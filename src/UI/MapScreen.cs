// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using Godot;
using WardensReckoning.Colony;
using WardensReckoning.Sim;
using WardensReckoning.World;

namespace WardensReckoning.UI;

/// <summary>
/// The screen while a world is open: the map with its camera, a bar at the bottom to run the years and pick
/// the year shown, the factions alive that year on the right, and the in-game menu (Esc).
/// With a game (a world exported with "continue"), the years run on: Next year runs one, Play runs them one
/// after another. Without one (an older export), the world can only be looked at.
/// The export's founding sites (step 18a) are on the map as numbered survey tags (step 44c2, MapMarkers) and listed on the right; picking one
/// shows what it is like and offers to found a colony there.
///
/// The hidden world (step 38, library Review 52, adopted 3 Dec 2026): unless the game shows the whole world, the
/// founders know only the land. The map shows the terrain and the founding sites, without borders or towns; the
/// year bar and the factions' list are gone; the book holds only the founders and their rumours. With "Show the whole
/// world" everything is as before.
///
/// The founders (step 44a, library Review 58): drawn once per game by `FoundingSeed` (Founders.Draw), the same at
/// every site. The founding offer lists them, each with their past and what they heard, seen from that site.
///
/// Looking only (step 42, library Review 56; on the colony bar since step 43, Review 57; in every game since step 48,
/// Review 59): the colony bar's "World" (or M) opens this screen over the colony with `back` given. The world is shown
/// as it stands, with the years it has run beside the colony, and the colony's place as its camp (MapMarkers); no founding
/// sites, and nothing can be run, founded or saved from it. With the world hidden, only the land and the colony, and
/// the book holds the colony's founders and what they told. Back, Esc or M return to the colony.
///
/// "Show the whole world" (step 48, Review 59) is a row in the settings: turned on or off from this screen's menu, the
/// screen is made again when the settings close, as the game now shows it (the same founders: `FoundingSeed` kept).
/// </summary>
public partial class MapScreen : Node
{
    readonly Main main;
    readonly ExportedWorld world;
    readonly Game? game;
    readonly string note;
    // Whether the whole world is shown (step 38); else only the land, the sites and the rumours.
    readonly bool whole;
    IReadOnlyList<Founder>? party;
    MapView? map;
    HSlider? slider;
    Label? yearLabel;
    Button? play;
    Button? next;
    VBoxContainer? legend;
    int wanted = -1;
    bool playing;
    BookPanel? book;
    IReadOnlyList<BookEntry>? exportBook;   // the book of a world that can only be looked at (no game to add to it)
    double untilNextYear;
    Control? siteBox;
    CanvasLayer? hudLayer;
    // Looking only (step 42): what to do to go back; null for the ordinary map screen.
    readonly Action? back;
    // Looking only from a colony (step 48): the colony's place, and its founders' rumours for the hidden world's book.
    readonly (int X, int Y)? home;
    Label? hoverWords;          // what the cell under the mouse means (step 44b2b; from a colony, step 51a2)
    readonly IReadOnlyList<BookPanel.Rumours>? told;

    /// <summary>Picking an expedition's destination (step 44b1): the cell clicked is given to this, and the map
    /// closes. Null for looking only.</summary>
    public Action<(int X, int Y)>? Pick { get; init; }

    /// <summary>What a cell means, in words, and the way a party would take there (null: none).</summary>
    /// <param name="Short">One line, shown in the legend while the mouse is over the cell: "(66, 141): to the east,
    /// about 7 days there and back."</param>
    /// <param name="More">What is known of the cell besides (step 51a2: what it holds, a camp left there), shown with
    /// Short in the box a click opens; "" for nothing more.</param>
    public sealed record CellWords(string Short, string More, IReadOnlyList<(int X, int Y)>? Way);

    /// <summary>From a colony (step 44b2b; on every world map since step 51a2): what a cell means. Null: cells are not
    /// described (the map of a world without a colony).</summary>
    public Func<(int X, int Y), CellWords>? Describe { get; init; }

    /// <summary>The colony's expeditions' destinations, drawn on the map (step 44b1), and whether a party has got
    /// there (step 44c2).</summary>
    public IReadOnlyList<(int X, int Y, bool Reached)> Destinations { get; init; } = Array.Empty<(int, int, bool)>();

    /// <summary>The camps parties left, kept by the colony (step 50), drawn faded.</summary>
    public IReadOnlyList<(int X, int Y)> LeftCamps { get; init; } = Array.Empty<(int, int)>();

    /// <summary>Called when a party's marker is clicked (step 49): its place in `Parties`. Only from a colony.</summary>
    public Action<int>? PartyPicked { get; init; }

    /// <summary>Called when a cell is right-clicked (step 54, library Review 63 G4): the cell and the screen point.
    /// Only from a colony.</summary>
    public Action<(int X, int Y), Vector2>? CellOrdered { get; init; }

    /// <summary>Called when the player clicks where there is nothing to click (step 54: the selection is dropped).</summary>
    public Action? NothingClicked { get; init; }

    /// <summary>From a colony in the hidden world (step 59, the map pilot): whether the colony has seen a cell, and a
    /// number that changes when it sees more. Null: no fog.</summary>
    public Func<int, int, bool>? Seen { get; init; }
    public Func<int>? SeenVersion { get; init; }

    // The map pilot's lines in the legend (step 59): which cells and which fog are shown, and the keys that switch them.
    Label? pilotView, pilotGrid, pilotPolitics, pilotCells, pilotFog, pilotRelief;

