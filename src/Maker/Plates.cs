// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using WardensReckoning.Sim;

namespace WardensReckoning.Maker;

/// <summary>One of the world's plates: where its middle is (world units), which way and how fast it drifts, how much
/// it leans to land (+) or sea (-), and how much bigger than its neighbours it may grow.</summary>
public sealed record Plate(double X, double Y, double Dx, double Dy, double Lean, double Room);

/// <summary>A volcano: the cell its peak is on; "volcano", "caldera" (a collapsed top with a crater) or "seamount"
/// (sunk under the sea); where it came from ("border", "rift" or "hotspot"); whether it still erupts now and then.</summary>
public sealed record Volcano(int X, int Y, string Kind, string Origin, bool Active);

/// <summary>
/// The world's large shape (game step 60): its heights and what made them. Every grid is [row, column], a row for
/// each y and a column for each x.
/// </summary>
public sealed class Shape
{
    /// <summary>How high every cell is, from 0 (the deepest sea) to 1 (the highest peak); the coast is at the sea level.</summary>
    public required double[,] Heights { get; init; }
    /// <summary>Which plate each cell belongs to, and the next nearest: the one across the nearest border.</summary>
    public required int[,] Plate { get; init; }
    public required int[,] Other { get; init; }
    /// <summary>How far each cell is from that border, in world units.</summary>
    public required double[,] Gap { get; init; }
    /// <summary>How hard the two plates push together at the nearest border (below 0: they pull apart), and how fast
    /// they slide past each other there.</summary>
    public required double[,] Push { get; init; }
    public required double[,] Slide { get; init; }
    /// <summary>The crust above the coast's level (above 0: continental).</summary>
    public required double[,] Crust { get; init; }
    public required IReadOnlyList<Plate> Plates { get; init; }
    public required IReadOnlyList<Volcano> Volcanoes { get; init; }
    /// <summary>True on a fault line.</summary>
    public required bool[,] Faults { get; init; }
    /// <summary>How wide one cell is, in world units.</summary>
    public required double Cell { get; init; }
}

/// <summary>
/// Plates and continents: the large shape of the world (game step 60, library Review 65 K3: a port of the generator's
/// north/plates.py by its behaviour, checked by measures; the same seed gives a different world from the Python one,
/// as its dice are the game's own).
///
/// The ground of a real world is broken into plates, huge slabs that drift a few centimetres a year. Where two push
/// together, the land folds up into mountains, or at sea a chain of volcanic islands rises (an island arc); where they
/// pull apart, the land sinks into a rift valley, or at sea a ridge forms; where they slide past each other is a fault.
///
/// 1. **Plates:** points spread over the world; every cell belongs to the nearest, measured from a slightly wavy copy
///    of the map so borders bend. Each drifts its own way.
/// 2. **Crust:** continents come from smooth noise, high for land, low for sea; each plate leans a little to land or
///    sea; the map's edge is pulled down into an open ocean. The coast is put where LandShare of the world is above it.
/// 3. **Borders:** for every cell, how far it is from the border with the next nearest plate and how hard the two
///    push together there: mountains, island arcs, rifts and ridges.
/// 4. **Detail:** noise adds hills, rougher in the mountains; volcanoes add cones and craters.
///
/// Everything is worked out in world units, so the same seed and world size give the same continents at any map
/// size, only drawn finer on a bigger map.
/// </summary>
public static class Plates
{
    /// <summary>The cells the land share is measured on: always the same points of the world, whatever the map's size,
    /// so the size does not move the coast.</summary>
    const int Sample = 256;

    /// <summary>The coarse grid the distance from the coast and the volcanoes are worked out on: this many cells per
    /// world unit, whatever the map's size.</summary>
    const int Coarse = 128;

