// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using Godot;
using WardensReckoning.World;

namespace WardensReckoning.UI;

/// <summary>
/// The map of one year: the terrain, the borders over the land, the towns with their pictures, and the export's
/// founding sites (step 18a: white diamonds with their numbers, where the player may found a colony).
/// One map cell is one unit here, so the map is Size units wide and the camera zooms in on it.
/// </summary>
public partial class MapView : Node2D
{
    readonly ExportedWorld world;
    readonly bool[] land;
    readonly byte[] borderBytes;
    readonly Dictionary<string, Texture2D?> sprites = new();
    readonly float side;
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

    /// <summary>The colony's place on the world, drawn as a brass square (step 48), or null.</summary>
    public (int X, int Y)? Home { get; init; }

    /// <summary>Where the colony's expeditions head (step 44b1): each drawn as a brass ring.</summary>
    public IReadOnlyList<(int X, int Y)> Destinations { get; init; } = Array.Empty<(int, int)>();

    /// <summary>The colony's parties on the world map (step 44b2): where each is, and the cells of its way still
    /// ahead. Drawn as a brass triangle with a dark edge, its way as a line.</summary>
    public IReadOnlyList<((double X, double Y) At, IReadOnlyList<(int X, int Y)> Ahead)> Parties { get; init; } =
        Array.Empty<((double, double), IReadOnlyList<(int, int)>)>();

    /// <summary>Picking a cell (step 44b1, an expedition's destination): a left click anywhere gives its cell
    /// (CellClicked) instead of opening a site or a town.</summary>
    public bool PickingCell { get; init; }

    /// <summary>Called when the player picks a cell while `PickingCell`.</summary>
    public event Action<(int X, int Y)>? CellClicked;

    /// <summary>Called when the mouse moves onto another cell while `PickingCell` (step 44b2b), or off the world
    /// (null).</summary>
    public event Action<(int X, int Y)?>? CellHovered;

    (int X, int Y)? hover;
    IReadOnlyList<(int X, int Y)> preview = Array.Empty<(int, int)>();

    /// <summary>The cell under the mouse while picking (step 44b2b): outlined in brass with a dark edge.</summary>
    public (int X, int Y)? Hover
    {
        get => hover;
        set { hover = value; townLayer?.QueueRedraw(); }
    }

    /// <summary>The way a party would take to the cell under the mouse (step 44b2b): drawn as a faint line.</summary>
    public IReadOnlyList<(int X, int Y)> Preview
    {
        get => preview;
        set { preview = value; townLayer?.QueueRedraw(); }
    }

    public MapView() : this(null!) { }

    public MapView(ExportedWorld world)
    {
        this.world = world;
        land = world == null ? Array.Empty<bool>() : Pictures.Land(world);
        borderBytes = new byte[world == null ? 0 : world.Size * world.Size * 4];
        side = world == null ? 10 : (float)MapYear.SpriteSide(world.Size);
    }

    public override void _Ready()
    {
        var terrain = new Sprite2D { Centered = false, TextureFilter = TextureFilterEnum.Nearest };
        var image = Image.LoadFromFile(world.PathOf("terrain.png"));
        if (image != null)
            terrain.Texture = ImageTexture.CreateFromImage(image);
        else
            GD.PushWarning("This world has no terrain.png: export it again with the newer generator.");
        AddChild(terrain);

        borders = new Sprite2D { Centered = false, TextureFilter = TextureFilterEnum.Nearest };
        AddChild(borders);
        // A node draws itself before its children, so the towns get a child of their own, added last: on top.
        townLayer = new Node2D();
        townLayer.Draw += DrawTowns;
        AddChild(townLayer);
        ShowYear(world.Years);
    }

    /// <summary>Called when the player clicks a town on the map (the topmost town under the mouse).</summary>
    public event Action<TownDrawing>? TownClicked;

    /// <summary>Called when the player clicks a founding site on the map (a site is picked before a town under it).</summary>
    public event Action<FoundingSite>? SiteClicked;