    // The pilot's two switches (library Review 65 L8): T for the cells, F for the fog; kept in the settings.
    void SwitchPilot(bool cells)
    {
        if (cells)
            map!.Tiles = Settings.MapPilotTiles = !Settings.MapPilotTiles;
        else
            map!.Parchment = Settings.MapPilotParchment = !Settings.MapPilotParchment;
        Settings.Save();
        ShowPilot();
    }

    void ShowPilot()
    {
        bool painted = Settings.MapPainted;
        if (pilotView != null)
            pilotView.Text = "V  Map: " + (painted ? "painted" : "plain");
        if (pilotGrid != null)
        {
            pilotGrid.Visible = painted;
            pilotGrid.Text = "G  Grid: " + (Settings.MapGrid ? "on" : "off");
        }
        if (pilotPolitics != null)
        {
            pilotPolitics.Visible = painted;
            pilotPolitics.Text = "P  Who holds the land: " + (Settings.MapPolitics ? "on" : "off");
        }
        if (pilotCells != null)
            pilotCells.Visible = !painted;
        if (pilotRelief != null)
            pilotRelief.Visible = !painted;
        if (pilotCells != null)
            pilotCells.Text = "T  Cells: " + (Settings.MapPilotTiles
                ? "picture tiles" + (MapView.TilesDelivered ? " (the art desk's sample; other land as squares)" : " (no sample tiles yet: squares)")
                : "colour squares with a grid");
        if (pilotFog != null)
            pilotFog.Text = "F  Not seen: " + (Settings.MapPilotParchment ? "hidden" : "broad terrain");
        if (pilotRelief != null)
            pilotRelief.Text = "R  Relief: " + (Settings.MapRelief ? "on" : "off");
    }

    /// <summary>The colony being played, from a colony (step 55): the book is then its own record, in tabs.</summary>
    public WardensReckoning.Colony.Colony? Colony { get; init; }

    /// <summary>Opens the book at tab `tab` (step 55: "Read the journal").</summary>
    public void OpenBook(BookPanel.Tab tab)
    {
        book!.ShowYear(map!.Year);
        book.ShowTab(tab);
    }

    /// <summary>Selects the party at `index` in `Parties` (drawn with brackets), or none.</summary>
    public void Select(int? index) => map.SelectedParty = index;

    /// <summary>The words for the bar while time runs on the map (step 49): the speed, and why it paused. Null: the
    /// map pauses the game, as before.</summary>
    public Func<string>? Running { get; init; }
    Label? runningLabel;

    /// <summary>Puts the colony's markers where they are now (step 49, as time runs on the map).</summary>
    public void Refresh(IReadOnlyList<(int X, int Y, bool Reached)> destinations,
                        IReadOnlyList<((double X, double Y) At, IReadOnlyList<(int X, int Y)> Ahead, PartyLook Look)> parties,
                        IReadOnlyList<(int X, int Y)> leftCamps)
    {
        map.LeftCamps = leftCamps;
        map.Destinations = destinations;
        map.Parties = parties;
    }

    Control? partyBox;

    // The button that picks the cell in its box, while picking.
    const string PickWords = "\u201cHead here\u201d";

    // Picking on the open map (step 51a3: "Send on to" from a party's box): what a click picks for, what a cell means
    // meanwhile, and the line the legend shows. Null: not picking on the open map.
    Action<(int X, int Y)>? sendingOn;
    Func<(int X, int Y), CellWords>? sendDescribe;
    string? sendHint;

    // What a cell means just now: as for the cell picked on the open map, or as ever.
    Func<(int X, int Y), CellWords>? DescribeNow => sendDescribe ?? Describe;

    // The legend's line before the mouse is over a cell.
    string HoverHint => sendHint ?? "Move the mouse over the map; click a cell to see what is known of it.";

    /// <summary>Picks a cell on this map, at its zoom, without closing it (step 51a3): `hint` is the legend's line
    /// ("Click the cell to send Ka on to."), `describe` what each cell means meanwhile, and `pick` is given the cell
    /// once the player presses "Send here" in its box. Esc stops picking.</summary>
    public void PickOnMap(string hint, Action<(int X, int Y)> pick, Func<(int X, int Y), CellWords> describe)
    {
        CloseMenu();
        ShowBox(null);
        sendingOn = pick;
        sendDescribe = describe;
        sendHint = hint + " Esc: stop choosing.";
        map!.PickingCell = true;
        map.Hover = null;
        if (hoverWords != null)
            hoverWords.Text = HoverHint;
    }

    /// <summary>Stops picking on the open map (step 51a3): clicks show cells' boxes again.</summary>
    public void StopPicking()
    {
        sendingOn = null;
        sendDescribe = null;
        sendHint = null;
        map!.PickingCell = Pick != null;
        map.Hover = null;
        map.Preview = Array.Empty<(int, int)>();
        if (hoverWords != null)
            hoverWords.Text = HoverHint;
    }

    /// <summary>Shows `words` in a box over the map with a Close button (step 51a3: what came of sending a party on).</summary>
    public void ShowNote(string words)
    {
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 8);
        var line = new Label { Text = words, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        line.AddThemeFontSizeOverride("font_size", 13);
        column.AddChild(line);
        var close = new Button { Text = "Close", SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin };
        close.Pressed += () => ShowBox(null);
        column.AddChild(close);
        ShowBox(column);
    }

