// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using WardensReckoning.Sim;
using WardensReckoning.World;

namespace WardensReckoning.Colony;

/// <summary>A biome's ground on a local map (local_maps.json biome_ground): its usual surface, its share of rough
/// ground, and how thick its trees and rocks are.</summary>
public sealed record BiomeGround(string Surface, double Rough, double Trees, double Rocks);

/// <summary>How the game makes local maps (step 44c1, content/local_maps.json).</summary>
public sealed record LocalRules(int Size, int Clearing, double RiverOffset, double RiverWinding, (double Low, double High) RiverWidth,
                                int Beach, double LandformRough, double LandformRocks, IReadOnlyDictionary<string, BiomeGround> Ground,
                                (double Low, double High) MudBank = default, double MudBankScale = 12,
                                (double Low, double High) StreamWidth = default)
{
    public static readonly LocalRules None = new(256, 14, 30, 18, (4, 8), 4, 0.3, 3, new Dictionary<string, BiomeGround>());
}

/// <summary>
/// The game makes a local map for any world cell (step 44c1, library Review 60 E10), as the generator does for the
/// founding sites (its north/local.py, ported here step by step). The world export has local maps only for its
/// founding sites; an expedition can head anywhere, so where it arrives, the game makes the ground itself.
///
/// A tile is one metre; the map is `Size` tiles across, centred on the middle of the cell. For each tile:
///
/// 1. **Which world cell is it in?** On a world whose cells are wider than the map (most), all of them are the
///    cell's own; on a very big world, the edges reach into the next cells and take their water and biome.
/// 2. **Its surface:** its biome's own (local_maps.json biome_ground), then rough ground where a smooth noise is
///    highest, covering exactly the biome's share of rough land (more on a landform); sand on a beach; mud along fresh
///    water, a band MudBank metres wide, wider or narrower as a third noise says (step 51b, library Review 62 F6, the
///    same as the generator's).
/// 3. **Water:** salt in the sea and salt lakes, fresh in fresh lakes; a river cell has a winding band of fresh water
///    across it, from the higher river cell beside it towards the lower.
/// 4. **Trees and rocks:** by the dice, thicker where a second noise is high (so they stand in clumps), never on
///    water, never in the clearing at the middle where a party arrives.
///
/// The noise is the generator's, number for number (Sim.Noise), so the rough ground and the water are those the
/// generator would make there. The dice are the game's own (xoshiro256**, Sim.Dice) where the generator uses
/// NumPy's, so the trees, the rocks and a river's width and side differ from what the generator would draw; the same
/// world and cell always give the same map.
/// </summary>
public static class LocalMaker
{
    // Added to the map seed for the noise, as the generator does (so the rough ground and the water match).
    const long NoiseOffset = 7307;
    static readonly (int Dx, int Dy)[] Around = { (-1, -1), (0, -1), (1, -1), (-1, 0), (1, 0), (-1, 1), (0, 1), (1, 1) };

