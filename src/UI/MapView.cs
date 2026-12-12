// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using Godot;
using WardensReckoning.World;

namespace WardensReckoning.UI;

/// <summary>How a party looks on the world map (its M2 marker, step 44c2).</summary>
public enum PartyLook
{
    /// <summary>On its way: a pack, boots and a staff.</summary>
    Walking,
    /// <summary>Stopped for the night: a low tent.</summary>
    Camping,
    /// <summary>Where it headed, waiting there: a seated traveller.</summary>
    Waiting,
    /// <summary>On its way home: a return arrow ("Returning home", not the way it faces).</summary>
    Homeward,
}

/// <summary>
/// The map of one year: the terrain, the borders over the land, the towns with their pictures, the export's
/// founding sites (step 18a, where the player may found a colony), and the colony's own markers.
/// One map cell is one unit here, so the map is Size units wide and the camera zooms in on it. The markers (step
/// 44c2, MapMarkers) are drawn in screen pixels instead, at their own size however far the map is zoomed.
/// </summary>
public partial class MapView : Node2D
{
    readonly ExportedWorld world;
    readonly bool[] land;
    readonly byte[] borderBytes;
    // How many map cells wide a settlement can be clicked, worked out each time the map is drawn (its picture is a
    // fixed number of screen pixels, MapSettlements.ClickSide, so in map cells it shrinks as the map is zoomed in).
    float townSide = 10;
    Sprite2D? borders;
    ImageTexture? borderTexture;
    Node2D? townLayer;
    List<TownDrawing> towns = new();

    public int Year { get; private set; } = -1;

    /// <summary>The hidden world (step 38, library Review 52): only the terrain and the founding sites are drawn,
    /// no borders and no towns, and towns can't be clicked.</summary>
    public bool Hidden { get; init; }

    /// <summary>Whether the founding sites are drawn (and can be clicked): not on a colony's world map (step 48).</summary>
    public bool Sites { get; init; } = true;

    /// <summary>The colony's place on the world (step 48), drawn as its camp (M1), or null.</summary>
    public (int X, int Y)? Home { get; init; }

    /// <summary>Where the colony's expeditions head (step 44b1), each a survey flag (M3), with a tick once a party
    /// has got there (`Reached`).</summary>
    public IReadOnlyList<(int X, int Y, bool Reached)> Destinations
    {
        get => destinations;
        set { destinations = value; townLayer?.QueueRedraw(); }      // set again as time runs on the map (step 49)
    }
    IReadOnlyList<(int X, int Y, bool Reached)> destinations = Array.Empty<(int, int, bool)>();

    /// <summary>The camps parties left and the colony keeps (step 50, library Review 62 F1): each drawn as a camping
    /// party's marker (M2), faded.</summary>
    public IReadOnlyList<(int X, int Y)> LeftCamps
    {
        get => leftCamps;
        set { leftCamps = value; townLayer?.QueueRedraw(); }
    }
    IReadOnlyList<(int X, int Y)> leftCamps = Array.Empty<(int, int)>();

    /// <summary>The colony's parties on the world map (step 44b2): where each is, the cells of its way still ahead,
    /// and how it looks (step 44c2). Drawn as its M2 marker, its way as a brass line.</summary>
    public IReadOnlyList<((double X, double Y) At, IReadOnlyList<(int X, int Y)> Ahead, PartyLook Look)> Parties
    {
        get => parties;
        set { parties = value; townLayer?.QueueRedraw(); }
    }
    IReadOnlyList<((double X, double Y) At, IReadOnlyList<(int X, int Y)> Ahead, PartyLook Look)> parties =
        Array.Empty<((double, double), IReadOnlyList<(int, int)>, PartyLook)>();

    /// <summary>Called when the player clicks a party's marker (step 49): its place in `Parties`.</summary>
    public event Action<int>? PartyClicked;

    /// <summary>The party selected (step 54, library Review 63 G4): its place in `Parties`, drawn with brackets round
    /// it; null for none.</summary>
    public int? SelectedParty
    {
        get => selectedParty;
        set { selectedParty = value; townLayer?.QueueRedraw(); }
    }
    int? selectedParty;

    /// <summary>Called when the player right-clicks a cell (step 54): the cell, and the screen point clicked. A right
    /// press dragged further than a few pixels moves the map instead (MapCamera), and is no click.</summary>
    public event Action<(int X, int Y), Vector2>? CellRightClicked;

    /// <summary>Called when the player left-clicks where there is nothing to click (step 54: to drop the selection).</summary>
    public event Action? ClickedNothing;