    /// <summary>A cell's box (step 51a2): where it is and how far, what is known of it, and while picking the button
    /// that picks it. The cell stays outlined while the box is open.</summary>
    public void ShowCell((int X, int Y) cell)
    {
        if (DescribeNow is not { } describe)
            return;
        var said = describe(cell);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 8);
        column.AddChild(Ledger.Label("Cell (" + cell.X + ", " + cell.Y + ")", 18));
        Label Line(string text, int size)
        {
            var line = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart };
            line.AddThemeFontSizeOverride("font_size", size);
            column.AddChild(line);
            return line;
        }
        Line(said.Short, 13);
        if (said.More != "")
            Line(said.More, 13);
        var buttons = new HBoxContainer();
        buttons.AddThemeConstantOverride("separation", 8);
        if (sendingOn != null)
        {
            var send = new Button { Text = "Send here", TooltipText = "Send the party on to this cell" };
            send.Pressed += () =>
            {
                var picked = sendingOn;
                StopPicking();
                ShowBox(null);
                picked(cell);
            };
            buttons.AddChild(send);
        }
        else if (Pick != null)
        {
            var pick = new Button { Text = "Head here", TooltipText = "Pick this cell" };
            pick.Pressed += () =>
            {
                Pick(cell);
                back?.Invoke();
            };
            buttons.AddChild(pick);
        }
        var close = new Button { Text = "Close" };
        close.Pressed += () => ShowBox(null);
        buttons.AddChild(close);
        column.AddChild(buttons);
        ShowBox(column);
        map!.Chosen = cell;
        map.ChosenNoWay = said.Way == null;
    }

    /// <summary>Shows `content` in a box over the map (step 49: a party's box), replacing the one shown; null closes it.</summary>
    public void ShowBox(Control? content)
    {
        if (map != null)
            map.Chosen = null;                          // a cell's box (ShowCell) marks its cell; any other box does not
        partyBox?.QueueFree();
        partyBox = null;
        if (content == null)
            return;
        var panel = new PanelContainer { CustomMinimumSize = new Vector2(360, 0) };
        panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopLeft);
        panel.Position = new Vector2(16, 16);
        panel.AddChild(content);
        hudLayer!.AddChild(panel);
        partyBox = panel;
    }

    /// <summary>
    /// Shows a small menu (step 54b, the order menu) with its top left corner at screen point `at`, kept on screen; any
    /// menu shown before goes. It is a plain panel on the map's own layer, not a Godot popup window: a popup keeps the
    /// click that closes it, so the next right click on the map was lost (the maintainer's check of 08-12-2026).
    /// Esc or a left click on the map closes it (CloseMenu).
    /// </summary>
    public void ShowMenu(Control content, Vector2 at)
    {
        CloseMenu();
        var panel = new PanelContainer();
        panel.AddChild(content);
        hudLayer!.AddChild(panel);
        var size = panel.GetCombinedMinimumSize();
        var screen = GetViewport().GetVisibleRect().Size;
        panel.Position = new Vector2(Math.Clamp(at.X, 0, Math.Max(0, screen.X - size.X)), Math.Clamp(at.Y, 0, Math.Max(0, screen.Y - size.Y)));
        menu = panel;
    }

    /// <summary>Closes the menu ShowMenu showed, if it is open.</summary>
    public void CloseMenu()
    {
        menu?.QueueFree();
        menu = null;
    }

    PanelContainer? menu;

    /// <summary>The colony's parties on the world map, where each is, its way ahead (step 44b2) and how it looks
    /// (step 44c2).</summary>
    public IReadOnlyList<((double X, double Y) At, IReadOnlyList<(int X, int Y)> Ahead, PartyLook Look)> Parties { get; init; } =
        Array.Empty<((double, double), IReadOnlyList<(int, int)>, PartyLook)>();

    /// <summary>The world shown.</summary>
    public ExportedWorld World => world;

    /// <summary>The game on it, or null when it can only be looked at: a colony founded here joins it (step 42).</summary>
    public Game? Game => game;

    /// <summary>The seed of the colony founded from this screen (step 44a): drawn when the world is opened, so the
    /// founders are the same at every site.</summary>
    public long FoundingSeed { get; init; }

    /// <summary>The founders and what they know (step 44a), drawn the first time they are asked for; null without the
    /// colony's content.</summary>
    public IReadOnlyList<Founder>? FoundingParty =>
        party ??= main?.Content is WardensReckoning.Colony.Content content ? Founders.Draw(world, game, FoundingSeed, content) : null;

    // The book's rumours, before a site is chosen (the hidden world): each founder's name, their past, and what they
    // heard, seen from the middle of the world.
    List<BookPanel.Rumours> RumourLines()
    {
        if (FoundingParty is not { } founders || main.Content is not { } content)
            return new List<BookPanel.Rumours>();
        return founders.Select(f => new BookPanel.Rumours(
                           f.Past.Name, Founders.PastOnTheMap(f.Past, world.Size)[(f.Past.Name.Length + 2)..],
                           f.Rumours.Select(r => Founders.WordsOnTheMap(r, world.Size, content.Rumours)).ToList()))
                       .ToList();
    }

    public MapScreen() : this(null!, null!, null, "", true) { }

    /// <summary>`game` is null when the world cannot be played on; `note` then says why. `whole`: whether the whole
    /// world is shown, or only what the founders know (step 38). Looking only from a colony: `back`, and the colony's
    /// place (`home`) and its founders' rumours (`told`).</summary>
    public MapScreen(Main main, ExportedWorld world, Game? game, string note, bool whole, Action? back = null,
                     (int X, int Y)? home = null, IReadOnlyList<BookPanel.Rumours>? told = null)
    {
        this.back = back;
        this.home = home;
        this.told = told;
        this.main = main;
        this.world = world;
        this.game = game;
        this.note = note;
        this.whole = whole;
    }

    public override void _Ready()
    {
        // The screen is laid out in rows and columns, so nothing covers the map: the book on the left (when
        // open), the map in the middle, the factions on the right, and the bar along the bottom. The map is drawn
        // in a SubViewport of its own: a picture inside the layout, with its own camera, that takes the room the
        // panels leave and grows when the book is closed.
        var hud = new CanvasLayer();
        if (back != null)
        {
            // Looking only: over the colony and its menu (layer 10), and working while the colony is paused.
            hud.Layer = 20;
            ProcessMode = ProcessModeEnum.Always;
        }
        AddChild(hud);
        hudLayer = hud;
        if (back != null)
        {
            // Looking only: an opaque backdrop, so the colony behind does not show through the panels.
            var backdrop = new ColorRect { Color = new Color(0.1f, 0.1f, 0.1f) };
            backdrop.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            hud.AddChild(backdrop);
        }
        var screen = new VBoxContainer();
        screen.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        screen.AddThemeConstantOverride("separation", 0);
        hud.AddChild(screen);
        var middle = new HBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        middle.AddThemeConstantOverride("separation", 0);
        screen.AddChild(middle);

        // The book, on the left: the whole book or one faction's history (BookPanel.cs).
        book = new BookPanel(world, () => game?.BookEntries ?? (exportBook ??= Book.FromExport(world)),
                             whole ? null : told ?? RumourLines(),
                             Colony is { } playing ? new BookPanel.ColonyPages(playing, told ?? RumourLines(), whole) : null);
        middle.AddChild(book);

        var frame = new SubViewportContainer { Stretch = true, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                                               SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        middle.AddChild(frame);
        var view = new SubViewport { HandleInputLocally = true };
        frame.AddChild(view);
        map = new MapView(world) { Hidden = !whole, Sites = back == null, Home = home, Destinations = Destinations, Parties = Parties, LeftCamps = LeftCamps, PickingCell = Pick != null,
                           Pilot = back != null && home != null, Seen = Seen, SeenVersion = SeenVersion,
                           Tiles = Settings.MapPilotTiles, Parchment = Settings.MapPilotParchment, Relief = Settings.MapRelief, Painted = Settings.MapPainted, Grid = Settings.MapGrid,
                           Politics = Settings.MapPolitics };
        // A click on a cell (step 51a2, the maintainer's choice): a box with what is known of it. While picking, the box
        // has the button that picks it; without a Describe (no colony), a click picks at once, as before.
        // CellClicked comes only while picking (from the start, or on the open map, step 51a3), CellLooked otherwise.
        map.CellClicked += cell =>
        {
            if (DescribeNow != null)
                ShowCell(cell);
            else if (Pick != null)
            {
                Pick(cell);
                back?.Invoke();
            }
        };
        if (Describe != null)
            map.CellLooked += ShowCell;
        // The cell under the mouse (step 44b2b; on every map from a colony, step 51a2): outlined, the way there drawn
        // faintly, and its short line written in the legend, worked out again only when the mouse reaches another cell.
        if (Describe != null)
            map.CellHovered += cell =>
            {
                map.Hover = cell;
                var said = cell is var (x, y) ? DescribeNow!((x, y)) : new CellWords("Off the world.", "", null);
                map.Preview = said.Way ?? (IReadOnlyList<(int X, int Y)>)Array.Empty<(int, int)>();
                map.NoWay = cell != null && said.Way == null;
                if (hoverWords != null)
                    hoverWords.Text = said.Short;
            };
        map.TownClicked += town => { if (whole && town.Faction is int f) OpenFaction(f); };
        if (PartyPicked != null && Pick == null)
            map.PartyClicked += i => PartyPicked(i);
        if (CellOrdered != null && Pick == null)
            map.CellRightClicked += (cell, at) => { if (sendingOn == null) CellOrdered(cell, at); };
        if (NothingClicked != null && Pick == null)
            map.ClickedNothing += () => { CloseMenu(); NothingClicked(); };
        if (back == null)
            map.SiteClicked += OpenSite;
        view.AddChild(map);
        // From the colony (step 44c2b, the maintainer's choice), the map opens close over the colony, a world cell 11
        // screen pixels wide, so the cells near it can be told apart; zoom out (the wheel) for the whole world.
        view.AddChild(new MapCamera(world.Size) { Start = back != null && home is var (hx, hy) ? (new Vector2(hx + 0.5f, hy + 0.5f), Settings.MapOpenZoom) : null });

        var side = new PanelContainer { CustomMinimumSize = new Vector2(300, 0), Visible = !PanelHidden };
        middle.AddChild(side);
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        side.AddChild(scroll);
        legend = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        scroll.AddChild(legend);

        var bar = new PanelContainer { CustomMinimumSize = new Vector2(0, 48) };
        screen.AddChild(bar);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 12);
        bar.AddChild(row);
        play = new Button { Text = "Play", CustomMinimumSize = new Vector2(80, 0), Disabled = game == null,
                            FocusMode = Control.FocusModeEnum.None,
                            TooltipText = game == null ? note : "Run the years on, one after another (Space)" };
        play.Pressed += TogglePlay;
        row.AddChild(play);
        next = new Button { Text = "Next year", Disabled = game == null, FocusMode = Control.FocusModeEnum.None,
                            TooltipText = game == null ? note : "Run one year (N)" };
        next.Pressed += () => RunYears(1);
        row.AddChild(next);
        // The panel on the right folds away for more map (step 44c2b), and stays so until shown again (this run).
        var panelButton = new Button { Text = PanelHidden ? "Show panel" : "Hide panel", FocusMode = Control.FocusModeEnum.None,
                                       TooltipText = "Fold away the panel on the right for more map, or bring it back (L)" };
        panelButton.Pressed += () => TogglePanel(side, panelButton);
        togglePanel = () => TogglePanel(side, panelButton);
        row.AddChild(panelButton);
        var bookButton = new Button { Text = "Book", FocusMode = Control.FocusModeEnum.None,
                                      TooltipText = "Everything that happened (B); click a faction or a town for its own history" };
        bookButton.Pressed += () => { book.ShowYear(map.Year); book.Toggle(); };
        row.AddChild(bookButton);
        yearLabel = new Label { CustomMinimumSize = new Vector2(130, 0), VerticalAlignment = VerticalAlignment.Center };
        row.AddChild(yearLabel);
        // Time running on the map (step 49): the speed, and why it paused, on the bar.
        if (Running != null)
        {
            runningLabel = new Label { VerticalAlignment = VerticalAlignment.Center };
            runningLabel.AddThemeColorOverride("font_color", Ledger.Brass);
            row.AddChild(runningLabel);
        }
        slider = new HSlider { MinValue = 0, MaxValue = world.Years, Step = 1, Value = world.Years,
                               SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                               SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
                               FocusMode = Control.FocusModeEnum.None };   // so the arrow keys keep moving the map
        // Dragging gives many values a second; the map is redrawn once a frame, with the newest.
        slider.ValueChanged += value => wanted = (int)value;
        row.AddChild(slider);
        row.AddChild(new Label { Text = Title(), VerticalAlignment = VerticalAlignment.Center });
        if (!whole)
        {
            // The hidden world (step 38): no years to run or look back on, only the book of rumours.
            play.Visible = next.Visible = yearLabel.Visible = false;
            slider.Visible = false;
            bookButton.Text = "Rumours";
            bookButton.TooltipText = "What the founders heard before setting out (B)";
            // The title takes the room the slider left, so it stays at the right.
            row.GetChild<Label>(row.GetChildCount() - 1).SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            row.GetChild<Label>(row.GetChildCount() - 1).HorizontalAlignment = HorizontalAlignment.Right;
        }

        if (back != null)
        {
            // Looking only: nothing to run, and a way back instead of the in-game menu.
            play.Visible = next.Visible = false;
            var leave = new Button { Text = "Back", FocusMode = Control.FocusModeEnum.None, TooltipText = "Back to the colony (Esc or M)" };
            leave.Pressed += back;
            row.AddChild(leave);
            row.MoveChild(leave, 0);
        }
        else
        {
            var menuLayer = new CanvasLayer { Layer = 10 };
            AddChild(menuLayer);
            var menu = new PauseMenu(main, game == null ? null : Save)
            {
                // "Show the whole world" for this game (step 48): when the settings close, the screen is made again
                // as the game now shows it.
                Whole = game == null ? null : new WholeWorldChoice(() => game.WholeWorld, on => game.WholeWorld = on),
            };
            menu.SettingsChanged += () => map.Redraw();
            menu.SettingsClosed += () =>
            {
                if (game != null && game.WholeWorld != whole)
                    main.ShowWorld(game, FoundingSeed);
            };
            menuLayer.AddChild(menu);
        }

        ShowLegend();
    }

    /// <summary>Moves the slider to `year` (the map follows on the next frame).</summary>
    public void PickYear(int year) => slider!.Value = year;

    /// <summary>Runs `count` years on (for testing too: `-- --run <years>`).</summary>
    public void RunYears(int count)
    {
        if (game == null)
            return;
        // Following the present: when the newest year is shown, the new years are shown as they come.
        bool following = (int)slider!.Value == world.Years;
        for (int i = 0; i < count; i++)
            YearCore.RunYear(game);
        slider.MaxValue = world.Years;
        if (following)
            slider.Value = world.Years;
        ShowLegend();
    }

    void TogglePlay()
    {
        playing = !playing;
        play!.Text = playing ? "Pause" : "Play";
        untilNextYear = 0;
    }

    /// <summary>Saves the game into the saves folder; returns what to tell the player.</summary>
    public string SaveNow() => game == null ? "Nothing to save: this world can only be looked at." : Save();

    string Save()
    {
        string name = string.Format("world-{0}-h{1}-year-{2}.json", world.Seed, world.HistorySeed, game!.Year);
        string path = System.IO.Path.Combine(Saves.Folder, name);
        try
        {
            SaveFile.Write(path, game);
            return "Saved as " + name;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return "Could not save: " + e.Message;
        }
    }

    string Title() => world.HistorySeed is int history ? "Seed " + world.Seed + ", history " + history : "Seed " + world.Seed;

    public override void _Process(double delta)
    {
        if (runningLabel != null && Running != null)
            runningLabel.Text = Running();
        if (playing)
        {
            untilNextYear -= delta;
            if (untilNextYear <= 0)
            {
                RunYears(1);
                untilNextYear = 1.0 / Math.Max(0.1, Settings.YearsPerSecond);
            }
        }
        if (wanted >= 0 && wanted != map!.Year)
        {
            map.ShowYear(wanted);
            ShowLegend();
            book?.ShowYear(map.Year);
        }
        wanted = -1;
    }

    // Whether the panel on the right is folded away (step 44c2b): kept while the game runs, for every map screen.
    static bool PanelHidden;
    Action? togglePanel;

    void TogglePanel(Control side, Button button)
    {
        PanelHidden = !PanelHidden;
        side.Visible = !PanelHidden;
        button.Text = PanelHidden ? "Show panel" : "Hide panel";
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Echo: false } key)
            return;
        if (key.Keycode == Key.L)
        {
            togglePanel?.Invoke();
            GetViewport().SetInputAsHandled();
            return;
        }
        // The map pilot's switches (step 59), on a colony's world map.
        if (map is { Pilot: true } && key.Keycode is Key.V or Key.G or Key.P)
        {
            if (key.Keycode == Key.V)
                map.Painted = Settings.MapPainted = !Settings.MapPainted;
            else if (!map.Painted)
            { }                                         // G and P belong to the painted map
            else if (key.Keycode == Key.G)
                map.Grid = Settings.MapGrid = !Settings.MapGrid;
            else
                map.Politics = Settings.MapPolitics = !Settings.MapPolitics;
            Settings.Save();
            ShowPilot();
            GetViewport().SetInputAsHandled();
            return;
        }
        if (map is { Pilot: true } && key.Keycode == Key.R)
        {
            map.Relief = Settings.MapRelief = !Settings.MapRelief;
            Settings.Save();
            ShowPilot();
            GetViewport().SetInputAsHandled();
            return;
        }
        if (map is { Pilot: true } && key.Keycode is Key.T or Key.F)
        {
            SwitchPilot(cells: key.Keycode == Key.T);
            GetViewport().SetInputAsHandled();
            return;
        }
        if (key.Keycode == Key.B)
        {
            book!.ShowYear(map!.Year);
            book.Toggle();
            GetViewport().SetInputAsHandled();
            return;
        }
        if (menu != null && key.Keycode == Key.Escape)
        {
            CloseMenu();                                // Esc closes the order menu first (step 54b)
            GetViewport().SetInputAsHandled();
            return;
        }
        if (sendingOn != null && key.Keycode == Key.Escape)
        {
            StopPicking();                              // Esc stops picking on the open map first (step 51a3)
            ShowBox(null);
            GetViewport().SetInputAsHandled();
            return;
        }
        if (back != null && key.Keycode is Key.Escape or Key.M)
        {
            back();
            GetViewport().SetInputAsHandled();
            return;
        }
        if (game == null || !whole || back != null)
            return;
        if (key.Keycode == Key.Space)
            TogglePlay();
        else if (key.Keycode == Key.N)
            RunYears(1);
        else
            return;
        GetViewport().SetInputAsHandled();
    }

    /// <summary>Opens the book: at `faction`'s history, or the whole book for -1 (for testing: `-- --book <faction>`).</summary>
    /// <summary>Types `typed` in the book's search box (for testing: `-- --search <text>`).</summary>
    public void SearchBook(string typed) => book?.SetSearch(typed);

    public void OpenBook(int faction)
    {
        if (faction < 0)
        {
            book!.ShowYear(map!.Year);
            book.Open(null);
        }
        else
            OpenFaction(faction);
    }

    /// <summary>Opens the book at `faction`'s history, in the year shown.</summary>
    public void OpenFaction(int faction)
    {
        book!.ShowYear(map!.Year);
        book.Open(faction);
    }

    // The founding sites, as buttons at the top of the list (so they can be picked with the keyboard too).
    void ShowSites()
    {
        var sites = world.FoundingSites;
        if (sites.Count == 0)
        {
            var none = new Label { Text = "No founding sites: export this world again with the newer generator to found a colony on it.",
                                   AutowrapMode = TextServer.AutowrapMode.WordSmart };
            none.AddThemeFontSizeOverride("font_size", 12);
            legend!.AddChild(none);
            return;
        }
        legend!.AddChild(Ui.Label("Founding sites", 15));
        foreach (var site in sites)
        {
            var chosen = site;
            var button = new Button { Text = SiteLine(site), Alignment = HorizontalAlignment.Left, ClipText = true,
                                      TooltipText = "Look at site " + site.Site + ", and found a colony there" };
            button.AddThemeFontSizeOverride("font_size", 13);
            button.Pressed += () => OpenSite(chosen);
            legend.AddChild(button);
        }
        legend.AddChild(new HSeparator());
    }

    // "3: monsoon forest, a brook".
    static string SiteLine(FoundingSite site) => site.Site + ": " + (site.Biome ?? "unknown land").Replace('_', ' ') + ", " + WaterWords(site);

    static string WaterWords(FoundingSite site) => site.Water switch
    {
        "river" => "a river",
        "stream" => "a brook",
        "lake" => "a lake",
        "sea" => "the sea (salt)",
        _ => site.FreshWater ? "fresh water" : "no water",
    };

    /// <summary>Shows founding site number `number` (for testing: `-- --site <number>`).</summary>
    public void OpenSiteNumber(int number)
    {
        if (world.FoundingSites.FirstOrDefault(s => s.Site == number) is FoundingSite site)
            OpenSite(site);
    }

    /// <summary>Shows founding site `site`: what it is like, and the offer to found a colony there.</summary>
    public void OpenSite(FoundingSite site)
    {
        siteBox?.QueueFree();
        map.ChosenSite = site.Site;             // its tag on the map gets a tick (step 44c2)
        var box = new Control();
        box.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        box.MouseFilter = Control.MouseFilterEnum.Ignore;
        hudLayer!.AddChild(box);
        siteBox = box;
        // Laid out as the art desk's proposal (step 47d): the title and where, the water, the season to arrive in; the
        // founders in a box of their own that scrolls; the two buttons fixed at the bottom, side by side.
        var column = Ui.CentredColumn(box);
        column.AddThemeConstantOverride("separation", 8);
        column.CustomMinimumSize = new Vector2(480, 0);
        var title = Ledger.Label("Founding site " + site.Site, 18);
        title.AutowrapMode = TextServer.AutowrapMode.Off;
        column.AddChild(title);
        column.AddChild(Ledger.Heading((site.Biome ?? "Unknown land").Replace('_', ' ') + " \u00b7 world (" + site.X + ", " + site.Y + ")"));
        string drink = site.FreshWater ? "Fresh water: the founders can drink from " + WaterWords(site) + "."
                                       : "No fresh water: the founders live on the 60 litres they bring until they build a well.";
        column.AddChild(Ledger.Label(drink, Ledger.Body));
        if (site.Biome != null && main.Content?.Water.ColdBiomes.Contains(site.Biome) == true)
            column.AddChild(Ledger.Label("Its water freezes in winter.", Ledger.Small, Ledger.Faded));
        // The season to start in (step 33, library Review 50 S1): spring by default; a winter start is a harder one.
        var season = new OptionButton { CustomMinimumSize = new Vector2(150, Ledger.ButtonHeight) };
        foreach (string name in Calendar.SeasonNames)
            season.AddItem(name);
        season.Selected = 0;
        season.TooltipText = "The season the founders arrive in. A winter start is a harder start.";
        var seasonRow = new HBoxContainer();
        seasonRow.AddThemeConstantOverride("separation", 12);
        var arriveIn = Ledger.Label("Arrive in", Ledger.Body);
        arriveIn.AutowrapMode = TextServer.AutowrapMode.Off;
        arriveIn.CustomMinimumSize = new Vector2(80, 0);
        seasonRow.AddChild(arriveIn);
        seasonRow.AddChild(season);
        column.AddChild(seasonRow);
        // The founders (step 44a, library Review 58): the same at every site; who they are, where they come from and
        // what they heard, seen from this site.
        if (FoundingParty is { Count: > 0 } founders && main.Content is { } content)
        {
            column.AddChild(new HSeparator());
            column.AddChild(Ledger.Heading("Founders & what they heard"));
            // In a box that scrolls when there is more than fits, so the buttons below stay on the screen.
            var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
            var told = new VBoxContainer();
            told.AddThemeConstantOverride("separation", 2);
            scroll.AddChild(told);
            column.AddChild(scroll);
            foreach (var founder in founders)
            {
                var past = founder.Past;
                var name = Ledger.Label(past.Name, Ledger.Body);
                name.AddThemeFontSizeOverride("font_size", Ledger.Body + 1);
                told.AddChild(name);
                var who = Ledger.Label(Founders.PastLine(past, world.Size, site.X, site.Y, content.Rumours)[(past.Name.Length + 2)..], Ledger.Small, Ledger.Faded);
                who.CustomMinimumSize = new Vector2(440, 0);
                told.AddChild(who);
                foreach (var rumour in founder.Rumours)
                {
                    var placed = Founders.Place(rumour, founder.Past, world.Size, site.X, site.Y, 0, content.Rumours);
                    var said = Ledger.Label("\u201c" + placed.Words + "\u201d", Ledger.Body - 1);
                    said.CustomMinimumSize = new Vector2(440, 0);
                    told.AddChild(said);
                }
                told.AddChild(new Control { CustomMinimumSize = new Vector2(0, 6) });
            }
            // As tall as what it holds, up to 300 pixels; then it scrolls.
            scroll.CustomMinimumSize = new Vector2(460, Math.Min(300, told.GetCombinedMinimumSize().Y));
        }
        column.AddChild(new HSeparator());
        var footer = new HBoxContainer();
        footer.AddThemeConstantOverride("separation", 12);
        column.AddChild(footer);
        // "Found a colony here" is the chosen action: filled brass, as a pressed button is (it says so in words too).
        var found = new Button { Text = "Found a colony here", CustomMinimumSize = new Vector2(0, 36), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                                 SizeFlagsStretchRatio = 2 };
        Ledger.Chosen(found);
        found.Pressed += () => main.FoundColony(world, game, site.Site, season.Selected, whole, founders: FoundingParty, seed: FoundingSeed);
        footer.AddChild(found);
        var notHere = new Button { Text = "Not here", CustomMinimumSize = new Vector2(0, 36), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        notHere.Pressed += CloseSite;
        footer.AddChild(notHere);
        found.GrabFocus();
    }

    // A legend row: the marker's 16-pixel picture, then what it means.
    static Control MarkerRow(string marker, string words, bool faded = false)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        if (MapMarkers.Picture(marker, 16) is Texture2D picture)
            row.AddChild(new TextureRect { Texture = picture, StretchMode = TextureRect.StretchModeEnum.KeepCentered,
                                           TextureFilter = CanvasItem.TextureFilterEnum.Nearest, CustomMinimumSize = new Vector2(16, 16),
                                           Modulate = new Color(1, 1, 1, faded ? MapMarkers.Faded : 1) });
        var label = Ledger.Label(words, Ledger.Body);
        label.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;     // the words take the rest of the row
        row.AddChild(label);
        return row;
    }

    void CloseSite()
    {
        siteBox?.QueueFree();
        siteBox = null;
        map.ChosenSite = null;
    }

    // The year shown, and the factions alive in it, the most people first, each with its colour and path.
    void ShowLegend()
    {
        string played = game != null && world.Years > world.ExportYears ? " (played from " + world.ExportYears + ")" : "";
        yearLabel!.Text = "Year " + map!.Year + " of " + world.Years + played;
        foreach (var child in legend!.GetChildren())
            child.QueueFree();
        if (note != "")
        {
            var why = new Label { Text = note, AutowrapMode = TextServer.AutowrapMode.WordSmart };
            why.AddThemeFontSizeOverride("font_size", 12);
            why.AddThemeColorOverride("font_color", Ledger.Warning);      // the ledger's warning colour, not orange (step 47e)
            legend.AddChild(why);
        }
        // From a colony (step 48): its place instead of the founding sites.
        if (back != null)
        {
            if (Pick != null)
                legend.AddChild(Ledger.Label("Click the cell the expedition heads for, then " + PickWords + ". Esc: back without choosing.",
                                             Ledger.Body, Ledger.Warning));
            if (Describe != null)
            {
                hoverWords = Ledger.Label(HoverHint, Ledger.Body);
                legend.AddChild(hoverWords);
            }
            // The map pilot (step 59, library Review 65 L8): what is shown, and the keys that switch it.
            if (home != null)
            {
                legend.AddChild(Ledger.Label("Map pilot", Ledger.Body, Ledger.Warning));
                pilotView = Ledger.Label("", Ledger.Body);
                legend.AddChild(pilotView);
                pilotGrid = Ledger.Label("", Ledger.Body);
                legend.AddChild(pilotGrid);
                if (!map!.Hidden)
                {
                    pilotPolitics = Ledger.Label("", Ledger.Body);
                    legend.AddChild(pilotPolitics);
                }
                pilotCells = Ledger.Label("", Ledger.Body);
                legend.AddChild(pilotCells);
                if (Seen != null)
                {
                    pilotFog = Ledger.Label("", Ledger.Body);
                    legend.AddChild(pilotFog);
                }
                pilotRelief = Ledger.Label("", Ledger.Body);
                legend.AddChild(pilotRelief);
                ShowPilot();
            }
            // Each marker on the map, with its own picture (step 44c2), only for what is there.
            if (home != null)
                legend.AddChild(MarkerRow("M1_colony_normal", "Your colony"));
            if (Destinations.Any(d => !d.Reached))
                legend.AddChild(MarkerRow("M3_destination_planned", "Where an expedition heads"));
            if (Destinations.Any(d => d.Reached))
                legend.AddChild(MarkerRow("M3_destination_reached", "Where a party has got to"));
            foreach (var (look, words) in new[] { (PartyLook.Walking, "A party on its way"), (PartyLook.Camping, "A party camping for the night"),
                                                  (PartyLook.Waiting, "A party waiting where it headed"), (PartyLook.Homeward, "A party returning home") })
                if (Parties.Any(p => p.Look == look))
                    legend.AddChild(MarkerRow("M2_party_" + look.ToString().ToLowerInvariant(), words));
            if (LeftCamps.Count > 0)
                legend.AddChild(MarkerRow("M2_party_camping", "A camp a party left (kept for a while)", faded: true));
            legend.AddChild(new HSeparator());
        }
        else
            ShowSites();
        if (!whole)
        {
            // The hidden world (step 38): no factions to list; who lives out there is for the rumours to tell.
            var unknown = new Label { Text = (back != null ? "Beyond your colony" : "Beyond your sites")
                                             + " the world is unknown. Rumours (B) tell what the founders heard.",
                                      AutowrapMode = TextServer.AutowrapMode.WordSmart };
            unknown.AddThemeFontSizeOverride("font_size", 12);
            legend.AddChild(unknown);
            return;
        }
        foreach (var (faction, people) in MapYear.Alive(world, map.Year))
        {
            var info = world.Factions[faction];
            // A row is clickable: it opens the book at that faction's history.
            var line = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Stop,
                                           MouseDefaultCursorShape = Control.CursorShape.PointingHand,
                                           TooltipText = "Open the " + info.Name + "'s history" };
            int chosen = faction;
            line.GuiInput += input =>
            {
                if (input is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true })
                    OpenFaction(chosen);
            };
            line.AddChild(new ColorRect { Color = Color.Color8(info.Red, info.Green, info.Blue),
                                          CustomMinimumSize = new Vector2(12, 12),
                                          SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
                                          MouseFilter = Control.MouseFilterEnum.Pass });
            string path = (string?)world.Faction(faction, map.Year)?["path"] ?? "";
            var name = new Label { Text = info.Name + (path != "" ? " (" + path + ")" : ""),
                                   SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, ClipText = true,
                                   MouseFilter = Control.MouseFilterEnum.Pass };
            name.AddThemeFontSizeOverride("font_size", 13);
            line.AddChild(name);
            var count = new Label { Text = people.ToString("N0"), MouseFilter = Control.MouseFilterEnum.Pass };
            count.AddThemeFontSizeOverride("font_size", 13);
            line.AddChild(count);
            legend.AddChild(line);
        }
    }
}
