// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
namespace WardensReckoning.Maker;

/// <summary>The history's world: the map seen region by region. Every grid is [row, column] of regions.</summary>
public sealed record HistoryLand(int Factor, double[,] Heights, WaterMap Water, double[,] Temperature, double[,] Rainfall,
                                 int[,] Biomes, double Cell, IReadOnlyList<Volcano> Volcanoes, bool[,] Faults,
                                 IReadOnlyList<Homeland> Homelands, IReadOnlyDictionary<string, bool[,]> Places,
                                 double MineralReach);

/// <summary>
/// The history's world (game step 63, a port of the generator's north/coarse.py, its first half). The map can be drawn
/// very finely, but the history does not need every cell: a town's fields, a border, a march work as well on a coarser
/// grid. So the history gets HistoryGrid regions per world unit, however finely the map is drawn.
///
/// Every region's height is the average of the map's cells in it; the water, climate and biomes are then worked out
/// again on those heights the same way the map made them, so the history's rivers run downhill on the history's land.
/// What the map found on its own (fault lines, the places, the homelands) is carried over: a region is near a volcano if
/// any of its cells is, a homeland lies in the region its cell is in. When the map is no finer than the regions, the
/// factor is 1 and the history uses the map itself.
/// </summary>
public static class HistoryWorld
{
    /// <summary>How many map cells wide a region is: `size` cells across `across` world units, `perUnit` regions in each.</summary>
    public static int Factor(int size, double across, int perUnit) => Math.Max(1, (int)Math.Floor(size / Math.Max(1, perUnit * across)));

    /// <summary>True for every `f` × `f` block of `grid` with any true cell in it (a ragged edge counts its own cells).</summary>
    public static bool[,] BlockAny(bool[,] grid, int f)
    {
        int rows = (grid.GetLength(0) + f - 1) / f, columns = (grid.GetLength(1) + f - 1) / f;
        var result = new bool[rows, columns];
        for (int r = 0; r < grid.GetLength(0); r++)
            for (int c = 0; c < grid.GetLength(1); c++)
                if (grid[r, c])
                    result[r / f, c / f] = true;
        return result;
    }

    /// <summary>The history's world for a map `f` cells to a region: the land worked out again on the averaged heights.
    /// `places` are Geology.Places of the map.</summary>
    public static HistoryLand Shrink(int f, double[,] heights, double cell, bool[,] faults, IReadOnlyList<Volcano> volcanoes,
                                     IReadOnlyList<Homeland> homelands, IReadOnlyDictionary<string, bool[,]> places,
                                     double seaLevel, ClimateRules climate, LakeRules lakes, ErosionRules erosion,
                                     BiomeRules biomeRules, long seed)
    {
        double regionCell = cell * f;
        var small = Grid.BlockMean(heights, f);
        int rows = small.GetLength(0), columns = small.GetLength(1);
        var regionVolcanoes = volcanoes.Select(v => v with { X = Math.Min(v.X / f, columns - 1), Y = Math.Min(v.Y / f, rows - 1) }).ToList();
        double mineralReach = lakes.MineralReach / regionCell;
        var water = Water.ShapeWater(small, seaLevel);
        Erosion.SiltLakes(small, water, erosion.SiltedDepth);
        var temperature = Climate.Temperature(small, seaLevel, climate);
        var rainfall = Climate.Rainfall(small, water, seaLevel, climate, seed);
        Water.AddFlow(water, rainfall, temperature, lakes);
        Water.BalanceLakes(water, small, temperature, lakes, regionVolcanoes, mineralReach);
        var biomes = Climate.BiomeMap(temperature, rainfall, water, small, seaLevel, climate.PeakHeightMetres, regionCell, biomeRules);
        var lands = homelands.Select(h => h with { X = Math.Min(h.X / f, columns - 1), Y = Math.Min(h.Y / f, rows - 1) }).ToList();
        var pooled = places.ToDictionary(p => p.Key, p => BlockAny(p.Value, f));
        return new HistoryLand(f, small, water, temperature, rainfall, biomes, regionCell, regionVolcanoes, BlockAny(faults, f),
                               lands, pooled, mineralReach);
    }

    /// <summary>For every kind of place, true where it is within `reach` regions.</summary>
    public static Dictionary<string, bool[,]> NearPlaces(IReadOnlyDictionary<string, bool[,]> pooled, int reach) =>
        pooled.ToDictionary(p => p.Key, p => Grid.Grow(p.Value, reach));
}