    /// <summary>
    /// The world's shape and heights, `width` by `height` cells, from `seed`, for the world size `world` (a key of
    /// PlateRules.Worlds). `octaves` and `persistence` are the hills' layers of detail (at a map 256 cells across; one
    /// more for each doubling) and their roughness; the coast lands exactly on `seaLevel`.
    /// </summary>
    /// <param name="givenPlates">Plates to use instead of the ones the seed makes: only for checking the port against
    /// the generator's own plates (the tests).</param>
    public static Shape ShapeWorld(int width, int height, long seed, string world, PlateRules rules, int octaves = 6,
                                   double persistence = 0.5, double seaLevel = 0.45, IReadOnlyList<Plate>? givenPlates = null)
    {
        var (across, count) = rules.Worlds[world];
        int longest = Math.Max(width, height);
        var plates = givenPlates ?? MakePlates(seed, count, across * width / longest, across * height / longest, rules);

        (int[,] Plate, int[,] Other, double[,] Gap, double[,] Crust) Fields(double[] xs, double[] ys, double[,] edge)
        {
            var (wx, wy) = Warped(xs, ys, seed, rules);
            var (plate, other, gap) = NearestTwo(wx, wy, plates);
            return (plate, other, gap, CrustAt(xs, ys, edge, plate, other, gap, plates, seed, rules));
        }

        // Where the coast is: the crust's level that leaves LandShare of the world above it, measured on the same
        // Sample x Sample points of the world at every map size.
        var (sx, sy, sedge) = WorldPoints(Math.Max(1, Sample * width / longest), Math.Max(1, Sample * height / longest), across);
        double coast = Quantile(Fields(sx, sy, sedge).Crust, 1 - rules.LandShare);

        var (xs, ys, edge) = WorldPoints(width, height, across);
        var (plateOf, otherOf, gap, crust) = Fields(xs, ys, edge);
        Each(crust, (r, c) => crust[r, c] -= coast);
        var coarse = CoarseFields(Fields, coast, width, height, across);
        var inland = InlandDistance(coarse, xs, ys);
        var (push, slide) = Motion(plates, plateOf, otherOf);

        var beads = Noise(xs, ys, rules.BeadSize, seed + 307, 3);
        int layers = octaves + Math.Max(0, (int)Math.Round(Math.Log2(longest / 256.0)));
        var detail = Noise(xs, ys, rules.DetailSize, seed, layers, persistence);
        var elevation = new double[height, width];
        Each(elevation, (r, c) =>
        {
            // The ground before the borders: rising inland and levelling off, dropping to the deep sea off the coast.
            double k = crust[r, c];
            double rise = rules.InlandRise * (1 - Math.Exp(-inland[r, c] / rules.InlandReach));
            double deep = -k;
            double seaFloor = -(rules.ShelfDepth * Math.Min(1, deep / rules.Shelf) + (1 - rules.ShelfDepth) * Math.Min(1, deep / rules.Abyss));
            double e = k > 0 ? k * rules.LandRise + rise : seaFloor;
            double landish = Math.Clamp((k + 0.03) / 0.06, 0, 1);       // 1 on continental crust, 0 out at sea
            double together = Math.Max(push[r, c], 0), apart = Math.Max(-push[r, c], 0), g = gap[r, c];
            double mountains = rules.MountainHeight * together * Math.Exp(-Sq(g / rules.MountainWidth)) * landish;
            // An arc is a string of islands, not a wall: smooth noise breaks it into beads.
            double bead = Math.Clamp((beads[r, c] + 0.2) / 0.5, 0, 1);
            double arcs = rules.ArcHeight * together * Math.Exp(-Sq(g / rules.ArcWidth)) * (1 - landish) * bead;
            double rifts = rules.RiftDepth * apart * Math.Exp(-Sq(g / rules.RiftWidth)) * landish;
            double ridges = rules.RidgeHeight * apart * Math.Exp(-Sq(g / rules.RidgeWidth)) * (1 - landish);
            e += mountains + arcs - rifts + ridges;
            // Hills and wrinkles, rougher in the mountains, fading out towards the coast on land (no ponds on the shore).
            double rough = 1 + rules.MountainRoughness * Math.Min(mountains / Math.Max(rules.MountainHeight, 1e-9), 1);
            double fade = k > 0 ? Math.Clamp(inland[r, c] / rules.HillsInland, 0, 1) : 1;
            elevation[r, c] = e + rules.Detail * detail[r, c] * rough * fade;
        });

        // Volcanoes: cones (and craters), placed on the coarse grid so every map size has the same ones.
        var found = FindVolcanoes(coarse, plates, seed, rules, across, width, height);
        double cell = across / longest;
        foreach (var spot in found)
            RaiseCone(elevation, xs, ys, cell, spot, rules);

        // Last, the map's very edge is always sea, even where an island arc or a mountain reaches it.
        Each(elevation, (r, c) => elevation[r, c] -= 3.0 * Sq(Math.Clamp(1 - edge[r, c] / rules.EdgeSure, 0, 1)));

        // Fault lines: on land, one or two cells wide along borders where the plates mostly slide.
        var faults = new bool[height, width];
        Each(elevation, (r, c) => faults[r, c] = elevation[r, c] > 0 && slide[r, c] >= rules.FaultSlide
                                                 && Math.Abs(push[r, c]) < rules.FaultPush && gap[r, c] <= 0.75 * cell);
        var volcanoes = new List<Volcano>();
        foreach (var spot in found)
        {
            int x = Math.Min(width - 1, (int)(spot.X / cell)), y = Math.Min(height - 1, (int)(spot.Y / cell));
            // One whose cone stays under the sea everywhere near its peak is a seamount (an atoll, one day).
            double near = double.MinValue;
            for (int r = Math.Max(0, y - 1); r < Math.Min(height, y + 2); r++)
                for (int c = Math.Max(0, x - 1); c < Math.Min(width, x + 2); c++)
                    near = Math.Max(near, elevation[r, c]);
            string kind = near > 0 ? spot.Kind : "seamount";
            volcanoes.Add(new Volcano(x, y, kind, spot.Origin, spot.Active && kind != "seamount"));
        }
        return new Shape
        {
            Heights = ToHeights(elevation, seaLevel, rules.LandCurve), Plate = plateOf, Other = otherOf, Gap = gap,
            Push = push, Slide = slide, Crust = crust, Plates = plates, Volcanoes = volcanoes, Faults = faults, Cell = cell,
        };
    }

