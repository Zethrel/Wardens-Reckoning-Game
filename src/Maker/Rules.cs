// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using System.Text.Json.Nodes;

namespace WardensReckoning.Maker;

/// <summary>Reads the values of one content/world/*.json file: a missing or wrong value stops with the file's and the
/// value's name.</summary>
sealed class JsonValues
{
    readonly JsonObject root;
    readonly string file;

    public JsonValues(string json, string file)
    {
        this.file = file;
        root = JsonNode.Parse(json)?.AsObject() ?? throw new InvalidDataException(file + ": not a JSON object");
    }

    public double D(string key) => root[key]?.GetValue<double>() ?? throw new InvalidDataException(file + ": " + key + " missing");
    public int I(string key) => root[key]?.GetValue<int>() ?? throw new InvalidDataException(file + ": " + key + " missing");
    public string S(string key) => (string?)root[key] ?? throw new InvalidDataException(file + ": " + key + " missing");
    public JsonObject O(string key) => root[key] as JsonObject ?? throw new InvalidDataException(file + ": " + key + " missing");
    public JsonArray A(string key) => root[key] as JsonArray ?? throw new InvalidDataException(file + ": " + key + " missing");
}

/// <summary>The climate (step 61; content/world/climate.json, from the generator's climate_settings.py): the warmth at
/// sea level on the map's north and south edges (°C), the highest peak in metres, where the wind blows from (west,
/// east, north or south), and how wet the world is (1 is ordinary).</summary>
public sealed record ClimateRules(double NorthTemperature, double SouthTemperature, double PeakHeightMetres, string WindFrom,
                                  double Wetness)
{
    public static ClimateRules Read(string json)
    {
        var v = new JsonValues(json, "climate.json");
        var rules = new ClimateRules(v.D("north_temperature"), v.D("south_temperature"), v.D("peak_height_metres"),
                                     v.S("wind_from"), v.D("wetness"));
        if (rules.WindFrom is not ("west" or "east" or "north" or "south"))
            throw new InvalidDataException("climate.json: wind_from must be west, east, north or south");
        return rules;
    }
}

/// <summary>Lakes and runoff (step 61; content/world/lakes.json, from lake_settings.py): evaporation in millimetres a
/// year is EvaporationAtZero + EvaporationPerDegree × the temperature, never below EvaporationLeast. Water is a river from a flow
/// of RiverFlow; a lake has a name from MinLakeSize cells.</summary>
public sealed record LakeRules(double EvaporationAtZero, double EvaporationPerDegree, double EvaporationLeast,
                               double SaltFlatShare, double MineralReach, double RiverFlow, int MinLakeSize)
{
    public static LakeRules Read(string json)
    {
        var v = new JsonValues(json, "lakes.json");
        return new LakeRules(v.D("evaporation_at_zero"), v.D("evaporation_per_degree"), v.D("evaporation_least"),
                             v.D("salt_flat_share"), v.D("mineral_reach"), v.D("river_flow"), v.I("min_lake_size"));
    }
}

/// <summary>Erosion (step 61; content/world/erosion.json, from erosion_settings.py): Rounds of rivers cutting (Cutting ×
/// discharge ^ RiverPower) and slopes creeping (Creep); land never below the sea plus Lowest; lakes shallower than
/// SiltedDepth fill with mud.</summary>
public sealed record ErosionRules(int Rounds, double Cutting, double RiverPower, double Creep, double Lowest, double SiltedDepth)
{
    public static ErosionRules Read(string json)
    {
        var v = new JsonValues(json, "erosion.json");
        return new ErosionRules(v.I("rounds"), v.D("cutting"), v.D("river_power"), v.D("creep"), v.D("lowest"), v.D("silted_depth"));
    }
}

/// <summary>Fjords (step 61; content/world/fjords.json, from coast_settings.py): see that file's "about".</summary>
public sealed record FjordRules(double Cold, double Mountain, double Length, double Catchment, double Width, double Depth,
                                double Spacing, double Shortest, double Wander, double Branch)
{
    public static FjordRules Read(string json)
    {
        var v = new JsonValues(json, "fjords.json");
        return new FjordRules(v.D("fjord_cold"), v.D("fjord_mountain"), v.D("fjord_length"), v.D("fjord_catchment"),
                              v.D("fjord_width"), v.D("fjord_depth"), v.D("fjord_spacing"), v.D("fjord_shortest"),
                              v.D("fjord_wander"), v.D("fjord_branch"));
    }
}

/// <summary>Small helpers for grids ([row, column]) that several parts of the world maker share.</summary>
public static partial class Grid
{
    /// <summary>The eight neighbours of a cell, as (step across, step down), in the order every walk tries them (the
    /// generator's grids.NEIGHBOURS).</summary>
    public static readonly (int Dx, int Dy)[] Neighbours =
        { (-1, -1), (0, -1), (1, -1), (-1, 0), (1, 0), (-1, 1), (0, 1), (1, 1) };

