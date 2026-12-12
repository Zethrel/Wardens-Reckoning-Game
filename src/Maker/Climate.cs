// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
namespace WardensReckoning.Maker;

/// <summary>
/// Climate: how warm and how wet every part of the world is (game step 61, a port of the generator's north/climate.py,
/// its temperature and rain; the biomes are game step 62).
///
/// **Temperature** depends on latitude (the north edge colder than the south, in proportion between) and height (air
/// cools by about 6.5 degrees for every 1000 metres it rises).
///
/// **Rain** follows the wind. Walking across the map the way the wind blows: over the sea and lakes the air soaks up
/// moisture; over land a little falls as rain at every step, so land gets drier away from the windward coast; where
/// the land rises the air is pushed up and drops much more (wet windward slopes); behind a mountain the air has rained
/// out (a dry rain shadow), and plants and soil give a little moisture back. The result is smoothed and given gentle
/// variation by noise.
///
/// **Biomes** come from a table (content/world/biomes.json): each land cell gets the first biome whose ranges hold it.
/// </summary>
public static class Climate
{
    /// <summary>How much colder it gets per metre of height: 6.5 degrees per 1000 metres.</summary>
    public const double LapseRate = 6.5 / 1000;

    // The rain model (the generator's constants), for one cell of a 256 x 256 map and scaled for other sizes.
    const double RainPerStep = 0.015;            // share of the air's moisture that rains out on flat land
    const double RainPerMetreClimbed = 1.0 / 3000;
    const double MostRainInOneStep = 0.06;
    const double SoakUpPerStep = 0.12;           // how fast air over water regains moisture
    const double LandMoistureFloor = 0.25;       // air over land slowly regains moisture up to this,
    const double LandRecoveryPerStep = 0.02;     // at this rate
    const double MoistureToMm = 100_000;         // rain in mm for a step that rains out all of it
    const int Smoothing = 4;                     // cells of smoothing on a 256 map

