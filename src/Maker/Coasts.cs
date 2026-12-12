// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
namespace WardensReckoning.Maker;

/// <summary>A place on the coast or in the land: the cell that marks it, and how many cells it covers (1 for a
/// harbour or an atoll).</summary>
public sealed record Feature(int X, int Y, int Cells);

/// <summary>What the coasts are like: a grid of Coasts.Kinds places (0 none, 1 beach, 2 cliff, 3 tidal flat, 4 reef),
/// and the bays, capes, harbours and atolls, the largest first.</summary>
public sealed record CoastMap(int[,] Kind, IReadOnlyList<Feature> Bays, IReadOnlyList<Feature> Capes,
                              IReadOnlyList<Feature> Harbours, IReadOnlyList<Feature> Atolls);

/// <summary>
/// The coasts: beaches, cliffs, tidal flats, reefs and atolls, bays, capes and harbours (game step 62, a port of the
/// generator's north/coasts.py). Where the land meets the sea, its shape decides what the shore is like:
///
/// - A **gentle** shore gets a **beach**, unless it is frozen; a **steep** one is a **cliff**. Steepness is the rise
///   between neighbouring cells in height per world unit, so it means the same at every map size.
/// - **Shelter** is how much of the square around a cell is land. Sea with a lot of land round it is a **bay**; land
///   with a lot of sea round it a **cape**.
/// - In shallow, sheltered water by a gentle shore the tide leaves **tidal flats**.
/// - In warm, shallow sea a little off the shore **coral reefs** grow; round a warm seamount, a ring: an **atoll**.
/// - A **harbour** is deep, sheltered water right by a shore that is no cliff.
///
/// Nothing here changes the land or the water: it says what the coast is.
/// </summary>
public static class Coasts
{
    public static readonly string[] Kinds = { "none", "beach", "cliff", "tidal flat", "reef" };
    public const int Beach = 1, Cliff = 2, Tidal = 3, Reef = 4;

