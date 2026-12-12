// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
namespace WardensReckoning.World;

/// <summary>
/// The painted world map (game step 59c, the map pilot; library Review 65 L2 C and the art desk's landscape brief of
/// 12-12-2026): a picture of the whole world, several pixels a cell, painted once from the export's grids so the map
/// reads as one landscape instead of squares. Plain .NET, no Godot, so the tests can check it.
///
/// It only reads the world and changes nothing in it. Its little variations (where a coast wiggles, how forest
/// clumps) come from its own noise, seeded from the world's seed and a number of its own, never from the game's dice.
///
/// How a pixel is painted, in three passes:
/// 1. **Water or land:** for the sea and for lakes, each cell is 1 (water) or 0, smoothed between cell middles and
///    roughened with noise, then cut at one half. At a cell's middle the smoothing gives the cell's own value and the
///    noise is too small to cross the half, so **every cell's middle is painted as what it really is**; between
///    middles the coast curves, never more than half a cell from the true cell edge.
/// 2. **Colour and height:** the sea gets darker with depth and lighter near the shore; land takes its cell's kind
///    (forest, open land, dry land, cold land, wetland), the boundaries frayed by noise, each with a texture of its
///    own; high land turns to rock and, higher, snow; cliffs and beaches edge the coast.
/// 3. **Light and rivers:** the land is shaded from the north-west by the slope of its height (with ridges on high
///    ground), then the rivers are drawn as lines between the middles of river cells that touch, and into the lake or
///    sea at their mouths, wider downhill where more river has joined.
/// </summary>
public static class Landscape
{
    /// <summary>Pixels a map cell: 16 on worlds up to 128 cells across, 12 up to 256, 6 on bigger ones, so the picture
    /// stays at most about 3072 pixels across (36 MB) and stays sharp enough when zoomed in (first values).</summary>
    public static int ScaleFor(int size) => size <= 128 ? 16 : size <= 256 ? 12 : 6;

    /// <summary>The landscape's own seed number, mixed with the world's seed (never the game's dice).</summary>
    const long OwnSeed = 0x1a2d_5ca9;

    // ---- Colours (the art desk's sample: from dark to light, forest, open land, dry land, cold land) ---------------
    static readonly (double R, double G, double B) Deep = (24, 44, 86), Shallow = (70, 120, 146), Foam = (150, 182, 192);
    static readonly (double R, double G, double B) Forest = (40, 74, 46), Open = (118, 142, 86), Dry = (200, 178, 126),
                                                   Cold = (220, 225, 230), Wet = (84, 100, 76), Rock = (138, 134, 128),
                                                   Snow = (236, 238, 242), Sand = (214, 196, 146), Cliff = (88, 78, 68);
    static readonly (double R, double G, double B) FreshLake = (82, 132, 178), SaltLake = (120, 150, 166),
                                                   SaltFlat = (218, 214, 200), River = (66, 112, 164);

    /// <summary>
    /// The painted world, `scale` pixels a cell: red, green, blue and alpha (always 255) for every pixel, row after
    /// row, (Size * scale) pixels wide and high.
    /// </summary>
    public static byte[] Paint(ExportedWorld world, int scale)
    {
        var map = new Fields(world);
        int side = world.Size * scale;
        var rgb = new double[side * side * 3];
        var height = new double[side * side];

        // Passes 1 and 2, row by row; rows do not depend on each other, so they are painted on several cores at once
        // (the same picture whatever the order: every pixel only reads the world and the noise).
        Parallel.For(0, side, py =>
        {
            for (int px = 0; px < side; px++)
            {
                double u = (px + 0.5) / scale, v = (py + 0.5) / scale;
                var (r, g, b, h) = map.Colour(u, v);
                int i = py * side + px;
                rgb[i * 3] = r;
                rgb[i * 3 + 1] = g;
                rgb[i * 3 + 2] = b;
                height[i] = h;
            }
        });

        // Pass 3a: light from the north-west, by each pixel's slope (water has height 0 and is left as it is).
        var bytes = new byte[side * side * 4];
        double steep = 18.0 * scale;             // how strongly slopes are lit, per pixel, alike at every scale
        double flat = 1 / Math.Sqrt(3);
        Parallel.For(0, side, py =>
        {
            for (int px = 0; px < side; px++)
            {
                int i = py * side + px;
                double light = 1;
                if (height[i] > 0)
                {
                    double H(int x, int y) => height[Math.Clamp(y, 0, side - 1) * side + Math.Clamp(x, 0, side - 1)];
                    double nx = -steep * (H(px + 1, py) - H(px - 1, py)) / 2;
                    double ny = -steep * (H(px, py + 1) - H(px, py - 1)) / 2;
                    double facing = (-nx - ny + 1) / Math.Sqrt(nx * nx + ny * ny + 1) / Math.Sqrt(3);
                    light = Math.Clamp(1 + 1.1 * (facing - flat), 0.45, 1.25);
                }
                for (int c = 0; c < 3; c++)
                    bytes[i * 4 + c] = (byte)Math.Clamp(Math.Round(rgb[i * 3 + c] * light), 0, 255);
                bytes[i * 4 + 3] = 255;
            }
        });

        // Pass 3b: the rivers, over everything.
        map.DrawRivers(bytes, side, scale);
        return bytes;
    }