    /// <summary>The local map of world cell (cx, cy). With `side` (dx, dy), the map moves towards that side of the
    /// cell until its middle is `gap` metres from the edge, as the generator moves a founding site to the water beside
    /// it (its to_water); without, the map is centred on the cell. `streams`, [y, x] (step 64d: known only while the
    /// game makes a world, from its water's flow), marks the land cells a stream runs through: a stream cell gets a
    /// narrower band of fresh water (StreamWidth) as a river cell gets a river.</summary>
    public static LocalMap Make(ExportedWorld world, int cx, int cy, LocalRules rules, (int Dx, int Dy)? side = null,
                                double gap = 0, bool[,]? streams = null)
    {
        int size = world.Size, n = rules.Size;
        double metres = world.MetresPerCell ?? 1_000_000.0 / size;
        var waterGrid = world.Grid("water");
        var biomeGrid = world.Grid("biomes");
        var lakeGrid = world.Grid("lakes");
        var landGrid = world.Grid("landforms");
        var names = world.Data["biomes"] as System.Text.Json.Nodes.JsonArray ?? new System.Text.Json.Nodes.JsonArray();
        string? BiomeName(int number) => number > 0 && number - 1 < names.Count ? names[number - 1]!.ToString() : null;

        // 1. Every tile's middle, in world metres, and the world cell it lies in.
        double middleX = (cx + 0.5) * metres, middleY = (cy + 0.5) * metres;
        if (side is (int dx, int dy))
        {
            middleX += dx * Math.Max(0, metres / 2 - gap);
            middleY += dy * Math.Max(0, metres / 2 - gap);
        }
        double left = middleX - n / 2.0, top = middleY - n / 2.0;
        var xs = new double[n];
        var ys = new double[n];
        var columns = new int[n];
        var rows = new int[n];
        for (int i = 0; i < n; i++)
        {
            xs[i] = left + i + 0.5;
            ys[i] = top + i + 0.5;
            columns[i] = Math.Clamp((int)Math.Floor(xs[i] / metres), 0, size - 1);
            rows[i] = Math.Clamp((int)Math.Floor(ys[i] / metres), 0, size - 1);
        }
        long seedHere = world.Seed + NoiseOffset + 1009L * cx + 9176L * cy;
        var dice = new Dice(world.Seed * 1_000_003L + cx * 4099L + cy, "local map");

        // 2. Surfaces: each tile's biome's own, then rough ground where the noise is highest.
        var surface = new string[n * n];
        var roughShare = new double[n * n];
        var treeShare = new double[n * n];
        var rockShare = new double[n * n];
        var fallback = new BiomeGround("grass", 0.1, 0, 0);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                int i = y * n + x, wx = columns[x], wy = rows[y];
                var ground = BiomeName(biomeGrid[wx, wy]) is string b && rules.Ground.TryGetValue(b, out var g) ? g : fallback;
                bool landform = landGrid[wx, wy] > 0;
                surface[i] = ground.Surface;
                roughShare[i] = landform ? Math.Min(1, ground.Rough + rules.LandformRough) : ground.Rough;
                treeShare[i] = ground.Trees;
                rockShare[i] = landform ? ground.Rocks * rules.LandformRocks : ground.Rocks;
            }
        var bumps = Noise.FractalAxes(xs.Select(v => v / 40.0).ToArray(), ys.Select(v => v / 40.0).ToArray(), seedHere, octaves: 4);
        // Each tile's place in the order of the noise, as a share of the tiles (0 lowest); rough where it is in the
        // top share (ties, which the noise hardly ever has, go by the tile's number).
        var order = Enumerable.Range(0, n * n).OrderBy(i => bumps[i / n, i % n]).ThenBy(i => i).ToArray();
        var rank = new double[n * n];
        for (int k = 0; k < order.Length; k++)
            rank[order[k]] = k / (double)(n * n);
        for (int i = 0; i < n * n; i++)
            if (rank[i] >= 1 - roughShare[i])
                surface[i] = "rough";

        // 3. Water.
        var salt = new bool[n * n];
        var fresh = new bool[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                int i = y * n + x, w = waterGrid[columns[x], rows[y]];
                bool lake = w == 2, freshLake = lake && lakeGrid[columns[x], rows[y]] == 1;
                salt[i] = w == 1 || lake && !freshLake;
                fresh[i] = freshLake;
            }
        string? water = null;
        if (Running(waterGrid, streams, cx, cy) is string running)
        {
            River(world, cx, cy, xs, ys, metres, seedHere, dice, rules, fresh, running, streams);
            water = running;
        }
        var wet = new bool[n * n];
        for (int i = 0; i < n * n; i++)
        {
            if (salt[i])
                surface[i] = "salt_water";
            if (fresh[i])
                surface[i] = "fresh_water";
            wet[i] = salt[i] || fresh[i];
        }
        var beach = Near(salt, n, rules.Beach);
        for (int i = 0; i < n * n; i++)
            if (beach[i] && !wet[i])
                surface[i] = "sand";
        // Mud banks (step 51b): each tile's steps from fresh water (counted as Near counts them) against a width that
        // wanders between MudBank.Low and MudBank.High with a third noise, as the generator's north/local.py does.
        if (fresh.Any(f => f) && rules.MudBank.High > 0)
        {
            var (low, high) = rules.MudBank;
            var widths = Noise.FractalAxes(xs.Select(v => v / rules.MudBankScale).ToArray(), ys.Select(v => v / rules.MudBankScale).ToArray(),
                                           seedHere + 3, octaves: 2);
            var reached = (bool[])fresh.Clone();
            for (int step = 1; step <= (int)Math.Ceiling(high); step++)
            {
                reached = Near(reached, n, 1);
                for (int i = 0; i < n * n; i++)
                    if (reached[i] && !wet[i] && !beach[i] && step <= low + widths[i / n, i % n] * (high - low))
                        surface[i] = "mud";
            }
        }