    /// <summary>What every coast is like. `cell` is a cell's width in world units; the shores of `fjords` are cliffs
    /// (a glacier left their walls steep).</summary>
    public static CoastMap Shape(double[,] h, WaterMap water, double[,] temperature, IReadOnlyList<Volcano> volcanoes,
                                 double cell, double seaLevel, CoastRules rules, long seed, IReadOnlyList<Fjord>? fjords = null)
    {
        int rows = h.GetLength(0), columns = h.GetLength(1);
        var sea = water.Ocean;
        var land = Not(sea);
        int Cells(double length) => Math.Max(1, (int)Math.Round(length / cell));

        var steep = Grid.Steepness(h, cell);
        var shore = And(Grid.Grow(sea, 1), land);              // land right by the sea
        var nearShore = And(Grid.Grow(land, 1), sea);          // sea right by the land
        var kind = new int[rows, columns];

        // Beaches and cliffs.
        var beachLand = And(Grid.Grow(sea, Cells(rules.BeachWidth)), land);
        bool Gentle(int r, int c) => steep[r, c] < rules.BeachSlope;
        var cliffs = new bool[rows, columns];
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < columns; c++)
            {
                if (beachLand[r, c] && Gentle(r, c) && temperature[r, c] > rules.BeachWarmth)
                    kind[r, c] = Beach;
                cliffs[r, c] = shore[r, c] && steep[r, c] >= rules.CliffSlope;
            }
        if (fjords is { Count: > 0 })
        {
            var cut = new bool[rows, columns];
            foreach (var fjord in fjords)
                foreach (var (x, y) in fjord.Cells)
                    cut[y, x] = sea[y, x];
            var byFjord = Grid.Grow(cut, 1);
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < columns; c++)
                    cliffs[r, c] |= shore[r, c] && byFjord[r, c];
        }
        Each(rows, columns, (r, c) => { if (cliffs[r, c]) kind[r, c] = Cliff; });

        // Shelter, bays and capes.
        var sheltered = Shelter(land, Cells(rules.ShelterReach));
        var open = new double[rows, columns];
        Each(rows, columns, (r, c) => open[r, c] = 1 - sheltered[r, c]);
        var bayMask = new bool[rows, columns];
        var capeMask = new bool[rows, columns];
        var nearSea = Grid.Grow(sea, 2);
        Each(rows, columns, (r, c) =>
        {
            bayMask[r, c] = sea[r, c] && sheltered[r, c] >= rules.BayShelter;
            capeMask[r, c] = land[r, c] && open[r, c] >= rules.CapeSea && nearSea[r, c];
        });
        var bays = Features(bayMask, sheltered, rules.SmallestBay / (cell * cell), deepest: true);
        var capes = Features(capeMask, open, rules.SmallestCape / (cell * cell), deepest: false);

        // Tidal flats: shallow, sheltered sea by a gentle shore.
        var gentleShore = new bool[rows, columns];
        Each(rows, columns, (r, c) => gentleShore[r, c] = shore[r, c] && Gentle(r, c));
        var byGentleShore = Grid.Grow(gentleShore, Cells(rules.TidalWidth));
        Each(rows, columns, (r, c) =>
        {
            if (sea[r, c] && h[r, c] > seaLevel - rules.TidalDepth && byGentleShore[r, c] && sheltered[r, c] >= rules.TidalShelter)
                kind[r, c] = Tidal;
        });

        // Reefs: warm, shallow sea a little off the shore; and atolls round warm seamounts.
        var far = Grid.Grow(land, Cells(rules.ReefFar));
        var near = Grid.Grow(land, Cells(rules.ReefNear));
        var xs = Enumerable.Range(0, columns).Select(c => (c + 0.5) * cell).ToArray();
        var ys = Enumerable.Range(0, rows).Select(r => (r + 0.5) * cell).ToArray();
        var patches = Plates.Noise(xs, ys, rules.ReefPatchSize, seed + 601, 3);
        Each(rows, columns, (r, c) =>
        {
            if (sea[r, c] && far[r, c] && !near[r, c] && patches[r, c] > rules.ReefGaps && temperature[r, c] >= rules.ReefWarmth
                && h[r, c] > seaLevel - rules.ReefDepth && kind[r, c] == 0)
                kind[r, c] = Reef;
        });
        var atolls = new List<Feature>();
        double radius = rules.AtollRadius / cell;
        foreach (var volcano in volcanoes)
        {
            if (volcano.Kind != "seamount" || temperature[volcano.Y, volcano.X] < rules.ReefWarmth)
                continue;
            int span = (int)radius + 2;
            for (int y = Math.Max(0, volcano.Y - span); y < Math.Min(rows, volcano.Y + span + 1); y++)
                for (int x = Math.Max(0, volcano.X - span); x < Math.Min(columns, volcano.X + span + 1); x++)
                {
                    double apart = Math.Sqrt((x - volcano.X) * (x - volcano.X) + (y - volcano.Y) * (y - volcano.Y));
                    if (Math.Abs(apart - radius) <= 0.75 && sea[y, x])
                        kind[y, x] = Reef;
                }
            atolls.Add(new Feature(volcano.X, volcano.Y, 1));
        }

        // Harbours: deep, sheltered water right by a shore that is no cliff; the most sheltered first, kept apart.
        var besideCliff = Grid.Grow(cliffs, 1);
        var candidates = new List<int>();
        Each(rows, columns, (r, c) =>
        {
            if (nearShore[r, c] && !besideCliff[r, c] && h[r, c] < seaLevel - rules.HarbourDepth
                && sheltered[r, c] >= rules.HarbourShelter && kind[r, c] == 0)
                candidates.Add(r * columns + c);
        });
        var bestFirst = candidates.OrderBy(i => -sheltered[i / columns, i % columns]).ThenBy(i => i);
        var harbours = Plates.Spaced(bestFirst, columns, cell, rules.HarbourSpacing)
                             .Select(i => new Feature(i % columns, i / columns, 1)).ToList();
        return new CoastMap(kind, bays, capes, harbours, atolls);
    }

    /// <summary>
    /// The share of land in the square of `reach` cells round every cell (off the map counts as sea). A summed-area
    /// table holds, for every cell, how many land cells lie above and to the left of it; the land in any rectangle is
    /// then four look-ups (the whole corner, minus the strip above, minus the strip to the left, plus the corner taken
    /// away twice), so every square costs the same however large.
    /// </summary>
    public static double[,] Shelter(bool[,] land, int reach)
    {
        int rows = land.GetLength(0), columns = land.GetLength(1);
        var table = new double[rows + 1, columns + 1];
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < columns; c++)
                table[r + 1, c + 1] = (land[r, c] ? 1 : 0) + table[r, c + 1] + table[r + 1, c] - table[r, c];
        var share = new double[rows, columns];
        double square = (2 * reach + 1) * (2 * reach + 1);
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < columns; c++)
            {
                int top = Math.Clamp(r - reach, 0, rows), bottom = Math.Clamp(r + reach + 1, 0, rows);
                int left = Math.Clamp(c - reach, 0, columns), right = Math.Clamp(c + reach + 1, 0, columns);
                share[r, c] = (table[bottom, right] - table[top, right] - table[bottom, left] + table[top, left]) / square;
            }
        return share;
    }

    /// <summary>Each connected area of `mask` at least `smallest` cells large, as a Feature, the largest first (then by
    /// row and column). Its cell is the one furthest inside it (`deepest`), or the one where `score` is highest: the tip
    /// of a cape.</summary>
    public static List<Feature> Features(bool[,] mask, double[,] score, double smallest, bool deepest)
    {
        int columns = mask.GetLength(1);
        var found = new List<Feature>();
        foreach (var positions in Grid.Areas(mask))
        {
            if (positions.Count < smallest)
                continue;
            int best = positions[0];
            if (deepest)
            {
                var depths = Grid.DepthIn(positions, columns);
                int most = depths[0];
                for (int k = 1; k < depths.Length; k++)
                    if (depths[k] > most)
                        (most, best) = (depths[k], positions[k]);
            }
            else
            {
                double most = score[best / columns, best % columns];
                foreach (int p in positions)
                    if (score[p / columns, p % columns] > most)
                        (most, best) = (score[p / columns, p % columns], p);
            }
            found.Add(new Feature(best % columns, best / columns, positions.Count));
        }
        return found.OrderBy(f => -f.Cells).ThenBy(f => f.Y).ThenBy(f => f.X).ToList();
    }

    internal static bool[,] Not(bool[,] a)
    {
        var b = new bool[a.GetLength(0), a.GetLength(1)];
        Each(a.GetLength(0), a.GetLength(1), (r, c) => b[r, c] = !a[r, c]);
        return b;
    }

    internal static bool[,] And(bool[,] a, bool[,] b)
    {
        var both = new bool[a.GetLength(0), a.GetLength(1)];
        Each(a.GetLength(0), a.GetLength(1), (r, c) => both[r, c] = a[r, c] && b[r, c]);
        return both;
    }

    internal static void Each(int rows, int columns, Action<int, int> act)
    {
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < columns; c++)
                act(r, c);
    }
}
