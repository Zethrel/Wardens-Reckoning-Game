// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
namespace WardensReckoning.Maker;

/// <summary>A fjord: its mouth on the full map, and every cell it cut (x, y), sorted.</summary>
public sealed record Fjord(int X, int Y, IReadOnlyList<(int X, int Y)> Cells);

/// <summary>
/// Fjords: the sea let into cold mountain valleys (game step 61, a port of the generator's north/fjords.py).
///
/// In an ice age, glaciers grind the river valleys of cold mountain coasts into deep, steep troughs; when the ice
/// melts the sea floods them. Here, before the water is worked out:
///
/// 1. The heights are shrunk to a coarse grid (FjordGrid cells per world unit) and its drainage found.
/// 2. A valley mouth on a cold coast whose valley climbs into the mountains is a fjord's mouth; biggest valley first,
///    kept the rules' spacing apart.
/// 3. From the mouth the fjord follows the valley up, into the neighbour bringing the most water, for its length.
/// 4. That path, smoothed and wandering a little, is cut into the full map below the sea, deepest at the mouth.
/// </summary>
public static class Fjords
{
    /// <summary>The coarse grid the valleys are found on: this many cells per world unit.</summary>
    public const int FjordGrid = 128;

    /// <summary>Cuts the fjords into `heights` ([row, column]), in place; returns them, biggest valley first.</summary>
    public static List<Fjord> Carve(double[,] heights, double seaLevel, double cell, ClimateRules climate, FjordRules rules, long seed)
    {
        int rows = heights.GetLength(0), columns = heights.GetLength(1);
        int factor = Math.Max(1, (int)Math.Round(1 / (cell * FjordGrid)));
        var small = Grid.Shrink(heights, factor);
        int smallRows = small.GetLength(0), smallColumns = small.GetLength(1);
        if (smallRows < 3 || smallColumns < 3)
            return new List<Fjord>();
        var drained = Water.AddFlow(Water.ShapeWater(small, seaLevel));
        double perCell = Water.ReferenceCells / (smallRows * smallColumns);
        double Count(int x, int y) => drained.Flow![y, x] / perCell;               // cells upstream
        var flat = new double[smallRows, smallColumns];
        for (int r = 0; r < smallRows; r++)
            for (int c = 0; c < smallColumns; c++)
                flat[r, c] = seaLevel;
        var warmth = Climate.Temperature(flat, seaLevel, climate);                  // the warmth at sea level
        var metres = Climate.Metres(small, seaLevel, climate.PeakHeightMetres);
        double coarseCell = cell * factor;
        int reach = Math.Max(2, (int)Math.Round(rules.Length / coarseCell));

        // For every cell, the cells whose water runs into it (in reading order).
        var upstream = new Dictionary<(int X, int Y), List<(int X, int Y)>>();
        (int X, int Y)? Down(int x, int y) => Water.Below(drained.Steps, y, x) is var (br, bc) ? (bc, br) : null;
        for (int y = 0; y < smallRows; y++)
            for (int x = 0; x < smallColumns; x++)
                if (Down(x, y) is (int, int) below)
                {
                    if (!upstream.TryGetValue(below, out var list))
                        upstream[below] = list = new List<(int, int)>();
                    list.Add((x, y));
                }
        IComparable BySize((int X, int Y) c) => (Count(c.X, c.Y), -c.Y, -c.X);
        List<(int X, int Y)> Feeders((int X, int Y) c) => upstream.TryGetValue(c, out var list) ? list : new List<(int, int)>();
        (int X, int Y) Biggest(List<(int X, int Y)> feeders) => feeders.OrderByDescending(BySize).First();

        var mouths = new List<(double NegCount, int Y, int X)>();
        for (int y = 0; y < smallRows; y++)
            for (int x = 0; x < smallColumns; x++)
            {
                if (drained.Ocean[y, x] || Down(x, y) is not var (bx, by) || !drained.Ocean[by, bx])
                    continue;
                if (Count(x, y) * coarseCell * coarseCell < rules.Catchment || warmth[y, x] > rules.Cold)
                    continue;
                mouths.Add((-Count(x, y), y, x));
            }
        mouths.Sort();

        double spacing = rules.Spacing / coarseCell;
        var fjords = new List<(int X, int Y, List<List<(int X, int Y)>> Paths)>();
        foreach (var (_, y, x) in mouths)
        {
            if (fjords.Any(f => double.Hypot(x - f.X, y - f.Y) < spacing))
                continue;
            // How far this one reaches: a repeatable share of the length, from the mouth's place and the seed.
            double share = rules.Shortest + (1 - rules.Shortest) * Sim.Noise.Lattice(x, y, seed + 701);
            int length = Math.Max(3, (int)Math.Round(reach * share));
            var path = new List<(int X, int Y)> { (x, y) };
            List<(int X, int Y)>? branch = null;
            while (path.Count < length)
            {
                var feeders = Feeders(path[^1]).OrderByDescending(BySize).ToList();
                if (feeders.Count == 0)
                    break;
                if (branch == null && feeders.Count > 1 && path.Count > 2
                    && Count(feeders[1].X, feeders[1].Y) >= rules.Branch * Count(feeders[0].X, feeders[0].Y))
                    branch = Climb(path[^1], feeders[1], Feeders, Biggest, (length - path.Count) / 2);
                path.Add(feeders[0]);
            }
            if (path.Count < 3 || !Climbs(path, Feeders, Biggest, reach, metres, rules.Mountain))
                continue;
            // Start one step out at sea, so the cut always meets the sea on the full map too.
            var paths = new List<List<(int X, int Y)>> { new[] { Down(x, y)!.Value }.Concat(path).ToList() };
            if (branch != null && branch.Count > 2)
                paths.Add(branch);
            fjords.Add((x, y, paths));
        }

        var found = new List<Fjord>();
        for (int number = 0; number < fjords.Count; number++)
        {
            var cells = new SortedSet<(int X, int Y)>();
            (double X, double Y) mouth = (0, 0);
            for (int part = 0; part < fjords[number].Paths.Count; part++)
            {
                var full = Smooth(fjords[number].Paths[part].Select(p => ((p.X + 0.5) * factor, (p.Y + 0.5) * factor)).ToList(), 3);
                full = Wander(full, rules.Wander / cell, seed + 709 + number * 13 + part);
                foreach (var c in Cut(heights, full, rules.Width / cell / 2 * (part > 0 ? 0.7 : 1.0), seaLevel, rules.Depth))
                    cells.Add(c);
                if (part == 0)
                    mouth = full[Math.Min(full.Count - 1, 8)];          // (the first points are out at sea)
            }
            found.Add(new Fjord(Math.Min(columns - 1, (int)mouth.X), Math.Min(rows - 1, (int)mouth.Y), cells.ToList()));
        }
        return found;
    }

