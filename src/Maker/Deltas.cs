// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
namespace WardensReckoning.Maker;

/// <summary>A delta: the river mouth at its apex, how much new land it built (cells), and its channels, each the cells
/// (x, y) from the apex to the sea.</summary>
public sealed record Delta(int X, int Y, int Cells, IReadOnlyList<IReadOnlyList<(int X, int Y)>> Channels);

/// <summary>
/// Deltas: new land where a big river meets a shallow sea (game step 62, a port of the generator's north/deltas.py).
///
/// A river carries mud; where it meets the sea it slows and drops it, and over the ages the mud builds a fan of low,
/// flat land out into the sea, which the river crosses in several channels. Here, once the rivers are known:
///
/// 1. Every river mouth with a flow of at least DeltaFlow is a candidate, the biggest river first.
/// 2. Its fan reaches DeltaSize world units out to sea (more for a bigger river: the square root of how many times
///    DeltaFlow it carries), DeltaSpread degrees either side of the way out to sea, with ragged edges from noise. Most
///    of that sea must be shallow (DeltaShallow).
/// 3. Every shallow sea cell in the fan rises just above the sea, highest at the mouth.
/// 4. The river splits into DeltaChannels channels across the fan, kept on the water and drawn as rivers.
///
/// The coast has moved, so the water is worked out again afterwards (Add).
/// </summary>
public static class Deltas
{
    const double Radians = Math.PI / 180.0;          // as Python's math.radians

    /// <summary>Builds the deltas into `heights`, in place; returns them, the biggest river first.</summary>
    public static List<Delta> Build(double[,] heights, WaterMap water, double cell, double seaLevel, CoastRules rules, long seed)
    {
        int rows = heights.GetLength(0), columns = heights.GetLength(1);
        var sea = water.Ocean;
        var mouths = new List<(double Size, int Y, int X)>();
        for (int y = 0; y < rows; y++)
            for (int x = 0; x < columns; x++)
                if (!sea[y, x] && water.Flow![y, x] >= rules.DeltaFlow && Water.Below(water.Steps, y, x) is var (by, bx) && sea[by, bx])
                    mouths.Add((-water.Flow[y, x], y, x));
        mouths.Sort();
        var built = new List<Delta>();
        foreach (var (size, y, x) in mouths)
        {
            double reach = rules.DeltaSize * Math.Sqrt(-size / rules.DeltaFlow) / cell;     // in cells
            reach = Math.Min(reach, 3 * rules.DeltaSize / cell);
            if (built.Any(d => Math.Sqrt((x - d.X) * (x - d.X) + (y - d.Y) * (y - d.Y)) < rules.DeltaSpacing * reach))
                continue;
            var fan = FanOf(heights, sea, x, y, reach, seaLevel, rules, seed + 801 + built.Count);
            if (fan == null)
                continue;
            var (inside, distance, direction) = fan.Value;
            int count = 0;
            foreach (var ((cx, cy), d) in inside.Zip(distance))
            {
                heights[cy, cx] = seaLevel + 0.0005 + rules.DeltaRise * (1 - d / reach);
                count++;
            }
            var channels = Spread(rules.DeltaChannels, rules.DeltaSpread * 0.7)
                .Select((angle, k) => (IReadOnlyList<(int X, int Y)>)OnLand(Channel(x, y, direction, reach, angle,
                                                                                     seed + 811 + built.Count * 7 + k), heights, seaLevel))
                .ToList();
            built.Add(new Delta(x, y, count, channels));
        }
        return built;
    }

    /// <summary>Builds the deltas, then works the water out again on the new coast: the deltas and the new water (with
    /// its channels). With no delta the water is returned as it was.</summary>
    public static (List<Delta> Deltas, WaterMap Water) Add(double[,] heights, WaterMap water, double[,] temperature,
                                                           double[,] rainfall, double cell, double seaLevel, CoastRules rules,
                                                           LakeRules lakes, IReadOnlyList<Volcano>? volcanoes,
                                                           double mineralReach, long seed)
    {
        var built = Build(heights, water, cell, seaLevel, rules, seed);
        if (built.Count == 0)
            return (built, water);
        var again = Water.ShapeWater(heights, seaLevel);
        Water.AddFlow(again, rainfall, temperature, lakes);
        Water.BalanceLakes(again, heights, temperature, lakes, volcanoes, mineralReach);
        var channels = new bool[heights.GetLength(0), heights.GetLength(1)];
        foreach (var delta in built)
            foreach (var path in delta.Channels)
                foreach (var (cx, cy) in path)
                    if (!again.Ocean[cy, cx])
                        channels[cy, cx] = true;
        again.Channels = channels;
        return (built, again);
    }