    static double Sq(double v) => v * v;

    // Calls `act` for every [row, column] of `grid`.
    static void Each<T>(T[,] grid, Action<int, int> act)
    {
        for (int r = 0; r < grid.GetLength(0); r++)
            for (int c = 0; c < grid.GetLength(1); c++)
                act(r, c);
    }

    /// <summary>`count` plates spread over a world `width` by `height` world units: each at the best of ten random
    /// spots, the one furthest from the plates already placed, so they spread out instead of clumping.</summary>
    public static List<Plate> MakePlates(long seed, int count, double width, double height, PlateRules rules)
    {
        var dice = new Dice(seed, "plates");
        double spacing = Math.Sqrt(width * height / count);
        var plates = new List<Plate>();
        for (int i = 0; i < count; i++)
        {
            (double Far, double X, double Y)? best = null;
            for (int t = 0; t < 10; t++)
            {
                double x = dice.Uniform(0, width), y = dice.Uniform(0, height);
                double nearest = plates.Count == 0 ? double.PositiveInfinity : plates.Min(p => Math.Sqrt(Sq(x - p.X) + Sq(y - p.Y)));
                if (best == null || nearest > best.Value.Far)
                    best = (nearest, x, y);
            }
            double angle = dice.Uniform(0, 2 * Math.PI), speed = dice.Uniform(0.3, 1.0);
            double lean = dice.Uniform(-rules.PlateLean, rules.PlateLean), room = dice.Uniform(0, Sq(0.4 * spacing));
            plates.Add(new Plate(best!.Value.X, best.Value.Y, speed * Math.Cos(angle), speed * Math.Sin(angle), lean, room));
        }
        return plates;
    }

