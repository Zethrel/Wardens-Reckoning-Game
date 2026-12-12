// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
namespace WardensReckoning.Maker;

/// <summary>
/// Each people its own land: where it likes to live, and what it can grow there (game step 63, a port of the
/// generator's north/tastes.py, its start).
///
/// 1. **Its own site score:** the usual five parts with the people's own weights (people_sites), and three more it
///    may look for: *high ground* (0 at the sea, 1 at the top), *near metal* (1 on a deposit, 0 at MetalReach cells),
///    *away from others* (0 at another people's settlement, 1 at OthersReach cells from any). Its food part is its own.
/// 2. **Extra settlements at the start:** after the peoples have spread, each people with tastes founds its "extra"
///    settlements on its best sites, in its own land or no one's, on land no settlement farms, MinDistance from every
///    other; each farms the free land round it, as a colony does.
/// 3. **Its own food:** people_food says how much a biome grows for this people instead of biome_food; a path may
///    farm some biomes as others (path_land in factions.json).
/// </summary>
public sealed class Tastes
{
    /// <summary>How far, in cells of a 256 map, "near metal" and "away from others" reach.</summary>
    public const int MetalReach = 30, OthersReach = 30;

    readonly IReadOnlyList<Culture> cultures;
    readonly SettlementRules rules;
    readonly FactionRules factionRules;
    readonly int[,] biomes;
    readonly BiomeRules biomeRules;
    readonly double[,] heights;
    readonly WaterMap water;
    readonly double seaLevel;
    readonly Settled settled;
    readonly Dictionary<(int People, string? Path), double[,]> scores = new();

    /// <summary>Every own site score worked out, by people and path (kept for the history's migration).</summary>
    public IReadOnlyDictionary<(int People, string? Path), double[,]> Scores => scores;

    /// <summary>How many extra settlements each people founded at the start.</summary>
    public Dictionary<int, int> Founded { get; } = new();

    public Tastes(IReadOnlyList<Culture> cultures, SettlementRules rules, FactionRules factionRules, int[,] biomes, BiomeRules biomeRules,
                  double[,] heights, WaterMap water, double seaLevel, Settled settled)
    {
        (this.cultures, this.rules, this.factionRules, this.biomes, this.biomeRules) = (cultures, rules, factionRules, biomes, biomeRules);
        (this.heights, this.water, this.seaLevel, this.settled) = (heights, water, seaLevel, settled);
    }

    string? NameOf(int people) => people >= 0 && people < cultures.Count ? cultures[people].Name : null;

    /// <summary>The people's own site weights, in order, or null (it uses the usual ones).</summary>
    IReadOnlyList<(string Part, double Weight)>? Weights(int people) =>
        NameOf(people) is string name && rules.PeopleSites.TryGetValue(name, out var wants) ? wants.Weights : null;

    int Extra(int people) => NameOf(people) is string name && rules.PeopleSites.TryGetValue(name, out var wants) ? wants.Extra : 0;

    /// <summary>The path a first faction starts on.</summary>
    string? StartPath(int people, PeopleMap folk, int faction)
    {
        if (folk.Firsts != null && faction >= 0)
            return factionRules.Find(folk.Firsts[faction])!.Path;
        return (factionRules.Find(NameOf(people) ?? "") ?? factionRules.DefaultFaction).Path;
    }

    /// <summary>The biome a path farms this biome as (by name); itself if the path changes nothing.</summary>
    string FarmedAs(string? path, string biome) =>
        path != null && factionRules.PathLand.TryGetValue(path, out var land) && land.TryGetValue(biome, out var other) ? other : biome;

    /// <summary>How much food a biome (its place in the biome rules; -1 none) grows for a people on a path.</summary>
    public double FoodOf(int people, int biome, string? path)
    {
        if (biome < 0)
            return 0.0;
        string name = FarmedAs(path, biomeRules.Biomes[biome].Name);
        if (NameOf(people) is string who && rules.PeopleFood.TryGetValue(who, out var own) && own.TryGetValue(name, out var food))
            return food;
        return rules.BiomeFood.GetValueOrDefault(name, rules.DefaultFood);
    }