    /// <summary>Whether the painted map shows water (sea or lake) at map point (u, v), in cells (a cell's middle is
    /// at x + 0.5, y + 0.5). Every cell's middle is water exactly when the cell is sea or lake.</summary>
    public static bool IsWater(ExportedWorld world, double u, double v) => new Fields(world).Water(u, v) != 0;

    /// <summary>The colour the rivers are drawn in.</summary>
    public static (byte R, byte G, byte B) RiverColour => ((byte)River.R, (byte)River.G, (byte)River.B);

    // What the painter reads from the world, worked out once: one value per cell, row after row.
    sealed class Fields
    {
        readonly int size;
        readonly long seed;
        readonly double sea;                    // sea level, 0 to 1
        readonly double[] isSea, isLake, height, gentle;
        readonly int[] water, lakeKind, coastKind, landform;
        readonly Pictures.Broad[] landKind;     // a land cell's kind; a water cell takes a neighbouring land cell's

        public Fields(ExportedWorld world)
        {
            size = world.Size;
            seed = (world.Data["seed"] is { } s ? (long)s : 0) ^ OwnSeed;
            sea = world.Data["sea_level"] is { } level ? (double)level : 0.45;
            water = world.Grid("water").Values;
            var heights = world.Grid("height").Values;
            int[] Optional(string name) => world.Data["grids"]?[name] != null ? world.Grid(name).Values : new int[size * size];
            lakeKind = Optional("lakes");
            coastKind = Optional("coasts");
            landform = Optional("landforms");
            isSea = Rounded(water.Select(w => w == 1 ? 1.0 : 0.0).ToArray());
            isLake = Rounded(water.Select(w => w == 2 ? 1.0 : 0.0).ToArray());
            height = heights.Select(h => h / 65535.0).ToArray();
            // For the light, the heights blurred twice with their neighbours, so slopes run smoothly across cells
            // instead of showing each cell's edge as a crease.
            gentle = Blurred(Blurred(height));
            var biomes = world.Grid("biomes").Values;
            var names = (world.Data["biomes"] as System.Text.Json.Nodes.JsonArray)?.Select(b => (string)b!).ToList() ?? new List<string>();
            landKind = new Pictures.Broad[size * size];
            var known = new bool[size * size];
            for (int i = 0; i < landKind.Length; i++)
                if (water[i] == 0 || water[i] == 3)
                {
                    landKind[i] = Pictures.BroadOf(biomes[i] > 0 && biomes[i] - 1 < names.Count ? names[biomes[i] - 1] : "");  // 0 none, else 1 + its place
                    known[i] = true;
                }
            // Water cells take the kind of land beside them (so land painted a little into a water cell along a curved
            // coast has a sensible colour); spread out a few cells from the shore.
            for (int round = 0; round < 3; round++)
            {
                var next = (bool[])known.Clone();
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        int i = y * size + x;
                        if (known[i])
                            continue;
                        foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                        {
                            int ax = x + dx, ay = y + dy;
                            if (ax < 0 || ay < 0 || ax >= size || ay >= size || !known[ay * size + ax])
                                continue;
                            landKind[i] = landKind[ay * size + ax];
                            next[i] = true;
                            break;
                        }
                    }
                known = next;
            }
            for (int i = 0; i < landKind.Length; i++)
                if (!known[i])
                    landKind[i] = Pictures.Broad.Open;
        }

