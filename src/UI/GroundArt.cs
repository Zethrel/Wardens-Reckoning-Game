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
/// another ground is shown, when the water freezes or thaws (step 36: fresh water drawn as ice, art batch 5), or when
/// the land's look changes (step 37: the seasons, spreading over the first days of each, and snow in a cold winter;
/// GroundLook.Stamp says when).
///
/// The seasons (step 37, library Review 51 W3 to W5, W7): a land tile's pictures are recoloured by its surface's tint
/// for the season the tile shows (GroundSeasons, art batch 5 revision 2), edges by their own surface's tint; a tile
/// under snow is drawn as snow, whose edges then reach over every tile still free of it.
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
    // The pictures recoloured for a season, made the first time they are needed (step 37).
    readonly Dictionary<(string Name, bool Fine, int Season), Image> tinted = new();
    readonly GroundSeasons seasons;

    // The painted blocks, by block and size, with the frame each was last drawn in (to drop the oldest).
    readonly Dictionary<(int Bx, int By, bool Fine), (ImageTexture Texture, long Used)> blocks = new();
    Ground? ground;
    bool freezing;
    // The land's look (step 37): the day, whether the colony's biome is cold, its freezing months, and the stamp of
    // what the land shows today.
    Moment now;
    bool cold;
    IReadOnlySet<int> freezingMonths = new HashSet<int>();
    string stamp = "";
    long frame;
    int paintedThisFrame;
    // What the blocks drawn in this frame and the last weigh (compact 1, fine 4).
    int shownThisFrame, shownLastFrame;

    /// <summary>Pictures that could not be found, for a warning.</summary>
    public List<string> Missing { get; } = new();

    public GroundArt(IEnumerable<string> surfaces, GroundSeasons seasons)
    {
        this.seasons = seasons;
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

    /// <summary>Begins a frame: blocks may be painted again, and a new ground, water freezing or thawing
    /// (`freezingNow`: Work.Freezing) or the land's look changing (step 37: `today`, `coldBiome`, `freezing`) empties
    /// what was kept.</summary>
    public void NewFrame(Ground shown, bool freezingNow, Moment today, bool coldBiome, IReadOnlySet<int> freezing)
    {
        string look = GroundLook.Stamp(today, seasons.ChangeDays, coldBiome, freezing);
        if (freezingNow != this.freezing || look != stamp)
        {
            blocks.Clear();
            this.freezing = freezingNow;
            stamp = look;
        }
        now = today;
        cold = coldBiome;
        freezingMonths = freezing;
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

    // Snow lying on the land outranks every surface, so its edges reach over every tile still free of it.
    const int SnowRank = 1000;

    /// <summary>
    /// What tile (x, y) of `ground` is drawn as, its edge rank as drawn, and the season it shows: ice for fresh water
    /// while freezing (Ice.DrawnAs), snow for land under snow (GroundLook), else its own surface; each only if its
    /// pictures are there.
    /// </summary>
    (string Id, int? Rank, int Season) DrawnAt(Ground ground, int x, int y)
    {
        var surface = ground.SurfaceAt(x, y);
        if (surface.EdgeRank is 0)                                  // water: no seasons, frozen or not
            return (Ice.DrawnAs(surface.Id, freezing) is var water && Has(water) ? water : surface.Id, 0, 0);
        var (season, snow) = GroundLook.At(now, x, y, seasons.ChangeDays, cold, freezingMonths);
        if (snow && Has("snow"))
            return ("snow", SnowRank, season);
        if (surface.EdgeRank is not int rank)
            return (surface.Id, null, season);                      // the road: no edges
        // While a season spreads, a tile already in the new season is drawn as its own kind of that surface, a step
        // above the tiles still in the old one, so its edge reaches over them: the change spreads in ragged patches,
        // not square tiles. ("grass" in autumn is "grass#2"; every land rank is doubled to make room for the step.)
        return (surface.Id + "#" + season, rank * 2 + (season == now.Season ? 1 : 0), season);
    }

    // The surface a drawn id is a kind of: "grass#2" is grass.
    static string SurfaceOf(string drawn) => drawn.IndexOf('#') is int hash and >= 0 ? drawn[..hash] : drawn;

    // A picture recoloured for a season (step 37): the original when its surface has no tint then.
    Image? Picture(string name, string surface, bool fine, int season)
    {
        if (!pictures.TryGetValue((name, fine), out var original))
            return null;
        var tint = seasons.TintOf(surface, season);
        if (tint == GroundTint.None)
            return original;
        if (tinted.TryGetValue((name, fine, season), out var done))
            return done;
        // Every pixel's colour through the tint, its see-through part kept exactly (Rgba8: four bytes a pixel).
        byte[] data = original.GetData();
        for (int i = 0; i < data.Length; i += 4)
            (data[i], data[i + 1], data[i + 2]) = tint.Apply(data[i], data[i + 1], data[i + 2]);
        var image = Image.CreateFromData(original.GetWidth(), original.GetHeight(), false, Image.Format.Rgba8, data);
        tinted[(name, fine, season)] = image;
        return image;
    }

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

    // Paints one block: each tile's own picture, then its edges in their order (GroundEdges.At), each in the look of
    // the tile it belongs to.
    Image Paint(Ground ground, int bx, int by, bool fine)
    {
        int px = fine ? 64 : 32;
        var image = Image.CreateEmpty(Block * px, Block * px, false, Image.Format.Rgba8);
        var whole = new Rect2I(0, 0, px, px);
        // How the block's tiles and the ring around it are drawn, worked out once (edges ask about every neighbour).
        var drawn = new (string Id, int? Rank, int Season)[Block + 2, Block + 2];
        for (int ty = -1; ty <= Block; ty++)
            for (int tx = -1; tx <= Block; tx++)
                if (ground.Inside(bx * Block + tx, by * Block + ty))
                    drawn[tx + 1, ty + 1] = DrawnAt(ground, bx * Block + tx, by * Block + ty);
        (string Id, int? Rank) Look(int x, int y)
        {
            var d = drawn[x - bx * Block + 1, y - by * Block + 1];
            return (d.Id, d.Rank);
        }
        for (int ty = 0; ty < Block; ty++)
            for (int tx = 0; tx < Block; tx++)
            {
                int x = bx * Block + tx, y = by * Block + ty;
                if (!ground.Inside(x, y))
                    continue;
                var at = new Vector2I(tx * px, ty * px);
                var (kind, _, season) = drawn[tx + 1, ty + 1];
                string surface = SurfaceOf(kind);
                if (Picture(surface + "_" + Variant(x, y, 0, 4), surface, fine, season) is Image tile)
                    image.BlitRect(tile, whole, at);
                string second = Variant(x, y, 7, 2) == 2 ? "_2" : "";
                foreach (var (overKind, piece, dx, dy) in GroundEdges.At(ground.Width, ground.Height, x, y, Look))
                {
                    string over = SurfaceOf(overKind);
                    int from = drawn[tx + dx + 1, ty + dy + 1].Season;      // the season of the tile it reaches from
                    if ((Picture(over + "_edge_" + piece + second, over, fine, from)
                         ?? Picture(over + "_edge_" + piece, over, fine, from)) is Image edge)
                        image.BlendRect(edge, whole, at);
                }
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