    /// <summary>
    /// For every point: the nearest plate, the next nearest, and how far the point is from the border between them.
    /// "Nearest" is the distance squared less the plate's Room, so some plates grow larger; the border between two plates
    /// is then a straight line, and the distance to it can be worked out directly.
    /// </summary>
    static (int[,] Plate, int[,] Other, double[,] Gap) NearestTwo(double[,] x, double[,] y, IReadOnlyList<Plate> plates)
    {
        int rows = x.GetLength(0), columns = x.GetLength(1);
        var first = new int[rows, columns];
        var second = new int[rows, columns];
        var gap = new double[rows, columns];
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < columns; c++)
            {
                double best = double.PositiveInfinity, next = double.PositiveInfinity;
                int a = 0, b = 0;
                for (int i = 0; i < plates.Count; i++)
                {
                    double reach = Sq(x[r, c] - plates[i].X) + Sq(y[r, c] - plates[i].Y) - plates[i].Room;
                    if (reach < best)
                    {
                        next = best; b = a;
                        best = reach; a = i;
                    }
                    else if (reach < next)
                    {
                        next = reach; b = i;
                    }
                }
                first[r, c] = a;
                second[r, c] = b;
                double apart = Math.Sqrt(Sq(plates[b].X - plates[a].X) + Sq(plates[b].Y - plates[a].Y));
                gap[r, c] = (next - best) / (2 * Math.Max(apart, 1e-9));
            }
        return (first, second, gap);
    }

    /// <summary>Where the cells are in the world: the world position (world units) of the middle of each column and
    /// row, and each cell's distance from the map's edge (as a share of the map's width).</summary>
    static (double[] Xs, double[] Ys, double[,] Edge) WorldPoints(int width, int height, double across)
    {
        double longest = Math.Max(width, height);
        var xs = new double[width];
        var ys = new double[height];
        for (int c = 0; c < width; c++)
            xs[c] = (c + 0.5) / longest;
        for (int r = 0; r < height; r++)
            ys[r] = (r + 0.5) / longest;
        var edge = new double[height, width];
        for (int r = 0; r < height; r++)
            for (int c = 0; c < width; c++)
                edge[r, c] = Math.Min(Math.Min(xs[c], width / longest - xs[c]), Math.Min(ys[r], height / longest - ys[r]));
        return (xs.Select(v => v * across).ToArray(), ys.Select(v => v * across).ToArray(), edge);
    }

    /// <summary>Smooth noise from -1 to 1 over the grid of columns `xs` and rows `ys` (world units), its largest shapes
    /// `size` world units across (the generator's own noise, Sim.Noise).</summary>
    internal static double[,] Noise(double[] xs, double[] ys, double size, long seed, int layers = 6, double roughness = 0.5)
    {
        var grid = Sim.Noise.FractalAxes(xs.Select(v => v / size).ToArray(), ys.Select(v => v / size).ToArray(), seed, layers, roughness);
        Each(grid, (r, c) => grid[r, c] = (grid[r, c] - 0.5) * 2);
        return grid;
    }

    /// <summary>Every cell's position moved a little by smooth noise, so plate borders bend.</summary>
    static (double[,] X, double[,] Y) Warped(double[] xs, double[] ys, long seed, PlateRules rules)
    {
        var nx = Noise(xs, ys, rules.WarpSize, seed + 211, 4);
        var ny = Noise(xs, ys, rules.WarpSize, seed + 223, 4);
        var wx = new double[ys.Length, xs.Length];
        var wy = new double[ys.Length, xs.Length];
        Each(wx, (r, c) =>
        {
            wx[r, c] = xs[c] + rules.Warp * nx[r, c];
            wy[r, c] = ys[r] + rules.Warp * ny[r, c];
        });
        return (wx, wy);
    }

    /// <summary>The crust: smooth noise, leaning towards each plate's Lean (half and half on a border, so no step
    /// there), pulled down near the map's edge.</summary>
    static double[,] CrustAt(double[] xs, double[] ys, double[,] edge, int[,] plate, int[,] other, double[,] gap,
                             IReadOnlyList<Plate> plates, long seed, PlateRules rules)
    {
        var crust = Noise(xs, ys, rules.ContinentSize, seed + 101, rules.CoastLayers, rules.CoastRoughness);
        // The ring's inner edge waves too, so no coast runs straight along the map's edge.
        var wave = Noise(xs, ys, rules.WarpSize, seed + 401, 3);
        Each(crust, (r, c) =>
        {
            double across = 0.5 * Math.Exp(-gap[r, c] / rules.MountainWidth);
            double k = crust[r, c] + plates[plate[r, c]].Lean * (1 - across) + plates[other[r, c]].Lean * across;
            // (Never thinner than half the ring, though.)
            double pull = Math.Max(Math.Clamp(1 - (edge[r, c] + rules.EdgeOcean * 0.5 * wave[r, c]) / rules.EdgeOcean, 0, 1),
                                   Math.Clamp(1 - edge[r, c] / (rules.EdgeOcean * 0.5), 0, 1));
            crust[r, c] = k - rules.EdgeDrop * pull * pull;
        });
        return crust;
    }

    /// <summary>The value below which `share` of the grid's values lie, blended between the two nearest (as NumPy's
    /// quantile does by default).</summary>
    public static double Quantile(double[,] grid, double share)
    {
        var values = grid.Cast<double>().OrderBy(v => v).ToArray();
        double at = share * (values.Length - 1);
        int low = (int)Math.Floor(at), high = Math.Min(low + 1, values.Length - 1);
        return values[low] + (values[high] - values[low]) * (at - low);
    }

    /// <summary>How the two plates at the nearest border move against each other: how fast they close in along the
    /// line between their middles (below 0: they pull apart), and how fast they pass each other across it.</summary>
    static (double[,] Push, double[,] Slide) Motion(IReadOnlyList<Plate> plates, int[,] plate, int[,] other)
    {
        int rows = plate.GetLength(0), columns = plate.GetLength(1);
        var push = new double[rows, columns];
        var slide = new double[rows, columns];
        Each(push, (r, c) =>
        {
            Plate a = plates[plate[r, c]], b = plates[other[r, c]];
            double nx = b.X - a.X, ny = b.Y - a.Y, length = Math.Max(Math.Sqrt(nx * nx + ny * ny), 1e-9);
            nx /= length;
            ny /= length;
            double mx = a.Dx - b.Dx, my = a.Dy - b.Dy;
            push[r, c] = mx * nx + my * ny;
            slide[r, c] = Math.Abs(mx * ny - my * nx);
        });
        return (push, slide);
    }

    // The plates and crust on the coarse grid (Coarse cells per world unit), the same at every map size.
    sealed record CoarseGrid(int Columns, int Rows, double Cell, double[] Xs, double[] Ys, double[,] Edge,
                             int[,] Plate, int[,] Other, double[,] Gap, double[,] Crust);

    static CoarseGrid CoarseFields(Func<double[], double[], double[,], (int[,], int[,], double[,], double[,])> fields,
                                   double coast, int width, int height, double across)
    {
        double longest = Math.Max(width, height);
        int columns = Math.Max(1, (int)Math.Round(Coarse * across * width / longest));
        int rows = Math.Max(1, (int)Math.Round(Coarse * across * height / longest));
        var (xs, ys, edge) = WorldPoints(columns, rows, across);
        var (plate, other, gap, crust) = fields(xs, ys, edge);
        Each(crust, (r, c) => crust[r, c] -= coast);
        return new CoarseGrid(columns, rows, across / Math.Max(columns, rows), xs, ys, edge, plate, other, gap, crust);
    }

    // A volcano still to be placed: where (world units), how high its cone, its top (a hotspot's, or null), and so on.
    sealed record Spot(double X, double Y, double Height, double? Top, string Origin, string Kind, bool Active);

    /// <summary>Where the volcanoes are: along borders where plates push together, a few in rift valleys (both picked
    /// on the coarse grid: every coarse cell near such a border gets a repeatable random number, the best win, none
    /// closer than the spacing), and a chain behind every hotspot.</summary>
    static List<Spot> FindVolcanoes(CoarseGrid coarse, IReadOnlyList<Plate> plates, long seed, PlateRules rules,
                                    double across, int width, int height)
    {
        var (push, _) = Motion(plates, coarse.Plate, coarse.Other);
        int columns = coarse.Columns;

        List<Spot> Pick(Func<int, int, bool> where, Func<int, int, double> score, double spacing, string origin)
        {
            var positions = new List<(double Score, int Position)>();
            for (int r = 0; r < coarse.Rows; r++)
                for (int c = 0; c < columns; c++)
                    if (where(r, c))
                        positions.Add((score(r, c), r * columns + c));
            var ordered = positions.OrderByDescending(p => p.Score).ThenBy(p => p.Position).Select(p => p.Position);
            var found = new List<Spot>();
            foreach (int position in Spaced(ordered, columns, coarse.Cell, spacing))
            {
                int y = position / columns, x = position % columns;
                double chance = Sim.Noise.Lattice(x, y, seed + 509);
                found.Add(new Spot((x + 0.5) * coarse.Cell, (y + 0.5) * coarse.Cell, rules.VolcanoHeight, null, origin,
                                   chance < rules.CalderaShare ? "caldera" : "volcano",
                                   Sim.Noise.Lattice(x, y, seed + 521) < rules.ActiveShare));
            }
            return found;
        }

        bool Inside(int r, int c) => coarse.Edge[r, c] > rules.EdgeSure * 2;
        double Luck(int r, int c) => Sim.Noise.Lattice(c, r, seed + 503);
        var spots = Pick((r, c) => Inside(r, c) && push[r, c] >= rules.ArcPush && coarse.Gap[r, c] < rules.VolcanoReach,
                         (r, c) => push[r, c] * Luck(r, c), rules.VolcanoSpacing, "border");
        spots.AddRange(Pick((r, c) => Inside(r, c) && push[r, c] <= -rules.RiftPull && coarse.Crust[r, c] > 0
                                      && coarse.Gap[r, c] < 2 * rules.RiftWidth,
                            (r, c) => -push[r, c] * Luck(r, c), rules.RiftVolcanoSpacing, "rift"));
        spots.AddRange(HotspotChains(plates, seed, rules, across, width, height));
        return spots;
    }

    /// <summary>The positions (y × columns + x on the coarse grid), in the order given, skipping any closer than
    /// `spacing` (world units) to one already kept; kept ones are filed in buckets, so only nearby ones are checked.</summary>
    internal static IEnumerable<int> Spaced(IEnumerable<int> positions, int columns, double cell, double spacing)
    {
        int reach = Math.Max(1, (int)Math.Ceiling(spacing / cell));
        var kept = new Dictionary<(int, int), List<(int X, int Y)>>();
        foreach (int position in positions)
        {
            int y = position / columns, x = position % columns;
            int bx = x / reach, by = y / reach;
            bool tooClose = false;
            for (int i = -1; i <= 1 && !tooClose; i++)
                for (int j = -1; j <= 1 && !tooClose; j++)
                    if (kept.TryGetValue((bx + i, by + j), out var bucket))
                        tooClose = bucket.Any(k => Math.Sqrt(Sq(x - k.X) + Sq(y - k.Y)) * cell < spacing);
            if (tooClose)
                continue;
            if (!kept.TryGetValue((bx, by), out var list))
                kept[(bx, by)] = list = new List<(int, int)>();
            list.Add((x, y));
            yield return position;
        }
    }

    /// <summary>The hotspots' chains: the newest volcano over the plume, the older ones further along the way its plate
    /// drifts, each lower than the one before.</summary>
    static List<Spot> HotspotChains(IReadOnlyList<Plate> plates, long seed, PlateRules rules, double across, int width, int height)
    {
        var dice = new Dice(seed, "hotspots");
        double longest = Math.Max(width, height);
        double wide = across * width / longest, high = across * height / longest;
        double margin = rules.EdgeOcean * across;
        var found = new List<Spot>();
        int hotspots = (int)Math.Round(rules.Hotspots * wide * high);
        for (int h = 0; h < hotspots; h++)
        {
            double x = dice.Uniform(margin, wide - margin), y = dice.Uniform(margin, high - margin);
            int count = dice.Int(rules.ChainLength.Low, rules.ChainLength.High);
            double caldera = dice.Random();
            var (wx, wy) = Warped(new[] { x }, new[] { y }, seed, rules);
            var plate = plates[NearestTwo(wx, wy, plates).Plate[0, 0]];
            double speed = Math.Sqrt(Sq(plate.Dx) + Sq(plate.Dy));
            for (int age = 0; age < count; age++)
            {
                double cx = x + plate.Dx / speed * rules.ChainStep * age, cy = y + plate.Dy / speed * rules.ChainStep * age;
                if (!(margin / 2 <= cx && cx <= wide - margin / 2 && margin / 2 <= cy && cy <= high - margin / 2))
                    break;
                found.Add(new Spot(cx, cy, rules.VolcanoHeight * Math.Pow(rules.ChainSinking, age),
                                   rules.HotspotTop - rules.HotspotSink * age, "hotspot",
                                   age == 0 && caldera < rules.CalderaShare ? "caldera" : "volcano", age == 0));
            }
        }
        return found;
    }

    /// <summary>Adds one volcano's cone (and a caldera's crater) to the elevation.</summary>
    static void RaiseCone(double[,] elevation, double[] xs, double[] ys, double cell, Spot spot, PlateRules rules)
    {
        double radius = rules.VolcanoRadius;
        int rows = elevation.GetLength(0), columns = elevation.GetLength(1);
        int left = Math.Max(0, (int)((spot.X - radius) / cell)), right = Math.Min(columns, (int)((spot.X + radius) / cell) + 2);
        int top = Math.Max(0, (int)((spot.Y - radius) / cell)), bottom = Math.Min(rows, (int)((spot.Y + radius) / cell) + 2);
        if (left >= right || top >= bottom)
            return;
        double rise = spot.Height;
        if (spot.Top is double peakTop)
        {
            // A hotspot volcano at sea rises from the sea floor to its own top (above or below the sea).
            int row = Math.Min(rows - 1, (int)(spot.Y / cell)), column = Math.Min(columns - 1, (int)(spot.X / cell));
            double ground = elevation[row, column];
            if (ground < 0)
            {
                // The cell the peak is in must reach the top, however coarse the map: its middle may be partway down
                // the cone. (A caldera's highest point is its rim, 0.6 ^ 1.5 of the cone.)
                double off = Math.Sqrt(Sq(xs[column] - spot.X) + Sq(ys[row] - spot.Y)) / radius;
                double reach = spot.Kind == "caldera" ? Math.Pow(0.6, 1.5) : Math.Pow(Math.Max(0.05, 1 - off), 1.5);
                rise = Math.Max(0, peakTop - ground) / reach;
            }
        }
        for (int r = top; r < bottom; r++)
            for (int c = left; c < right; c++)
            {
                double distance = Math.Sqrt(Sq(xs[c] - spot.X) + Sq(ys[r] - spot.Y)) / radius;
                double cone = rise * Math.Pow(Math.Clamp(1 - distance, 0, 1), 1.5);
                if (spot.Kind == "caldera" && distance < 0.4)
                {
                    // The top has fallen in: inside the rim (0.4 of the way out) a bowl, deepest in the middle.
                    double rim = rise * Math.Pow(0.6, 1.5);
                    cone = rim - rules.CalderaDepth * rise * (1 - Math.Pow(distance / 0.4, 4));
                }
                elevation[r, c] += cone;
            }
    }

    /// <summary>How far each cell is from the sea, in world units: steps over the coarse grid (to any of the eight
    /// neighbours) from its sea cells, blended between coarse cells, so it is the same at every map size.</summary>
    static double[,] InlandDistance(CoarseGrid coarse, double[] xs, double[] ys)
    {
        int rows = coarse.Rows, columns = coarse.Columns;
        var steps = new int[rows, columns];
        var queue = new Queue<(int R, int C)>();
        Each(steps, (r, c) =>
        {
            bool sea = coarse.Crust[r, c] <= 0;
            steps[r, c] = sea ? 0 : -1;
            if (sea)
                queue.Enqueue((r, c));
        });
        while (queue.Count > 0)
        {
            var (r, c) = queue.Dequeue();
            for (int dr = -1; dr <= 1; dr++)
                for (int dc = -1; dc <= 1; dc++)
                {
                    int ar = r + dr, ac = c + dc;
                    if (ar >= 0 && ac >= 0 && ar < rows && ac < columns && steps[ar, ac] < 0)
                    {
                        steps[ar, ac] = steps[r, c] + 1;
                        queue.Enqueue((ar, ac));
                    }
                }
        }
        var distance = new double[rows, columns];
        Each(distance, (r, c) => distance[r, c] = Math.Max(0, steps[r, c]) * coarse.Cell);

        // Blended between the four nearest coarse cells.
        var result = new double[ys.Length, xs.Length];
        for (int r = 0; r < ys.Length; r++)
            for (int c = 0; c < xs.Length; c++)
            {
                double gx = Math.Clamp(xs[c] / coarse.Cell - 0.5, 0, columns - 1), gy = Math.Clamp(ys[r] / coarse.Cell - 0.5, 0, rows - 1);
                int ix = Math.Min((int)Math.Floor(gx), Math.Max(columns - 2, 0)), iy = Math.Min((int)Math.Floor(gy), Math.Max(rows - 2, 0));
                double tx = gx - ix, ty = gy - iy;
                int right = Math.Min(ix + 1, columns - 1), down = Math.Min(iy + 1, rows - 1);
                double upper = distance[iy, ix] + (distance[iy, right] - distance[iy, ix]) * tx;
                double lower = distance[down, ix] + (distance[down, right] - distance[down, ix]) * tx;
                result[r, c] = upper + (lower - upper) * ty;
            }
        return result;
    }

    /// <summary>
    /// Elevation (0 at the coast) as heights from 0 (the deepest sea) to 1 (the highest peak), the coast exactly on
    /// `seaLevel`: the land stretched from the coast to the highest peak, the sea from the deepest point to the coast.
    /// A `curve` above 1 lifts the lowlands and hills: the share of the way to the peak, s, becomes 1 - (1 - s)^(1/curve),
    /// which rises gently from the coast, so a low shore stays low.
    /// </summary>
    public static double[,] ToHeights(double[,] elevation, double seaLevel, double curve)
    {
        double highest = elevation.Cast<double>().Max(), lowest = elevation.Cast<double>().Min();
        var heights = new double[elevation.GetLength(0), elevation.GetLength(1)];
        Each(heights, (r, c) =>
        {
            double e = elevation[r, c];
            if (e > 0)
            {
                double share = highest > 0 ? 1 - Math.Pow(1 - Math.Clamp(e / highest, 0, 1), 1 / curve) : 0;
                heights[r, c] = seaLevel + (1 - seaLevel) * share;
            }
            else if (e < 0)
                heights[r, c] = lowest < 0 ? seaLevel * (1 - e / lowest) : seaLevel;
            else
                heights[r, c] = seaLevel;
        });
        return heights;
    }
}