    public override void _UnhandledInput(InputEvent @event)
    {
        // Picking (step 44b2b): the cell under the mouse, each time it moves onto another.
        if (PickingCell && @event is InputEventMouseMotion)
        {
            var at = GetGlobalMousePosition();
            int hx = (int)Math.Floor(at.X), hy = (int)Math.Floor(at.Y);
            (int X, int Y)? cell = hx >= 0 && hy >= 0 && hx < world.Size && hy < world.Size ? (hx, hy) : null;
            if (cell != hover)
                CellHovered?.Invoke(cell);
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
        else if (SiteAt(point) is FoundingSite site)
            SiteClicked?.Invoke(site);
        else if (TownAt(point) is TownDrawing town)
            TownClicked?.Invoke(town);
        else
            return;
        GetViewport().SetInputAsHandled();
    }

    // How big a site's diamond is, in map cells: at least a cell and a half, so it can be clicked when zoomed out.
    float SiteSize => Math.Max(1.5f, side * 0.6f);

    /// <summary>The founding site whose diamond is at map point `point`, or null.</summary>
    public FoundingSite? SiteAt(Vector2 point) => !Sites ? null :
        world.FoundingSites.FirstOrDefault(s => Math.Abs(point.X - (s.X + 0.5f)) + Math.Abs(point.Y - (s.Y + 0.5f)) <= SiteSize);

    /// <summary>The town drawn at map point `point` in the year shown (the topmost, as drawn last), or null.</summary>
    public TownDrawing? TownAt(Vector2 point) => Hidden ? null : MapYear.TownAt(towns, point.X, point.Y, side);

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
        Pictures.BordersInto(borderBytes, world, world.Borders(Year), land, (byte)Settings.BorderAlpha);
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

    // Draws every town on townLayer (its Draw signal calls this whenever it is asked to redraw), then the
    // founding sites over them.
    void DrawTowns()
    {
        var layer = townLayer!;
        DrawTownPictures(layer);
        var font = ThemeDB.FallbackFont;
        float size = SiteSize;
        float mark = size * 0.6f;                       // the colony's own marks, smaller than a site's diamond
        // The colony's place (step 48): a brass square with a dark edge, so it shows on any land.
        if (Home is var (hx, hy))
        {
            var square = new Rect2(hx + 0.5f - mark, hy + 0.5f - mark, 2 * mark, 2 * mark);
            layer.DrawRect(square, Ledger.Brass);
            layer.DrawRect(square, Ledger.Ink, false, mark * 0.25f);
        }
        // The parties (step 44b2): the way ahead as a dark line with brass inside, the party as a triangle.
        foreach (var (at, ahead) in Parties)
        {
            var points = new[] { new Vector2((float)at.X, (float)at.Y) }.Concat(ahead.Select(c => new Vector2(c.X + 0.5f, c.Y + 0.5f))).ToArray();
            if (points.Length > 1)
            {
                layer.DrawPolyline(points, Ledger.Ink, mark * 0.4f);
                layer.DrawPolyline(points, Ledger.Brass, mark * 0.2f);
            }
            var p = points[0];
            var triangle = new[] { p + new Vector2(0, -mark * 1.2f), p + new Vector2(mark, mark * 0.8f), p + new Vector2(-mark, mark * 0.8f) };
            layer.DrawColoredPolygon(triangle, Ledger.Brass);
            layer.DrawPolyline(triangle.Append(triangle[0]).ToArray(), Ledger.Ink, mark * 0.25f);
        }
        // Picking (step 44b2b): the way a party would take, faint, and the cell under the mouse, outlined.
        // The outline is the cell itself when zoomed in, and grows with the marks when zoomed out, so it can be seen.
        if (preview.Count > 1)
            layer.DrawPolyline(preview.Select(c => new Vector2(c.X + 0.5f, c.Y + 0.5f)).ToArray(), new Color(Ledger.Parchment, 0.6f), Math.Max(0.3f, mark * 0.3f));
        if (hover is var (ox, oy))
        {
            float half = Math.Max(0.5f, mark);
            var cell = new Rect2(ox + 0.5f - half, oy + 0.5f - half, 2 * half, 2 * half);
            layer.DrawRect(cell, Ledger.Ink, false, half * 0.35f);
            layer.DrawRect(cell, Ledger.Brass, false, half * 0.18f);
            if (half > 0.5f)
                layer.DrawRect(new Rect2(ox, oy, 1, 1), Ledger.Parchment);      // the cell itself, filled
        }
        // Where expeditions head (step 44b1): a brass ring with a dark edge.
        foreach (var (dx, dy) in Destinations)
        {
            var middle = new Vector2(dx + 0.5f, dy + 0.5f);
            layer.DrawArc(middle, mark, 0, Mathf.Tau, 24, Ledger.Ink, mark * 0.5f);
            layer.DrawArc(middle, mark, 0, Mathf.Tau, 24, Ledger.Brass, mark * 0.3f);
        }
        foreach (var site in Sites ? world.FoundingSites : Array.Empty<FoundingSite>())
        {
            var middle = new Vector2(site.X + 0.5f, site.Y + 0.5f);
            var diamond = new[] { middle + new Vector2(0, -size), middle + new Vector2(size, 0), middle + new Vector2(0, size), middle + new Vector2(-size, 0) };
            layer.DrawColoredPolygon(diamond, new Color(0.98f, 0.97f, 0.92f));
            layer.DrawPolyline(diamond.Append(diamond[0]).ToArray(), new Color(0.1f, 0.1f, 0.1f), size * 0.15f);
            // The number, at a size of its own (fonts are drawn in pixels, so it is drawn small and scaled up).
            string number = site.Site.ToString();
            float scale = size / 12f;
            layer.DrawSetTransform(middle, 0, new Vector2(scale, scale));
            float width = font.GetStringSize(number, HorizontalAlignment.Left, -1, 14).X;
            layer.DrawString(font, new Vector2(-width / 2, 5), number, HorizontalAlignment.Left, -1, 14, new Color(0.1f, 0.1f, 0.1f));
            layer.DrawSetTransform(Vector2.Zero, 0, Vector2.One);
        }
    }

    void DrawTownPictures(Node2D layer)
    {
        foreach (var town in towns)
        {
            var picture = Sprite(town);
            var middle = new Vector2(town.X + 0.5f, town.Y + 0.5f);
            if (picture != null)
                layer.DrawTextureRect(picture, new Rect2(middle - new Vector2(side, side) / 2, new Vector2(side, side)), false);
            else
            {
                // No picture for its set: a dot in its faction's colour (a ring for a ruin), as the atlas draws it.
                var colour = new Color(0.53f, 0.53f, 0.53f);
                if (town.Faction is int f && f < world.Factions.Count)
                    colour = Color.Color8(world.Factions[f].Red, world.Factions[f].Green, world.Factions[f].Blue);
                float radius = Math.Max(2, side / 6);
                if (!town.Ruined)
                    layer.DrawCircle(middle, radius, colour);
                layer.DrawArc(middle, radius, 0, Mathf.Tau, 24, new Color(0.12f, 0.12f, 0.12f), 0.5f);
            }
        }
    }

    // The first of the town's picture files that exists, loaded once and kept (ruins dimmed as the generator dims them).
    Texture2D? Sprite(TownDrawing town)
    {
        foreach (var file in MapYear.SpriteFiles(world, town))
        {
            string key = file + (town.Ruined ? "#dim" : "");
            if (!sprites.TryGetValue(key, out var texture))
            {
                texture = null;
                string path = world.PathOf(file);
                if (File.Exists(path) && Image.LoadFromFile(path) is Image image)
                {
                    if (town.Ruined && world.RuinDim > 0)
                    {
                        image.Convert(Image.Format.Rgba8);
                        image = Image.CreateFromData(image.GetWidth(), image.GetHeight(), false, Image.Format.Rgba8,
                                                     Pictures.Dimmed(image.GetData(), world.RuinDim));
                    }
                    texture = ImageTexture.CreateFromImage(image);
                }
                sprites[key] = texture;
            }
            if (texture != null)
                return texture;
        }
        return null;
    }
}