    Vector2? rightFrom;                 // where a right press began on screen, to tell a click from a drag
    float rightMoved;                   // how far the mouse has moved with the right button down, in screen pixels

    /// <summary>The party whose marker is at map point `point` (the last drawn, so the one on top), or null; at least
    /// 24 screen pixels square, as a founding site's tag.</summary>
    public int? PartyAt(Vector2 point)
    {
        if (townLayer == null)
            return null;
        var toScreen = townLayer.GetGlobalTransformWithCanvas();
        var on = toScreen * point;
        for (int i = parties.Count - 1; i >= 0; i--)
            if (MapMarkers.Box(markerSize, toScreen * new Vector2((float)parties[i].At.X, (float)parties[i].At.Y)).HasPoint(on))
                return i;
        return null;
    }

    int markerSize = 16;                // the marker pictures' size now (16, 32 or 64; MapMarkers.BucketFor)
    Transform2D drawnAt;                // the map's place on screen when last drawn, to draw again when it moves
    int? hoverSite;                     // the founding site under the mouse (its M6 tag gets side brackets)
    int? chosenSite;

    /// <summary>The founding site open on the right (its M6 tag gets a tick), or null.</summary>
    public int? ChosenSite
    {
        get => chosenSite;
        set { chosenSite = value; townLayer?.QueueRedraw(); }
    }

    bool noWay;

    /// <summary>While picking: true when there is no way by land to the cell under the mouse (its brackets get a
    /// cross, M5).</summary>
    public bool NoWay
    {
        get => noWay;
        set { noWay = value; townLayer?.QueueRedraw(); }
    }

    /// <summary>Picking a cell (step 44b1, an expedition's destination): a left click anywhere gives its cell
    /// (CellClicked) instead of opening a site or a town. It can be turned on and off on an open map (step 51a3:
    /// sending a party on from the map itself).</summary>
    public bool PickingCell { get; set; }

    /// <summary>Called when the player picks a cell while `PickingCell`.</summary>
    public event Action<(int X, int Y)>? CellClicked;

    /// <summary>Called when the mouse moves onto another cell (step 44b2b; since step 51a2 on any map that listens), or
    /// off the world (null).</summary>
    public event Action<(int X, int Y)?>? CellHovered;

    /// <summary>Called when the player left-clicks a cell where there is no party, site or town to click (step 51a2):
    /// the map shows what is known of it. Not while `PickingCell` (CellClicked is called then).</summary>
    public event Action<(int X, int Y)>? CellLooked;

    /// <summary>The cell whose box is open (step 51a2): outlined as the cell under the mouse is, until the box
    /// closes. Null: none.</summary>
    public (int X, int Y)? Chosen
    {
        get => chosenCell;
        set { chosenCell = value; townLayer?.QueueRedraw(); }
    }
    (int X, int Y)? chosenCell;

    /// <summary>Whether no way by land reaches the chosen cell (its brackets get a cross, as NoWay for the hover).</summary>
    public bool ChosenNoWay { get; set; }

    (int X, int Y)? hover;
    IReadOnlyList<(int X, int Y)> preview = Array.Empty<(int, int)>();

    /// <summary>The cell under the mouse while picking (step 44b2b): marked by corner brackets (M5).</summary>
    public (int X, int Y)? Hover
    {
        get => hover;
        set { hover = value; townLayer?.QueueRedraw(); }
    }

    /// <summary>The way a party would take to the cell under the mouse (step 44b2b): drawn as a narrow dashed line.</summary>
    public IReadOnlyList<(int X, int Y)> Preview
    {
        get => preview;
        set { preview = value; townLayer?.QueueRedraw(); }
    }

    // ---- The map pilot (step 59, library Review 65 L2, L5 and L8) ------------------------------------------------

    /// <summary>The map pilot is on (a colony's world map): the grid or the sample tiles are drawn.</summary>
    public bool Pilot { get; init; }

    /// <summary>From a colony in the hidden world: whether the colony has seen cell (x, y). The pilot's fog covers the
    /// cells not seen (Review 65 L5). Null: no fog (the whole world shown, or no colony).</summary>
    public Func<int, int, bool>? Seen { get; init; }

    /// <summary>A number that changes whenever the colony sees more (how many cells it has seen), so the fog is made
    /// again only then.</summary>
    public Func<int>? SeenVersion { get; init; }

    /// <summary>The pilot's fog (Review 65 L5): hidden, dark slate, for cells not seen (true) or their broad terrain
    /// (false).</summary>
    public bool Parchment
    {
        get => parchment;
        set { parchment = value; UpdateFog(force: true); }
    }
    bool parchment;