    // Whether the valley, followed up from the mouth for `reach` steps (the fjord itself may stop sooner), climbs to
    // `mountain` metres.
    static bool Climbs(List<(int X, int Y)> path, Func<(int X, int Y), List<(int X, int Y)>> feeders,
                       Func<List<(int X, int Y)>, (int X, int Y)> biggest, int reach, double[,] metres, double mountain)
    {
        var valley = new List<(int X, int Y)>(path);
        while (valley.Count < reach)
        {
            var next = feeders(valley[^1]);
            if (next.Count == 0)
                break;
            valley.Add(biggest(next));
        }
        return valley.Max(c => metres[c.Y, c.X]) >= mountain;
    }

    // A side branch: from `start` into `first`, then up the biggest feeder each step, `steps` long.
    static List<(int X, int Y)> Climb((int X, int Y) start, (int X, int Y) first, Func<(int X, int Y), List<(int X, int Y)>> feeders,
                                      Func<List<(int X, int Y)>, (int X, int Y)> biggest, int steps)
    {
        var path = new List<(int X, int Y)> { start, first };
        while (path.Count < steps)
        {
            var next = feeders(path[^1]);
            if (next.Count == 0)
                break;
            path.Add(biggest(next));
        }
        return path;
    }

    /// <summary>The path moved from side to side by smooth noise, up to `amount` cells, fading in from its start.</summary>
    static List<(double X, double Y)> Wander(List<(double X, double Y)> path, double amount, long seed)
    {
        if (path.Count < 3 || amount <= 0)
            return path;
        var moved = new List<(double X, double Y)> { path[0] };
        for (int k = 1; k < path.Count; k++)
        {
            var (ax, ay) = path[k - 1];
            var (bx, by) = path[k];
            double dx = bx - ax, dy = by - ay;
            double size = double.Hypot(dx, dy);
            if (size == 0)
                size = 1.0;
            double side = (Sim.Noise.Value(k / 6.0, 0.5, seed) - 0.5) * 2 * amount * Math.Min(1.0, k / 8.0);
            moved.Add((bx - dy / size * side, by + dx / size * side));
        }
        return moved;
    }

