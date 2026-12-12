// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
namespace WardensReckoning.Maker;

/// <summary>What the water layer works out (game step 61). Grids are [row, column].</summary>
public sealed class WaterMap
{
    /// <summary>True for sea: at or below the sea's level and joined to the map's edge.</summary>
    public required bool[,] Ocean { get; init; }
    /// <summary>The lakes, each a list of its cells (x, y) sorted by x then y, the largest lake first.</summary>
    public required List<List<(int X, int Y)>> Lakes { get; set; }
    /// <summary>The water's surface: the land, with every hollow filled to its rim (tilted a hair towards the outlet).</summary>
    public required double[,] Surface { get; init; }
    /// <summary>Which way each cell's water runs: its neighbour's place in Grid.Neighbours, or -1 (sea, or nowhere lower).</summary>
    public required int[,] Steps { get; init; }
    /// <summary>The rain through each cell, its whole catchment (AddFlow); null until then.</summary>
    public double[,]? Flow { get; set; }

    /// <summary>Every cell in a lake, as a grid of true and false.</summary>
    public bool[,] LakeCells()
    {
        var cells = new bool[Ocean.GetLength(0), Ocean.GetLength(1)];
        foreach (var lake in Lakes)
            foreach (var (x, y) in lake)
                cells[y, x] = true;
        return cells;
    }
}

/// <summary>
/// Water: the sea, the lakes, and where rain runs to (game step 61, a port of the generator's north/water.py; given
/// the same heights, the same sea, lakes and rivers).
///
/// 1. **The sea:** every cell at or below the sea's level joined to the map's edge. A hollow below the sea inside the
///    land is not sea: nothing joins it to the ocean, so it becomes a lake.
/// 2. **Lakes:** water running into a hollow cannot leave until it is full to the lowest point of its rim. Filling
///    every hollow (priority-flood: from the sea, always stepping onto the lowest cell next to what is reached) gives
///    the lakes.
/// 3. **Drainage:** every land cell sends its water to the neighbour most steeply downhill; a filled lake is tilted a
///    hair towards where it spills, so water always finds its way out.
/// 4. **Flow:** each land cell catches its rain, and passes everything it holds to the cell below, from the highest
///    to the lowest: a cell's flow is the rain of its whole catchment. Where it is large, there is a river.
/// </summary>
public static class Water
{
    /// <summary>How much a filled lake tilts towards its outlet at each step: far too small to see.</summary>
    public const double Tilt = 1e-6;

    /// <summary>Flow is measured as if the map were 256 × 256, so river sizes mean the same at any size.</summary>
    public const double ReferenceCells = 256 * 256;

    /// <summary>Yearly rain, in millimetres, that counts as one unit.</summary>
    public const double RainPerUnit = 1000;

    /// <summary>Steps 1 to 3: the sea, the lakes and which way water runs. No flow yet.</summary>
    public static WaterMap ShapeWater(double[,] heights, double seaLevel)
    {
        var ocean = FindOcean(heights, seaLevel);
        var lakes = FindLakes(heights, ocean, Fill(heights, ocean, 0));
        var surface = Fill(heights, ocean, Tilt);
        return new WaterMap { Ocean = ocean, Lakes = lakes, Surface = surface, Steps = DrainageSteps(surface, ocean) };
    }

    /// <summary>Step 4: the flow from `rainfall` (mm a year; null: one unit for every land cell). With the temperature
    /// and the lake rules, only the rain that runs off counts.</summary>
    public static WaterMap AddFlow(WaterMap water, double[,]? rainfall = null, double[,]? temperature = null, LakeRules? rules = null)
    {
        if (rainfall != null && temperature != null && rules != null)
            rainfall = Runoff(rainfall, temperature, rules);
        water.Flow = Accumulate(water.Surface, water.Ocean, water.Steps, rainfall);
        return water;
    }

    /// <summary>How much water the sun can take a year, in millimetres.</summary>
    public static double Evaporation(double temperature, LakeRules rules) =>
        Math.Max(rules.EvaporationLeast, rules.EvaporationAtZero + rules.EvaporationPerDegree * temperature);