    /// <summary>The value of a grid at fractional positions: column gx[r, c], row gy[r, c], blended between its four
    /// nearest cells (the generator's plates.blend).</summary>
    public static double[,] Blend(double[,] grid, Func<int, int, double> gx, Func<int, int, double> gy, int rows, int columns)
    {
        int gridRows = grid.GetLength(0), gridColumns = grid.GetLength(1);
        var result = new double[rows, columns];
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < columns; c++)
            {
                double x = Math.Clamp(gx(r, c), 0, gridColumns - 1), y = Math.Clamp(gy(r, c), 0, gridRows - 1);
                int ix = Math.Min((int)Math.Floor(x), Math.Max(gridColumns - 2, 0)), iy = Math.Min((int)Math.Floor(y), Math.Max(gridRows - 2, 0));
                double tx = x - ix, ty = y - iy;
                int right = Math.Min(ix + 1, gridColumns - 1), down = Math.Min(iy + 1, gridRows - 1);
                double top = grid[iy, ix] + (grid[iy, right] - grid[iy, ix]) * tx;
                double bottom = grid[down, ix] + (grid[down, right] - grid[down, ix]) * tx;
                result[r, c] = top + (bottom - top) * ty;
            }
        return result;
    }

    /// <summary>The grid as one cell per `factor` × `factor` block, each the block's average (a ragged edge is dropped).</summary>
    public static double[,] Shrink(double[,] grid, int factor)
    {
        if (factor == 1)
            return (double[,])grid.Clone();
        return Blocks(grid, factor, grid.GetLength(0) / factor, grid.GetLength(1) / factor);
    }

    /// <summary>One value per `factor` × `factor` block: the block's average, a ragged edge counting its own cells (the
    /// last row and column repeated to fill the block; the generator's coarse.block_mean).</summary>
    public static double[,] BlockMean(double[,] grid, int factor) =>
        Blocks(grid, factor, (grid.GetLength(0) + factor - 1) / factor, (grid.GetLength(1) + factor - 1) / factor);

    /// <summary>The blocks' averages, added as NumPy's mean over a block adds them: each row of the block pairwise,
    /// then the rows' sums one after another.</summary>
    static double[,] Blocks(double[,] grid, int factor, int rows, int columns)
    {
        int lastRow = grid.GetLength(0) - 1, lastColumn = grid.GetLength(1) - 1;
        var result = new double[rows, columns];
        var row = new double[factor];
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < columns; c++)
            {
                double sum = 0;
                for (int i = 0; i < factor; i++)
                {
                    for (int j = 0; j < factor; j++)
                        row[j] = grid[Math.Min(r * factor + i, lastRow), Math.Min(c * factor + j, lastColumn)];
                    sum += PairwiseSum(row);
                }
                result[r, c] = sum / (factor * factor);
            }
        return result;
    }

    /// <summary>`mask` grown by `steps` cells in every direction (the eight neighbours, each step; the generator's
    /// coasts.grow).</summary>
    public static bool[,] Grow(bool[,] mask, int steps)
    {
        int rows = mask.GetLength(0), columns = mask.GetLength(1);
        var grown = (bool[,])mask.Clone();
        for (int s = 0; s < steps; s++)
        {
            var wider = (bool[,])grown.Clone();
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < columns; c++)
                {
                    if (!grown[r, c])
                        continue;
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int ar = r + dy, ac = c + dx;
                            if (ar >= 0 && ac >= 0 && ar < rows && ac < columns)
                                wider[ar, ac] = true;
                        }
                }
            grown = wider;
        }
        return grown;
    }

    /// <summary>How steep the ground is at every cell: the largest rise or fall to a neighbour, in height per world unit
    /// (the generator's coasts.steepness).</summary>
    public static double[,] Steepness(double[,] h, double cell)
    {
        int rows = h.GetLength(0), columns = h.GetLength(1);
        var steepest = new double[rows, columns];
        foreach (var (dx, dy) in Neighbours)
        {
            double apart = cell * (dx != 0 && dy != 0 ? Math.Sqrt(2) : 1.0);
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < columns; c++)
                {
                    int ar = r + dy, ac = c + dx;
                    if (ar < 0 || ac < 0 || ar >= rows || ac >= columns)
                        continue;
                    double rise = Math.Abs(h[r, c] - h[ar, ac]) / apart;
                    if (rise > steepest[r, c])
                        steepest[r, c] = rise;
                }
        }
        return steepest;
    }

    /// <summary>
    /// Every connected area of cells with the same label (diagonals too), each as its cells' positions (y × columns +
    /// x); a label below 0 belongs to no area. The areas come in the order their first cell is met reading the map like
    /// a page, each area's cells in the order a flood fill (last in, first out) takes them: the generator's
    /// grids.area_indexes, so "the first cell with the most" picks the same cell.
    /// </summary>
    public static List<List<int>> Areas(int[,] labels)
    {
        int rows = labels.GetLength(0), columns = labels.GetLength(1);
        var seen = new bool[rows, columns];
        var found = new List<List<int>>();
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < columns; c++)
            {
                if (seen[r, c] || labels[r, c] < 0)
                    continue;
                seen[r, c] = true;
                int mark = labels[r, c];
                var cells = new List<int> { r * columns + c };
                var waiting = new Stack<int>();
                waiting.Push(r * columns + c);
                while (waiting.Count > 0)
                {
                    int i = waiting.Pop(), ir = i / columns, ic = i % columns;
                    foreach (var (dx, dy) in Neighbours)
                    {
                        int ar = ir + dy, ac = ic + dx;
                        if (ar >= 0 && ac >= 0 && ar < rows && ac < columns && !seen[ar, ac] && labels[ar, ac] == mark)
                        {
                            seen[ar, ac] = true;
                            cells.Add(ar * columns + ac);
                            waiting.Push(ar * columns + ac);
                        }
                    }
                }
                found.Add(cells);
            }
        return found;
    }

    /// <summary>The areas of the true cells of `mask` (as Areas).</summary>
    public static List<List<int>> Areas(bool[,] mask)
    {
        int rows = mask.GetLength(0), columns = mask.GetLength(1);
        var labels = new int[rows, columns];
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < columns; c++)
                labels[r, c] = mask[r, c] ? 0 : -1;
        return Areas(labels);
    }

    /// <summary>For an area (positions y × columns + x): how many straight steps each of its cells is from its edge (1
    /// next to a cell outside it or to the map's border), in the order given (the generator's grids.depth_in).</summary>
    public static int[] DepthIn(IReadOnlyList<int> positions, int columns)
    {
        int top = int.MaxValue, left = int.MaxValue, bottom = int.MinValue, right = int.MinValue;
        foreach (int p in positions)
        {
            top = Math.Min(top, p / columns); bottom = Math.Max(bottom, p / columns);
            left = Math.Min(left, p % columns); right = Math.Max(right, p % columns);
        }
        int height = bottom - top + 1, width = right - left + 1, far = height + 2 + width + 2;
        // The area's box with a ring outside it; then sweeps along the rows and columns, both ways, each keeping the
        // nearer of "as before" and "one more than the neighbour just swept".
        var depth = new int[height + 2, width + 2];
        foreach (int p in positions)
            depth[p / columns - top + 1, p % columns - left + 1] = far;
        for (int x = 1; x < width + 2; x++)
            for (int y = 0; y < height + 2; y++) depth[y, x] = Math.Min(depth[y, x], depth[y, x - 1] + 1);
        for (int x = width; x >= 0; x--)
            for (int y = 0; y < height + 2; y++) depth[y, x] = Math.Min(depth[y, x], depth[y, x + 1] + 1);
        for (int y = 1; y < height + 2; y++)
            for (int x = 0; x < width + 2; x++) depth[y, x] = Math.Min(depth[y, x], depth[y - 1, x] + 1);
        for (int y = height; y >= 0; y--)
            for (int x = 0; x < width + 2; x++) depth[y, x] = Math.Min(depth[y, x], depth[y + 1, x] + 1);
        return positions.Select(p => depth[p / columns - top + 1, p % columns - left + 1]).ToArray();
    }
    /// <summary>
    /// The sum of `values` added as NumPy's sum() adds them (pairwise: blocks of up to 128 added in eight running totals,
    /// longer lists split in two and each half added so). The last digit can differ from adding one after another, and
    /// a comparison of two sums must see the generator's numbers.
    /// </summary>
    public static double PairwiseSum(IReadOnlyList<double> values) => Pairwise(values, 0, values.Count);

    static double Pairwise(IReadOnlyList<double> a, int start, int n)
    {
        if (n < 8)
        {
            double sum = 0;
            for (int i = 0; i < n; i++)
                sum += a[start + i];
            return sum;
        }
        if (n <= 128)
        {
            var r = new double[8];
            for (int j = 0; j < 8; j++)
                r[j] = a[start + j];
            int i = 8;
            for (; i < n - n % 8; i += 8)
                for (int j = 0; j < 8; j++)
                    r[j] += a[start + i + j];
            double sum = ((r[0] + r[1]) + (r[2] + r[3])) + ((r[4] + r[5]) + (r[6] + r[7]));
            for (; i < n; i++)
                sum += a[start + i];
            return sum;
        }
        int half = n / 2;
        half -= half % 8;
        return Pairwise(a, start, half) + Pairwise(a, start + half, n - half);
    }

    /// <summary>The sum of `values` as Python's own sum() adds them since Python 3.12: one after another, keeping a
    /// running correction for the rounding of each addition (Neumaier's summation).</summary>
    public static double PythonSum(IEnumerable<double> values)
    {
        double total = 0, correction = 0;
        foreach (double x in values)
        {
            double t = total + x;
            correction += Math.Abs(total) >= Math.Abs(x) ? (total - t) + x : (x - t) + total;
            total = t;
        }
        return correction != 0 && double.IsFinite(correction) ? total + correction : total;
    }
}
