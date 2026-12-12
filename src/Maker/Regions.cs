// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
namespace WardensReckoning.Maker;

/// <summary>One area of the world to name: its kind ("land", "island", "sea", "ocean", "range" or a biome kind such as
/// "forest"), how many cells it covers, the cell deepest inside it (where a label goes), the people who name it (-1:
/// no one can), whether no one lived on it so the nearest people named it, and its name once given.</summary>
public sealed class Region
{
    public required string Kind { get; init; }
    public required int Cells { get; init; }
    public required int X { get; init; }
    public required int Y { get; init; }
    public required int People { get; init; }
    public required bool Nearest { get; init; }
    public string? Name { get; set; }
}

/// <summary>
/// Names of the land: landmasses, seas, the ocean, mountain ranges and regions of one biome (game step 63, a port of
/// the generator's north/regions.py).
///
/// 1. **Landmasses:** every piece of land the sea surrounds, lakes included: a *land* from LandSize cells, an *island*
///    from SmallestIsland.
/// 2. **Seas and the ocean:** the water within SeaReach cells of a named landmass's coast is its *sea* (each cell to the
///    coast that reaches it first); all the water beyond is the one *ocean*.
/// 3. **Mountain ranges:** connected land at least RangeMetres above the sea.
/// 4. **Regions of one biome kind:** connected land whose biomes give the same kind of name.
/// 5. **Who names them:** the people whose land covers most of it, or, if no one lives there, the people nearest.
///
/// Sizes are for a 256 × 256 map and grow with the map. The regions are found before the history, from the land and the
/// peoples as they are then, and named after it with dice of their own.
/// </summary>
public static class Regions
{
    public static readonly string[] Kinds = { "land", "island", "sea", "ocean", "range" };
    /// <summary>The order regions are named in; biome regions come after, by kind.</summary>
    public static readonly string[] Order = { "land", "island", "ocean", "sea", "range" };
    public const string NearestNote = "no one lived there: named by the nearest people";
    /// <summary>Straight steps only (no diagonals), for growing over the sea and towards the nearest people.</summary>
    static readonly (int Dx, int Dy)[] Straight = { (1, 0), (-1, 0), (0, 1), (0, -1) };

