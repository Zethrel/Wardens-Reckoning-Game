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
/// year is EvaporationAtZero + EvaporationPerDegree × the temperature, never below EvaporationLeast.</summary>
public sealed record LakeRules(double EvaporationAtZero, double EvaporationPerDegree, double EvaporationLeast,
                               double SaltFlatShare, double MineralReach)
{
    public static LakeRules Read(string json)
    {
        var v = new JsonValues(json, "lakes.json");
        return new LakeRules(v.D("evaporation_at_zero"), v.D("evaporation_per_degree"), v.D("evaporation_least"),
                             v.D("salt_flat_share"), v.D("mineral_reach"));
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
public static class Grid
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
        int rows = grid.GetLength(0) / factor, columns = grid.GetLength(1) / factor;
        var result = new double[rows, columns];
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < columns; c++)
            {
                double sum = 0;
                for (int i = 0; i < factor; i++)
                    for (int j = 0; j < factor; j++)
                        sum += grid[r * factor + i, c * factor + j];
                result[r, c] = sum / (factor * factor);
            }
        return result;
    }
}
