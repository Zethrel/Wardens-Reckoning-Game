// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
namespace WardensReckoning.Maker;

/// <summary>
/// Erosion: rivers cut valleys, slopes crumble (game step 61, a port of the generator's north/erosion.py).
///
/// Running water wears the land down: a river cuts into its bed, faster the more water it carries and the steeper it
/// runs (valleys, and canyons in hard dry land); a river spilling out of a hollow cuts down the rim it spills over;
/// steep slopes crumble towards gentler ones. This works on a coarse grid of the world (ErosionGrid cells per world
/// unit, the same at every map size), for the rules' Rounds:
///
/// 1. **Where the water goes:** the coarse land's own water and climate. Each cell's discharge is the runoff of its
///    whole catchment.
/// 2. **Rivers cut:** visiting the cells from the sea upwards, each sinks towards the cell its water runs to, by an
///    amount growing with the discharge and the slope (the stream power law, solved as Braun and Willett (2013) do:
///    the cell below has already been lowered, so each new height is one division and nothing overshoots).
/// 3. **Slopes creep:** every land cell moves a little towards the average of its four neighbours.
///
/// How much each coarse cell wore down is blended back onto the full map, which keeps its fine detail and gains the
/// valleys.
/// </summary>
public static class Erosion
{
    /// <summary>The coarse grid erosion works on: this many cells per world unit.</summary>
    public const int ErosionGrid = 192;

    // Where the coarse land's water goes: the land cells from the lowest upwards, the cell each one's water runs to
    // (-1: none), each cell's discharge, how far to its receiver (1, or √2 across a corner), and the coarse rain (mm).
    sealed record Ways(int[] Order, int[] Receiver, double[] Discharge, double[] Distance, double[,] Rainfall);