    /// <summary>The pilot's cells (Review 65 L2): the art desk's sample tiles where there is one (true), or colour
    /// squares with a grid (false).</summary>
    public bool Tiles
    {
        get => tiles;
        set { tiles = value; townLayer?.QueueRedraw(); }
    }
    bool tiles;

    /// <summary>Relief shading over the land (step 59b): on (true, the first choice) or off, R on the world map. Not
    /// over the painted map, which has its own light.</summary>
    public bool Relief
    {
        get => relief;
        set { relief = value; ShowLayers(); }
    }

    /// <summary>The painted map (step 59c, Landscape) instead of the squares and tiles: V on the world map.</summary>
    public bool Painted
    {
        get => painted;
        set { painted = value; ShowLayers(); if (borders != null) Redraw(); }
    }

    /// <summary>Who holds the land over the painted map (step 59d): a faint tint and border lines; P on the map.</summary>
    public bool Politics
    {
        get => politics;
        set { politics = value; if (borders != null) Redraw(); }
    }
    bool politics = true;

    // Who holds each cell this year (step 59d), for the painted map's border lines.
    int[]? holders;

    /// <summary>How strong the tint of who holds the land is over the painted map (step 59d): faint, so the land shows
    /// through; the border lines carry the shapes. At most the Settings' border strength.</summary>
    const int PaintedTint = 28;
    bool painted;

    /// <summary>The grid over the painted map (step 59c): G on the world map.</summary>
    public bool Grid
    {
        get => grid;
        set { grid = value; townLayer?.QueueRedraw(); }
    }
    bool grid;

    Sprite2D? terrainSprite, paintedSprite;

    // The painted maps made so far, one a world (by its folder), kept while the game runs: painting takes a second or
    // two, so it is done once, away from the screen's own thread, and the plain map shows until it is ready.
    static readonly Dictionary<string, Task<(byte[] Bytes, int Scale)>> paintings = new();

    // Which layers show: the painted map or the plain one with its relief.
    void ShowLayers()
    {
        bool paintedReady = paintedSprite?.Texture != null;
        if (paintedSprite != null)
            paintedSprite.Visible = painted;
        if (terrainSprite != null)
            terrainSprite.Visible = !(painted && paintedReady);
        if (reliefSprite != null)
            reliefSprite.Visible = relief && !painted;
        townLayer?.QueueRedraw();
    }

    // Starts painting this world (or finds it painted), and shows it when ready.
    void StartPainting()
    {
        paintedSprite = new Sprite2D { Centered = false, TextureFilter = TextureFilterEnum.Linear, Visible = painted };
        AddChild(paintedSprite);
        Task<(byte[] Bytes, int Scale)> task;
        lock (paintings)
        {
            if (!paintings.TryGetValue(world.Folder, out task!))
            {
                var made = world;
                task = Task.Run(() => { int scale = Landscape.ScaleFor(made.Size); return (Landscape.Paint(made, scale), scale); });
                paintings[world.Folder] = task;
            }
        }
        task.ContinueWith(done =>
        {
            if (done.IsCompletedSuccessfully)
                Callable.From(() => ShowPainting(done.Result.Bytes, done.Result.Scale)).CallDeferred();
            else
                GD.PushWarning("The painted map could not be made: " + done.Exception?.GetBaseException().Message);
        });
    }

    void ShowPainting(byte[] bytes, int scale)
    {
        if (!IsInstanceValid(this) || paintedSprite == null || !IsInstanceValid(paintedSprite))
            return;                                     // the map was closed while it was being painted
        int side = world.Size * scale;
        paintedSprite.Texture = ImageTexture.CreateFromImage(Image.CreateFromData(side, side, false, Image.Format.Rgba8, bytes));
        paintedSprite.Scale = new Vector2(1f / scale, 1f / scale);   // one map cell is one unit, as the plain map
        ShowLayers();
    }
    bool relief = true;

    Sprite2D? reliefSprite;
    byte[]? reliefBytes;
    ImageTexture? reliefTexture;

    // Makes the relief shading again (step 59b): over every land cell, but not over parchment (an unseen cell under
    // parchment must not show its hills, library Review 65 L5a).
    void UpdateRelief()
    {
        if (reliefSprite == null)
            return;
        reliefBytes ??= new byte[world.Size * world.Size * 4];
        Pictures.ReliefInto(reliefBytes, world, Seen != null && parchment ? (x, y) => !Seen(x, y) : null);
        var image = Image.CreateFromData(world.Size, world.Size, false, Image.Format.Rgba8, reliefBytes);
        if (reliefTexture == null)
        {
            reliefTexture = ImageTexture.CreateFromImage(image);
            reliefSprite.Texture = reliefTexture;
        }
        else
            reliefTexture.Update(image);
    }