    /// <summary>The path with its corners cut `rounds` times (Chaikin's method): each segment is replaced by the points a
    /// quarter and three quarters along it, so a zigzag of grid steps becomes a curve.</summary>
    static List<(double X, double Y)> Smooth(List<(double X, double Y)> path, int rounds)
    {
        for (int round = 0; round < rounds; round++)
        {
            if (path.Count < 3)
                return path;
            var cutPath = new List<(double X, double Y)> { path[0] };
            for (int i = 0; i + 1 < path.Count; i++)
            {
                var (ax, ay) = path[i];
                var (bx, by) = path[i + 1];
                cutPath.Add((0.75 * ax + 0.25 * bx, 0.75 * ay + 0.25 * by));
                cutPath.Add((0.25 * ax + 0.75 * bx, 0.25 * ay + 0.75 * by));
            }
            cutPath.Add(path[^1]);
            path = cutPath;
        }
        return path;
    }

    /// <summary>Sinks every cell within `halfWidth` cells of the line through `path` (full-map positions) below the sea,
    /// in place; returns the cells cut. Deepest and widest at the mouth, half as deep and narrower at the far end.</summary>
    static List<(int X, int Y)> Cut(double[,] h, List<(double X, double Y)> path, double halfWidth, double seaLevel, double depth)
    {
        int rows = h.GetLength(0), columns = h.GetLength(1);
        var cut = new List<(int X, int Y)>();
        int total = path.Count - 1;
        for (int k = 0; k < total; k++)
        {
            var (ax, ay) = path[k];
            var (bx, by) = path[k + 1];
            double half = Math.Max(0.75, halfWidth * (1.3 - 0.7 * k / Math.Max(1, total)));
            int top = Math.Max(0, (int)(Math.Min(ay, by) - half - 1)), bottom = Math.Min(rows, (int)(Math.Max(ay, by) + half + 2));
            int left = Math.Max(0, (int)(Math.Min(ax, bx) - half - 1)), right = Math.Min(columns, (int)(Math.Max(ax, bx) + half + 2));
            if (top >= bottom || left >= right)
                continue;
            double dx = bx - ax, dy = by - ay, length = dx * dx + dy * dy;
            for (int y = top; y < bottom; y++)
                for (int x = left; x < right; x++)
                {
                    double px = x + 0.5, py = y + 0.5;
                    double t = length != 0 ? Math.Clamp(((px - ax) * dx + (py - ay) * dy) / length, 0, 1) : 0;
                    if (double.Hypot(px - (ax + t * dx), py - (ay + t * dy)) > half)
                        continue;
                    double along = (k + t) / Math.Max(1, total);
                    double floor = seaLevel - depth * (1 - 0.5 * along);
                    if (h[y, x] > floor)
                        h[y, x] = floor;
                    cut.Add((x, y));
                }
        }
        return cut;
    }
}