        // 4. Trees and rocks, in clumps, not on water and not in the clearing.
        var clumps = Noise.FractalAxes(xs.Select(v => v / 25.0).ToArray(), ys.Select(v => v / 25.0).ToArray(), seedHere + 1, octaves: 3);
        var things = new string?[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                int i = y * n + x;
                bool middle = Math.Sqrt((x + 0.5 - n / 2.0) * (x + 0.5 - n / 2.0) + (y + 0.5 - n / 2.0) * (y + 0.5 - n / 2.0)) <= rules.Clearing;
                double treeRoll = dice.Random(), rockRoll = dice.Random();
                if (wet[i] || middle)
                    continue;
                if (treeRoll < treeShare[i] * 2 * clumps[y, x])
                    things[i] = "tree";
                else if (rockRoll < rockShare[i])
                    things[i] = "rock";
            }
        if (water == null && fresh.Any(f => f))
            water = "lake";
        else if (water == null && salt.Any(s => s))
            water = "sea";
        return LocalMap.Made(n, surface, things, cx, cy, BiomeName(biomeGrid[cx, cy]), fresh.Any(f => f), water, metres);
    }

    // A river across a river cell: a winding band of fresh water from the side of the higher wet cell beside it to
    // the side of the lower, passing river_offset metres from the middle (the generator's river()).
    static void River(ExportedWorld world, int cx, int cy, double[] xs, double[] ys, double metres, long seed, Dice dice,
                      LocalRules rules, bool[] fresh, string kind = "river", bool[,]? streams = null)
    {
        int size = world.Size, n = xs.Length;
        var height = world.Grid("height");
        var waterGrid = world.Grid("water");
        var around = Around.Select(d => (X: cx + d.Dx, Y: cy + d.Dy)).Where(c => c.X >= 0 && c.Y >= 0 && c.X < size && c.Y < size).ToList();
        var wet = around.Where(c => waterGrid[c.X, c.Y] is 1 or 2 || Running(waterGrid, streams, c.X, c.Y) != null).ToList();
        (int X, int Y) up, down;
        if (wet.Count > 0)
        {
            down = wet.OrderBy(c => height[c.X, c.Y]).ThenBy(c => c.Y).ThenBy(c => c.X).First();
            var ups = wet.Where(c => Running(waterGrid, streams, c.X, c.Y) != null && c != down).ToList();
            up = ups.Count > 0 ? ups.OrderByDescending(c => height[c.X, c.Y]).ThenBy(c => c.Y).ThenBy(c => c.X).First()
                               : (2 * cx - down.X, 2 * cy - down.Y);
        }
        else
            (up, down) = ((cx, cy - 1), (cx, cy + 1));
        double ux = down.X - up.X, uy = down.Y - up.Y;
        double length = Math.Sqrt(ux * ux + uy * uy);
        if (length == 0)
            length = 1;
        ux /= length;
        uy /= length;
        double vx = -uy, vy = ux;
        double middleX = (cx + 0.5) * metres, middleY = (cy + 0.5) * metres;
        int side = dice.Random() < 0.5 ? 1 : -1;
        var (low, high) = kind == "river" ? rules.RiverWidth : rules.StreamWidth;
        double width = dice.Uniform(low, high);
        var steps = Enumerable.Range(-n, 2 * n).Select(v => v / 60.0).ToArray();
        var winding = Noise.FractalAxes(steps, new[] { 0.5 }, seed + 2, octaves: 3);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                double px = xs[x] - middleX, py = ys[y] - middleY;
                double along = px * ux + py * uy, across = px * vx + py * vy;
                int step = Math.Clamp((int)Math.Round(along, MidpointRounding.ToEven) + n, 0, 2 * n - 1);
                double centre = side * rules.RiverOffset + (winding[0, step] - 0.5) * 2 * rules.RiverWinding;
                if (Math.Abs(across - centre) <= width / 2)
                    fresh[y * n + x] = true;
            }
    }

    // What runs through world cell (x, y): "river" (the world map's own), "stream" (marked in `streams`), or null. A cell
    // of the sea or a lake has neither (the generator's running()).
    static string? Running(World.Grid water, bool[,]? streams, int x, int y) =>
        water[x, y] == 3 ? "river" : streams != null && water[x, y] == 0 && streams[y, x] ? "stream" : null;

    // The tiles within `reach` tiles (across, down, or both, a step at a time) of a tile in `mask`.
    static bool[] Near(bool[] mask, int n, int reach)
    {
        var grown = (bool[])mask.Clone();
        for (int r = 0; r < reach; r++)
        {
            var spread = (bool[])grown.Clone();
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    if (grown[y * n + x])
                    {
                        if (y > 0) spread[(y - 1) * n + x] = true;
                        if (y < n - 1) spread[(y + 1) * n + x] = true;
                        if (x > 0) spread[y * n + x - 1] = true;
                        if (x < n - 1) spread[y * n + x + 1] = true;
                    }
            grown = spread;
        }
        return grown;
    }
}