    Sprite2D? fog;
    byte[]? fogBytes;
    ImageTexture? fogTexture;
    Pictures.Broad[]? broad;
    int? fogVersion;

    /// <summary>Makes the fog again if the colony has seen more since (or at once, `force`).</summary>
    public void UpdateFog(bool force = false)
    {
        if (Seen == null || fog == null)
            return;
        int version = SeenVersion?.Invoke() ?? 0;
        if (!force && version == fogVersion)
            return;
        fogVersion = version;
        UpdateRelief();                                 // under parchment, the cells seen just now get their hills
        broad ??= Pictures.BroadMap(world);
        fogBytes ??= new byte[world.Size * world.Size * 4];
        Pictures.FogInto(fogBytes, world.Size, broad, Seen, parchment);
        var image = Image.CreateFromData(world.Size, world.Size, false, Image.Format.Rgba8, fogBytes);
        if (fogTexture == null)
        {
            fogTexture = ImageTexture.CreateFromImage(image);
            fog.Texture = fogTexture;
        }
        else
            fogTexture.Update(image);
        townLayer?.QueueRedraw();
    }

    // The art desk's sample tiles (Review 65 L8), by name and size: assets/map_pilot/<name>_<16 or 48>.png. Missing
    // ones are null, and their cells keep the colour square.
    static readonly Dictionary<string, Texture2D?> sampleTiles = new();

    /// <summary>Whether any of the sample tiles has been delivered (assets/map_pilot).</summary>
    public static bool TilesDelivered => new[] { "forest", "grassland", "cold", "dry", "river" }.Any(n => SampleTile(n, 48) != null || SampleTile(n, 16) != null);

    static Texture2D? SampleTile(string name, int size)
    {
        string file = "res://assets/map_pilot/" + name + "_" + size + ".png";
        if (!sampleTiles.TryGetValue(file, out var picture))
        {
            picture = ResourceLoader.Exists(file) ? GD.Load<Texture2D>(file) : null;
            sampleTiles[file] = picture;
        }
        return picture;
    }