    /// <summary>Every region to be named, in the order they are to be named. `peopleOf` is each cell's people (-1: none).</summary>
    public static List<Region> Find(double[,] heights, WaterMap water, int[,] biomes, BiomeRules biomeRules, int[,] peopleOf,
                                    double seaLevel, double peakMetres, RegionRules rules)
    {
        int rows = heights.GetLength(0), columns = heights.GetLength(1);
        double area = Math.Pow(columns / 256.0, 2);
        double reach = rules.SeaReach * columns / 256;
        var sea = water.Ocean;
        var lake = water.LakeCells();
        var nearest = NearestPeople(peopleOf);

        Region MakeRegion(string kind, List<int> positions)
        {
            var (x, y) = DeepestOf(positions, columns);
            var (people, counted) = Majority(positions.Select(p => peopleOf[p / columns, p % columns]));
            bool byNearest = counted == 0;
            if (byNearest)
                people = Majority(positions.Select(p => nearest[p / columns, p % columns])).Value;
            return new Region { Kind = kind, Cells = positions.Count, X = x, Y = y, People = people, Nearest = byNearest };
        }

        // 1. Landmasses: all land, lakes included.
        var landmassOf = new int[rows, columns];
        Coasts.Each(rows, columns, (r, c) => landmassOf[r, c] = -1);
        var namedLands = new List<Region>();
        foreach (var positions in Grid.Areas(Coasts.Not(sea)))
        {
            if (positions.Count < rules.SmallestIsland * area)
                continue;
            foreach (int p in positions)
                landmassOf[p / columns, p % columns] = namedLands.Count;
            namedLands.Add(MakeRegion(positions.Count >= rules.LandSize * area ? "land" : "island", positions));
        }

        // 2. Seas: grown out over the water from each named landmass's coast at once.
        var (seaOf, ocean) = CoastalSeas(sea, landmassOf, namedLands.Count, reach);
        var seas = seaOf.Where(p => p.Count >= rules.SmallestSea * area).Select(p => MakeRegion("sea", p)).ToList();
        var oceans = ocean.Count >= rules.SmallestSea * area ? new List<Region> { MakeRegion("ocean", ocean) } : new List<Region>();

        // 3. Mountain ranges: high land that is not a lake.
        var metres = Climate.Metres(heights, seaLevel, peakMetres);
        var high = new bool[rows, columns];
        Coasts.Each(rows, columns, (r, c) => high[r, c] = !sea[r, c] && !lake[r, c] && metres[r, c] >= rules.RangeMetres);
        var ranges = Grid.Areas(high).Where(p => p.Count >= rules.SmallestRange * area).Select(p => MakeRegion("range", p)).ToList();

        // 4. Regions of one biome kind: each cell labelled with its kind's number (-1: none).
        var kinds = rules.BiomeNames.Values.Where(k => k != null).Select(k => k!).Distinct().OrderBy(k => k, StringComparer.Ordinal).ToList();
        var label = new int[rows, columns];
        Coasts.Each(rows, columns, (r, c) =>
        {
            label[r, c] = -1;
            if (sea[r, c] || lake[r, c] || biomes[r, c] < 0)
                return;
            if (rules.BiomeNames.TryGetValue(biomeRules.Biomes[biomes[r, c]].Name, out var kind) && kind != null)
                label[r, c] = kinds.IndexOf(kind);
        });
        var byBiome = Grid.Areas(label).Where(p => p.Count >= rules.SmallestBiomeRegion * area)
                          .Select(p => MakeRegion(kinds[label[p[0] / columns, p[0] % columns]], p)).ToList();

        var found = new List<Region>();
        var all = namedLands.Concat(oceans).Concat(seas).Concat(ranges).ToList();
        foreach (var kind in Order)
            found.AddRange(all.Where(r => r.Kind == kind).OrderBy(r => -r.Cells).ThenBy(r => r.Y).ThenBy(r => r.X));
        found.AddRange(byBiome.OrderBy(r => r.Kind, StringComparer.Ordinal).ThenBy(r => -r.Cells).ThenBy(r => r.Y).ThenBy(r => r.X));
        return found;
    }

    /// <summary>Gives every region with a people a name, in order; a region nobody can name keeps null.</summary>
    public static List<Region> Name(List<Region> regions, Namer namer)
    {
        foreach (var region in regions.Where(r => r.People >= 0))
            region.Name = namer.Name(region.People, region.Kind);
        return regions;
    }

    /// <summary>The named regions as named places, to list and export with the rivers and lakes.</summary>
    public static List<NamedPlace> NamedPlaces(IEnumerable<Region> regions) =>
        regions.Where(r => r.Name != null).Select(r => new NamedPlace
        {
            Kind = r.Kind, Name = r.Name!, X = r.X, Y = r.Y, Culture = r.People, Size = r.Cells,
            Note = r.Nearest ? NearestNote : "",
        }).ToList();