    /// <summary>The people's own site score of every cell (0 on the sea and lakes), worked out once for each path and
    /// kept. `peopleOf` says which people a settlement is, for "away from others".</summary>
    public double[,] ScoreGrid(int people, IReadOnlyList<Settlement> places, IReadOnlyList<Deposit> deposits,
                               Func<Settlement, int> peopleOf, string? path)
    {
        if (scores.TryGetValue((people, path), out var kept))
            return kept;
        int rows = heights.GetLength(0), columns = heights.GetLength(1);
        var weights = Weights(people) ?? rules.SiteWeights.Select(p => (p.Key, p.Value)).ToList();
        var parts = new Dictionary<string, double[,]>(settled.Parts);
        var food = new double[rows, columns];
        Coasts.Each(rows, columns, (r, c) => food[r, c] = FoodOf(people, biomes[r, c], path));
        parts["food"] = food;
        double Weight(string part) => weights.Where(w => w.Part == part).Select(w => w.Weight).FirstOrDefault();
        if (Weight("high_ground") != 0)
        {
            var high = new double[rows, columns];
            Coasts.Each(rows, columns, (r, c) => high[r, c] = Math.Max(0.0, (heights[r, c] - seaLevel) / (1.0 - seaLevel)));
            parts["high_ground"] = high;
        }
        if (Weight("near_metal") != 0)
        {
            var metal = new bool[rows, columns];
            foreach (var d in deposits)
                metal[d.Y, d.X] = true;
            parts["near_metal"] = Settlements.Nearness(metal, MetalReach);
        }
        if (Weight("away_from_others") != 0)
        {
            var others = new bool[rows, columns];
            foreach (var p in places.Where(p => !p.Ruined && peopleOf(p) >= 0 && peopleOf(p) != people))
                others[p.Y, p.X] = true;
            var near = Settlements.Nearness(others, OthersReach);
            var away = new double[rows, columns];
            Coasts.Each(rows, columns, (r, c) => away[r, c] = 1.0 - near[r, c]);
            parts["away_from_others"] = away;
        }
        double total = Grid.PythonSum(weights.Select(w => w.Weight));
        var grid = new double[rows, columns];
        if (total != 0)
        {
            var lakes = water.LakeCells();
            Coasts.Each(rows, columns, (r, c) =>
                grid[r, c] = water.Ocean[r, c] || lakes[r, c] ? 0.0 : Grid.PythonSum(weights.Select(w => w.Weight * parts[w.Part][r, c])) / total);
        }
        scores[(people, path)] = grid;
        return grid;
    }

    /// <summary>The food of these cells for a people on a path (added as Python's sum adds), and the people it feeds.</summary>
    public (double Food, int Capacity) Capacity(IEnumerable<(int X, int Y)> cells, int people, string? path)
    {
        double share = (double)(Settlements.ReferenceSize * Settlements.ReferenceSize) / (heights.GetLength(0) * heights.GetLength(1));
        double food = Grid.PythonSum(cells.Select(c => FoodOf(people, biomes[c.Y, c.X], path))) * share;
        return (food, (int)Math.Round(food * rules.PeoplePerFood));
    }

    /// <summary>Each first faction's extra settlements at the start, on its best sites; returns their indices. A people's
    /// extra settlements are shared among its first factions, each founding its share (rounded up) in its own land or
    /// no one's.</summary>
    public List<int> FoundExtras(PeopleMap folk, IReadOnlyList<Deposit> deposits, long seed)
    {
        var places = settled.Settlements;
        var owner = settled.Owner;
        int rows = owner.GetLength(0), columns = owner.GetLength(1);
        int spacing = Settlements.DistanceCells(rules.MinDistance, columns, rows);
        var lakes = water.LakeCells();
        var founded = new List<int>();
        var peopleOf = folk.PeopleOf;
        for (int faction = 0; faction < peopleOf.Count; faction++)
        {
            int people = peopleOf[faction];
            int wanted = Weights(people) != null ? Extra(people) : 0;
            if (wanted <= 0)
                continue;
            wanted = (int)Math.Ceiling((double)wanted / peopleOf.Count(p => p == people));
            string? path = StartPath(people, folk, faction);
            var grid = ScoreGrid(people, places, deposits, p => p.Culture is int c ? peopleOf[c] : -1, path);
            var sites = new List<(double Score, int X, int Y)>();
            int me = faction;
            Coasts.Each(rows, columns, (y, x) =>
            {
                if (grid[y, x] >= rules.MinSiteScore && owner[y, x] < 0 && (folk.CultureOf[y, x] < 0 || folk.CultureOf[y, x] == me))
                    sites.Add((grid[y, x], x, y));
            });
            int made = 0;
            foreach (var (score, x, y) in sites.OrderBy(s => -s.Score).ThenBy(s => s.Y).ThenBy(s => s.X))
            {
                if (made >= wanted)
                    break;
                if (owner[y, x] >= 0 || places.Any(p => Math.Sqrt((x - p.X) * (x - p.X) + (y - p.Y) * (y - p.Y)) < spacing))
                    continue;
                int index = places.Count;
                var cells = Claim(x, y, owner, water.Ocean, lakes, spacing);
                var (food, capacity) = Capacity(cells, people, path);
                double filled = 0.4 + 0.5 * Sim.Noise.Lattice(x, y, seed + 307);
                int population = (int)Math.Round(capacity * filled);
                places.Add(new Settlement { X = x, Y = y, Score = score, Land = cells.Count, Food = food, Capacity = capacity,
                                            Population = population, Name = folk.Namer.Name(people, "settlement"), Culture = faction });
                foreach (var (cx, cy) in cells)
                {
                    owner[cy, cx] = index;
                    if (folk.CultureOf[cy, cx] < 0)
                        folk.CultureOf[cy, cx] = faction;
                }
                founded.Add(index);
                made++;
            }
            if (made > 0)
                Founded[people] = Founded.GetValueOrDefault(people) + made;
        }
        return founded;
    }