    // The pilot's cells, under the towns and markers: the sample tiles on seen cells (tiles), or a grid over every
    // cell (squares), once cells are big enough on screen (Review 65 L3: tiles from about 12 pixels a cell, the grid
    // from 8). Only the cells on screen are drawn.
    void DrawPilot(Node2D layer, Transform2D toScreen, float pixelsPerCell)
    {
        if (!Pilot)
            return;                                     // the pilot is for a colony's world map only
        var inverse = toScreen.AffineInverse();
        var screen = layer.GetViewportRect();
        var from = inverse * screen.Position;
        var to = inverse * screen.End;
        int x0 = Math.Max(0, (int)Math.Floor(from.X)), y0 = Math.Max(0, (int)Math.Floor(from.Y));
        int x1 = Math.Min(world.Size - 1, (int)Math.Ceiling(to.X)), y1 = Math.Min(world.Size - 1, (int)Math.Ceiling(to.Y));
        if (painted)
        {
            // The painted map has no squares; the grid only when asked for (G), from 8 pixels a cell.
            if (grid && pixelsPerCell >= 8)
                DrawGrid(layer, toScreen, inverse, x0, y0, x1, y1);
            if (politics && !Hidden && pixelsPerCell >= 3)
                DrawBorderLines(layer, toScreen, inverse, x0, y0, x1, y1, pixelsPerCell);
        }
        else if (tiles && pixelsPerCell >= 12)
        {
            broad ??= Pictures.BroadMap(world);
            var water = world.Grid("water").Values;
            int tileSize = pixelsPerCell >= 32 ? 48 : 16;
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    if (Seen != null && !Seen(x, y))
                        continue;                       // not seen: the fog's broad colour or parchment stays
                    int i = y * world.Size + x;
                    if (Pictures.SampleTile(broad[i], water[i] == 3) is string name && SampleTile(name, tileSize) is Texture2D picture)
                        // The river tile runs west to east; a river with water to its north or south and none to its
                        // west or east is drawn turned (transposed: the picture's rows become columns).
                        layer.DrawTextureRect(picture, new Rect2(x, y, 1, 1), false, null, name == "river" && RunsNorthSouth(x, y, water));
                }
        }
        else if (!tiles && pixelsPerCell >= 8)
            DrawGrid(layer, toScreen, inverse, x0, y0, x1, y1);
    }

    // Who holds the land, as lines (step 59d): along every cell edge between land of two different holders, a line in
    // each holder's colour on its own side, so a border reads as two colours side by side, whatever the zoom. Not
    // along coasts, nor towards land no one holds (there the faint tint ends): those edges follow cells, and beside a
    // curved coast they would draw boxes.
    void DrawBorderLines(Node2D layer, Transform2D toScreen, Transform2D inverse, int x0, int y0, int x1, int y1, float pixelsPerCell)
    {
        if (holders == null)
            return;
        layer.DrawSetTransformMatrix(inverse);
        float width = Math.Clamp(pixelsPerCell / 8f, 1.5f, 3f);
        float inset = width / 2 / pixelsPerCell;        // half a line, in cells, so each colour stays on its own side
        void Side(int holder, Vector2 a, Vector2 b)
        {
            if (holder < 0)
                return;
            var f = world.Factions[holder];
            layer.DrawLine(toScreen * a, toScreen * b, new Color(f.Red / 255f, f.Green / 255f, f.Blue / 255f), width);
        }
        int size = world.Size;
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                int here = y * size + x;
                if (!land[here])
                    continue;
                int h = holders[here];
                // The edge to the east, and the edge to the south: each edge once.
                if (h < 0)
                    continue;
                if (x + 1 < size && land[here + 1] && holders[here + 1] != h && holders[here + 1] >= 0)
                {
                    Side(h, new Vector2(x + 1 - inset, y), new Vector2(x + 1 - inset, y + 1));
                    Side(holders[here + 1], new Vector2(x + 1 + inset, y), new Vector2(x + 1 + inset, y + 1));
                }
                if (y + 1 < size && land[here + size] && holders[here + size] != h && holders[here + size] >= 0)
                {
                    Side(h, new Vector2(x, y + 1 - inset), new Vector2(x + 1, y + 1 - inset));
                    Side(holders[here + size], new Vector2(x, y + 1 + inset), new Vector2(x + 1, y + 1 + inset));
                }
            }
        layer.DrawSetTransformMatrix(Transform2D.Identity);
    }

    // The grid in screen pixels, one pixel wide whatever the zoom: dark lines, faint enough not to hide the land.
    static void DrawGrid(Node2D layer, Transform2D toScreen, Transform2D inverse, int x0, int y0, int x1, int y1)
    {
        layer.DrawSetTransformMatrix(inverse);
        var line = new Color(Ledger.Ink, 0.45f);
        for (int x = x0; x <= x1 + 1; x++)
            layer.DrawLine((toScreen * new Vector2(x, y0)).Round(), (toScreen * new Vector2(x, y1 + 1)).Round(), line, 1);
        for (int y = y0; y <= y1 + 1; y++)
            layer.DrawLine((toScreen * new Vector2(x0, y)).Round(), (toScreen * new Vector2(x1 + 1, y)).Round(), line, 1);
        layer.DrawSetTransformMatrix(Transform2D.Identity);
    }

    // Whether a river cell runs north to south (step 59b): water (river, lake or sea) north or south of it, and none
    // west or east.
    bool RunsNorthSouth(int x, int y, int[] water)
    {
        bool Wet(int ax, int ay) => ax >= 0 && ay >= 0 && ax < world.Size && ay < world.Size && water[ay * world.Size + ax] != 0;
        return !Wet(x - 1, y) && !Wet(x + 1, y) && (Wet(x, y - 1) || Wet(x, y + 1));
    }

    public MapView() : this(null!) { }

    public MapView(ExportedWorld world)
    {
        this.world = world;
        land = world == null ? Array.Empty<bool>() : Pictures.Land(world);
        borderBytes = new byte[world == null ? 0 : world.Size * world.Size * 4];
    }

    public override void _Ready()
    {
        var terrain = terrainSprite = new Sprite2D { Centered = false, TextureFilter = TextureFilterEnum.Nearest };
        var image = Image.LoadFromFile(world.PathOf("terrain.png"));
        if (image != null)
            terrain.Texture = ImageTexture.CreateFromImage(image);
        else
            GD.PushWarning("This world has no terrain.png: export it again with the newer generator.");
        AddChild(terrain);
        // The painted map (step 59c), over the plain one, under the fog.
        if (Pilot)
            StartPainting();
        // The pilot's fog over the cells the colony has not seen (step 59), between the land and everything else.
        if (Seen != null)
        {
            fog = new Sprite2D { Centered = false, TextureFilter = TextureFilterEnum.Nearest };
            AddChild(fog);
        }
        // The pilot's relief shading (step 59b), over the land and the fog: the colours under it are multiplied by its
        // grey (CanvasItemMaterial's Mul), and it is drawn smooth (Linear), so hills and valleys run across cells.
        if (Pilot)
        {
            reliefSprite = new Sprite2D
            {
                Centered = false, TextureFilter = TextureFilterEnum.Linear, Visible = relief && !painted,
                Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Mul },
            };
            AddChild(reliefSprite);
            UpdateRelief();
        }
        UpdateFog(force: true);

        borders = new Sprite2D { Centered = false, TextureFilter = TextureFilterEnum.Nearest };
        AddChild(borders);
        // A node draws itself before its children, so the towns get a child of their own, added last: on top.
        townLayer = new Node2D { TextureFilter = TextureFilterEnum.Nearest };       // marker pixels stay sharp
        townLayer.Draw += DrawTowns;
        AddChild(townLayer);
        ShowYear(world.Years);
    }

    /// <summary>Called when the player clicks a town on the map (the topmost town under the mouse).</summary>
    public event Action<TownDrawing>? TownClicked;

    /// <summary>Called when the player clicks a founding site on the map (a site is picked before a town under it).</summary>
    public event Action<FoundingSite>? SiteClicked;

    // The markers keep their size on screen, so they are drawn again whenever the map moves or zooms under them.
    public override void _Process(double delta)
    {
        if (townLayer != null && townLayer.GetGlobalTransformWithCanvas() != drawnAt)
            townLayer.QueueRedraw();
        UpdateFog();                                    // only when the colony has seen more (step 59)
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        // The founding site under the mouse (step 44c2): its tag gets side brackets.
        if (!PickingCell && Sites && @event is InputEventMouseMotion)
        {
            int? under = SiteAt(GetGlobalMousePosition())?.Site;
            if (under != hoverSite)
            {
                hoverSite = under;
                townLayer?.QueueRedraw();
            }
        }
        // The cell under the mouse, each time it moves onto another (step 44b2b while picking; step 51a2 on any map
        // that listens). While picking, a moving mouse means nothing else.
        if (@event is InputEventMouseMotion && (PickingCell || CellHovered != null))
        {
            var at = GetGlobalMousePosition();
            int hx = (int)Math.Floor(at.X), hy = (int)Math.Floor(at.Y);
            (int X, int Y)? cell = hx >= 0 && hy >= 0 && hx < world.Size && hy < world.Size ? (hx, hy) : null;
            if (cell != hover)
                CellHovered?.Invoke(cell);
            if (PickingCell)
                return;
        }
        // A right click (step 54): pressed and let go within a few pixels. The press may never reach the map: a right
        // press while the order menu is open only closes the menu (Godot keeps that press), so a let-go without a press
        // seen counts as a click too, unless the mouse was dragged.
        if (@event is InputEventMouseMotion drag && drag.ButtonMask.HasFlag(MouseButtonMask.Right))
            rightMoved += drag.Relative.Length();
        if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Right } right && !PickingCell)
        {
            if (right.Pressed)
            {
                rightFrom = right.Position;
                rightMoved = 0;
                return;
            }
            bool click = rightMoved < 5 && (rightFrom is not Vector2 from || from.DistanceTo(right.Position) < 5);
            rightFrom = null;
            rightMoved = 0;
            if (click)
            {
                var at = GetGlobalMousePosition();
                int rx = (int)Math.Floor(at.X), ry = (int)Math.Floor(at.Y);
                if (rx >= 0 && ry >= 0 && rx < world.Size && ry < world.Size && CellRightClicked != null)
                {
                    CellRightClicked((rx, ry), right.Position);
                    GetViewport().SetInputAsHandled();
                }
            }
            return;
        }
        if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true })
            return;
        var point = GetGlobalMousePosition();
        if (PickingCell)
        {
            int cx = (int)Math.Floor(point.X), cy = (int)Math.Floor(point.Y);
            if (cx < 0 || cy < 0 || cx >= world.Size || cy >= world.Size)
                return;
            CellClicked?.Invoke((cx, cy));
        }
        else if (PartyClicked != null && PartyAt(point) is int party)
            PartyClicked(party);
        else if (SiteAt(point) is FoundingSite site)
            SiteClicked?.Invoke(site);
        else if (TownAt(point) is TownDrawing town)
            TownClicked?.Invoke(town);
        else if (CellLooked != null && (int)Math.Floor(point.X) is int lx && (int)Math.Floor(point.Y) is int ly
                 && lx >= 0 && ly >= 0 && lx < world.Size && ly < world.Size)
        {
            // A plain cell (step 51a2): the selection is dropped as for a click on nothing, then the cell's box opens.
            ClickedNothing?.Invoke();
            CellLooked((lx, ly));
        }
        else
        {
            ClickedNothing?.Invoke();
            return;
        }
        GetViewport().SetInputAsHandled();
    }

    /// <summary>The founding site whose tag is at map point `point` (the last drawn, so the one on top), or null.
    /// A tag can be clicked anywhere in its picture, at least 24 screen pixels square (MapMarkers.Box).</summary>
    public FoundingSite? SiteAt(Vector2 point)
    {
        if (!Sites || townLayer == null)
            return null;
        var toScreen = townLayer.GetGlobalTransformWithCanvas();
        var on = toScreen * point;
        return world.FoundingSites.LastOrDefault(s => MapMarkers.Box(markerSize, toScreen * new Vector2(s.X + 0.5f, s.Y + 0.5f)).HasPoint(on));
    }

    /// <summary>The town drawn at map point `point` in the year shown (the topmost, as drawn last), or null. A
    /// town can be clicked anywhere in its picture, at least 24 screen pixels square (step 49b).</summary>
    public TownDrawing? TownAt(Vector2 point) => Hidden ? null : MapYear.TownAt(towns, point.X, point.Y, townSide);

    /// <summary>Shows `year`: the borders and towns as they were then.</summary>
    public void ShowYear(int year)
    {
        Year = Math.Clamp(year, 0, world.Years);
        Redraw();
    }

    /// <summary>Draws the current year again (after a setting changed).</summary>
    public void Redraw()
    {
        if (Hidden)
        {
            // Nothing of the peoples: no borders, no towns. The founding sites are drawn by DrawTowns.
            towns = new List<TownDrawing>();
            townLayer?.QueueRedraw();
            return;
        }
        // Over the painted map (step 59d) a faint tint, or none when the political layer is off; the lines are drawn
        // with the towns.
        int alpha = !painted ? Settings.BorderAlpha : politics ? Math.Min(Settings.BorderAlpha, PaintedTint) : 0;
        Pictures.BordersInto(borderBytes, world, world.Borders(Year), land, (byte)alpha);
        holders ??= new int[world.Size * world.Size];
        Pictures.HoldersInto(holders, world, world.Borders(Year), land);
        var image = Image.CreateFromData(world.Size, world.Size, false, Image.Format.Rgba8, borderBytes);
        if (borderTexture == null)
        {
            borderTexture = ImageTexture.CreateFromImage(image);
            borders!.Texture = borderTexture;
        }
        else
            borderTexture.Update(image);        // the same size every year, so the picture is replaced in place
        towns = MapYear.Towns(world, Year);
        townLayer?.QueueRedraw();
    }

    // Draws every town on townLayer (its Draw signal calls this whenever it is asked to redraw), then the markers
    // over them. Both are drawn in screen pixels, at the size the zoom asks for (16, 32 or 64: MapMarkers.BucketFor).
    void DrawTowns()
    {
        var layer = townLayer!;
        var toScreen = layer.GetGlobalTransformWithCanvas();
        drawnAt = toScreen;
        float pixelsPerCell = toScreen.X.Length();
        markerSize = MapMarkers.BucketFor(pixelsPerCell, markerSize);
        townSide = MapSettlements.ClickSide(markerSize) / pixelsPerCell;
        DrawPilot(layer, toScreen, pixelsPerCell);
        DrawTownPictures(layer, toScreen);
        DrawMarkers(layer, toScreen);
    }

    // The markers (step 44c2, MapMarkers), in screen pixels, in the art desk's order: routes first, then where
    // expeditions head, the colony, the parties, the cell being picked, and the founding sites on top.
    void DrawMarkers(Node2D layer, Transform2D toScreen)
    {
        // From here on the layer draws in screen pixels: undo the map's place and zoom, and turn map points into
        // screen points ourselves (`Screen`).
        int size = markerSize;
        layer.DrawSetTransformMatrix(toScreen.AffineInverse());
        Vector2 Screen(double x, double y) => toScreen * new Vector2((float)x, (float)y);
        Vector2 Middle((int X, int Y) cell) => Screen(cell.X + 0.5, cell.Y + 0.5);

        // Routes: each party's way ahead, starting at the edge of its marker (MapMarkers.FromEdge), and while
        // picking, the way a party would take.
        foreach (var (at, ahead, _) in Parties)
        {
            var anchor = Screen(at.X, at.Y);
            var points = new[] { anchor }.Concat(ahead.Select(Middle)).ToArray();
            MapMarkers.DrawAhead(layer, MapMarkers.FromEdge(points, MapMarkers.Box(size, anchor)), size);
        }
        if (preview.Count > 1)
            MapMarkers.DrawPreview(layer, preview.Select(Middle).ToArray(), size);

        foreach (var camp in leftCamps)
            MapMarkers.Draw(layer, "M2_party_camping", size, Middle(camp), faded: true);
        foreach (var (dx, dy, reached) in Destinations)
            MapMarkers.Draw(layer, reached ? "M3_destination_reached" : "M3_destination_planned", size, Middle((dx, dy)));
        if (Home is (int hx, int hy))
            MapMarkers.Draw(layer, "M1_colony_normal", size, Middle((hx, hy)), middleAnchor: true);   // in the middle of its cell (step 59b)
        // The selected party (step 54): the picking brackets round its marker.
        if (selectedParty is int chosen && chosen < Parties.Count)
            MapMarkers.Draw(layer, "M5_pick_land_way", size, Screen(Parties[chosen].At.X, Parties[chosen].At.Y) - new Vector2(0, size / 2), middleAnchor: true);
        foreach (var (at, _, look) in Parties)
            MapMarkers.Draw(layer, look switch
            {
                PartyLook.Camping => "M2_party_camping",
                PartyLook.Waiting => "M2_party_waiting",
                PartyLook.Homeward => "M2_party_homeward",
                _ => "M2_party_walking",
            }, size, Screen(at.X, at.Y));
        // Picking (step 44b2b): brackets round the cell under the mouse, with a cross when no way by land reaches it;
        // and (step 44c2b, the maintainer's choice) the cell itself outlined on its own edges, a dark line with a light
        // one inside, once a cell is big enough on screen to tell its edges (4 pixels).
        // The same for the cell whose box is open (step 51a2), so it stays marked when the mouse moves on.
        foreach (var marked in new (int X, int Y)?[] { chosenCell, chosenCell == hover ? null : hover })
        {
            if (marked is not var (ox, oy))
                continue;
            var corner = Screen(ox, oy);
            var cellBox = new Rect2(corner.Round(), (Screen(ox + 1, oy + 1) - corner).Round());
            if (cellBox.Size.X >= 4)
            {
                layer.DrawRect(cellBox.Grow(1), Ledger.Ink, false, 2);
                layer.DrawRect(cellBox, Ledger.Focus, false, 1);
            }
            MapMarkers.Draw(layer, (marked == hover ? noWay : ChosenNoWay) ? "M5_pick_no_land_way" : "M5_pick_land_way", size, Middle((ox, oy)), middleAnchor: true);
        }

        foreach (var site in Sites ? world.FoundingSites : Array.Empty<FoundingSite>())
        {
            var anchor = Middle((site.X, site.Y));
            string state = site.Site == chosenSite ? "chosen" : site.Site == hoverSite ? "hover" : "normal";
            MapMarkers.Draw(layer, "M6_founding_" + state, size, anchor);
            MapMarkers.DrawNumber(layer, site.Site, size, anchor);
        }
        layer.DrawSetTransformMatrix(Transform2D.Identity);
    }

    // The settlements of the year shown (step 49b, MapSettlements): each picture at its own size, centred on its
    // cell, in screen pixels like the markers.
    void DrawTownPictures(Node2D layer, Transform2D toScreen)
    {
        int size = markerSize;
        layer.DrawSetTransformMatrix(toScreen.AffineInverse());
        foreach (var town in towns)
        {
            var middle = toScreen * new Vector2(town.X + 0.5f, town.Y + 0.5f);
            if (MapSettlements.Picture(world, town, size) is Texture2D picture)
                MapSettlements.Draw(layer, picture, size, middle);
            else
            {
                // No picture for its set: a dot in its faction's colour (a ring for a ruin), as the atlas draws it.
                var colour = new Color(0.53f, 0.53f, 0.53f);
                if (town.Faction is int f && f < world.Factions.Count)
                    colour = Color.Color8(world.Factions[f].Red, world.Factions[f].Green, world.Factions[f].Blue);
                float radius = size / 6f;
                if (!town.Ruined)
                    layer.DrawCircle(middle, radius, colour);
                layer.DrawArc(middle, radius, 0, Mathf.Tau, 24, new Color(0.12f, 0.12f, 0.12f), 1);
            }
        }
        layer.DrawSetTransformMatrix(Transform2D.Identity);
    }
}
