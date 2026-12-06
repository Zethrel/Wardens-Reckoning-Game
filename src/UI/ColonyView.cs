// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using System.Globalization;
using Godot;
using WardensReckoning.Colony;

namespace WardensReckoning.UI;

/// <summary>
/// The colony's local map, drawn (step 18a, library Review 38): one unit here is one tile (a metre), so the map is
/// as many units wide as it has tiles, and MapCamera zooms in on it as it does on the world map.
///
/// The ground is a picture of one pixel a tile, each surface its colour, a tree a dark green pixel and a rock a grey
/// one, painted once and stretched by the camera (crisp squares: TextureFilterEnum.Nearest), so a forest shows at
/// any zoom. Over it, in `_Draw`, everything else, as plain shapes:
///
/// - each surface also has a symbol (water ripples, rough ground's specks...), so no surface is told apart by colour
///   alone (FP-11); trees, rocks and the symbols are drawn only when zoomed in far enough to see them;
/// - trees (step 27a): from `TreePictures` screen pixels a tile up, the adopted v3 pictures
///   (`res://assets/vegetation/`, Vegetation Art Standard v1.1), about one in three a conifer by a fixed sum of the
///   tile's numbers (TreeArts.KindAt); further out, or if the pictures can't be loaded, a dark green triangle;
/// - walls, doors, floors and roads as squares; buildings under way as outlines with their progress;
/// - stores (stockpiles; the carts as their picture), the drinking place and bedrolls as shapes with a letter;
/// - the colonists (step A4): from `TreePictures` screen pixels a tile up, as Style I human figures (StyleIArt; a trial,
///   not adopted art), 1 × 1.5 tiles standing on their position, the build by their number (Appearance.StarterBuild),
///   all in the starter outfit, a collapsed one lying down and greyed; further out, or if the figures can't be
///   loaded, circles. Sorted with the trees by depth (step 27b): a tree's crown covers a colonist behind it;
///   the crowns in front of the picked colonist and of the one under the mouse fade, and with the bar's Trees button
///   on (or V held) every crown does (the Forest Visibility and Canopy Occlusion specification v1.3);
/// - over everything: the tile marks, the build ghost, and the colonists' rings, names and talk.
///
/// This class only draws: it reads the colony and never changes it (Shared Systems §19.1).
/// </summary>
public partial class ColonyView : Node2D
{
    // Each surface's colour, and the symbol drawn over it. A surface not in this table (new content) still gets a
    // colour made from its name, and no symbol.
    static readonly Dictionary<string, Color> Colours = new()
    {
        ["grass"] = new Color(0.44f, 0.60f, 0.31f),
        ["rough"] = new Color(0.53f, 0.50f, 0.38f),
        ["sand"] = new Color(0.86f, 0.79f, 0.56f),
        ["snow"] = new Color(0.93f, 0.95f, 0.97f),
        ["mud"] = new Color(0.40f, 0.31f, 0.21f),
        ["fresh_water"] = new Color(0.27f, 0.48f, 0.78f),
        ["salt_water"] = new Color(0.15f, 0.30f, 0.52f),
        ["ice"] = Color.Color8(0xA9, 0xC1, 0xC9),         // frozen fresh water (step 36, art batch 5's far-zoom colour)
        ["road"] = new Color(0.62f, 0.57f, 0.47f),
        ["ground"] = new Color(0.50f, 0.47f, 0.40f),
    };

    static readonly Color Ink = new(0.08f, 0.08f, 0.08f);
    static readonly Color Paper = new(0.97f, 0.96f, 0.92f);

    Func<Colony.Colony> colony;
    Sprite2D? groundPicture;

    /// <summary>From this many screen pixels a tile up, trees are drawn as pictures (step 27a). At 16 a picture is
    /// drawn at half its size; closer than that the triangles are clearer.</summary>
    public const float TreePictures = 16;

    // The tree pictures by kind ("deciduous", "conifer"), with what the manifest says about each; empty if they
    // couldn't be loaded (then trees are triangles at every zoom).
    readonly Dictionary<string, (TreeArt Art, Texture2D Picture)> treePictures = new();
    // The seasonal pictures (step 40, art batch 6, library Review 54) by kind and season ("autumn", "bare",
    // "bare_snow", "snow"), and the summer pictures recoloured for spring ("spring"), made when first needed.
    readonly Dictionary<(string Kind, string Season), Texture2D> seasonalTrees = new();
    // The colonists' figures (step A4), loaded in _Ready; in their own skin only.
    StyleIArt? figures;

    /// <summary>Whether the colonists were last drawn as figures (step A4), so a click on a figure's head picks them.</summary>
    public bool Figures { get; private set; }

    /// <summary>The tile picked in the inspector, outlined (or null).</summary>
    public (int X, int Y)? SelectedTile { get; set; }

    /// <summary>The colonist picked in the inspector, ringed (or null).</summary>
    public ColonistId? SelectedWorker { get; set; }

    /// <summary>The colonists selected for command (step 29a): one clicked, or those whose feet a dragged box took
    /// in; each marked with four corner brackets.</summary>
    public IReadOnlyCollection<ColonistId> Chosen { get; set; } = Array.Empty<ColonistId>();

    /// <summary>The box being dragged to select colonists (step 29a), in tiles, or null.</summary>
    public Rect2? DragBox { get; set; }

    /// <summary>Under the mouse (step 26d, UI plan UI-04): the colonist, or else the tile, lightly marked; null for
    /// nothing (the mouse is off the map, or a build tool is in hand).</summary>
    public ColonistId? HoverWorker { get; set; }
    public (int X, int Y)? HoverTile { get; set; }

    public ColonyView() : this(null!) { }

    // Where each colonist stood before the last tick (step 21b), by their number, and the colony that was: the
    // colonists are drawn on the way from there to where they are now, as far as the next tick is due, so that a
    // walk of a metre a second looks like walking, not a hop a second.
    readonly Dictionary<long, (double X, double Y)> before = new();
    Colony.Colony? beforeOf;

    /// <summary>How far the next tick is due, 0 to 1 (the pacer's), or 1 when paused: where colonists are drawn
    /// between where they stood and where they are.</summary>
    public double Due { get; set; } = 1;

    /// <summary>Real seconds the game has been running, not paused (step A5): the working figures' rock keeps time
    /// with it, so paused, they stand still.</summary>
    public double Moving { get; set; }

    /// <summary>Notes where everyone stands, just before a tick (the session calls it).</summary>
    public void Remember()
    {
        var now = colony();
        before.Clear();
        beforeOf = now;
        foreach (var w in now.Work?.Workers ?? Array.Empty<Worker>())
            before[w.Id.Value] = (w.X, w.Y);
    }

    /// <summary>
    /// The colonist drawn under map point (x, y) (step A4): as figures, by where they are drawn and in the order they
    /// are drawn (the frontmost wins), so a click picks what the player sees; as circles, the nearest within reach.
    /// </summary>
    public Worker? WorkerUnder(double x, double y)
    {
        var c = colony();
        if (!Figures)
            return Inspect.WorkerAt(c, x, y);
        var order = (c.Work?.Workers ?? Array.Empty<Worker>()).OrderBy(w => DrawnAt(w).Y).ToList();
        return Inspect.WorkerUnder(c, x, y, w => { var at = DrawnAt(w); return (at.X, at.Y); }, order);
    }

    /// <summary>Where a colonist is drawn now.</summary>
    Vector2 DrawnAt(Worker w)
    {
        if (beforeOf != colony() || !before.TryGetValue(w.Id.Value, out var from))
            return new Vector2((float)w.X, (float)w.Y);
        float t = (float)Math.Clamp(Due, 0, 1);
        return new Vector2((float)(from.X + (w.X - from.X) * t), (float)(from.Y + (w.Y - from.Y) * t));
    }

    /// <summary>`colony` gives the colony to draw each frame (a loaded save replaces the one being played).</summary>
    public ColonyView(Func<Colony.Colony> colony) => this.colony = colony;

    public override void _Ready()
    {
        // A node draws itself before its children, so the ground picture is told to go behind: under the shapes.
        groundPicture = new Sprite2D { Centered = false, TextureFilter = TextureFilterEnum.Nearest, ShowBehindParent = true };
        AddChild(groundPicture);
        PaintGround();
        // The tree pictures are pixel art: drawn with crisp pixels, not smoothed.
        TextureFilter = TextureFilterEnum.Nearest;
        LoadTreePictures();
        figures = new StyleIArt(new[] { Appearance.Reference });
        piles = new PileArt();
        // The ground's pictures (step 35): if any surface lacks its four tiles, the ground stays flat colours.
        if (colony().Content is Content content)
        {
            groundArt = new GroundArt(content.Surfaces.Keys, content.GroundSeasons);
            foreach (var name in groundArt.Missing)
                GD.PushWarning("Ground picture missing, the ground stays flat colours: " + name);
            groundCovered = content.Surfaces.Keys.All(groundArt.Has);
        }
        foreach (var name in piles.Missing)
            GD.PushWarning("Pile picture missing, drawn as a stand-in: " + name);
        foreach (var name in figures.Missing)
            GD.PushWarning("Style I picture missing, colonists stay circles: " + name);
    }