    /// <summary>The rain that runs off to the rivers, in millimetres a year: rain × e^(-evaporation / rain).</summary>
    public static double[,] Runoff(double[,] rainfall, double[,] temperature, LakeRules rules)
    {
        int rows = rainfall.GetLength(0), columns = rainfall.GetLength(1);
        var result = new double[rows, columns];
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < columns; c++)
            {
                double rain = rainfall[r, c];
                result[r, c] = rain > 0 ? rain * Math.Exp(-Evaporation(temperature[r, c], rules) / Math.Max(rain, 1e-9)) : 0;
            }
        return result;
    }

    /// <summary>True for each cell at or below the sea's level that joins the map's edge (a flood fill from the low
    /// cells on the edge, over all eight neighbours).</summary>
    public static bool[,] FindOcean(double[,] heights, double seaLevel)
    {
        int rows = heights.GetLength(0), columns = heights.GetLength(1);
        var found = new bool[rows, columns];
        var visit = new Stack<(int R, int C)>();
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < columns; c++)
                if ((r == 0 || c == 0 || r == rows - 1 || c == columns - 1) && heights[r, c] <= seaLevel)
                {
                    found[r, c] = true;
                    visit.Push((r, c));
                }
        while (visit.Count > 0)
        {
            var (r, c) = visit.Pop();
            foreach (var (dx, dy) in Grid.Neighbours)
            {
                int ar = r + dy, ac = c + dx;
                if (ar >= 0 && ac >= 0 && ar < rows && ac < columns && !found[ar, ac] && heights[ar, ac] <= seaLevel)
                {
                    found[ar, ac] = true;
                    visit.Push((ar, ac));
                }
            }
        }
        return found;
    }

    /// <summary>
    /// The water's surface: every hollow filled to the lowest point of its rim. From the sea and the map's edge (where
    /// water can leave), always continuing from the lowest cell reached so far; a waiting line sorted by level, ties
    /// broken by when a cell joined it, so the same heights always give the same lakes.
    /// </summary>
    public static double[,] Fill(double[,] heights, bool[,] ocean, double tilt)
    {
        int rows = heights.GetLength(0), columns = heights.GetLength(1);
        var level = new double[rows, columns];
        var reached = new bool[rows, columns];
        var waiting = new PriorityQueue<(int R, int C), (double Level, long Order)>();
        long order = 0;
        bool Edge(int r, int c) => r == 0 || c == 0 || r == rows - 1 || c == columns - 1;
        // The sea and the land on the map's edge are at their own level. Only sea next to land, and the edge's land,
        // can lead somewhere new, so only they start in the line (in reading order, as the generator's).
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < columns; c++)
            {
                bool edgeLand = Edge(r, c) && !ocean[r, c];
                if (!ocean[r, c] && !edgeLand)
                    continue;
                level[r, c] = heights[r, c];
                reached[r, c] = true;
                bool nextToLand = false;
                foreach (var (dx, dy) in Grid.Neighbours)
                {
                    int ar = r + dy, ac = c + dx;
                    if (ar >= 0 && ac >= 0 && ar < rows && ac < columns && !ocean[ar, ac])
                        nextToLand = true;
                }
                if ((ocean[r, c] && nextToLand) || edgeLand)
                    waiting.Enqueue((r, c), (heights[r, c], order++));
            }
        while (waiting.TryDequeue(out var cell, out var at))
        {
            foreach (var (dx, dy) in Grid.Neighbours)
            {
                int ar = cell.R + dy, ac = cell.C + dx;
                if (ar < 0 || ac < 0 || ar >= rows || ac >= columns || reached[ar, ac])
                    continue;
                // Lower than where we came from: a hollow, filled to our level.
                double here = at.Level + tilt;
                level[ar, ac] = here > heights[ar, ac] ? here : heights[ar, ac];
                reached[ar, ac] = true;
                waiting.Enqueue((ar, ac), (level[ar, ac], order++));
            }
        }
        return level;
    }

    /// <summary>The filled cells that are not sea, grouped into lakes (cells touching across a side or a corner), the
    /// largest first.</summary>
    public static List<List<(int X, int Y)>> FindLakes(double[,] heights, bool[,] ocean, double[,] waterLevel)
    {
        int rows = heights.GetLength(0), columns = heights.GetLength(1);
        bool Wet(int r, int c) => !ocean[r, c] && waterLevel[r, c] > heights[r, c];
        var seen = new bool[rows, columns];
        var lakes = new List<List<(int X, int Y)>>();
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < columns; c++)
            {
                if (seen[r, c] || !Wet(r, c))
                    continue;
                seen[r, c] = true;
                var lake = new List<(int X, int Y)>();
                var visit = new Stack<(int R, int C)>();
                visit.Push((r, c));
                while (visit.Count > 0)
                {
                    var (vr, vc) = visit.Pop();
                    lake.Add((vc, vr));
                    foreach (var (dx, dy) in Grid.Neighbours)
                    {
                        int ar = vr + dy, ac = vc + dx;
                        if (ar >= 0 && ac >= 0 && ar < rows && ac < columns && !seen[ar, ac] && Wet(ar, ac))
                        {
                            seen[ar, ac] = true;
                            visit.Push((ar, ac));
                        }
                    }
                }
                lake.Sort();
                lakes.Add(lake);
            }
        // Largest first; lakes of the same size by their first cell.
        return lakes.OrderBy(l => -l.Count).ThenBy(l => l[0]).ToList();
    }

    /// <summary>For each land cell, which neighbour its water runs to: the steepest way down (the drop divided by the
    /// distance, 1 to a side and √2 to a corner), a tie going to the first in Grid.Neighbours; -1 for the sea and for
    /// land with nowhere lower to go.</summary>
    public static int[,] DrainageSteps(double[,] surface, bool[,] ocean)
    {
        int rows = surface.GetLength(0), columns = surface.GetLength(1);
        var best = new int[rows, columns];
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < columns; c++)
            {
                best[r, c] = -1;
                if (ocean[r, c])
                    continue;
                double steepest = 0;
                for (int k = 0; k < Grid.Neighbours.Length; k++)
                {
                    var (dx, dy) = Grid.Neighbours[k];
                    int ar = r + dy, ac = c + dx;
                    if (ar < 0 || ac < 0 || ar >= rows || ac >= columns)
                        continue;
                    double slope = (surface[r, c] - surface[ar, ac]) / Math.Sqrt(dx * dx + dy * dy);
                    if (slope > steepest)
                    {
                        steepest = slope;
                        best[r, c] = k;
                    }
                }
            }
        return best;
    }

    /// <summary>The cell (row, column) that cell (r, c)'s water runs to, or null.</summary>
    public static (int R, int C)? Below(int[,] steps, int r, int c) =>
        steps[r, c] < 0 ? null : (r + Grid.Neighbours[steps[r, c]].Dy, c + Grid.Neighbours[steps[r, c]].Dx);

    /// <summary>How much rain passes through each cell, its whole catchment: the land cells visited from the highest to
    /// the lowest (cells of the same height in reading order), each passing all it holds to the cell below.</summary>
    public static double[,] Accumulate(double[,] surface, bool[,] ocean, int[,] steps, double[,]? rainfall)
    {
        int rows = surface.GetLength(0), columns = surface.GetLength(1);
        double cellShare = ReferenceCells / (columns * rows);
        var land = new List<int>();
        for (int i = 0; i < rows * columns; i++)
            if (!ocean[i / columns, i % columns])
                land.Add(i);
        var order = land.OrderBy(i => -surface[i / columns, i % columns]).ToList();     // OrderBy is stable
        var flow = new double[rows, columns];
        foreach (int i in order)
        {
            int r = i / columns, c = i % columns;
            double units = rainfall == null ? 1.0 : rainfall[r, c] / RainPerUnit;
            flow[r, c] += units * cellShare;
            if (Below(steps, r, c) is var (br, bc) && !ocean[br, bc])
                flow[br, bc] += flow[r, c];
        }
        return flow;
    }
}