    /// <summary>Heights (0 to 1) as metres above the sea (0 for the sea).</summary>
    public static double[,] Metres(double[,] heights, double seaLevel, double peakMetres)
    {
        int rows = heights.GetLength(0), columns = heights.GetLength(1);
        var metres = new double[rows, columns];
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < columns; c++)
                metres[r, c] = heights[r, c] <= seaLevel ? 0 : (heights[r, c] - seaLevel) / (1.0 - seaLevel) * peakMetres;
        return metres;
    }

    /// <summary>The yearly average temperature in °C for every cell.</summary>
    public static double[,] Temperature(double[,] heights, double seaLevel, ClimateRules rules)
    {
        int rows = heights.GetLength(0), columns = heights.GetLength(1);
        var metres = Metres(heights, seaLevel, rules.PeakHeightMetres);
        var result = new double[rows, columns];
        for (int r = 0; r < rows; r++)
        {
            double southness = rows > 1 ? (double)r / (rows - 1) : 0.5;   // 0 at the north edge, 1 at the south
            double atSeaLevel = rules.NorthTemperature + (rules.SouthTemperature - rules.NorthTemperature) * southness;
            for (int c = 0; c < columns; c++)
                result[r, c] = atSeaLevel - metres[r, c] * LapseRate;
        }
        return result;
    }

    /// <summary>The yearly rain in millimetres for every cell. `water` says where the sea and lakes are.</summary>
    public static double[,] Rainfall(double[,] heights, WaterMap water, double seaLevel, ClimateRules rules, long seed)
    {
        int rows = heights.GetLength(0), columns = heights.GetLength(1);
        // Every rate is for one cell of a 256 map; on a 512 map a cell is half as wide, so half as much rains out in it.
        double cellScale = 256.0 / Math.Max(rows, columns);
        var wet = water.LakeCells();
        var metres = Metres(heights, seaLevel, rules.PeakHeightMetres);

        // The wind blows along "lines": each line a row (west or east wind) or a column (north or south), walked in
        // the wind's direction. Map(line, step) is the cell (row, column) at that step of that line.
        bool across = rules.WindFrom is "west" or "east";
        int lines = across ? rows : columns, steps = across ? columns : rows;
        (int R, int C) Map(int line, int step) => rules.WindFrom switch
        {
            "west" => (line, step),
            "east" => (line, columns - 1 - step),
            "north" => (step, line),
            _ => (rows - 1 - step, line),
        };

        var moisture = Enumerable.Repeat(1.0, lines).ToArray();
        var previous = new double[lines];
        var rain = new double[rows, columns];
        double soak = Math.Min(1.0, SoakUpPerStep * cellScale);
        double flatShare = RainPerStep * cellScale;
        double most = MostRainInOneStep * cellScale;
        for (int step = 0; step < steps; step++)
            for (int line = 0; line < lines; line++)
            {
                var (r, c) = Map(line, step);
                bool overWater = water.Ocean[r, c] || wet[r, c], overSea = water.Ocean[r, c];
                double here = metres[r, c];
                double climbed = Math.Max(0.0, here - previous[line]);
                double share = overWater ? flatShare : Math.Min(flatShare + climbed * RainPerMetreClimbed, most);
                if (overWater)
                    moisture[line] = moisture[line] + (1.0 - moisture[line]) * soak;
                previous[line] = overWater ? 0.0 : here;
                double fallen = moisture[line] * share;
                if (!overSea)
                {
                    moisture[line] -= fallen;
                    if (moisture[line] < LandMoistureFloor)
                        moisture[line] = moisture[line] + (LandMoistureFloor - moisture[line]) * LandRecoveryPerStep * cellScale;
                }
                rain[r, c] = fallen / cellScale;       // per unit of distance, so a 512 map gets the same millimetres
            }

        rain = Smooth(rain, Math.Max(1, (int)Math.Round(Smoothing / cellScale)));
        var xs = Enumerable.Range(0, columns).Select(c => c * cellScale / 40).ToArray();
        var ys = Enumerable.Range(0, rows).Select(r => r * cellScale / 40).ToArray();
        var noise = Sim.Noise.FractalAxes(xs, ys, seed + 101, 3);
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < columns; c++)
                rain[r, c] = rain[r, c] * MoistureToMm * (0.8 + 0.4 * noise[r, c]) * rules.Wetness;
        return rain;
    }

    /// <summary>Every cell averaged with its neighbours up to `radius` cells away: across, then down (a box blur), with
    /// running totals, so it stays fast however large the radius.</summary>
    public static double[,] Smooth(double[,] grid, int radius)
    {
        int rows = grid.GetLength(0), columns = grid.GetLength(1);
        var across = new double[rows, columns];
        var totals = new double[Math.Max(rows, columns) + 1];
        for (int r = 0; r < rows; r++)
        {
            totals[0] = 0;
            for (int c = 0; c < columns; c++)
                totals[c + 1] = totals[c] + grid[r, c];
            for (int c = 0; c < columns; c++)
            {
                int low = Math.Max(0, c - radius), high = Math.Min(columns, c + radius + 1);
                across[r, c] = (totals[high] - totals[low]) / (high - low);
            }
        }
        var result = new double[rows, columns];
        for (int c = 0; c < columns; c++)
        {
            totals[0] = 0;
            for (int r = 0; r < rows; r++)
                totals[r + 1] = totals[r] + across[r, c];
            for (int r = 0; r < rows; r++)
            {
                int low = Math.Max(0, r - radius), high = Math.Min(rows, r + radius + 1);
                result[r, c] = (totals[high] - totals[low]) / (high - low);
            }
        }
        return result;
    }

    /// <summary>
    /// The biome of every land cell, as its place in rules.Biomes; -1 for the sea (and for land no biome fits). Each
    /// land cell gets the first biome in the table that fits it. Most ask only for a temperature and a rainfall; some ask
    /// for a height range in metres (glaciers, alpine meadows) or for wet ground (bogs, fens, marshes, swamps: WetGround).
    /// </summary>
    public static int[,] BiomeMap(double[,] temperature, double[,] rainfall, WaterMap water, double[,] heights,
                                  double seaLevel, double peakMetres, double cell, BiomeRules rules)
    {
        int rows = temperature.GetLength(0), columns = temperature.GetLength(1);
        var metres = Metres(heights, seaLevel, peakMetres);
        var wet = WetGround(heights, water, rainfall, metres, cell, rules);
        var choice = new int[rows, columns];
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < columns; c++)
            {
                choice[r, c] = -1;
                if (water.Ocean[r, c])
                    continue;
                for (int index = 0; index < rules.Biomes.Count; index++)
                {
                    var biome = rules.Biomes[index];
                    double t = temperature[r, c], rain = rainfall[r, c];
                    if (!(biome.Temperature.Low <= t && t < biome.Temperature.High && biome.Rainfall.Low <= rain && rain < biome.Rainfall.High))
                        continue;
                    if (biome.Height is var (low, high) && !(low <= metres[r, c] && metres[r, c] < high))
                        continue;
                    if (biome.Wet && !wet[r, c])
                        continue;
                    choice[r, c] = index;        // the first biome that fits keeps the cell
                    break;
                }
            }
        return choice;
    }

    /// <summary>Where the ground is waterlogged: flat, low land (at most WetHighest metres, no steeper than WetSlope)
    /// within WetReach of a lake or of a river with at least WetFlow, or with at least WetRain mm of rain a year (a bog
    /// can live on rain alone).</summary>
    public static bool[,] WetGround(double[,] heights, WaterMap water, double[,] rainfall, double[,] metres, double cell,
                                    BiomeRules rules)
    {
        int rows = heights.GetLength(0), columns = heights.GetLength(1);
        var fresh = water.LakeCells();
        if (water.Flow != null)
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < columns; c++)
                    fresh[r, c] |= !water.Ocean[r, c] && water.Flow[r, c] >= rules.WetFlow;
        var nearWater = Grid.Grow(fresh, Math.Max(1, (int)Math.Round(rules.WetReach / cell)));
        var steep = Grid.Steepness(heights, cell);
        var wet = new bool[rows, columns];
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < columns; c++)
                wet[r, c] = !water.Ocean[r, c] && !fresh[r, c] && steep[r, c] <= rules.WetSlope && metres[r, c] <= rules.WetHighest
                            && (nearWater[r, c] || rainfall[r, c] >= rules.WetRain);
        return wet;
    }
}