    /// <summary>
    /// Loads the tree pictures and their manifest (step 27a). The manifest is read with Godot's FileAccess, which
    /// finds `res://` files in the editor and, once the export settings include `*.json` files, in an exported game
    /// too. Anything missing is skipped, and the trees it would have drawn stay triangles.
    /// </summary>
    void LoadTreePictures()
    {
        const string folder = "res://assets/vegetation/";
        if (!Godot.FileAccess.FileExists(folder + "manifest.json"))
            return;
        foreach (var art in TreeArts.Read(Godot.FileAccess.GetFileAsString(folder + "manifest.json")))
            if (ResourceLoader.Exists(folder + art.File) && GD.Load<Texture2D>(folder + art.File) is Texture2D picture)
            {
                if (art.Season == null)
                    treePictures[art.Kind] = (art, picture);
                else
                    seasonalTrees[(art.Kind, art.Season)] = picture;
            }
    }

    /// <summary>
    /// The picture tree tile (x, y) shows now (step 40, library Review 54): its kind's picture for the season its tile
    /// shows (GroundLook, the same day the ground under it turns), the summer one recoloured in spring, or the summer
    /// one if a seasonal picture is missing. Every seasonal picture has the summer one's geometry (`art`).
    /// </summary>
    bool TreePicture(int x, int y, out TreeArt art, out Texture2D picture)
    {
        art = null!;
        picture = null!;
        string kind = TreeArts.KindAt(x, y);
        if (!treePictures.TryGetValue(kind, out var summer))
            return false;
        (art, picture) = summer;
        var c = colony();
        if (c.Content is not Content content)
            return true;
        var seasons = content.GroundSeasons;
        var (season, snow) = GroundLook.At(c.Now, x, y, seasons.ChangeDays, c.Work?.Cold ?? false, content.Water.FreezingMonths);
        if (TreeArts.SeasonPicture(kind, season, snow) is string key)
        {
            if (seasonalTrees.TryGetValue((kind, key), out var seasonal))
                picture = seasonal;
            return true;
        }
        var tint = seasons.TreeTintOf(kind, season);
        if (tint == GroundTint.None)
            return true;
        string name = WardensReckoning.Colony.Calendar.SeasonNames[season].ToLowerInvariant();
        if (!seasonalTrees.TryGetValue((kind, name), out var tinted))
        {
            // The summer picture's pixels through the tint, see-through kept (as the ground's: GroundArt.Picture).
            var image = summer.Picture.GetImage();
            if (image.IsCompressed())
                image.Decompress();
            image.Convert(Image.Format.Rgba8);
            byte[] data = image.GetData();
            for (int i = 0; i < data.Length; i += 4)
                (data[i], data[i + 1], data[i + 2]) = tint.Apply(data[i], data[i + 1], data[i + 2]);
            tinted = ImageTexture.CreateFromImage(Image.CreateFromData(image.GetWidth(), image.GetHeight(), false, Image.Format.Rgba8, data));
            seasonalTrees[(kind, name)] = tinted;
        }
        picture = tinted;
        return true;
    }

    // The ground as pictures (step 35), and whether every surface has them.
    GroundArt? groundArt;
    bool groundCovered;

    static readonly Color TreeColour = new(0.13f, 0.33f, 0.16f);
    static readonly Color RockColour = new(0.55f, 0.55f, 0.55f);

    // The ground the picture was painted from, how many obstacle changes it had then (step 28a), and whether its water
    // was frozen (step 36).
    (Ground? Ground, int Changes, bool Freezing, string Look) painted;

    // Whether the colony's water is frozen now (a cold biome, a freezing month): fresh water is then drawn as ice.
    bool Freezing => colony().Work?.Freezing ?? false;

    // What the land shows today (step 37): changes only in the first days of a season or a freezing spell.
    string LandLook => colony() is var c && c.Content != null
        ? GroundLook.Stamp(c.Now, c.Content.GroundSeasons.ChangeDays, c.Work?.Cold ?? false, c.Content.Water.FreezingMonths) : "";

    /// <summary>Paints the ground picture again (when another colony is loaded, or a tree is felled).</summary>
    public void PaintGround()
    {
        var ground = colony().Ground!;
        bool freezing = Freezing;
        painted = (ground, ground.ObstacleChanges, freezing, LandLook);
        var c = colony();
        var seasons = c.Content!.GroundSeasons;
        bool cold = c.Work?.Cold ?? false;
        var image = Image.CreateEmpty(ground.Width, ground.Height, false, Image.Format.Rgb8);
        for (int y = 0; y < ground.Height; y++)
            for (int x = 0; x < ground.Width; x++)
                image.SetPixel(x, y, ground.ObstacleAt(x, y) switch
                {
                    "tree" => TreeColour,
                    "rock" => RockColour,
                    _ => FlatColour(ground.SurfaceAt(x, y), x, y),
                });
        groundPicture!.Texture = ImageTexture.CreateFromImage(image);

        // A tile's flat colour (step 37): water as it is or ice; land under snow as snow; other land its colour
        // recoloured for the season it shows, as its pictures are.
        Color FlatColour(Surface surface, int x, int y)
        {
            if (surface.EdgeRank is 0)
                return ColourOf(Ice.DrawnAs(surface.Id, freezing));
            var (season, snow) = GroundLook.At(c.Now, x, y, seasons.ChangeDays, cold, c.Content.Water.FreezingMonths);
            if (snow)
                return ColourOf("snow");
            var colour = ColourOf(surface.Id);
            var (r, g, b) = seasons.TintOf(surface.Id, season).Apply((byte)colour.R8, (byte)colour.G8, (byte)colour.B8);
            return Color.Color8(r, g, b);
        }
    }

    /// <summary>The colour a surface is painted.</summary>
    public static Color ColourOf(string surface)
    {
        if (Colours.TryGetValue(surface, out var colour))
            return colour;
        // A made-up but steady colour for a surface this table does not know: the same name, the same colour.
        uint hash = 2166136261;
        foreach (char c in surface)
            hash = (hash ^ c) * 16777619;
        return Color.FromHsv(hash % 360 / 360f, 0.35f, 0.6f);
    }

    /// <summary>Called when the left mouse button goes down on the map, with the point in tiles.</summary>
    public event Action<Vector2>? Pressed;

    /// <summary>Called when the left mouse button comes up again (the end of a click or a drag).</summary>
    public event Action<Vector2>? Released;

    /// <summary>Called when the mouse moves over the map.</summary>
    public event Action<Vector2>? Moved;

    /// <summary>Called on a right click on the map (step 29a), with the point in tiles: the right button pressed and
    /// let go without dragging the map (a drag of the right button moves the camera, MapCamera).</summary>
    public event Action<Vector2>? RightClicked;