        // A 1-or-0 grid half kept and half blurred with its neighbours (weights 4 in the middle, 2 beside, 1 at the
        // corners, of 16), so staircases of cells round off. A cell's own value still decides its middle: a 1 stays at
        // least 0.625 and a 0 at most 0.375, whatever its neighbours, so the coast's wiggle (at most 0.1) cannot cross
        // one half there.
        double[] Rounded(double[] cells)
        {
            var result = new double[cells.Length];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    double blur = 0;
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                            blur += cells[Math.Clamp(y + dy, 0, size - 1) * size + Math.Clamp(x + dx, 0, size - 1)]
                                    * (dx == 0 && dy == 0 ? 4 : dx == 0 || dy == 0 ? 2 : 1) / 16.0;
                    result[y * size + x] = 0.5 * cells[y * size + x] + 0.5 * blur;
                }
            return result;
        }

        // A grid blurred once with its neighbours (weights 4, 2 and 1 of 16).
        double[] Blurred(double[] cells)
        {
            var result = new double[cells.Length];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                            result[y * size + x] += cells[Math.Clamp(y + dy, 0, size - 1) * size + Math.Clamp(x + dx, 0, size - 1)]
                                                    * (dx == 0 && dy == 0 ? 4 : dx == 0 || dy == 0 ? 2 : 1) / 16.0;
            return result;
        }

        // A per-cell value at map point (u, v), smoothed between cell middles along curves (Catmull-Rom: through every
        // cell middle exactly, and round between them, so a coast of square cells becomes a curved one).
        double Smooth(double[] cells, double u, double v)
        {
            double fx = Math.Clamp(u - 0.5, 0, size - 1), fy = Math.Clamp(v - 0.5, 0, size - 1);
            int x1 = (int)fx, y1 = (int)fy;
            double tx = fx - x1, ty = fy - y1;
            double Cell(int x, int y) => cells[Math.Clamp(y, 0, size - 1) * size + Math.Clamp(x, 0, size - 1)];
            double Row(int y) => Curve(Cell(x1 - 1, y), Cell(x1, y), Cell(x1 + 1, y), Cell(x1 + 2, y), tx);
            return Curve(Row(y1 - 1), Row(y1), Row(y1 + 1), Row(y1 + 2), ty);
        }

        // The Catmull-Rom curve through b (t = 0) and c (t = 1), bent by its neighbours a and d.
        static double Curve(double a, double b, double c, double d, double t) =>
            b + 0.5 * t * (c - a + t * (2 * a - 5 * b + 4 * c - d + t * (3 * (b - c) + d - a)));

        // The same, straight between cell middles (bilinear): for the depth of the sea, where curves would overshoot.
        double Straight(double[] cells, double u, double v)
        {
            double fx = Math.Clamp(u - 0.5, 0, size - 1), fy = Math.Clamp(v - 0.5, 0, size - 1);
            int x0 = (int)fx, y0 = (int)fy, x1 = Math.Min(x0 + 1, size - 1), y1 = Math.Min(y0 + 1, size - 1);
            double tx = fx - x0, ty = fy - y0;
            double top = cells[y0 * size + x0] * (1 - tx) + cells[y0 * size + x1] * tx;
            double bottom = cells[y1 * size + x0] * (1 - tx) + cells[y1 * size + x1] * tx;
            return top * (1 - ty) + bottom * ty;
        }

        int CellAt(double u, double v) => Math.Clamp((int)Math.Floor(v), 0, size - 1) * size + Math.Clamp((int)Math.Floor(u), 0, size - 1);

        // The coast's wiggle: at most 0.1 either way, so a cell's middle never crosses one half (see Rounded).
        double Wiggle(double u, double v) => 0.14 * (Noise(u * 1.3, v * 1.3, 1, 2) - 0.5) + 0.06 * (Noise(u * 4.5, v * 4.5, 9, 2) - 0.5);

        /// <summary>1 for sea, 2 for a lake, 0 for land at map point (u, v).</summary>
        public int Water(double u, double v)
        {
            double wiggle = Wiggle(u, v);
            if (Smooth(isSea, u, v) + wiggle > 0.5)
                return 1;
            return Smooth(isLake, u, v) + wiggle > 0.5 ? 2 : 0;
        }

        /// <summary>The colour at map point (u, v) before light and rivers, and the height the light is worked out
        /// from (0 for water).</summary>
        public (double R, double G, double B, double Height) Colour(double u, double v)
        {
            double wiggle = Wiggle(u, v);
            double seaness = Smooth(isSea, u, v) + wiggle;
            double fine = Noise(u * 3.5, v * 3.5, 4, 2);            // small texture
            if (seaness > 0.5)
            {
                // Deeper sea darker; a lighter band near the shore, and a light line right at it.
                double depth = Math.Clamp((sea - Straight(height, u, v)) / 0.2, 0, 1);
                double t = Math.Clamp(0.55 * Step(0.5, 0.95, seaness) + 0.45 * depth, 0, 1);
                var c = Mix(Shallow, Deep, t);
                if (seaness < 0.54)
                    c = Mix(c, Foam, 0.5);
                var sc = Shade(c, 0.97 + 0.06 * fine);
                return (sc.R, sc.G, sc.B, 0.0);
            }
            double lakeness = Smooth(isLake, u, v) + wiggle;
            if (lakeness > 0.5)
            {
                int kind = lakeKind[CellAt(u, v)];
                var c = kind switch { 2 or 3 => SaltLake, 4 => SaltFlat, _ => FreshLake };
                if (lakeness < 0.54 && kind != 4)
                    c = Mix(c, Foam, 0.35);
                var lc = Shade(c, 0.97 + 0.06 * fine);
                return (lc.R, lc.G, lc.B, 0.0);
            }

            // Land: the kind of the cell under a point pushed about by noise, so kinds meet along frayed lines.
            double ju = u + 1.2 * (Noise(u * 1.2, v * 1.2, 2, 3) - 0.5) + 0.4 * (Noise(u * 5, v * 5, 10, 2) - 0.5);
            double jv = v + 1.2 * (Noise(u * 1.2, v * 1.2, 3, 3) - 0.5) + 0.4 * (Noise(u * 5, v * 5, 11, 2) - 0.5);
            int here = CellAt(u, v), under = CellAt(ju, jv);
            var kindHere = water[under] is 0 or 3 ? landKind[under] : landKind[here];
            double clump = Noise(u * 2.6, v * 2.6, 5, 3);
            var land = kindHere switch
            {
                Pictures.Broad.Forest => Shade(Forest, 0.72 + 0.5 * fine - (clump > 0.56 ? 0.12 : 0)),
                Pictures.Broad.Dry => Shade(Dry, 0.9 + 0.18 * fine),
                Pictures.Broad.Cold => Shade(Cold, 0.93 + 0.1 * fine),
                Pictures.Broad.Wet => Shade(Mix(Wet, FreshLake, fine > 0.78 ? 0.45 : 0), 0.9 + 0.2 * fine),
                _ => Shade(Open, 0.88 + 0.22 * fine),
            };
            // Badlands and canyons (the landforms grid): dry gullies, dark streaks.
            if (landform[here] is 1 or 2 or 5)
            {
                double gully = 1 - Math.Abs(2 * Noise(u * 5, v * 5, 6, 2) - 1);
                if (gully > 0.82)
                    land = Shade(land, 0.72);
            }

            // Height: above the sea as a share of the way to the highest peak, with ridges on high ground.
            double above = Math.Max(0, (Smooth(gentle, u, v) - sea) / (1 - sea));
            double ridge = 1 - Math.Abs(2 * Noise(u * 2.4, v * 2.4, 7, 3) - 1);
            double high = above + 0.14 * ridge * ridge * Step(0.2, 0.38, above);
            land = Mix(land, Shade(Rock, 0.85 + 0.3 * fine), Step(0.27, 0.4, high));
            land = Mix(land, Shade(Snow, 0.96 + 0.06 * fine), Step(0.5, 0.6, high));

            // The coast's edge on land: sand along beaches, dark rock along sea cliffs (the coasts grid).
            if (seaness > 0.4)
            {
                int coast = coastKind[here];
                if (coast == 1 || coast == 3)
                    land = Mix(land, Sand, 0.8);
                else if (coast == 2)
                    land = Mix(land, Cliff, 0.75);
            }
            return (land.R, land.G, land.B, 0.02 + high);
        }

        /// <summary>
        /// Draws the rivers into the picture, as lines between the middles of river cells that touch (across a side,
        /// or across a corner where no side joins them), and from a river's lowest cell to the middle of the lake or
        /// sea beside it; each line winds a little, and is wider where more river cells have joined above it.
        /// </summary>
        public void DrawRivers(byte[] bytes, int side, int scale)
        {
            bool River(int x, int y) => x >= 0 && y >= 0 && x < size && y < size && water[y * size + x] == 3;
            bool Open(int x, int y) => x >= 0 && y >= 0 && x < size && y < size && water[y * size + x] is 1 or 2;
            // Downhill, for the widths: each river cell's lowest river neighbour lower than itself (equal heights
            // counted by the cell's number, so the way down never runs in a circle).
            bool Lower(int j, int i) => height[j] < height[i] || (height[j] == height[i] && j < i);
            var down = new int[size * size];
            var joined = new int[size * size];
            var rivers = new List<int>();
            for (int i = 0; i < water.Length; i++)
            {
                down[i] = -1;
                if (water[i] != 3)
                    continue;
                rivers.Add(i);
                joined[i] = 1;
                int x = i % size, y = i / size;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int j = (y + dy) * size + x + dx;
                        if ((dx, dy) != (0, 0) && River(x + dx, y + dy) && Lower(j, i) && (down[i] < 0 || height[j] < height[down[i]]))
                            down[i] = j;
                    }
            }
            foreach (int i in rivers.OrderByDescending(i => height[i]).ThenByDescending(i => i))
                if (down[i] >= 0)
                    joined[down[i]] += joined[i];
            double Radius(int i) => Math.Max(1.0, Math.Clamp(0.55 + 0.45 * Math.Log2(joined[i]), 1.0, 3.2) * scale / 8.0);

            foreach (int i in rivers)
            {
                int x = i % size, y = i / size;
                // To the river cells beside it (each pair once: only those after it), across a corner only where
                // neither side cell is river (else the two sides already join them).
                foreach (var (dx, dy) in new[] { (1, 0), (0, 1), (1, 1), (-1, 1) })
                {
                    if (!River(x + dx, y + dy))
                        continue;
                    if (dx != 0 && dy != 0 && (River(x + dx, y) || River(x, y + dy)))
                        continue;
                    int j = (y + dy) * size + x + dx;
                    Piece(bytes, side, scale, i, j, Math.Max(Radius(i), Radius(j)));
                }
                // Its mouth: a river cell with no river lower beside it runs into the lake or sea beside it, if any
                // (across a side first).
                if (down[i] < 0)
                    foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (-1, 1), (1, -1), (-1, -1) })
                        if (Open(x + dx, y + dy))
                        {
                            Piece(bytes, side, scale, i, (y + dy) * size + x + dx, Radius(i));
                            break;
                        }
            }
        }

        // One stretch of river from cell i's middle to cell j's, in four short pieces bent sideways by noise; its ends
        // stay on the cell middles, so stretches join.
        void Piece(byte[] bytes, int side, int scale, int i, int j, double radius)
        {
            var from = ((i % size + 0.5) * scale, (i / size + 0.5) * scale);
            var to = ((j % size + 0.5) * scale, (j / size + 0.5) * scale);
            double ex = to.Item1 - from.Item1, ey = to.Item2 - from.Item2;
            double length = Math.Sqrt(ex * ex + ey * ey);
            double sx = -ey / length, sy = ex / length;                 // sideways
            var points = new List<(double X, double Y)>();
            for (int k = 0; k <= 4; k++)
            {
                double t = k / 4.0;
                double bend = 0.28 * scale * (Noise((from.Item1 + ex * t) / scale * 1.7, (from.Item2 + ey * t) / scale * 1.7, 8, 2) - 0.5)
                              * Math.Sin(Math.PI * t) * 2;
                points.Add((from.Item1 + ex * t + sx * bend, from.Item2 + ey * t + sy * bend));
            }
            for (int k = 0; k < 4; k++)
                Stroke(bytes, side, points[k], points[k + 1], radius);
        }

        // One straight piece of river, `radius` pixels either side, its edge softened over one pixel.
        static void Stroke(byte[] bytes, int side, (double X, double Y) a, (double X, double Y) b, double radius)
        {
            int x0 = Math.Max(0, (int)Math.Floor(Math.Min(a.X, b.X) - radius - 1)), x1 = Math.Min(side - 1, (int)Math.Ceiling(Math.Max(a.X, b.X) + radius + 1));
            int y0 = Math.Max(0, (int)Math.Floor(Math.Min(a.Y, b.Y) - radius - 1)), y1 = Math.Min(side - 1, (int)Math.Ceiling(Math.Max(a.Y, b.Y) + radius + 1));
            double dx = b.X - a.X, dy = b.Y - a.Y, lengthSquared = Math.Max(1e-9, dx * dx + dy * dy);
            for (int py = y0; py <= y1; py++)
                for (int px = x0; px <= x1; px++)
                {
                    double cx = px + 0.5, cy = py + 0.5;
                    double t = Math.Clamp(((cx - a.X) * dx + (cy - a.Y) * dy) / lengthSquared, 0, 1);
                    double ox = cx - (a.X + t * dx), oy = cy - (a.Y + t * dy);
                    double cover = Math.Clamp(radius + 0.5 - Math.Sqrt(ox * ox + oy * oy), 0, 1);
                    if (cover <= 0)
                        continue;
                    int at = (py * side + px) * 4;
                    bytes[at] = (byte)Math.Round(bytes[at] + (River.R - bytes[at]) * cover);
                    bytes[at + 1] = (byte)Math.Round(bytes[at + 1] + (River.G - bytes[at + 1]) * cover);
                    bytes[at + 2] = (byte)Math.Round(bytes[at + 2] + (River.B - bytes[at + 2]) * cover);
                }
        }

        // ---- Noise: the landscape's own, from its seed and the stable map coordinates --------------------------

        // A whole number from the seed, a layer number and a lattice point, mixed so neighbours look unrelated.
        ulong Hash(long layer, long x, long y)
        {
            ulong h = unchecked((ulong)seed * 0x9E3779B97F4A7C15UL) ^ unchecked((ulong)layer * 0xBF58476D1CE4E5B9UL);
            h ^= (ulong)x * 0x94D049BB133111EBUL;
            h = (h ^ (h >> 31)) * 0xD6E8FEB86659FD93UL;
            h ^= (ulong)y * 0x9E3779B97F4A7C15UL;
            h = (h ^ (h >> 29)) * 0xBF58476D1CE4E5B9UL;
            return h ^ (h >> 32);
        }

        double Lattice(long layer, long x, long y) => (Hash(layer, x, y) >> 11) * (1.0 / (1UL << 53));

        // Smooth value noise from 0 to 1, `octaves` layers each twice as fine and half as strong.
        double Noise(double u, double v, long layer, int octaves)
        {
            double total = 0, weight = 1, sum = 0, f = 1;
            for (int o = 0; o < octaves; o++)
            {
                double x = u * f, y = v * f;
                long ix = (long)Math.Floor(x), iy = (long)Math.Floor(y);
                double tx = x - ix, ty = y - iy;
                tx = tx * tx * (3 - 2 * tx);
                ty = ty * ty * (3 - 2 * ty);
                long l = layer * 16 + o;
                double a = Lattice(l, ix, iy), b = Lattice(l, ix + 1, iy), c = Lattice(l, ix, iy + 1), d = Lattice(l, ix + 1, iy + 1);
                total += weight * ((a * (1 - tx) + b * tx) * (1 - ty) + (c * (1 - tx) + d * tx) * ty);
                sum += weight;
                weight *= 0.5;
                f *= 2;
            }
            return total / sum;
        }
    }

    static double Step(double from, double to, double x)
    {
        double t = Math.Clamp((x - from) / (to - from), 0, 1);
        return t * t * (3 - 2 * t);
    }

    static (double R, double G, double B) Mix((double R, double G, double B) a, (double R, double G, double B) b, double t) =>
        (a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t);

    static (double R, double G, double B) Shade((double R, double G, double B) c, double by) => (c.R * by, c.G * by, c.B * by);
}
