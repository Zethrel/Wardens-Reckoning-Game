// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using Godot;
using WardensReckoning.Colony;

namespace WardensReckoning.UI;

/// <summary>
/// The ground as pictures (step 35, art batch 4, library Review 50 G1 to G5). Each surface has four tiles, chosen by a
/// tile hash; where surfaces meet, the higher-ranked one's edge pieces (GroundEdges) lie on the lower, one of two
/// variants per tile.
///
/// Drawing every tile and edge each frame would be thousands of pictures, so the ground is painted in blocks of 8 x 8
/// tiles: once, into one picture per block (Godot's Image, on the CPU), which is then drawn as a single texture. Blocks
/// are made as they come into view, a few a frame, and the oldest are dropped once too many are kept. The ground's
/// surfaces don't change once a map is made (a road is a piece on top), so a block only needs painting again when
/// another ground is shown, or when the water freezes or thaws (step 36: fresh water drawn as ice, art batch 5).
/// </summary>
public sealed class GroundArt
{
    /// <summary>Tiles a block is wide and tall.</summary>
    public const int Block = 8;

    // How much is kept, in compact blocks (256 x 256 pixels, 256 KB each; a fine block is 512 x 512 and counts as 4):
    // 256 is 64 MB. When more than that is on screen at once (a very large window), twice what was on screen in the
    // last frame is kept instead, so the blocks in view are never dropped and painted again every frame.
    const int Kept = 256;
    // How many blocks are painted in one frame at most, so moving the camera never stalls a frame.
    const int PaintedPerFrame = 6;

    const string Folder = "res://assets/batch-4/";
    // The ice (step 36, art batch 5): four tiles, like a surface's, drawn in place of fresh water while it is frozen.
    const string IceFolder = "res://assets/batch-5/";

    // The pictures, as Images (they are copied into blocks, not drawn one by one), by name and size.
    readonly Dictionary<(string Name, bool Fine), Image> pictures = new();

    // The painted blocks, by block and size, with the frame each was last drawn in (to drop the oldest).
    readonly Dictionary<(int Bx, int By, bool Fine), (ImageTexture Texture, long Used)> blocks = new();
    Ground? ground;
    bool freezing;
    long frame;
    int paintedThisFrame;
    // What the blocks drawn in this frame and the last weigh (compact 1, fine 4).
    int shownThisFrame, shownLastFrame;

    /// <summary>Pictures that could not be found, for a warning.</summary>
    public List<string> Missing { get; } = new();

    public GroundArt(IEnumerable<string> surfaces)
    {
        foreach (string surface in surfaces)
            foreach (bool fine in new[] { false, true })
            {
                var names = Enumerable.Range(1, 4).Select(i => surface + "_" + i)
                    .Concat(new[] { "n", "e", "s", "w", "ne", "se", "sw", "nw" }
                        .SelectMany(p => new[] { surface + "_edge_" + p, surface + "_edge_" + p + "_2" }));
                foreach (string name in names)
                {
                    string file = Folder + (fine ? "fine/" : "compact/") + name + ".png";
                    if (!Load(file, name, fine) && !name.Contains("_edge_"))
                        Missing.Add(file);              // a surface without edges (water, the road) is expected
                }
            }
        // Without its ice, frozen water is drawn as open water (DrawnAs), with a warning.
        foreach (bool fine in new[] { false, true })
            for (int i = 1; i <= 4; i++)
            {
                string file = IceFolder + (fine ? "fine/" : "compact/") + Ice.Drawn + "_" + i + ".png";
                if (!Load(file, Ice.Drawn + "_" + i, fine))
                    Missing.Add(file);
            }
    }

    // Loads one picture into `pictures`, as plain pixels (Rgba8) that can be copied; false if there is no such file.
    bool Load(string file, string name, bool fine)
    {
        if (!ResourceLoader.Exists(file) || GD.Load<Texture2D>(file)?.GetImage() is not Image image)
            return false;
        if (image.IsCompressed())
            image.Decompress();
        image.Convert(Image.Format.Rgba8);
        pictures[(name, fine)] = image;
        return true;
    }

    /// <summary>Whether a surface's four tiles are all there (else the ground stays flat colours: ColonyView).</summary>
    public bool Has(string surface) => Enumerable.Range(1, 4).All(i => pictures.ContainsKey((surface + "_" + i, false)) && pictures.ContainsKey((surface + "_" + i, true)));