    /// <summary>The sea cells (positions y × columns + x) of each named landmass, and the ocean: every other sea cell. The
    /// sea a straight step from a landmass is its sea at distance 1 (the lowest numbered landmass, if two); from there
    /// each grows out a straight step at a time, all together, until `reach` steps from the coast.</summary>
    static (List<List<int>> Seas, List<int> Ocean) CoastalSeas(bool[,] sea, int[,] landmassOf, int count, double reach)
    {
        int rows = sea.GetLength(0), columns = sea.GetLength(1);
        var owner = new int[rows, columns];
        var queue = new Queue<(int R, int C, int Distance)>();
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < columns; c++)
            {
                owner[r, c] = -1;
                if (!sea[r, c])
                    continue;
                int coast = int.MaxValue;
                foreach (var (dx, dy) in Straight)
                {
                    int ar = r + dy, ac = c + dx;
                    if (ar >= 0 && ac >= 0 && ar < rows && ac < columns && landmassOf[ar, ac] >= 0)
                        coast = Math.Min(coast, landmassOf[ar, ac]);
                }
                if (coast != int.MaxValue)
                {
                    owner[r, c] = coast;
                    queue.Enqueue((r, c, 1));
                }
            }
        while (queue.Count > 0)
        {
            var (r, c, distance) = queue.Dequeue();
            if (distance >= reach)
                continue;
            foreach (var (dx, dy) in Straight)
            {
                int ar = r + dy, ac = c + dx;
                if (ar >= 0 && ac >= 0 && ar < rows && ac < columns && sea[ar, ac] && owner[ar, ac] < 0)
                {
                    owner[ar, ac] = owner[r, c];
                    queue.Enqueue((ar, ac, distance + 1));
                }
            }
        }
        var seas = Enumerable.Range(0, count).Select(_ => new List<int>()).ToList();
        var ocean = new List<int>();
        Coasts.Each(rows, columns, (r, c) =>
        {
            if (!sea[r, c])
                return;
            if (owner[r, c] >= 0)
                seas[owner[r, c]].Add(r * columns + c);
            else
                ocean.Add(r * columns + c);
        });
        return (seas, ocean);
    }

    /// <summary>For every cell, the people whose land is nearest it (straight steps over land and sea alike; -1 if there
    /// are none): every people's land grows out a step at a time, all together, each cell to whichever reaches it first.</summary>
    public static int[,] NearestPeople(int[,] peopleOf)
    {
        int rows = peopleOf.GetLength(0), columns = peopleOf.GetLength(1);
        var nearest = (int[,])peopleOf.Clone();
        var queue = new Queue<(int R, int C)>();
        Coasts.Each(rows, columns, (r, c) => { if (peopleOf[r, c] >= 0) queue.Enqueue((r, c)); });
        while (queue.Count > 0)
        {
            var (r, c) = queue.Dequeue();
            foreach (var (dx, dy) in Straight)
            {
                int ar = r + dy, ac = c + dx;
                if (ar >= 0 && ac >= 0 && ar < rows && ac < columns && nearest[ar, ac] < 0)
                {
                    nearest[ar, ac] = nearest[r, c];
                    queue.Enqueue((ar, ac));
                }
            }
        }
        return nearest;
    }

    /// <summary>The value met most often, ignoring -1 (the lowest on a tie; -1 if none), and how many were not -1.</summary>
    static (int Value, int Counted) Majority(IEnumerable<int> values)
    {
        var counts = new SortedDictionary<int, int>();
        int counted = 0;
        foreach (int v in values.Where(v => v >= 0))
        {
            counts[v] = counts.GetValueOrDefault(v) + 1;
            counted++;
        }
        if (counted == 0)
            return (-1, 0);
        int best = -1, most = 0;
        foreach (var (value, n) in counts)
            if (n > most)
                (best, most) = (value, n);
        return (best, counted);
    }

    /// <summary>The cell furthest inside an area (the most straight steps from its edge); among those, the one nearest
    /// the area's middle (then the topmost, then the leftmost).</summary>
    static (int X, int Y) DeepestOf(List<int> positions, int columns)
    {
        var depths = Grid.DepthIn(positions, columns);
        int deepest = depths.Max();
        var cells = positions.Where((_, k) => depths[k] == deepest).Select(p => (X: p % columns, Y: p / columns)).ToList();
        double mx = (double)cells.Sum(c => (long)c.X) / cells.Count, my = (double)cells.Sum(c => (long)c.Y) / cells.Count;
        return cells.OrderBy(c => Hypot(c.X - mx, c.Y - my)).ThenBy(c => c.Y).ThenBy(c => c.X).First();
    }

    /// <summary>√(x² + y²), as Python's math.hypot: the same for both orders of x and y.</summary>
    static double Hypot(double x, double y) => double.Hypot(x, y);
}