    /// <summary>At the start: every settlement's food, capacity and people by its people's own food and the land its
    /// path makes livable.</summary>
    public void Recount(long seed, PeopleMap folk)
    {
        if (rules.PeopleFood.Count == 0 && factionRules.PathLand.Values.All(l => l.Count == 0))
            return;
        var places = settled.Settlements;
        var cells = CellsOf(settled.Owner, places.Count);
        for (int index = 0; index < places.Count; index++)
        {
            var place = places[index];
            if (place.Culture is not int faction)
                continue;
            int people = folk.PeopleAt(faction);
            string? path = StartPath(people, folk, faction);
            bool ownFood = NameOf(people) is string name && rules.PeopleFood.ContainsKey(name);
            bool pathLand = path != null && factionRules.PathLand.TryGetValue(path, out var land) && land.Count > 0;
            if (!ownFood && !pathLand)
                continue;
            (place.Food, place.Capacity) = Capacity(cells[index], people, path);
            place.Population = (int)Math.Round(place.Capacity * (0.4 + 0.5 * Sim.Noise.Lattice(place.X, place.Y, seed + 307)));
        }
    }

    /// <summary>The cells each settlement farms, by its index, in reading order.</summary>
    public static List<List<(int X, int Y)>> CellsOf(int[,] owner, int count)
    {
        var cells = Enumerable.Range(0, count).Select(_ => new List<(int X, int Y)>()).ToList();
        Coasts.Each(owner.GetLength(0), owner.GetLength(1), (y, x) =>
        {
            if (owner[y, x] >= 0 && owner[y, x] < count)
                cells[owner[y, x]].Add((x, y));
        });
        return cells;
    }

    /// <summary>The free land a new settlement at (x, y) farms: every unowned cell of land it reaches within `reach`
    /// steps through land no other settlement farms, and no further than `reach` as the crow flies (so it is round).</summary>
    public static List<(int X, int Y)> Claim(int x, int y, int[,] owner, bool[,] ocean, bool[,] lakes, int reach)
    {
        int rows = owner.GetLength(0), columns = owner.GetLength(1);
        var steps = new Dictionary<(int, int), int> { [(x, y)] = 0 };
        var cells = new List<(int X, int Y)> { (x, y) };
        var waiting = new Queue<(int X, int Y)>();
        waiting.Enqueue((x, y));
        while (waiting.Count > 0)
        {
            var (cx, cy) = waiting.Dequeue();
            if (steps[(cx, cy)] >= reach)
                continue;
            foreach (var (dx, dy) in Grid.Neighbours)
            {
                int nx = cx + dx, ny = cy + dy;
                if (nx < 0 || ny < 0 || nx >= columns || ny >= rows || steps.ContainsKey((nx, ny)) || owner[ny, nx] >= 0
                    || ocean[ny, nx] || lakes[ny, nx])
                    continue;
                if ((nx - x) * (nx - x) + (ny - y) * (ny - y) > reach * reach)
                    continue;                              // beyond the circle
                steps[(nx, ny)] = steps[(cx, cy)] + 1;
                cells.Add((nx, ny));
                waiting.Enqueue((nx, ny));
            }
        }
        return cells;
    }
}