    /// <summary>
    /// Wears the land down, in place on `heights` (0 to 1, [row, column]). `cell` is one cell's width in world units.
    /// Returns how much each cell was lowered, and the yearly rain (mm) the coarse climate gave it (null if the map is
    /// too small to erode).
    /// </summary>
    public static (double[,] Lowered, double[,]? Rainfall) Erode(double[,] heights, double seaLevel, double cell, ClimateRules climate,
                                                                 LakeRules lakes, ErosionRules rules, long seed)
    {
        int rows = heights.GetLength(0), columns = heights.GetLength(1);
        int factor = Math.Max(1, (int)Math.Round(1 / (cell * ErosionGrid)));
        var small = Grid.Shrink(heights, factor);
        int smallRows = small.GetLength(0), smallColumns = small.GetLength(1);
        if (Math.Min(smallRows, smallColumns) < 3 || rules.Rounds <= 0)
            return (new double[rows, columns], null);
        var before = (double[,])small.Clone();
        double coarseCell = cell * factor;
        var land = new bool[smallRows, smallColumns];
        for (int r = 0; r < smallRows; r++)
            for (int c = 0; c < smallColumns; c++)
                land[r, c] = small[r, c] > seaLevel;
        Ways? ways = null;
        for (int round = 0; round < rules.Rounds; round++)
        {
            if (round % 3 == 0)                          // the water's ways change slowly: worked out now and then
                ways = Drainage(small, seaLevel, climate, lakes, seed);
            CutRivers(small, ways!, rules);
            Creep(small, land, rules.Creep);
            for (int r = 0; r < smallRows; r++)
                for (int c = 0; c < smallColumns; c++)
                    if (land[r, c])
                        small[r, c] = Math.Max(small[r, c], seaLevel + rules.Lowest);
        }
        var worn = new double[smallRows, smallColumns];
        for (int r = 0; r < smallRows; r++)
            for (int c = 0; c < smallColumns; c++)
                worn[r, c] = before[r, c] - small[r, c];
        // Back onto the full map: each full cell takes the wear of the coarse cells around it, blended.
        double Gx(int r, int c) => (c + 0.5) / factor - 0.5;
        double Gy(int r, int c) => (r + 0.5) / factor - 0.5;
        var lowered = Grid.Blend(worn, Gx, Gy, rows, columns);
        var rainfall = Grid.Blend(ways!.Rainfall, Gx, Gy, rows, columns);
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < columns; c++)
            {
                double l = heights[r, c] > seaLevel ? Math.Min(lowered[r, c], heights[r, c] - (seaLevel + rules.Lowest)) : 0.0;
                l = Math.Max(l, -0.05);                  // a little filling in, no more
                lowered[r, c] = l;
                heights[r, c] -= l;
            }
        return (lowered, rainfall);
    }

    // Where the coarse land's water goes, from its own water and climate.
    static Ways Drainage(double[,] small, double seaLevel, ClimateRules climate, LakeRules lakes, long seed)
    {
        int rows = small.GetLength(0), columns = small.GetLength(1);
        var made = Water.ShapeWater(small, seaLevel);
        var temperature = Climate.Temperature(small, seaLevel, climate);
        var rainfall = Climate.Rainfall(small, made, seaLevel, climate, seed);
        Water.AddFlow(made, rainfall, temperature, lakes);
        var receiver = new int[rows * columns];
        var distance = new double[rows * columns];
        var discharge = new double[rows * columns];
        var land = new List<int>();
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < columns; c++)
            {
                int i = r * columns + c, k = made.Steps[r, c];
                receiver[i] = k >= 0 ? i + Grid.Neighbours[k].Dy * columns + Grid.Neighbours[k].Dx : -1;
                distance[i] = k >= 0 ? Math.Sqrt(Grid.Neighbours[k].Dx * Grid.Neighbours[k].Dx + Grid.Neighbours[k].Dy * Grid.Neighbours[k].Dy) : 1.0;
                discharge[i] = made.Flow![r, c];
                if (!made.Ocean[r, c])
                    land.Add(i);
            }
        var order = land.OrderBy(i => made.Surface[i / columns, i % columns]).ToArray();   // lowest first, stable
        return new Ways(order, receiver, discharge, distance, rainfall);
    }

    // One round of rivers cutting their beds, in place: each new height h solves h - old = -power × (h - h_below), so
    // it sinks towards the cell below, never past it.
    static void CutRivers(double[,] small, Ways ways, ErosionRules rules)
    {
        int columns = small.GetLength(1);
        foreach (int i in ways.Order)
        {
            int j = ways.Receiver[i];
            if (j < 0)
                continue;
            // (A power of one half is a square root, as NumPy works it out.)
            double flow = Math.Max(ways.Discharge[i], 0.0);
            double power = rules.Cutting * (rules.RiverPower == 0.5 ? Math.Sqrt(flow) : Math.Pow(flow, rules.RiverPower)) / ways.Distance[i];
            double here = small[i / columns, i % columns], below = small[j / columns, j % columns];
            double lowered = (here + power * below) / (1 + power);
            if (lowered < here)
                small[i / columns, i % columns] = lowered;
        }
    }

    // Slopes creep: every land cell moves `amount` of the way towards the average of its four neighbours (the map's edge
    // counting as itself), all at once.
    static void Creep(double[,] small, bool[,] land, double amount)
    {
        int rows = small.GetLength(0), columns = small.GetLength(1);
        var old = (double[,])small.Clone();
        double At(int r, int c) => old[Math.Clamp(r, 0, rows - 1), Math.Clamp(c, 0, columns - 1)];
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < columns; c++)
                if (land[r, c])
                {
                    double average = (At(r - 1, c) + At(r + 1, c) + At(r, c - 1) + At(r, c + 1)) / 4;
                    small[r, c] += amount * (average - old[r, c]);
                }
    }

    /// <summary>Fills every lake shallower than `depth` with mud, in place: its cells rise to its surface, and it is no
    /// longer a lake (carving smooth valleys under the full map's small bumps leaves the bumps as little dams; a real
    /// valley floor would long since have filled the hollows behind them). Returns how many lakes silted up.</summary>
    public static int SiltLakes(double[,] heights, WaterMap made, double depth)
    {
        var kept = new List<List<(int X, int Y)>>();
        int filled = 0;
        foreach (var lake in made.Lakes)
        {
            if (lake.Max(cell => made.Surface[cell.Y, cell.X] - heights[cell.Y, cell.X]) < depth)
            {
                foreach (var (x, y) in lake)
                    heights[y, x] = made.Surface[y, x];
                filled++;
            }
            else
                kept.Add(lake);
        }
        made.Lakes = kept;
        return filled;
    }
}