    /// <summary>The channel's cells up to where it reaches the sea (or the map's edge).</summary>
    static List<(int X, int Y)> OnLand(List<(int X, int Y)> path, double[,] h, double seaLevel)
    {
        int rows = h.GetLength(0), columns = h.GetLength(1);
        var kept = new List<(int X, int Y)>();
        foreach (var (cx, cy) in path)
        {
            if (cx < 0 || cy < 0 || cx >= columns || cy >= rows || h[cy, cx] <= seaLevel)
                break;
            kept.Add((cx, cy));
        }
        return kept;
    }

    /// <summary>The fan of a delta at the mouth (x, y): the shallow sea cells it covers with their distance from the
    /// mouth, and the way out to sea (radians); null if the sea there is too deep.</summary>
    static (List<(int X, int Y)> Inside, List<double> Distance, double Direction)? FanOf(
        double[,] h, bool[,] sea, int x, int y, double reach, double seaLevel, CoastRules rules, long seed)
    {
        int rows = h.GetLength(0), columns = h.GetLength(1);
        int span = (int)reach + 2;
        int top = Math.Max(0, y - span), left = Math.Max(0, x - span);
        int bottom = Math.Min(rows, y + span + 1), right = Math.Min(columns, x + span + 1);
        double Apart(int cx, int cy) => Math.Sqrt((cx - x) * (cx - x) + (cy - y) * (cy - y));
        // The way out to sea: towards the middle of the sea within reach.
        long sumX = 0, sumY = 0, near = 0;
        for (int cy = top; cy < bottom; cy++)
            for (int cx = left; cx < right; cx++)
                if (Apart(cx, cy) <= reach && sea[cy, cx])
                {
                    sumX += cx - x; sumY += cy - y; near++;
                }
        if (near == 0)
            return null;
        double direction = Math.Atan2((double)sumY / near, (double)sumX / near);
        var inside = new List<(int, int)>();
        var distance = new List<double>();
        int fan = 0, shallowFan = 0;
        for (int cy = top; cy < bottom; cy++)
            for (int cx = left; cx < right; cx++)
            {
                double apart = Apart(cx, cy);
                double angle = Math.Atan2(cy - y, cx - x) - direction;
                angle = Math.Abs(Remainder(angle + Math.PI, 2 * Math.PI) - Math.PI);
                double ragged = Sim.Noise.Value((cx - left) / 4.0, (cy - top) / 4.0, seed);
                if (!sea[cy, cx] || angle > rules.DeltaSpread * Radians || apart > reach * (0.6 + 0.4 * ragged))
                    continue;
                fan++;
                if (h[cy, cx] > seaLevel - rules.DeltaShallow)
                {
                    shallowFan++;
                    inside.Add((cx, cy));
                    distance.Add(apart);
                }
            }
        if (fan == 0 || shallowFan < 0.5 * fan)
            return null;
        return (inside, distance, direction);
    }

    /// <summary>a modulo b with the sign of b, as Python's and NumPy's %.</summary>
    static double Remainder(double a, double b)
    {
        double mod = a % b;
        return mod != 0 && (b < 0) != (mod < 0) ? mod + b : mod;
    }

    /// <summary>`count` angles (radians) evenly across ±`degrees`.</summary>
    static List<double> Spread(int count, double degrees)
    {
        if (count <= 1)
            return new List<double> { 0.0 };
        return Enumerable.Range(0, count).Select(k => (-degrees + 2 * degrees * k / (count - 1)) * Radians).ToList();
    }

    /// <summary>One channel: from the apex (x, y) out across the fan at `angle` from the way out to sea, wandering a
    /// little; its cells one step at a time.</summary>
    static List<(int X, int Y)> Channel(int x, int y, double direction, double reach, double angle, long seed)
    {
        var cells = new List<(int X, int Y)> { (x, y) };
        int steps = Math.Max(2, (int)(reach * 1.1));
        for (int k = 1; k <= steps; k++)
        {
            double bend = (Sim.Noise.Value(k / 3.0, 0.5, seed) - 0.5) * 0.8;
            double a = direction + angle * Math.Pow((double)k / steps, 0.7) + bend;
            var (px, py) = cells[^1];
            int nx = (int)Math.Round(x + k * Math.Cos(a)), ny = (int)Math.Round(y + k * Math.Sin(a));
            // Step there one cell at a time, so the channel has no gaps.
            while ((px, py) != (nx, ny))
            {
                px += Math.Sign(nx - px);
                py += Math.Sign(ny - py);
                cells.Add((px, py));
            }
        }
        return cells;
    }
}