    // Where the right button went down, in screen pixels, or null.
    Vector2? rightDown;
    // How far (screen pixels) the mouse may move between press and release for it to count as a click.
    const float ClickSlack = 6;

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Left } button)
        {
            (button.Pressed ? Pressed : Released)?.Invoke(GetGlobalMousePosition());
            GetViewport().SetInputAsHandled();
        }
        else if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Right } right)
        {
            // Not marked handled: the camera also sees the right button (it drags the map with it).
            if (right.Pressed)
                rightDown = right.Position;
            else if (rightDown is Vector2 down && down.DistanceTo(right.Position) <= ClickSlack)
            {
                rightDown = null;
                RightClicked?.Invoke(GetGlobalMousePosition());
            }
            else
                rightDown = null;
        }
        else if (@event is InputEventMouseMotion motion)
        {
            // Once the right button has moved further than the slack, it is a drag of the camera, not a click, even
            // if it comes back to where it began.
            if (rightDown is Vector2 from && from.DistanceTo(motion.Position) > ClickSlack)
                rightDown = null;
            Moved?.Invoke(GetGlobalMousePosition());
        }
    }

    /// <summary>The colonists whose drawn feet are inside `box` (tiles), in the order of their numbers (step 29a).</summary>
    public List<ColonistId> WorkersIn(Rect2 box)
    {
        var c = colony();
        return Inspect.WorkersIn(c, box.Position.X, box.Position.Y, box.End.X, box.End.Y,
                                 w => { var at = DrawnAt(w); return (at.X, at.Y); });
    }

    /// <summary>
    /// What would be placed, shown before it is (step 18b): each tile with whether it may go there. A tile that may
    /// is outlined in white; one that may not is shaded and crossed out, so the two differ by shape, not colour only.
    /// </summary>
    public IReadOnlyList<(int X, int Y, bool Ok)> Ghost { get; set; } = Array.Empty<(int, int, bool)>();

    /// <summary>The build cursor's tile (the mouse's, or moved with the arrows), outlined; null when not building.</summary>
    public (int X, int Y)? Cursor { get; set; }

    public override void _Process(double delta)
    {
        // A tree felled (step 28a), another colony loaded, or the water freezing or thawing (step 36): the ground
        // picture is painted again.
        if (colony().Ground is Ground g && (g != painted.Ground || g.ObstacleChanges != painted.Changes || Freezing != painted.Freezing || LandLook != painted.Look))
            PaintGround();
        UpdateCanopy(delta);
        QueueRedraw();                      // the colonists move: draw again each frame
    }

    // ---- Canopy fading (step 27b; the adopted Forest Visibility and Canopy Occlusion specification v1.3) -----------

    // How far each crown has faded; a crown's number is its tile's, y × width + x.
    readonly Fader fader = new();
    // From the last frame drawn: whether trees were pictures, the colonists' radius, and the crowns on screen.
    bool lastPictures;
    float lastRadius = 0.38f;
    readonly List<int> crownsShown = new();

    /// <summary>
    /// Works out which crowns should fade and moves the fades on by `seconds` of real time (so the game's speed and
    /// pause don't change them, O5). The crowns in front of the picked colonist and of the one under the mouse fade
    /// whole (O2), together hiding no more of either than Settings.CanopyOpacity (B4; each crown's share, the smallest
    /// for a crown in front of both: Canopy.Goals). With the bar's Trees button on, or V held, every crown on screen
    /// goes to Settings.SeeThroughOpacity, but never above a looked-at colonist's share (B10). Only with tree pictures.
    /// </summary>
    void UpdateCanopy(double seconds)
    {
        fader.ReducedMotion = Settings.ReducedMotion;
        var goals = new Dictionary<int, double>();
        var c = colony();
        if (lastPictures && c.Ground is Ground ground && c.Work is Work work)
        {
            var targets = new List<Canopy.Target>();
            var near = new Dictionary<int, Canopy.Crown>();
            foreach (var id in new[] { SelectedWorker, HoverWorker }.Distinct())
                if (id != null && work.Workers.FirstOrDefault(w => w.Id == id) is Worker w)
                {
                    var at = DrawnAt(w);
                    // The colonist as drawn: a figure 1 × 1.5 tiles on their feet, or a circle.
                    targets.Add(new Canopy.Target(at.Y, Figures ? Inspect.FigureBox(at.X, at.Y, w.Collapsed != null)
                                                                : new Box(at.X - lastRadius, at.Y - lastRadius, 2 * lastRadius, 2 * lastRadius)));
                    // The trees that can be in front: from one column left to one right, from their row to 3 rows below
                    // (a crown reaches less than 3 tiles up from its foot and one tile to each side).
                    int fx = (int)Math.Floor(at.X), fy = (int)Math.Floor(at.Y);
                    for (int y = Math.Max(0, fy); y <= Math.Min(ground.Height - 1, fy + 3); y++)
                        for (int x = Math.Max(0, fx - 1); x <= Math.Min(ground.Width - 1, fx + 1); x++)
                            if (ground.ObstacleAt(x, y) == "tree" && treePictures.TryGetValue(TreeArts.KindAt(x, y), out var tree))
                                near[y * ground.Width + x] = new Canopy.Crown(y * ground.Width + x, y + 1, tree.Art.Crown(x + 0.5, y + 1));
                }
            goals = Canopy.Goals(targets, near.Values.ToList(), Settings.CanopyOpacity);
        }
        bool through = lastPictures && (Settings.SeeThroughTrees || Input.IsKeyPressed(Key.V));
        fader.Step(seconds, goals, through ? Settings.SeeThroughOpacity : null, through ? crownsShown : null);
    }

    /// <summary>For the benchmark (step 27b): how long the last `_Draw` took, in milliseconds, and how many tree
    /// pictures it drew.</summary>
    public double DrawMs { get; private set; }
    public int TreesDrawn => crownsShown.Count;

    public override void _Draw()
    {
        ulong start = Time.GetTicksUsec();
        DrawEverything();
        DrawMs = (Time.GetTicksUsec() - start) / 1000.0;
    }

    void DrawEverything()
    {
        upright.Clear();
        var c = colony();
        var ground = c.Ground!;
        // Only the tiles on screen are drawn: the camera's view, in map units.
        var view = GetViewport().GetCanvasTransform().AffineInverse() * GetViewportRect();
        int left = Math.Max(0, (int)Math.Floor(view.Position.X)), top = Math.Max(0, (int)Math.Floor(view.Position.Y));
        int right = Math.Min(ground.Width - 1, (int)Math.Ceiling(view.End.X)), bottom = Math.Min(ground.Height - 1, (int)Math.Ceiling(view.End.Y));
        // Screen pixels a tile. The camera's zoom can come out a hair under what was asked (15.99999 for 16), so it is
        // rounded to a thousandth before it is compared with the thresholds below (step 27c).
        float pixels = MathF.Round(GetViewport().GetCanvasTransform().Scale.X * 1000) / 1000;
        bool close = pixels >= 6;           // trees and rocks are worth drawing
        bool closer = pixels >= 14;         // and the surfaces' symbols
        bool pictures = pixels >= TreePictures && treePictures.Count > 0;   // trees as pictures (step 27a)
        var font = ThemeDB.FallbackFont;

        // A tree's picture reaches up to 3 tiles above its tile and half a tile to each side, so trees just below
        // and beside the view are drawn too, or their crowns would be cut off at the screen's edge.
        int treeLeft = pictures ? Math.Max(0, left - 1) : left, treeRight = pictures ? Math.Min(ground.Width - 1, right + 1) : right;
        int treeBottom = pictures ? Math.Min(ground.Height - 1, bottom + 3) : bottom;
        // Drawn in four passes (step 27b):
        // 1. what lies flat on the ground: each tile's ground (under a tree or rock, its surface's colour over its
        //    dark pixel in the ground picture), symbol and piece;
        // 2. the markers on the ground: buildings under way, gathering places, stores, bedrolls;
        // 3. what stands up, by depth: trees, rocks, colonists and the standing pieces, stores and workplaces gathered
        //    in passes 1 and 2 (step 39b), the one whose foot is higher on the screen first,
        //    so whoever is lower stands in front, and a crown covers a colonist behind it;
        // 4. over everything, so the leaves never hide them (O4): the tile marks, the build ghost and cursor, and the
        //    colonists' rings, names and talk.
        // 0. From the trees' zoom up, the ground as pictures (step 35, art batch 4), in blocks of 8 x 8 tiles over the
        //    flat ground picture. A block not painted yet stays flat this frame (a few are painted a frame).
        var painted = new HashSet<(int, int)>();
        if (pictures && groundArt != null && groundCovered)
        {
            groundArt.NewFrame(ground, Freezing, c.Now, c.Work?.Cold ?? false, c.Content!.Water.FreezingMonths);
            int b = GroundArt.Block;
            for (int by = Math.Max(0, (top - 1) / b); by <= Math.Min((ground.Height - 1) / b, (treeBottom + 1) / b); by++)
                for (int bx = Math.Max(0, (treeLeft - 1) / b); bx <= Math.Min((ground.Width - 1) / b, (treeRight + 1) / b); bx++)
                    if (groundArt.BlockAt(bx, by, pixels >= 48) is ImageTexture block)
                    {
                        DrawTextureRect(block, new Rect2(bx * b, by * b, b, b), false);
                        painted.Add((bx, by));
                    }
        }
        for (int y = top; y <= treeBottom; y++)
            for (int x = treeLeft; x <= treeRight; x++)
            {
                var at = new Vector2(x, y);
                bool inView = x >= left && x <= right && y <= bottom;
                bool pictured = painted.Contains((x / GroundArt.Block, y / GroundArt.Block));
                if (!pictured && close && ground.ObstacleAt(x, y) is string thing && thing is "tree" or "rock")
                    DrawRect(new Rect2(at, Vector2.One), ColourOf(ground.SurfaceAt(x, y).Id));
                if (!pictured && closer && inView)
                    DrawSymbol(Ice.DrawnAs(ground.SurfaceAt(x, y).Id, Freezing), at);
                if (inView && ground.PieceAt(x, y) is string piece)
                {
                    if (piece is "floor" or "road")
                        DrawPiece(piece, at);                           // flat: under everything
                    else
                        Upright(y + 1, () => DrawPiece(piece, at));     // standing (step 39b): by depth, in pass 3
                }
            }

        var work = c.Work!;
        // Buildings under way: an outline of their size, and how far along they are.
        foreach (var p in work.Projects.Where(p => !p.Felling))
        {
            var kind = work.KindOf(p);
            var box = new Rect2(p.X + 0.1f, p.Y + 0.1f, Math.Max(1, kind.Width) - 0.2f, Math.Max(1, kind.Height) - 0.2f);
            DrawRect(box, p.Removing ? new Color(0.85f, 0.3f, 0.2f) : new Color(1f, 0.85f, 0.2f), false, 0.08f);
            if (p.Paused)
                DrawLine(box.Position, box.End, Ink, 0.08f);       // a paused one is crossed through
        }
        // Gathering places (step 25d): the area softly filled and outlined in green.
        foreach (var gathering in work.Gatherings)
        {
            var area = new Rect2(gathering.Area.X, gathering.Area.Y, gathering.Area.Width, gathering.Area.Height);
            DrawRect(area, new Color(0.45f, 0.75f, 0.45f, 0.18f));
            DrawRect(area, new Color(0.3f, 0.6f, 0.3f), false, 0.1f);
        }
        // Meeting places (step 44b1): the area softly filled in brass and outlined in dark ink and brass, lighter than a
        // gathering place's green (told apart by lightness and by the inspector's words, not by colour alone).
        foreach (var meeting in work.MeetingPlaces)
        {
            var area = new Rect2(meeting.Area.X, meeting.Area.Y, meeting.Area.Width, meeting.Area.Height);
            DrawRect(area, new Color(Ledger.Brass, 0.22f));
            DrawRect(area, Ink, false, 0.14f);
            DrawRect(area, Ledger.Brass, false, 0.07f);
        }
        // Stores: a stockpile's area outlined, the carts and other stores as a box with their first letter.
        var springs = work.Springs.ToHashSet();
        // (A water barrel's or a wash basin's water is its piece: drawn with the pieces, not as a store.)
        // A stockpile (step 30a): its whole block outlined once; each of its tiles is a store of its own, drawn with
        // a stand-in pile when it holds something (the pile pictures come with step 30b).
        foreach (var pile in c.Stocks.Piles)
        {
            var area = pile.Area;
            DrawRect(new Rect2(area.X, area.Y, area.Width, area.Height), new Color(0.95f, 0.9f, 0.7f), false, 0.1f);
            foreach (var tile in pile.Tiles.Where(t => t.Goods.Count > 0))
                DrawPile(tile, new Vector2((float)tile.X, (float)tile.Y));
        }
        // A load put down loose (step 30a fix): a stand-in pile where it lies.
        foreach (var loose in c.Stocks.Inventories.Where(i => i.Loose && i.Goods.Count > 0))
            DrawPile(loose, new Vector2((float)loose.X, (float)loose.Y));
        // Stores (carts, water sources) and workplaces stand up (step 39b): drawn by depth in pass 3, on their tile's
        // bottom edge.
        foreach (var inventory in c.Stocks.Inventories.Where(i => i.Holder == Holder.Store && i.Capacity == null && i.Pile == null && !i.Loose))
            Upright((float)inventory.Y + 0.5f, () => DrawStore(inventory, springs, work, pixels, font));
        foreach (var site in work.Sites)
            Upright((float)site.Y + 0.5f, () => DrawSite(site, work, pixels, font));
        // Goods lying on the ground (step 28a): a felled tree's timber, or materials brought to a building, as a
        // stand-in pile until the pile pictures exist (Review 45).
        foreach (var lying in c.Stocks.Inventories.Where(i => i.Holder == Holder.Construction && i.Goods.Count > 0))
            DrawPile(lying, new Vector2((float)lying.X, (float)lying.Y));
        foreach (var bed in work.Bedrolls)
        {
            var middle = new Vector2((float)bed.X, (float)bed.Y);
            if (Batch2("bedroll", middle + new Vector2(0, 0.5f), pixels))
                continue;
            DrawRect(new Rect2(middle - new Vector2(0.3f, 0.42f), new Vector2(0.6f, 0.84f)), new Color(0.75f, 0.35f, 0.3f));
            DrawRect(new Rect2(middle - new Vector2(0.3f, 0.42f), new Vector2(0.6f, 0.84f)), Ink, false, 0.05f);
        }
        // 3. Trees, rocks and colonists by depth. A thing on row y has its foot at y + 1; a colonist's foot is where
        // they stand. Row by row, the colonists whose feet are above the row's feet are drawn first.
        float radius = Math.Max(0.38f, 5f / pixels);
        bool asFigures = pictures && figures is { Complete: true };      // colonists as figures (step A4)
        var standing = work.Workers.Select(w => (Worker: w, At: DrawnAt(w))).OrderBy(s => s.At.Y).ToList();
        int nextColonist = 0;
        var pieces = upright.OrderBy(u => u.Foot).ToList();     // OrderBy keeps equal feet in the order added
        int nextPiece = 0;
        crownsShown.Clear();
        for (int y = top; y <= treeBottom; y++)
        {
            for (; nextColonist < standing.Count && standing[nextColonist].At.Y < y + 1; nextColonist++)
                DrawColonistBody(standing[nextColonist].Worker, standing[nextColonist].At, radius, asFigures);
            for (; nextPiece < pieces.Count && pieces[nextPiece].Foot <= y + 1; nextPiece++)
                pieces[nextPiece].Draw();
            for (int x = treeLeft; x <= treeRight; x++)
                if (close && ground.ObstacleAt(x, y) is string thing && (pictures || (x >= left && x <= right && y <= bottom)))
                    DrawThing(thing, new Vector2(x, y), pictures);
        }
        for (; nextPiece < pieces.Count; nextPiece++)
            pieces[nextPiece].Draw();
        for (; nextColonist < standing.Count; nextColonist++)
            DrawColonistBody(standing[nextColonist].Worker, standing[nextColonist].At, radius, asFigures);
        upright.Clear();
        lastPictures = pictures;
        lastRadius = radius;
        Figures = asFigures;

        // 4. The tile under the mouse, faintly; the picked tile in brass with a dark edge, so it shows on any ground
        // (step 26d).
        if (HoverTile is var (hx, hy) && HoverTile != SelectedTile)
            DrawRect(new Rect2(hx + 0.04f, hy + 0.04f, 0.92f, 0.92f), new Color(1, 1, 1, 0.55f), false, 0.06f);
        if (SelectedTile is var (sx, sy))
        {
            DrawRect(new Rect2(sx - 0.04f, sy - 0.04f, 1.08f, 1.08f), Ink, false, 0.16f);
            DrawRect(new Rect2(sx, sy, 1, 1), Ledger.Brass, false, 0.1f);
        }
        foreach (var (gx, gy, ok) in Ghost)
        {
            var tile = new Rect2(gx + 0.08f, gy + 0.08f, 0.84f, 0.84f);
            if (ok)
            {
                DrawRect(tile, new Color(1, 1, 1, 0.25f));
                DrawRect(tile, Paper, false, 0.08f);
            }
            else
            {
                DrawRect(tile, new Color(0.8f, 0.1f, 0.1f, 0.35f));
                DrawLine(tile.Position, tile.End, Ink, 0.1f);
                DrawLine(new Vector2(tile.End.X, tile.Position.Y), new Vector2(tile.Position.X, tile.End.Y), Ink, 0.1f);
            }
        }
        // Trees marked for felling (step 28a): a red-brown notch on the trunk, over the leaves so it always shows; a
        // paused one is hollow.
        foreach (var p in work.Projects.Where(p => p.Felling && !p.Cancelled))
            DrawFellMark(new Vector2(p.X + 0.5f, p.Y + 0.75f), p.Paused, pixels);
        // A piece being taken down: its red outline again, over the piece, which now stands in pass 3 (step 39b).
        foreach (var p in work.Projects.Where(p => p.Removing && !p.Felling && !p.Cancelled))
        {
            var kind = work.KindOf(p);
            var box = new Rect2(p.X + 0.1f, p.Y + 0.1f, Math.Max(1, kind.Width) - 0.2f, Math.Max(1, kind.Height) - 0.2f);
            DrawRect(box, new Color(0.85f, 0.3f, 0.2f), false, 0.08f);
            if (p.Paused)
                DrawLine(box.Position, box.End, Ink, 0.08f);
        }
        // Progress (step 32, library Review 49 P1), over the leaves too: a bar under whatever someone is working now
        // (a building, a taking down or a felling, below its tiles; a grinding or a sawing, below its workplace), so
        // it never crosses the worker standing at it; gone once nobody works it.
        foreach (var p in work.Projects.Where(p => !p.Cancelled && !p.Paused))
            if (work.Progress(p.Id) is (var share, true) && work.KindOf(p) is var size)
                DrawProgress(new Vector2(p.X + Math.Max(1, size.Width) / 2f, p.Y + Math.Max(1, size.Height)), share, pixels);
        foreach (var site in work.Sites)
            if (work.Progress(site) is (var done, true))
                DrawProgress(new Vector2((float)site.X, (float)site.Y + 0.5f), done, pixels);
        if (Cursor is var (kx, ky))
        {
            DrawRect(new Rect2(kx - 0.05f, ky - 0.05f, 1.1f, 1.1f), Ink, false, 0.14f);
            DrawRect(new Rect2(kx + 0.05f, ky + 0.05f, 0.9f, 0.9f), Paper, false, 0.06f);
        }
        // The colonists' rings and names, over the leaves: a ring when picked (brass with a dark edge, step 26d) or
        // under the mouse (faint), and the name above, on the lowest line not taken by a name of a colonist standing
        // within a name's width, so names side by side (or of colonists on one spot) do not overlap.
        // A colonist under command takes two lines: their name, and the pennant above it (step 29a).
        var drawn = new List<(Vector2 At, int Level)>();
        var lines = new List<(Vector2 At, int Line)>();
        foreach (var w in work.Workers)
        {
            var at = DrawnAt(w);
            int span = w.CommandSince != null ? 2 : 1;
            // The lowest line (or two) no name nearby is on already.
            var taken = lines.Where(d => Math.Abs(d.At.X - at.X) * pixels < 70 && Math.Abs(d.At.Y - at.Y) * pixels < 20)
                             .Select(d => d.Line).ToHashSet();
            int level = 0;
            while (Enumerable.Range(level, span).Any(taken.Contains))
                level++;
            drawn.Add((at, level));
            for (int l = level; l < level + span; l++)
                lines.Add((at, l));
            var middle = at;
            // As a figure, the ring lies flat round the feet and the name goes above the head.
            if (asFigures)
                DrawSetTransform(at, 0, new Vector2(1, 0.5f));
            var ringAt = asFigures ? Vector2.Zero : middle;
            float ring = asFigures ? 0.42f : radius;
            if (SelectedWorker == w.Id)
            {
                DrawArc(ringAt, ring * 1.65f, 0, Mathf.Tau, 28, Ink, radius * 0.42f);
                DrawArc(ringAt, ring * 1.65f, 0, Mathf.Tau, 28, Ledger.Brass, radius * 0.26f);
            }
            else if (HoverWorker == w.Id)
                DrawArc(ringAt, ring * 1.5f, 0, Mathf.Tau, 24, new Color(1, 1, 1, 0.6f), radius * 0.15f);
            if (asFigures)
                DrawSetTransform(Vector2.Zero, 0, Vector2.One);
            var nameAt = middle - new Vector2(0, NameHeight(asFigures, w.Collapsed != null, radius) + level * 19f / pixels);
            DrawName(font, w.Name, nameAt, pixels, w.CommandSince != null);
            if (w.CommandSince != null)
                DrawPennant(nameAt - new Vector2(0, 22f / pixels), pixels, 1);    // over the head, above the name
            // Selected for command (step 29a): four corner brackets round the figure (or the circle).
            if (Chosen.Contains(w.Id))
                DrawBrackets(asFigures ? Inspect.FigureBox(at.X, at.Y, w.Collapsed != null)
                                       : new Box(at.X - radius, at.Y - radius, 2 * radius, 2 * radius), pixels);
        }
        // The box being dragged to select colonists (step 29a): see-through, with an edge.
        if (DragBox is Rect2 drag)
        {
            DrawRect(drag, new Color(0.75f, 0.9f, 0.95f, 0.18f));
            DrawRect(drag, new Color(0.85f, 0.95f, 1f, 0.9f), false, 2f / pixels);
        }
        // Talk (step 25b): over whoever's turn it is in a talk, a bubble with what it is about, above their name.
        foreach (var talk in work.Talks)
            if (work.Bubble(talk) is var (speaker, words) && work.Workers.FirstOrDefault(x => x.Id == speaker) is Worker who)
            {
                var at = DrawnAt(who);
                int level = drawn.FirstOrDefault(d => d.At == at).Level;
                DrawBubble(font, words, at - new Vector2(0, NameHeight(Figures, who.Collapsed != null, radius) + (level + (who.CommandSince != null ? 2 : 1)) * 19f / pixels + 6f / pixels), pixels);
            }
    }

    static readonly Color Bark = new(0.42f, 0.28f, 0.16f);
    static readonly Color Heartwood = new(0.80f, 0.64f, 0.42f);
    static readonly Color Plank = new(0.82f, 0.68f, 0.46f);
    static readonly Color Sack = new(0.72f, 0.64f, 0.48f);

    // The pile pictures (step 30b).
    PileArt piles = null!;

    // A pile of goods lying on the ground: the goods with the most units, as their picture for how full a stockpile
    // tile of them would be (step 30b), standing on the middle of the tile's bottom edge, the fine one from 48 screen
    // pixels a tile; for a good without pictures, a stand-in (step 28a): logs for timber, planks for lumber, a sack for
    // anything else, more logs or planks for more units (one, two or three).
    void DrawPile(Inventory lying, Vector2 middle)
    {
        var (good, count) = lying.Goods.OrderByDescending(g => g.Value).ThenBy(g => g.Key, StringComparer.Ordinal).First();
        var content = colony().Content!;
        float pixels = GetViewport().GetCanvasTransform().Scale.X;
        if (piles.Of(good, content.PileTier(good, count), content.PileTiers.Count, pixels >= 48) is var (picture, size))
        {
            var foot = new Vector2(middle.X, MathF.Floor(middle.Y) + 1);
            DrawTextureRect(picture, new Rect2(foot - new Vector2(size.X / 2, size.Y), size), false);
            return;
        }
        int shown = count >= 4 ? 3 : count >= 2 ? 2 : 1;
        if (good == "timber")
        {
            // Logs side on, the lowest first: two on the ground, the third on top of them.
            var spots = new[] { new Vector2(-0.18f, 0.22f), new Vector2(0.18f, 0.22f), new Vector2(0, 0.02f) };
            for (int i = 0; i < shown; i++)
            {
                var at = middle + spots[i];
                var log = new Rect2(at - new Vector2(0.17f, 0.09f), new Vector2(0.34f, 0.18f));
                DrawRect(log, Bark);
                DrawRect(log, Ink, false, 0.04f);
                DrawCircle(at + new Vector2(0.17f, 0), 0.09f, Heartwood);     // the cut end
                DrawArc(at + new Vector2(0.17f, 0), 0.09f, 0, Mathf.Tau, 12, Ink, 0.03f);
            }
            return;
        }
        if (good == "lumber")
        {
            for (int i = 0; i < shown; i++)
            {
                var plank = new Rect2(middle + new Vector2(-0.36f, 0.24f - i * 0.13f), new Vector2(0.72f, 0.11f));
                DrawRect(plank, Plank);
                DrawRect(plank, Ink, false, 0.03f);
            }
            return;
        }
        var bag = new Rect2(middle - new Vector2(0.2f, 0.1f), new Vector2(0.4f, 0.4f));
        DrawRect(bag, Sack);
        DrawRect(bag, Ink, false, 0.04f);
    }

    // A sawhorse (step 28b), side on: a beam on two pairs of splayed legs.
    void DrawSawhorse(Vector2 middle)
    {
        var legs = new[] { (-0.3f, -0.42f), (-0.3f, -0.12f), (0.3f, 0.12f), (0.3f, 0.42f) };
        foreach (var (top, foot) in legs)
            DrawLine(middle + new Vector2(top, -0.1f), middle + new Vector2(foot, 0.38f), Bark, 0.07f);
        var beam = new Rect2(middle + new Vector2(-0.42f, -0.2f), new Vector2(0.84f, 0.13f));
        DrawRect(beam, Plank);
        DrawRect(beam, Ink, false, 0.04f);
    }

    // A tree marked for felling (step 28a): a notch, as an axe cuts it, at least 8 screen pixels wide; hollow when
    // paused.
    void DrawFellMark(Vector2 at, bool paused, float pixels)
    {
        float size = Math.Max(0.32f, 8f / pixels);
        var notch = new[] { at + new Vector2(-size, -size * 0.5f), at + new Vector2(size * 0.2f, 0), at + new Vector2(-size, size * 0.5f) };
        if (!paused)
            DrawColoredPolygon(notch, new Color(0.78f, 0.25f, 0.12f));
        DrawPolyline(notch.Append(notch[0]).ToArray(), paused ? new Color(0.78f, 0.25f, 0.12f) : Ink, size * 0.18f);
    }

    // How far above a colonist's feet their name sits: over a figure's head (standing, or lying), or over a circle.
    static float NameHeight(bool asFigures, bool lying, float radius) => asFigures ? (lying ? 0.95f : 1.62f) : radius * 1.6f;

    // A colonist's body (step A4): a Style I figure standing on their feet, 1 × 1.5 tiles; collapsed, the same figure
    // lying on its side across their tile and greyed. Zoomed out (or without the figures), a circle with an outline,
    // grey while collapsed, at least 5 screen pixels across so they show. Drawn by depth among the trees (step 27b);
    // their rings and names come later, on top.
    // Each figure's motion so far (step A5): where it was drawn last frame, how far it has walked, which way it faces;
    // for the colony it was worked out for (a loaded colony starts afresh: its colonists may have the same numbers).
    readonly Dictionary<long, (Vector2 Last, double Travelled, bool Left, bool Away)> motion = new();
    Colony.Colony? motionOf;

    /// <summary>Whether the game is paused (step A5): paused, figures hold their pose.</summary>
    public bool Paused { get; set; }

    void DrawColonistBody(Worker w, Vector2 at, float radius, bool asFigure)
    {
        if (asFigure && figures != null)
        {
            string build = Appearance.StarterBuild(w.Id);
            if (w.Collapsed == null)
            {
                // Motion in code (step A5, Motion.cs): a bob walking, mirrored walking left, a rock working. Whether
                // they walk, and which way, comes from the simulation (where they are heading), so it doesn't depend
                // on how often the screen is drawn; the bob counts the distance drawn, so it keeps time with the feet.
                if (motionOf != colony())
                {
                    motion.Clear();
                    motionOf = colony();
                }
                var (last, travelled, left, away) = motion.TryGetValue(w.Id.Value, out var m) ? m : (at, 0.0, false, false);
                float step = (at - last).Length();
                // Paused, the pose holds; a jump (seen again after a while, or put somewhere) is no walk.
                if (!Paused && step <= Motion.Jump)
                    travelled += step;
                bool walking = w.Heading != null;
                if (w.Heading is var (hx, hy, _))
                {
                    left = Motion.FacesLeft(hx - w.X, left);
                    away = Motion.FacesAway(hx - w.X, hy - w.Y, away);     // step A6: the back, heading north
                }
                motion[w.Id.Value] = (at, travelled, left, away);
                var work = colony().Work!;
                bool working = !walking && (w.Job is TaskId t && work.JobOf(t)?.Step == Step.Working
                                            || w.Personal is { Left: not null, Kind: not PersonalKind.Sleep });
                float lift = walking ? (float)Motion.Bob(travelled) : 0;
                float sway = working ? (float)Motion.Rock(Moving) : 0;
                DrawSetTransform(at + new Vector2(sway, -lift), 0, new Vector2(left ? -1 : 1, 1));
                figures.Draw(this, build, StyleIArt.Starter, new Rect2(-0.5f, -1.5f, 1, 1.5f), back: away);
                DrawSetTransform(Vector2.Zero, 0, Vector2.One);
            }
            else
            {
                // Turned a quarter to lie head to the left, its middle a quarter tile above the feet.
                DrawSetTransform(at + new Vector2(0, -0.25f), -Mathf.Pi / 2, Vector2.One);
                figures.Draw(this, build, StyleIArt.Starter, new Rect2(-0.5f, -0.75f, 1, 1.5f), 0, new Color(0.62f, 0.62f, 0.62f));
                DrawSetTransform(Vector2.Zero, 0, Vector2.One);
            }
            return;
        }
        DrawCircle(at, radius, w.Collapsed != null ? new Color(0.6f, 0.6f, 0.6f) : new Color(0.95f, 0.85f, 0.65f));
        DrawArc(at, radius, 0, Mathf.Tau, 20, Ink, radius * 0.18f);
    }

    /// <summary>A chat bubble (step 25b): the words on paper with an ink edge and a little tail pointing down to the
    /// speaker, the same size on screen at any zoom.</summary>
    void DrawBubble(Font font, string text, Vector2 above, float pixels)
    {
        int size = 13;
        float scale = 1f / pixels;
        DrawSetTransform(above, 0, new Vector2(scale, scale));
        var width = font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;
        var box = new Rect2(-width / 2 - 6, -size - 5, width + 12, size + 11);
        DrawRect(box, Paper);
        DrawRect(box, Ink, false, 1.5f);
        DrawColoredPolygon(new[] { new Vector2(-5, box.End.Y), new Vector2(5, box.End.Y), new Vector2(0, box.End.Y + 7) }, Paper);
        DrawPolyline(new[] { new Vector2(-5, box.End.Y), new Vector2(0, box.End.Y + 7), new Vector2(5, box.End.Y) }, Ink, 1.5f);
        DrawString(font, new Vector2(-width / 2, 0), text, HorizontalAlignment.Left, -1, size, Ink);
        DrawSetTransform(Vector2.Zero, 0, Vector2.One);
    }

    // A small symbol for each surface that has one: what tells it apart besides its colour.
    void DrawSymbol(string surface, Vector2 at)
    {
        var shade = new Color(0, 0, 0, 0.28f);
        switch (surface)
        {
            case "fresh_water":
            case "salt_water":
                var light = new Color(1, 1, 1, 0.45f);
                DrawPolyline(new[] { at + new Vector2(0.15f, 0.4f), at + new Vector2(0.35f, 0.3f), at + new Vector2(0.55f, 0.4f), at + new Vector2(0.75f, 0.3f) }, light, 0.05f);
                if (surface == "salt_water")
                    DrawRect(new Rect2(at + new Vector2(0.44f, 0.64f), new Vector2(0.12f, 0.12f)), light);   // a square speck (step 27c)
                break;
            // Specks are small squares, not circles (step 27c): a circle is many points to work out, and a view of rough
            // ground at 16 px a tile has thousands of specks, which took most of the frame.
            case "rough":
                DrawRect(new Rect2(at + new Vector2(0.25f, 0.30f), new Vector2(0.1f, 0.1f)), shade);
                DrawRect(new Rect2(at + new Vector2(0.60f, 0.55f), new Vector2(0.1f, 0.1f)), shade);
                break;
            case "sand":
                DrawRect(new Rect2(at + new Vector2(0.465f, 0.465f), new Vector2(0.07f, 0.07f)), shade);
                break;
            case "mud":
                DrawLine(at + new Vector2(0.25f, 0.55f), at + new Vector2(0.75f, 0.55f), shade, 0.06f);
                break;
            case "snow":
                DrawLine(at + new Vector2(0.4f, 0.5f), at + new Vector2(0.6f, 0.5f), shade, 0.04f);
                DrawLine(at + new Vector2(0.5f, 0.4f), at + new Vector2(0.5f, 0.6f), shade, 0.04f);
                break;
        }
    }

    // A tree: its picture (`pictures`, step 27a), its foot on the middle of the tile's bottom edge, or else a dark
    // green triangle; a rock: its picture (art batch 1), or else a grey round stone with an outline; anything else: a
    // cross. The ground's colour under
    // trees and rocks is painted before (in _Draw), over their dark pixel in the ground picture.
    void DrawThing(string thing, Vector2 at, bool pictures)
    {
        switch (thing)
        {
            case "tree" when pictures && TreePicture((int)at.X, (int)at.Y, out var art, out var picture):
                // The crown (the rows above the crown line) at its fade now (step 27b), then the trunk, always solid.
                // The picture is the season's (step 40).
                var box = art.Picture(at.X + 0.5, at.Y + 1);
                int crown = (int)at.Y * colony().Ground!.Width + (int)at.X;
                crownsShown.Add(crown);
                float split = art.CrownLine / 32f;
                DrawTextureRectRegion(picture, new Rect2((float)box.X, (float)box.Y, (float)box.Width, split),
                                      new Rect2(0, 0, art.Width, art.CrownLine), new Color(1, 1, 1, (float)fader.OpacityOf(crown)));
                DrawTextureRectRegion(picture, new Rect2((float)box.X, (float)box.Y + split, (float)box.Width, (float)box.Height - split),
                                      new Rect2(0, art.CrownLine, art.Width, art.Height - art.CrownLine));
                break;
            case "tree":
                DrawColoredPolygon(new[] { at + new Vector2(0.5f, 0.08f), at + new Vector2(0.9f, 0.85f), at + new Vector2(0.1f, 0.85f) }, TreeColour);
                DrawPolyline(new[] { at + new Vector2(0.5f, 0.08f), at + new Vector2(0.9f, 0.85f), at + new Vector2(0.1f, 0.85f), at + new Vector2(0.5f, 0.08f) }, Ink, 0.05f);
                break;
            case "rock" when pictures && piles.OfBatch1(RockOn((int)at.X, (int)at.Y), GetViewport().GetCanvasTransform().Scale.X >= 48)
                              is var (stone, size):
                // A rock (art batch 1): one of four, by its tile, standing on the middle of the tile's bottom edge.
                DrawTextureRect(stone, new Rect2(new Vector2(at.X + 0.5f - size.X / 2, at.Y + 1 - size.Y), size), false);
                break;
            case "rock":
                DrawCircle(at + new Vector2(0.5f, 0.55f), 0.36f, RockColour);
                DrawArc(at + new Vector2(0.5f, 0.55f), 0.36f, 0, Mathf.Tau, 16, Ink, 0.05f);
                break;
            default:
                DrawLine(at + new Vector2(0.2f, 0.2f), at + new Vector2(0.8f, 0.8f), Ink, 0.08f);
                DrawLine(at + new Vector2(0.8f, 0.2f), at + new Vector2(0.2f, 0.8f), Ink, 0.08f);
                break;
        }
    }

    // Things that stand up, gathered in passes 1 and 2 and drawn by depth in pass 3 (step 39b): the screen row their
    // foot is on (map units), and how to draw them. Walls, doors, wells, basins, barrels, crates, carts, water
    // sources and workplaces: before, they were drawn under the trees, rocks and colonists, so a rock behind a wall
    // was drawn over the wall's top (the maintainer, 4 Dec 2026).
    readonly List<(float Foot, Action Draw)> upright = new();

    void Upright(float foot, Action draw) => upright.Add((foot, draw));

    // A store: a water source, the founders' cart, or another store as a box with its first letter.
    void DrawStore(Inventory inventory, HashSet<InventoryId> springs, Work work, float pixels, Font font)
    {
        var middle = new Vector2((float)inventory.X, (float)inventory.Y);
        if (springs.Contains(inventory.Id) && SourcePicture(inventory, work, pixels >= 48))
        {
        }
        else if (springs.Contains(inventory.Id))
        {
            // A water source without its picture: a blue round marked W; frozen, a pale one marked I (ice).
            bool frozen = work.SourceOf(inventory.Id).Frozen;
            DrawCircle(middle, 0.42f, frozen ? new Color(0.88f, 0.94f, 1f) : new Color(0.55f, 0.8f, 1f));
            DrawArc(middle, 0.42f, 0, Mathf.Tau, 20, Ink, 0.06f);
            Letter(font, frozen ? "I" : "W", middle, pixels);
        }
        else if (inventory.Covered && piles.OfCart("covered", pixels >= 48) is var (cart, size))
        {
            // The founders' carts (approved art, 3 Dec 2026): the covered cart, 2.5 tiles wide with its pole,
            // standing on the middle of the bottom edge of the carts' tile.
            DrawTextureRect(cart, new Rect2(middle + new Vector2(-size.X / 2, 0.5f - size.Y), size), false);
        }
        else
        {
            DrawRect(new Rect2(middle - new Vector2(0.45f, 0.35f), new Vector2(0.9f, 0.7f)), new Color(0.6f, 0.42f, 0.25f));
            DrawRect(new Rect2(middle - new Vector2(0.45f, 0.35f), new Vector2(0.9f, 0.7f)), Ink, false, 0.06f);
            Letter(font, Initial(inventory.Name), middle, pixels);
        }
    }

    // A workplace (step 28b): its picture (art batch 2); without it, a sawhorse as two crossed legs under a beam, any
    // other as a box with its first letter.
    void DrawSite(Site site, Work work, float pixels, Font font)
    {
        var middle = new Vector2((float)site.X, (float)site.Y);
        // Its picture (art batch 2), idle or working (a job at it under way), standing on its tile's bottom edge.
        bool working = work.Jobs.Any(j => j.Site == site.Id && j.Step == Step.Working);
        if (Batch2(site.Workshop + (working ? "_working" : ""), middle + new Vector2(0, 0.5f), pixels))
        {
        }
        else if (site.Workshop == "sawhorse")
            DrawSawhorse(middle);
        else
        {
            var box = new Rect2(middle - new Vector2(0.4f, 0.4f), new Vector2(0.8f, 0.8f));
            DrawRect(box, new Color(0.55f, 0.5f, 0.42f));
            DrawRect(box, Ink, false, 0.06f);
            Letter(font, Initial(colony().Content!.Workshops[site.Workshop].Name), middle, pixels);
        }
    }

    // A progress bar (step 32, library Review 49 P1): the share done, just under a bottom edge whose middle is `under`
    // (map units), 32 by 5 screen pixels at every zoom: a dark frame, the done part in brass.
    void DrawProgress(Vector2 under, double share, float pixels)
    {
        var size = new Vector2(32, 5) / pixels;
        var box = new Rect2(under + new Vector2(-size.X / 2, 3 / pixels), size);
        DrawRect(box, new Color(0.1f, 0.08f, 0.06f, 0.85f));
        float inset = 1 / pixels;
        DrawRect(new Rect2(box.Position + new Vector2(inset, inset), new Vector2((size.X - 2 * inset) * (float)share, size.Y - 2 * inset)),
                 new Color(0.86f, 0.7f, 0.3f));
    }

    // A picture of art batch 2 by name, standing on `foot` (map units: the middle of its tiles' bottom edge), the fine
    // one from 48 screen pixels a tile; false if there is none.
    bool Batch2(string name, Vector2 foot, float pixels)
    {
        if (piles.OfBatch1(name, pixels >= 48) is not var (picture, size))
            return false;
        DrawTextureRect(picture, new Rect2(foot - new Vector2(size.X / 2, size.Y), size), false);
        return true;
    }

    // Whether tile (x, y) is the top left tile of a well (2 x 2): wells stand on free tiles, so a run of well tiles is
    // whole wells side by side, and a well's top left tile has an even run of well tiles to its left and above it.
    bool WellCorner(int x, int y)
    {
        var ground = colony().Ground!;
        int Run(int dx, int dy)
        {
            int n = 0;
            for (int k = 1; ground.PieceAt(x + dx * k, y + dy * k) == "well"; k++)
                n++;
            return n;
        }
        var kind = colony().Content!.Pieces["well"];
        return Run(-1, 0) % kind.Width == 0 && Run(0, -1) % kind.Height == 0;
    }

    // Whether the wash basin on tile `at` holds water.
    bool BasinAt(Vector2 at) =>
        colony().Stocks.Inventories.Any(i => i.Holder == Holder.Store && i.Capacity != null && i.Goods.Count > 0
                                             && Ground.TileOf(i.X, i.Y) == ((int)at.X, (int)at.Y));

    // A water source as its picture (art batch 2), false if there is none:
    // - a well: the well, drawn once over its whole footprint (its source is on its access tile, outside it);
    // - a spring: the stone-ringed pool;
    // - a river, a lake or a brook: the place colonists draw from at the water's edge; frozen, the same place in
    //   frost; in a freezing month with the ice cut (not frozen this morning), the frozen place with the ice hole in
    //   the frozen water beside it (step 36).
    bool SourcePicture(Inventory inventory, Work work, bool fine)
    {
        var source = work.SourceOf(inventory.Id);
        var (x, y) = Ground.TileOf(inventory.X, inventory.Y);
        var foot = new Vector2(x + 0.5f, y + 1);
        float pixels = fine ? 64 : 32;
        switch (source.Kind)
        {
            case WaterKind.Well:
                // The well itself is drawn with the pieces; its access tile needs no marker of its own.
                return piles.OfBatch1("well", fine) != null;
            case WaterKind.Spring:
                return Batch2(source.Frozen ? "spring_frozen" : "spring", foot, pixels);
            default:
                // With the ice cut (step 36): the bank keeps its frozen shore place, and the hole is drawn in the ice
                // beside it (Ice.HoleTile), not on the bank.
                if (!source.Frozen && work.Freezing && source.Kind is WaterKind.River or WaterKind.Lake)
                {
                    var (hx, hy) = Ice.HoleTile(colony().Ground!, x, y);
                    return Batch2("shore_place_frozen", foot, pixels)
                         & Batch2("ice_hole", new Vector2(hx + 0.5f, hy + 1), pixels);
                }
                return Batch2(source.Frozen ? "shore_place_frozen" : "shore_place", foot, pixels);
        }
    }

    // The wall picture for tile (x, y): its neighbours that are walls or doors, as a mask (north 1, east 2, south 4,
    // west 8), so runs join and a wall shows its front face only where nothing continues it to the south.
    string WallName(int x, int y)
    {
        var ground = colony().Ground!;
        bool Joins(int nx, int ny) => ground.PieceAt(nx, ny) is "wall" or "door";
        int mask = (Joins(x, y - 1) ? 1 : 0) | (Joins(x + 1, y) ? 2 : 0) | (Joins(x, y + 1) ? 4 : 0) | (Joins(x - 1, y) ? 8 : 0);
        return "wall_" + mask.ToString("00", CultureInfo.InvariantCulture);
    }

    // The door picture for tile (x, y): in an east–west wall if a wall or door is to its east or west, else in a
    // north–south one; open while a colonist stands on it.
    string DoorName(int x, int y)
    {
        var c = colony();
        var ground = c.Ground!;
        bool eastWest = ground.PieceAt(x - 1, y) is "wall" or "door" || ground.PieceAt(x + 1, y) is "wall" or "door";
        bool open = c.Work!.Workers.Any(w => Ground.TileOf(w.X, w.Y) == (x, y));
        return "door_" + (eastWest ? "ew" : "ns") + (open ? "_open" : "_closed");
    }

    // One of four (1 to 4) for tile (x, y): always the same for a tile, mixed across the map (a hash, as for rocks).
    static int TileVariant(int x, int y) => RockOn(x, y)[^1] - '0';

    // Which of the four rock pictures stands on tile (x, y): always the same for a tile, mixed across the map (a
    // hash of the tile, not dice: drawing never changes the world).
    static string RockOn(int x, int y)
    {
        uint h = (uint)x * 73856093u ^ (uint)y * 19349663u;
        h ^= h >> 13;
        h *= 0x5bd1e995u;
        h ^= h >> 15;
        return "rock_0" + (1 + h % 4);
    }

    // A finished piece: a wall filled, a door with a gap, a floor and a road flat; the well and others as a box with a letter.
    void DrawPiece(string piece, Vector2 at)
    {
        var tile = new Rect2(at, Vector2.One);
        float scale = GetViewport().GetCanvasTransform().Scale.X;
        switch (piece)
        {
            // Art batch 3 (from the trees' zoom up; flat colours further out): a wall by which of its four neighbours
            // are walls or doors, a door by the wall it stands in (open while someone stands in it), a floor one of
            // four by its tile. Each stands on its tile's bottom edge.
            case "wall" when scale >= TreePictures && Batch2(WallName((int)at.X, (int)at.Y), at + new Vector2(0.5f, 1), scale):
                break;
            case "door" when scale >= TreePictures && Batch2(DoorName((int)at.X, (int)at.Y), at + new Vector2(0.5f, 1), scale):
                break;
            case "floor" when scale >= TreePictures && Batch2("floor_" + TileVariant((int)at.X, (int)at.Y), at + new Vector2(0.5f, 1), scale):
                break;
            case "wall":
                DrawRect(tile, new Color(0.36f, 0.25f, 0.15f));
                DrawRect(tile, Ink, false, 0.04f);
                break;
            case "door":
                DrawRect(tile, new Color(0.62f, 0.45f, 0.26f));
                DrawRect(new Rect2(at + new Vector2(0.3f, 0.1f), new Vector2(0.4f, 0.8f)), Ink, false, 0.06f);
                break;
            case "floor":
                DrawRect(tile, new Color(0.72f, 0.58f, 0.40f));
                DrawLine(at + new Vector2(0, 0.5f), at + new Vector2(1, 0.5f), new Color(0, 0, 0, 0.25f), 0.03f);
                break;
            case "road":
                DrawRect(tile, ColourOf("road"));
                break;
            case "water_barrel" or "crate" when DrawContainer(piece, at):
                break;
            case "crate":
                // A crate without its picture: a box with slats.
                DrawRect(new Rect2(at + new Vector2(0.12f, 0.2f), new Vector2(0.76f, 0.62f)), new Color(0.6f, 0.42f, 0.22f));
                DrawLine(at + new Vector2(0.12f, 0.5f), at + new Vector2(0.88f, 0.5f), Ink, 0.04f);
                DrawRect(new Rect2(at + new Vector2(0.12f, 0.2f), new Vector2(0.76f, 0.62f)), Ink, false, 0.05f);
                break;
            case "water_barrel":
                // A barrel: round, its staves' wood with water on top.
                DrawCircle(at + new Vector2(0.5f, 0.5f), 0.42f, new Color(0.55f, 0.38f, 0.2f));
                DrawCircle(at + new Vector2(0.5f, 0.5f), 0.28f, new Color(0.35f, 0.6f, 0.9f));
                DrawArc(at + new Vector2(0.5f, 0.5f), 0.42f, 0, Mathf.Tau, 20, Ink, 0.05f);
                break;
            case "well" when piles.OfBatch1("well", true) != null:
                // Drawn once, whole, from its top left tile (WellCorner), over its whole footprint.
                if (WellCorner((int)at.X, (int)at.Y) && colony().Content!.Pieces["well"] is var well)
                    Batch2("well", at + new Vector2(well.Width / 2f, well.Height), GetViewport().GetCanvasTransform().Scale.X);
                break;
            case "wash_basin" when Batch2(BasinAt(at) ? "wash_basin_water" : "wash_basin_empty", at + new Vector2(0.5f, 1),
                                          GetViewport().GetCanvasTransform().Scale.X):
                break;
            case "wash_basin":
                // A basin: a square tub, water inside, a wide rim.
                DrawRect(new Rect2(at + new Vector2(0.1f, 0.2f), new Vector2(0.8f, 0.6f)), new Color(0.6f, 0.45f, 0.28f));
                DrawRect(new Rect2(at + new Vector2(0.22f, 0.32f), new Vector2(0.56f, 0.36f)), new Color(0.45f, 0.7f, 0.95f));
                DrawRect(new Rect2(at + new Vector2(0.1f, 0.2f), new Vector2(0.8f, 0.6f)), Ink, false, 0.05f);
                break;
            default:
                DrawRect(tile, new Color(0.5f, 0.5f, 0.55f));
                DrawRect(tile, Ink, false, 0.05f);
                break;
        }
    }

    // A barrel or a crate as its picture (step 30c), by how full it is (Work.ContainerTier), standing on the middle
    // of its tile's bottom edge: empty, then three pictures, fuller and fuller. A crate of food and a barrel of water
    // are art batch 1's (approved 3 Dec 2026); a barrel of food is the resource set's barrel of grain. False if there
    // is no picture.
    bool DrawContainer(string piece, Vector2 at)
    {
        var c = colony();
        var store = c.Stocks.Inventories.FirstOrDefault(i => i.Holder == Holder.Store && i.Capacity != null && i.Pile == null
                                                             && Ground.TileOf(i.X, i.Y) == ((int)at.X, (int)at.Y));
        int tier = store == null ? 0 : c.Work!.ContainerTier(store);
        bool water = store != null && store.Goods.Keys.Any(g => c.Content!.Goods[g].Liquid);
        bool fine = GetViewport().GetCanvasTransform().Scale.X >= 48;
        string? named = tier == 0 ? null
            : piece == "crate" ? "crate_food_" + PileArt.Tiers[tier]
            : water ? "barrel_water_" + PileArt.Tiers[tier] : null;
        var shown = named != null ? piles.OfBatch1(named, fine) : piles.OfContainer(piece, 1 + tier, fine);
        if (shown is not var (picture, size))
            return false;
        DrawTextureRect(picture, new Rect2(new Vector2(at.X + 0.5f - size.X / 2, at.Y + 1 - size.Y), size), false);
        return true;
    }

    /// <summary>The letter a store is marked with: its name's last word's first letter ("The founders' carts": C,
    /// "House store": S).</summary>
    public static string Initial(string name)
    {
        var words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return words.Length == 0 ? "?" : words[^1][..1].ToUpperInvariant();
    }

    // A letter in the middle of a shape, readable at any zoom (drawn at screen size, then scaled down to the map).
    void Letter(Font font, string text, Vector2 middle, float pixels)
    {
        if (pixels < 10)
            return;
        int size = 14;
        float scale = 1f / pixels;
        DrawSetTransform(middle, 0, new Vector2(scale, scale));
        var width = font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;
        DrawString(font, new Vector2(-width / 2, size * 0.35f), text, HorizontalAlignment.Left, -1, size, Ink);
        DrawSetTransform(Vector2.Zero, 0, Vector2.One);
    }

    // A colonist's name over their head, on a pale strip so it reads on any ground. Under command (step 29a, library
    // Review 46: abundantly clear), on a brass plate with an ink edge and the pennant at its left.
    void DrawName(Font font, string text, Vector2 above, float pixels, bool commanded = false)
    {
        int size = 13;
        float scale = 1f / pixels;
        DrawSetTransform(above, 0, new Vector2(scale, scale));
        var width = font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;
        if (!commanded)
        {
            DrawRect(new Rect2(-width / 2 - 3, -size - 2, width + 6, size + 6), new Color(Paper, 0.85f));
            DrawString(font, new Vector2(-width / 2, 0), text, HorizontalAlignment.Left, -1, size, Ink);
        }
        else
        {
            // The plate is wider by the pennant's room (12 pixels), kept in the middle: the pennant, then the name.
            float left = -(width + 18) / 2;
            var plate = new Rect2(left, -size - 2, width + 18, size + 6);
            DrawRect(plate, Ledger.Brass);
            DrawRect(plate, Ink, false, 1.5f);
            PennantShape(new Vector2(left + 3, -size + 1), 0.75f);
            DrawString(font, new Vector2(left + 15, 0), text, HorizontalAlignment.Left, -1, size, Ink);
        }
        DrawSetTransform(Vector2.Zero, 0, Vector2.One);
    }

    // The command pennant (step 29a): a small brass flag on a dark pole, the same size on screen at any zoom, its foot
    // at `foot` (map units); `size` 1 is 16 screen pixels tall.
    void DrawPennant(Vector2 foot, float pixels, float size)
    {
        DrawSetTransform(foot, 0, new Vector2(1f / pixels, 1f / pixels));
        PennantShape(new Vector2(-3, -16 * size), size);
        DrawSetTransform(Vector2.Zero, 0, Vector2.One);
    }

    // The pennant's shape, in screen pixels from its top left: a pole and a swallow-tailed brass flag, edged in ink.
    void PennantShape(Vector2 top, float size)
    {
        float k = size;
        DrawRect(new Rect2(top.X, top.Y, 2 * k, 16 * k), Ink);
        var flag = new[] { top + new Vector2(2 * k, 0), top + new Vector2(12 * k, 0), top + new Vector2(9 * k, 3.5f * k),
                           top + new Vector2(12 * k, 7 * k), top + new Vector2(2 * k, 7 * k) };
        DrawColoredPolygon(flag, Ledger.Brass);
        DrawPolyline(flag.Append(flag[0]).ToArray(), Ink, 1.2f * k);
    }

    // Four corner brackets round a box (step 29a: selected for command), pale with a dark edge so they show on any
    // ground; their arms a quarter of the box's shorter side.
    void DrawBrackets(Box box, float pixels)
    {
        float x0 = (float)box.X, y0 = (float)box.Y, x1 = (float)(box.X + box.Width), y1 = (float)(box.Y + box.Height);
        float arm = (float)Math.Min(box.Width, box.Height) / 4, w = 3f / pixels;
        foreach (var (colour, width) in new[] { (Ink, w * 2), (new Color(0.85f, 0.95f, 1f), w) })
            foreach (var (cx, cy, dx, dy) in new[] { (x0, y0, 1, 1), (x1, y0, -1, 1), (x0, y1, 1, -1), (x1, y1, -1, -1) })
                DrawPolyline(new[] { new Vector2(cx + dx * arm, cy), new Vector2(cx, cy), new Vector2(cx, cy + dy * arm) }, colour, width);
    }
}