    /// <summary>Begins a frame: blocks may be painted again, and a new ground, or water freezing or thawing
    /// (`freezingNow`: Work.Freezing), empties what was kept.</summary>
    public void NewFrame(Ground shown, bool freezingNow)
    {
        if (freezingNow != freezing)
        {
            blocks.Clear();
            freezing = freezingNow;
        }
        frame++;
        paintedThisFrame = 0;
        shownLastFrame = shownThisFrame;
        shownThisFrame = 0;
        if (!ReferenceEquals(shown, ground))
        {
            blocks.Clear();
            ground = shown;
        }
    }

    /// <summary>
    /// The texture of block (bx, by), painted now if it isn't kept and this frame may paint more; or null (draw it flat
    /// this frame, and ask for another frame).
    /// </summary>
    public ImageTexture? BlockAt(int bx, int by, bool fine)
    {
        if (blocks.TryGetValue((bx, by, fine), out var kept))
        {
            blocks[(bx, by, fine)] = (kept.Texture, frame);
            shownThisFrame += Weight(fine);
            return kept.Texture;
        }
        if (paintedThisFrame >= PaintedPerFrame || ground == null)
            return null;
        paintedThisFrame++;
        var texture = ImageTexture.CreateFromImage(Paint(ground, bx, by, fine));
        blocks[(bx, by, fine)] = (texture, frame);
        shownThisFrame += Weight(fine);
        DropOldest();
        return texture;
    }

    // What a tile of `surface` is drawn as: ice for fresh water while freezing (Ice.DrawnAs), if the ice is there.
    string DrawnAs(string surface) => Ice.DrawnAs(surface, freezing) is var drawn && Has(drawn) ? drawn : surface;

    static int Weight(bool fine) => fine ? 4 : 1;

    // Drops the blocks drawn longest ago until what is kept fits; never one drawn in this frame.
    void DropOldest()
    {
        int limit = Math.Max(Kept, 2 * Math.Max(shownThisFrame, shownLastFrame));
        int weight = blocks.Keys.Sum(k => Weight(k.Fine));
        if (weight <= limit)
            return;
        foreach (var (key, used) in blocks.Select(b => (b.Key, b.Value.Used)).Where(b => b.Used < frame).OrderBy(b => b.Used).ToList())
        {
            if (weight <= limit)
                break;
            blocks.Remove(key);
            weight -= Weight(key.Fine);
        }
    }

    // Paints one block: each tile's own picture, then its edges in their order (GroundEdges.At).
    Image Paint(Ground ground, int bx, int by, bool fine)
    {
        int px = fine ? 64 : 32;
        var image = Image.CreateEmpty(Block * px, Block * px, false, Image.Format.Rgba8);
        var whole = new Rect2I(0, 0, px, px);
        for (int ty = 0; ty < Block; ty++)
            for (int tx = 0; tx < Block; tx++)
            {
                int x = bx * Block + tx, y = by * Block + ty;
                if (!ground.Inside(x, y))
                    continue;
                var at = new Vector2I(tx * px, ty * px);
                string surface = DrawnAs(ground.SurfaceAt(x, y).Id);
                if (pictures.TryGetValue((surface + "_" + Variant(x, y, 0, 4), fine), out var tile))
                    image.BlitRect(tile, whole, at);
                string second = Variant(x, y, 7, 2) == 2 ? "_2" : "";
                foreach (var (over, piece) in GroundEdges.At(ground, x, y))
                    if (pictures.TryGetValue((over + "_edge_" + piece + second, fine), out var edge)
                        || pictures.TryGetValue((over + "_edge_" + piece, fine), out edge))
                        image.BlendRect(edge, whole, at);
            }
        return image;
    }

    /// <summary>
    /// One of `count` (1 to count) for tile (x, y): always the same for a tile, mixed across the map. A hash of the
    /// tile, not dice: drawing never changes the world. `salt` gives another, independent mix (the edges' variant is
    /// not the tile's).
    /// </summary>
    public static int Variant(int x, int y, uint salt, int count)
    {
        uint h = (uint)x * 73856093u ^ (uint)y * 19349663u ^ salt * 83492791u;
        h ^= h >> 13;
        h *= 0x5bd1e995u;
        h ^= h >> 15;
        return 1 + (int)(h % (uint)count);
    }
}
