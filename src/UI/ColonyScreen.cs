// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using Godot;
using WardensReckoning.Colony;

namespace WardensReckoning.UI;

/// <summary>
/// The screen while a colony is played (step 18a, library Review 38): the local map filling the screen (ColonyView,
/// with the world map's camera), the inspector over its right side while something is picked (step 26a, UI plan
/// UI-01), the bar along the bottom (pause and the speeds, the date and time, the colonists), and the in-game menu
/// (Esc).
///
/// Time runs through the `Session` (src/Colony/Session.cs): each frame it is told how much real time passed, and it
/// runs the ticks now due at the chosen speed and makes the morning autosave. The screen never runs the colony
/// itself, so how fast the screen draws cannot change what happens (FP-01).
///
/// Keys: Space pauses or plays; 1, 2 and 3 choose the speed; Tab picks the next colonist; B opens the build panel
/// (ColonyScreen.Build.cs); J lists the buildings that wait, and why (FP-06); F3 shows the developer's trace beside
/// the player's words; P, X and R do what the picked tile offers (pause, cancel or take down, remove a stockpile);
/// I hides or shows the inspector, keeping what is picked; U turns a colonist's card to its next tab, Now, Skills or
/// Past (step 46b); M opens the world map (step 43); holding V shows the
/// trees see-through, as the bar's Trees button does while it is on (step 27b); Esc stops
/// building, or else lets go of what is picked, or else opens the menu. The mouse: a left click inspects the colonist or the tile under it, and
/// selects that colonist for command; a left drag selects everyone in the box, Shift and a click adds or takes one out;
/// a right click sends the selected colonists under command there (step 29a, ColonyScreen.Command.cs); the wheel
/// zooms; the right button drags.
/// </summary>
public partial class ColonyScreen : Node
{
    readonly Main main;
    readonly Session session;
    readonly string name;
    ColonyView? view;
    MapCamera? camera;
    Label? clock;
    Label? said;
    Button? pause;
    readonly Button[] speeds = new Button[Pacer.Speeds.Length];
    VBoxContainer? inspector;
    VBoxContainer? commandBox;
    // The inspector panel (step 26a): over the map's right side, shown while something is picked and not hidden;
    // a colonist's card in tabs (step 46b). Hidden with something picked, a small tab at the right edge brings it back.
    const int InspectorWidth = 320;
    PanelContainer? side;
    Button? reopen;
    Control? stage;                          // the middle: the map and what lies over it
    SubViewportContainer? mapFrame;
    bool hidden;
    // A colonist's card in tabs (step 46b, the maintainer's decision of 6 Dec 2026, against the wall of text): Now
    // (who, what they do, their needs, where), Skills (one short line a skill) and Past (a founder's past and what
    // they told; only for a founder).
    enum CardTab { Now, Skills, Past }
    CardTab cardTab = CardTab.Now;
    HBoxContainer? tabRow;
    Label? inspectorKind;
    VBoxContainer? inspectorColumn;
    readonly Dictionary<CardTab, Button> tabButtons = new();
    string shownCommands = "";
    Label? inspectorTitle;
    CanvasLayer? hudLayer;
    PanelContainer? bar;
    bool trace;
    bool listWaiting;
    double refresh;
    int newsShown = -1;      // -1: not yet looked (a loaded colony's old news is not shown again as new)
    int reportsShown;

    public ColonyScreen() : this(null!, null!, "") { }

    /// <summary>`name` names the colony in its saves ("colony-1234", the seed it was founded with); `visit`: show the
    /// site of that expedition (step 44c2b) instead of the colony at home.</summary>
    public ColonyScreen(Main main, Session session, string name, CaravanId? visit = null)
    {
        this.main = main;
        this.session = session;
        this.name = name;
        this.visit = visit;
    }

    // The map shown (step 44c2b): an expedition's site, or (null) home.
    readonly CaravanId? visit;

    /// <summary>The colony at home: its world, its expeditions, its saves.</summary>
    Colony.Colony Home => session.Colony;

    /// <summary>The colony on the map shown: home, or the site of the expedition shown (step 44c2b).</summary>
    Colony.Colony Colony => visit is CaravanId v && Home.VisitOf(v) is Colony.Colony site ? site : Home;

    public override void _ExitTree()
    {
        if (view != null)
            session.BeforeTick -= view.Remember;
    }

    public override void _Ready()
    {
        // Laid out as the world map's screen is: the map in a SubViewport in the middle, panels around it.
        var hud = new CanvasLayer();
        AddChild(hud);
        hudLayer = hud;
        var screen = new VBoxContainer();
        screen.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        screen.AddThemeConstantOverride("separation", 0);
        hud.AddChild(screen);
        // The middle: the map fills it; the inspector lies over its right side (step 26a), so opening and closing it
        // never moves the map.
        var middle = new Control { SizeFlagsVertical = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Pass };
        screen.AddChild(middle);
        stage = middle;

        var frame = new SubViewportContainer { Stretch = true };
        mapFrame = frame;
        frame.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        middle.AddChild(frame);
        var port = new SubViewport { HandleInputLocally = true };
        frame.AddChild(port);
        view = new ColonyView(() => Colony);
        port.AddChild(view);
        session.BeforeTick += view.Remember;
        camera = new MapCamera(Colony.Ground!.Width);
        port.AddChild(camera);
        // Start close, over the colonists (a whole local map is 256 metres; a colonist would be a speck).
        if (Colony.Work!.Workers.FirstOrDefault() is Worker first)
            camera.Look(new Vector2((float)first.X, (float)first.Y), 32);
        view.Pressed += OnPressed;
        view.Released += OnReleased;
        view.Moved += OnMoved;
        view.RightClicked += OnRightClick;           // step 29a: send those under command (ColonyScreen.Command.cs)

        // The inspector (step 26a, UI plan UI-01): a panel over the map's right side, 320 wide, from the top; hidden
        // until something is picked. As tall as what it shows (step 47d2, the maintainer, 6 Dec 2026: a grass tile
        // needs a short one), up to the map's height, scrolling beyond that (FitInspector).
        side = new PanelContainer { Visible = false };
        side.AddThemeStyleboxOverride("panel", Ledger.Panel());     // the Warden's Ledger look (step 26b)
        side.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight);
        side.OffsetLeft = -InspectorWidth;
        side.OffsetRight = 0;
        middle.AddChild(side);
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        side.AddChild(scroll);
        var column = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        column.AddThemeConstantOverride("separation", 4);
        scroll.AddChild(column);
        inspectorColumn = column;
        middle.Resized += FitInspector;
        // Its head: the title, and × to hide it; under it a colonist's tabs (step 46b).
        var head = new HBoxContainer();
        column.AddChild(head);
        inspectorTitle = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        inspectorTitle.AddThemeFontSizeOverride("font_size", 18);
        inspectorTitle.AddThemeColorOverride("font_color", Ledger.Parchment);
        head.AddChild(inspectorTitle);
        var close = new Button { Text = "×", TooltipText = "Hide the inspector; what is picked stays picked (I)", FocusMode = Control.FocusModeEnum.None };
        close.Pressed += ToggleHidden;
        head.AddChild(close);
        // Under the title, what it is and its keys (the art desk's proposal, step 47d): "COLONIST · U: next tab · I: hide".
        inspectorKind = Ledger.Label("", Ledger.Small, Ledger.Faded);
        inspectorKind.AutowrapMode = TextServer.AutowrapMode.Off;
        column.AddChild(inspectorKind);
        tabRow = new HBoxContainer();
        tabRow.AddThemeConstantOverride("separation", 4);
        column.AddChild(tabRow);
        foreach (var tab in Enum.GetValues<CardTab>())
        {
            var chosen = tab;
            var button = new Button { Text = tab.ToString(), ToggleMode = true, FocusMode = Control.FocusModeEnum.None,
                                      TooltipText = tab switch
                                      {
                                          CardTab.Now => "What they are doing, their needs, where they are (U: the next tab)",
                                          CardTab.Skills => "Their skills and interests (U: the next tab)",
                                          _ => "Where they came from, and what they told (U: the next tab)",
                                      } };
            button.Pressed += () => { cardTab = chosen; ShowInspection(); };
            tabRow.AddChild(button);
            tabButtons[tab] = button;
        }
        // The tab that brings a hidden inspector back, at the map's right edge.
        reopen = new Button { Text = "◂ Inspector", TooltipText = "Show the inspector again (I)", Visible = false,
                              FocusMode = Control.FocusModeEnum.None };
        reopen.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight);
        reopen.GrowHorizontal = Control.GrowDirection.Begin;
        reopen.Pressed += ToggleHidden;
        middle.AddChild(reopen);
        MakeNotices(middle);                 // the alerts and the hover tooltip (step 26d, ColonyScreen.Notices.cs)
        MakeCommandBar(middle);              // the selection's bar and the command counter (step 29a)
        MakeColonistsWindow(middle);         // the Colonists window (step 47c, ColonyScreen.Colonists.cs)
        inspector = new VBoxContainer();
        column.AddChild(inspector);
        // The commands of the picked tile (pause, cancel, take down...): made again only when they change, so a
        // button is not replaced under the mouse while it is being pressed.
        commandBox = new VBoxContainer();
        column.AddChild(commandBox);

        // The bar along the bottom (step 47b, the art desk's proposal adopted 6 Dec 2026): 48 pixels at 100%, in two
        // rows. Above: Pause and the speeds; Build, Waiting, the Colony menu (Schedules, Work, Squads), World and Trees;
        // the Colonists menu (the maintainer's change: one button, as more will join). Below: the date and time, the
        // keys, and the newest news. The upper row wraps when it does not fit (a large interface size).
        bar = new PanelContainer { CustomMinimumSize = new Vector2(0, 48) };
        var barStyle = Ledger.Panel();
        barStyle.ContentMarginLeft = barStyle.ContentMarginRight = 8;
        barStyle.ContentMarginTop = 4;
        barStyle.ContentMarginBottom = 2;
        bar.AddThemeStyleboxOverride("panel", barStyle);
        screen.AddChild(bar);
        var rows = new VBoxContainer();
        rows.AddThemeConstantOverride("separation", 2);
        bar.AddChild(rows);
        var row = new HFlowContainer();
        row.AddThemeConstantOverride("h_separation", 4);
        row.AddThemeConstantOverride("v_separation", 4);
        rows.AddChild(row);
        pause = Bar(row, "Pause", "Pause or play (Space)", TogglePause);
        // The speeds (library Review 41; 10x and 20x Review 53): at 1x a day lasts an hour, at 20x three minutes.
        for (int i = 0; i < Pacer.Speeds.Length; i++)
        {
            var speed = Pacer.Speeds[i];
            speeds[i] = Bar(row, (int)speed + "x", SpeedText(speed) + " (key " + (i + 1) + ")", () => SetSpeed(speed));
            speeds[i].ToggleMode = true;
        }
        row.AddChild(new Control { CustomMinimumSize = new Vector2(12, 0) });
        Bar(row, "Build  B", "Build walls, floors, the house, stockpiles, gathering places (B)", ToggleBuildPanel);
        Bar(row, "Waiting  J", "What waits, and why (J)", ShowWaiting);
        // The Colony menu: the management panels, each with its key.
        var colonyMenu = MenuOnBar(row, "Colony \u25be", "Schedules, work, squads and expeditions");
        colonyMenu.GetPopup().AddItem("Schedules   Alt+S", 0);
        colonyMenu.GetPopup().AddItem("Work   Alt+W", 1);
        colonyMenu.GetPopup().AddItem("Squads   Alt+Q", 2);
        colonyMenu.GetPopup().AddItem("Expeditions   Alt+E", 3);
        colonyMenu.GetPopup().IdPressed += id => ToggleManage(id switch { 0 => Manage.Schedules, 1 => Manage.Work, 2 => Manage.Squads, _ => Manage.Expeditions });
        // The maps (step 44c2b): home, and each expedition's site while a party is there; shown only while there is
        // more than one. The button names the map shown.
        mapsMenu = MenuOnBar(row, "", "Switch between home and the places your expeditions are at");
        mapsMenu.GetPopup().AboutToPopup += FillMaps;
        mapsMenu.GetPopup().IdPressed += id => main.ShowColony(session, name, id == 0 ? null : new CaravanId(id));
        ShowMaps();
        if (SessionMusic.TestEnabled)
            AddMusicTestMenu(row);
        // The world map (step 43, library Review 57; in every game since step 48, Review 59).
        if (WorldShown)
            Bar(row, "World  M", "The world as it stands; the colony waits while it is open (M)", () => OpenWorldMap());
        // Seeing through the trees (step 27b, B10): every crown faded while it is on; kept in the settings.
        var trees = Bar(row, "Trees", "See through the trees: every crown faded while this is on (or hold V for a moment)", () => { });
        trees.ToggleMode = true;
        trees.ButtonPressed = Settings.SeeThroughTrees;
        trees.Toggled += on =>
        {
            Settings.SeeThroughTrees = on;
            Settings.Save();
        };
        // The colonists, behind one button (the maintainer's change), which opens and closes the Colonists window
        // (step 47c, ColonyScreen.Colonists.cs). It counts them, and those under command with a pennant (the colour is
        // never the only sign).
        row.AddChild(new Control { CustomMinimumSize = new Vector2(12, 0) });
        colonistsButton = Bar(row, "Colonists", "The colonists, each with what they are doing; a window you can move (Tab: the next colonist)",
                              ToggleColonists);
        colonistsButton.ToggleMode = true;
        colonistsButton.SetPressedNoSignal(colonistsWindow?.Visible ?? false);   // (the window may already be open)
        // Below: the date and time, the keys, and the newest news (or "Paused: ..." when an alert paused the game).
        var status = new HBoxContainer();
        status.AddThemeConstantOverride("separation", 16);
        rows.AddChild(status);
        clock = Ledger.Label("", Ledger.Small, Ledger.Faded);
        clock.AutowrapMode = TextServer.AutowrapMode.Off;
        clock.CustomMinimumSize = new Vector2(190, 0);
        status.AddChild(clock);
        var keys = Ledger.Label("Space: pause / play   1\u20136: speed", Ledger.Small, Ledger.Faded);
        keys.AutowrapMode = TextServer.AutowrapMode.Off;
        status.AddChild(keys);
        said = new Label { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, ClipText = true, CustomMinimumSize = new Vector2(160, 0),
                           MouseFilter = Control.MouseFilterEnum.Stop };
        said.AddThemeFontSizeOverride("font_size", Ledger.Small);
        said.AddThemeColorOverride("font_color", Ledger.Parchment);
        status.AddChild(said);

        var menuLayer = new CanvasLayer { Layer = 10 };
        AddChild(menuLayer);
        // "Show the whole world" for this colony (step 48, Review 59): what it knows of the world, and its world's own
        // choice, kept the same; the World map shows it the next time it opens.
        menuLayer.AddChild(new PauseMenu(main, Save, LoadPanel.Colonies)
        {
            Whole = new WholeWorldChoice(() => Home.Knowledge.Whole, on =>
            {
                Home.Knowledge.Whole = on;
                if (Home.World != null)
                    Home.World.WholeWorld = on;
            }),
        });

        ShowSpeed();
        newsShown = Home.Work!.Told.Count;
        if (pending.Count > 0)
        {
            said.Text = pending[^1];
            said.TooltipText = string.Join("\n", pending);
        }
    }

    // A button on the bar, 24 pixels high (step 47b). Buttons do not take the keyboard's focus there, so Space and
    // the arrows stay the map's.
    static Button Bar(Container row, string text, string tooltip, Action pressed)
    {
        var button = new Button { Text = text, TooltipText = tooltip, FocusMode = Control.FocusModeEnum.None,
                                  CustomMinimumSize = new Vector2(0, Ledger.CompactHeight) };
        button.AddThemeConstantOverride("content_margin_top", 2);
        button.Pressed += pressed;
        row.AddChild(button);
        return button;
    }

    // A button on the bar that opens a list (step 47b): the Colony menu, the Colonists.
    static MenuButton MenuOnBar(Container row, string text, string tooltip)
    {
        var button = new MenuButton { Text = text, TooltipText = tooltip, FocusMode = Control.FocusModeEnum.None, Flat = false,
                                      CustomMinimumSize = new Vector2(0, Ledger.CompactHeight) };
        row.AddChild(button);
        return button;
    }



    public override void _Process(double delta)
    {
        session.Frame(delta);
        // The site shown was left (step 44c2b: the party called back, or its days used up): back home.
        if (visit is CaravanId shownVisit && Home.VisitOf(shownVisit) == null)
        {
            main.ShowColony(session, name, null, ExpeditionName(shownVisit) + " has left its site, and is on its way home.");
            return;
        }
        ShowMaps();
        // The markers move while time runs on the world map (step 49), four times a second.
        if (worldMap != null && mapRunning && (mapRefresh -= delta) <= 0)
        {
            mapRefresh = 0.25;
            var (destinations, parties) = MapMarkersNow();
            worldMap.Refresh(destinations, parties, Home.KeptSites.Keys.ToList());
            SelectNow();
        }
        view!.Due = session.Speed == Speed.Paused ? 1 : session.Pacer.Due;
        view.Paused = session.Speed == Speed.Paused;     // step A5: paused, figures hold their pose
        if (session.Speed != Speed.Paused)
            view.Moving += delta;            // step A5: the working rock keeps time only while the game runs
        FitBuildPanel();
        FollowManage();                      // the management panels (step 26e, ColonyScreen.Manage.cs)
        ShowCommandBar();                    // the selection, the command counter, the bar's pennants (step 29a)
        clock!.Text = Colony.Now.ShownWithSeconds(Colony.YearsBefore);   // with the world's year (step 42)
        // Anything the session has to tell (a failed autosave, a warning about a loaded save) is shown on the bar.
        if (session.Reports.Count > reportsShown)
        {
            said!.Text = session.Reports[^1];
            said.TooltipText = string.Join("\n", session.Reports);
            reportsShown = session.Reports.Count;
        }
        // News from the colony (step 19b: a sign seen at the water, someone ill): the newest on the bar, the last ten
        // in its tooltip. Home's, wherever the map shown is (an expedition's news is told at home).
        var told = Home.Work!.Told;
        if (told.Count > newsShown)
        {
            said!.Text = told[^1].Text;
            said.TooltipText = string.Join("\n", told.TakeLast(10).Select(n => Colony.Shown(new Moment(n.Tick)) + ": " + n.Text));
            newsShown = told.Count;
        }
        // The inspector is written again four times a second, so what it shows follows the colony; the alerts and
        // the tooltip's words with it (step 26d).
        FollowMouse();
        PauseOnAlerts();                     // step 41: every frame, so an alert is caught in the frame it appears
        refresh -= delta;
        if (refresh <= 0)
        {
            refresh = 0.25;
            ShowInspection();
            ShowAlerts();
            ShowColonists();
            ShowReached();
            ShowTooltip();
        }
    }

    // ---- The world map (step 43, library Review 57) -------------------------------------------------------------------

    // Whether the colony has a world to show: one that runs on beside it (step 42). Whole or hidden, as the colony
    // knows it (step 48, Review 59).
    bool WorldShown => Home.World != null;

    MenuButton? mapsMenu;

    // The maps button (step 44c2b): its words (the map shown), and whether there is more than one map.
    void ShowMaps()
    {
        if (mapsMenu == null)
            return;
        mapsMenu.Visible = Home.Visits.Count > 0;
        mapsMenu.Text = (visit is CaravanId v ? ExpeditionName(v) : "Home") + " \u25be";
    }

    string ExpeditionName(CaravanId id) => Home.Work!.Expeditions.FirstOrDefault(e => e.Id == id)?.Name ?? "Expedition";

    // The maps to switch to: home, then each site a party is at.
    void FillMaps()
    {
        var popup = mapsMenu!.GetPopup();
        popup.Clear();
        popup.AddItem("Home", 0);
        foreach (var (id, site) in Home.Visits)
            popup.AddItem(ExpeditionName(new CaravanId(id)) + " at (" + site.Site?.X + ", " + site.Site?.Y + ")", (int)id);
    }

    MapScreen? worldMap;

    // What a cell of the world map means (step 44b2b; on every world map since step 51a2): the short line "(66, 141):
    // to the east, about 7 days there and back" (the colony's own cell, or no way by land), what is known of the cell
    // besides (what it holds, a camp left there), and the way there.
    MapScreen.CellWords DescribeCell((int X, int Y) cell)
    {
        var work = Home.Work!;
        string at = "(" + cell.X + ", " + cell.Y + ")";
        // What the cell holds, as far as the colony has seen (step 51a, library Review 62 F5).
        string holds = work.CellHolds(cell) ?? "";
        if (Home.Site is not var (sx, sy))
            return new(at, holds, null);
        if (cell == (sx, sy))
            return new(at + ": your colony.", holds, null);
        if (work.FindWay((sx, sy), cell) is not { } way || work.WayDays(way) is not double road)
            return new(at + ": no way by land.", holds, null);
        int days = (int)Math.Ceiling(2 * road);
        // A camp a party left there, kept (step 50): how long ago, and how long it is kept.
        string camp = "";
        if (Home.KeptSites.TryGetValue(cell, out var kept))
        {
            int ago = (int)((Home.Now.Tick - kept.Now.Tick) / Calendar.TicksPerDay);
            camp = " Your camp, left " + (ago == 0 ? "today" : ago == 1 ? "a day ago" : ago + " days ago") + ", kept for "
                   + Math.Max(0, Home.Content!.KeptSiteDays - ago) + " more days.";
        }
        return new(at + ": to the " + work.EdgeFor(cell) + ", about " + days + (days == 1 ? " day" : " days") + " there and back.",
                   (holds + camp).Trim(), way);
    }

    // The colony's founders and what they told, for the hidden world's book (step 48): each founder's name, where they
    // came from (seen from the colony), and their rumours' words.
    List<BookPanel.Rumours> FoundersTold()
    {
        var site = Home.Site ?? (Home.WorldSize / 2, Home.WorldSize / 2);
        return Home.Pasts.Values.Select(past => new BookPanel.Rumours(
                   past.Name, Founders.PastLine(past, Home.WorldSize, site.X, site.Y, Home.Content!.Rumours)[(past.Name.Length + 2)..],
                   Home.Rumours.Where(r => r.Teller == past.Name).Select(r => r.Words).ToList()))
               .ToList();
    }

    /// <summary>For testing without a mouse (`-- --world-cell x,y`, step 51a2): the world map, with cell (x, y)'s box open.</summary>
    public void LookAtWorldCell(int x, int y)
    {
        OpenWorldMap();
        worldMap?.ShowCell((x, y));
    }

    // Opens the world map over the colony (the button, or M). The whole scene tree is paused while it is open, as
    // the in-game menu pauses it (M2): no ticks run, and the colony carries on at its speed when the map is closed.
    // The map itself keeps working while paused (MapScreen's looking-only mode sets ProcessMode Always). With `pick`
    // (step 44b1), the cell clicked is an expedition's destination, and the map closes.
    //
    // With "Keep time running on the world map" on (step 49, library Review 61 X1), nothing is paused: the colony runs
    // on under the map (its own view hidden and still, so it takes no clicks), Space and 1 to 6 set the speed, alerts
    // pause as ever, and the markers move. `describe`: what a cell means while picking (DescribeCell by default).
    void OpenWorldMap(Action<(int X, int Y)>? pick = null, Func<(int X, int Y), MapScreen.CellWords>? describe = null)
    {
        if (worldMap != null || Home.World is not WardensReckoning.Sim.Game world)
            return;
        mapRunning = Settings.KeepTimeOnMap;
        if (mapRunning)
        {
            view!.Visible = false;
            view.ProcessMode = ProcessModeEnum.Disabled;
        }
        else
            GetTree().Paused = true;
        var (destinations, parties) = MapMarkersNow();
        worldMap = new MapScreen(main, world.World, world, "", Home.Knowledge.Whole, CloseWorldMap, Home.Site, FoundersTold())
        {
            Pick = pick, Describe = describe ?? DescribeCell,
            Destinations = destinations, Parties = parties, LeftCamps = Home.KeptSites.Keys.ToList(), Colony = Home,
            // The map pilot's fog (step 59): only in the hidden world.
            Seen = Home.Knowledge.Whole ? null : (x, y) => Home.Work!.Seen(x, y), SeenVersion = () => Home.Knowledge.Seen.Count,
            PartyPicked = ShowParty,
            CellOrdered = OrderAt,
            NothingClicked = () => { selectedParty = null; worldMap?.Select(null); worldMap?.ShowBox(null); },
            Running = mapRunning ? () => session.Speed == Speed.Paused ? "Paused" + (said!.Text != "" ? " \u00b7 " + said.Text : "") : (int)session.Speed + "x" : null,
        };
        AddChild(worldMap);
        SelectNow();
    }

    bool mapRunning;                    // time runs while the world map is open (step 49)
    double mapRefresh;
    List<CaravanId> mapParties = new(); // the expedition of each party on the map, in order
    CaravanId? selectedParty;           // the party selected on the world map (step 54), if it is still out

    // The selected party's place among the parties on the map, as the map is drawn again (parties come and go).
    void SelectNow()
    {
        int index = selectedParty is CaravanId id ? mapParties.IndexOf(id) : -1;
        if (index < 0)
            selectedParty = null;
        worldMap?.Select(index < 0 ? null : index);
    }

    // The colony's markers as they are now: where its expeditions head, and its parties on the road.
    (List<(int X, int Y, bool Reached)>, List<((double X, double Y) At, IReadOnlyList<(int X, int Y)> Ahead, PartyLook Look)>) MapMarkersNow()
    {
        var work = Home.Work!;
        var out_ = work.Expeditions.Where(e => e.OffTheMap && e.Way.Count > 0).ToList();
        mapParties = out_.Select(e => e.Id).ToList();
        return (work.Expeditions.Select(e => (e.Destination.X, e.Destination.Y, e.Stage == ExpeditionStage.There)).ToList(),
                out_.Select(e => (work.WhereOnMap(e)!.Value, (IReadOnlyList<(int X, int Y)>)e.Way.Skip(e.At + 1).ToList(), Look(e))).ToList());
    }

    // A party clicked on the world map (step 49): its box, with what it can be told to do.
    void ShowParty(int index)
    {
        if (worldMap == null || index >= mapParties.Count || Home.Work!.Expeditions.FirstOrDefault(x => x.Id == mapParties[index]) is not Expedition e)
            return;
        var id = e.Id;
        selectedParty = id;                             // selected (step 54): a right click on a cell gives it orders
        SelectNow();
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 8);
        column.AddChild(Ledger.Label(e.Name, 18));
        column.AddChild(Words(StageWords(e), 13));
        column.AddChild(Words("Right-click a cell to send it there.", 12));
        var buttons = new HBoxContainer();
        buttons.AddThemeConstantOverride("separation", 8);
        // Waiting on the world map ("Go here", step 54): it can make camp where it is.
        if (e.Stage == ExpeditionStage.There && Home.VisitOf(id) == null && e.WalkingOut == null)
        {
            var camp = new Button { Text = "Make camp here", TooltipText = "Go onto this cell's own map, at the edge it came from" };
            camp.Pressed += () => { Tell(Home.Work!.MakeCamp(id) ?? e.Name + " makes camp."); worldMap?.ShowBox(null); };
            buttons.AddChild(camp);
        }
        var on = new Button { Text = "Send on to\u2026", TooltipText = "Pick another cell for it to go on to, without coming home first" };
        // On the open map, at its zoom (step 51a3, the maintainer's PC check): the cell is picked here, and the map stays.
        on.Pressed += () => worldMap?.PickOnMap("Click the cell to send " + e.Name + " on to.", cell => AskSendOn(id, cell, camp: true),
                                                cell => DescribeSendOn(id, cell));
        var back = new Button { Text = "Call back", Disabled = e.Stage == ExpeditionStage.Homeward, TooltipText = "It walks home the way it came" };
        back.Pressed += () => { Tell(Home.Work.CallBack(id) ?? e.Name + " is called back."); worldMap?.ShowBox(null); };
        var close = new Button { Text = "Close" };
        close.Pressed += () => worldMap?.ShowBox(null);
        buttons.AddChild(on);
        buttons.AddChild(back);
        buttons.AddChild(close);
        column.AddChild(buttons);
        worldMap.ShowBox(column);
    }

    // Sending a party on (step 49): the world map in picking mode, each cell described from where the party is; the
    // cell clicked sends it on, after asking if its food or water would not last.
    void PickSendOn(CaravanId id)
    {
        OpenWorldMap(cell => AskSendOn(id, cell, camp: true), cell => DescribeSendOn(id, cell));
    }

    // A right click on a cell of the world map (step 54, library Review 63 G4): with a party selected, a small menu of
    // orders: "Go here" (it waits there on the world map) and "Make camp here" (onto the site's map). On the cell it is
    // waiting in, "Make camp here" makes camp at once.
    void OrderAt((int X, int Y) cell, Vector2 at)
    {
        if (worldMap == null || selectedParty is not CaravanId id || Home.Work!.Expeditions.FirstOrDefault(x => x.Id == id) is not Expedition e)
            return;
        bool here = e.Cell == cell && e.Stage == ExpeditionStage.There;
        // A small menu where the mouse is (step 54b: a plain panel on the map, MapScreen.ShowMenu, not a popup window).
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 2);
        column.AddChild(Words(e.Name + " to (" + cell.X + ", " + cell.Y + ")", 12));
        Button Order(string text, string tip, bool disabled, Action act)
        {
            var button = new Button { Text = text, TooltipText = tip, Disabled = disabled, Alignment = HorizontalAlignment.Left };
            button.Pressed += () => { worldMap?.CloseMenu(); act(); };
            column.AddChild(button);
            return button;
        }
        Order("Go here", "Walk there and wait on the world map", here, () => AskSendOn(id, cell, camp: false));
        Order("Make camp here", "Walk there and go onto its own map, at the edge it comes from", here && Home.VisitOf(id) != null,
              () => { if (here) Tell(Home.Work.MakeCamp(id) ?? e.Name + " makes camp."); else AskSendOn(id, cell, camp: true); });
        worldMap.ShowMenu(column, at);
    }

    // Sends a party on to `cell` (to make camp there, or to wait there on the world map), after asking if its food or
    // water would not last (step 49).
    void AskSendOn(CaravanId id, (int X, int Y) cell, bool camp)
    {
        var work = Home.Work!;
        {
            var (plan, why) = work.SendOnPlan(id, cell);
            if (plan == null)
            {
                Told(why!);
                return;
            }
            string name = work.Expeditions.First(x => x.Id == id).Name;
            if (plan.Short is not string what)
            {
                Told(work.SendOn(id, cell, camp) ?? name + " is sent on to (" + cell.X + ", " + cell.Y + ").");
                return;
            }
            var ask = new ConfirmationDialog
            {
                Title = "Send " + name + " on?",
                DialogText = "Its " + what + " will not last the way there and home: about " + Math.Ceiling(plan.OutDays + plan.HomeDays)
                             + " days, and it carries " + (what == "food" ? plan.FoodDays : plan.WaterDays).ToString("0.#")
                             + " days' worth. It will turn home when its " + what + " is down to the way home.",
                OkButtonText = "Send it on", CancelButtonText = "Not now", ProcessMode = ProcessModeEnum.Always,
            };
            ask.Confirmed += () => Told(work.SendOn(id, cell, camp) ?? name + " is sent on to (" + cell.X + ", " + cell.Y + ").");
            ask.Confirmed += ask.QueueFree;
            ask.Canceled += ask.QueueFree;
            AddChild(ask);
            ask.PopupCentered();
        }
    }

    // What came of sending a party on (step 51a3): in the colony's bar as ever, and, with the world map open, in a box
    // on it, its markers moved at once.
    void Told(string words)
    {
        Tell(words);
        if (worldMap == null)
            return;
        var (destinations, parties) = MapMarkersNow();
        worldMap.Refresh(destinations, parties, Home.KeptSites.Keys.ToList());
        SelectNow();
        worldMap.ShowNote(words);
    }

    // What a cell means for sending a party on: the days on from where it is, and home from there.
    MapScreen.CellWords DescribeSendOn(CaravanId id, (int X, int Y) cell)
    {
        var work = Home.Work!;
        string at = "(" + cell.X + ", " + cell.Y + ")";
        string holds = work.CellHolds(cell) ?? "";      // what it holds, as for any cell (step 51a2)
        var (plan, why) = work.SendOnPlan(id, cell);
        if (plan == null)
            return new(at + ": " + why, holds, null);
        var e = work.Expeditions.First(x => x.Id == id);
        var way = e.Cell is var (cx, cy) ? work.FindWay((cx, cy), cell) : null;
        return new(at + ": about " + Math.Ceiling(plan.OutDays) + " days on, and " + Math.Ceiling(plan.HomeDays) + " home from there; food for "
                + plan.FoodDays.ToString("0.#") + " days, water for " + plan.WaterDays.ToString("0.#")
                + (plan.Short is string s ? ". Its " + s + " will not last." : "."), holds, way);
    }

    // How a party looks on the world map (step 44c2): waiting where it headed, returning home, camping for the night,
    // or walking.
    static PartyLook Look(Expedition e) => e.Stage switch
    {
        ExpeditionStage.There => PartyLook.Waiting,
        ExpeditionStage.Homeward => PartyLook.Homeward,
        _ => e.Camping ? PartyLook.Camping : PartyLook.Walking,
    };

    // Back, Esc or M on the map.
    void CloseWorldMap()
    {
        worldMap?.QueueFree();
        worldMap = null;
        GetTree().Paused = false;
        view!.Visible = true;
        view.ProcessMode = ProcessModeEnum.Inherit;
        mapRunning = false;
    }

    void TogglePause() => SetSpeed(session.Speed == Speed.Paused ? lastSpeed : Speed.Paused);

    Speed lastSpeed = Speed.X1;

    /// <summary>What a speed means, in words: "1x: 24 game seconds a real second (a day in 60 minutes)" (library
    /// Review 41: at 1x a real second runs `Calendar.TicksPerRealSecond` ticks).</summary>
    static string SpeedText(Speed speed)
    {
        int perSecond = Calendar.TicksPerRealSecond * (int)speed;
        double dayMinutes = Calendar.TicksPerDay / (double)perSecond / 60;
        string day = dayMinutes >= 120 ? (dayMinutes / 60).ToString("0.#") + " hours" : dayMinutes.ToString("0.#") + " minutes";
        return (int)speed + "x: " + perSecond + " game seconds a real second (a day in " + day + ")";
    }

    /// <summary>Sets the speed (Paused or one of `Pacer.Speeds`), and shows it on the bar.</summary>
    public void SetSpeed(Speed speed)
    {
        if (main.Music?.CombatPreview == true && speed != Speed.Paused)
            speed = Speed.X1;
        if (speed != Speed.Paused)
            lastSpeed = speed;
        session.Speed = speed;
        ShowSpeed();
    }

    // The pause button says what pressing it does; the speed in use is pressed in, and named in words for those
    // who do not see the pressed look (FP-11: not by its look alone).
    void ShowSpeed()
    {
        bool paused = session.Speed == Speed.Paused;
        pause!.Text = paused ? "Play" : "Pause";
        for (int i = 0; i < speeds.Length; i++)
        {
            speeds[i].ButtonPressed = !paused && session.Speed == Pacer.Speeds[i];
            speeds[i].Disabled = main.Music?.CombatPreview == true && Pacer.Speeds[i] != Speed.X1;
        }
        pause.TooltipText = paused ? "Paused: play at " + (int)lastSpeed + "x (Space)" : "Playing at " + (int)session.Speed + "x: pause (Space)";
    }

    // When the computer can't keep up (Review 53), the chosen speed's button says the speed reached: "20x (14x)".
    void ShowReached()
    {
        for (int i = 0; i < speeds.Length; i++)
        {
            var speed = Pacer.Speeds[i];
            bool behind = session.Speed == speed && session.Pacer.Behind;
            speeds[i].Text = (int)speed + "x" + (behind ? " (" + Math.Round(session.Pacer.Reached) + "x)" : "");
            speeds[i].TooltipText = SpeedText(speed) + " (key " + (i + 1) + ")"
                + (behind ? "\nThis computer keeps up about " + Math.Round(session.Pacer.Reached) + "x here." : "");
        }
    }

    // ---- Inspecting ------------------------------------------------------------------------------------------------

    void OnMapClick(Vector2 point)
    {
        if (view!.WorkerUnder(point.X, point.Y) is Worker w)
            PickWorker(w.Id, false);
        else
            PickTile((int)Math.Floor(point.X), (int)Math.Floor(point.Y));
    }

    // Picks a colonist for the inspector; they are then the only one selected for command (step 29a), unless
    // `keepChoice` (a box selected several).
    void PickWorker(ColonistId id, bool centre, bool keepChoice = false)
    {
        if (!keepChoice)
            Choose(new[] { id });
        listWaiting = false;
        hidden = false;                  // picking something shows it (step 26a)
        view!.SelectedWorker = id;
        view.SelectedTile = null;
        if (centre && Colony.Work!.Workers.FirstOrDefault(w => w.Id == id) is Worker w)
            camera!.Position = new Vector2((float)w.X, (float)w.Y);
        ShowInspection();
    }

    /// <summary>Inspects tile (x, y), if it is on the map (for testing too: `-- --inspect x,y`).</summary>
    public void PickTile(int x, int y)
    {
        if (!Colony.Ground!.Inside(x, y))
            return;
        listWaiting = false;
        hidden = false;
        Choose(Array.Empty<ColonistId>());   // a tile picked: nobody is selected for command (step 29a)
        view!.SelectedTile = (x, y);
        view.SelectedWorker = null;
        ShowInspection();
    }

    /// <summary>Lists every building that waits, with why, in the inspector (J); a button for each picks its tile
    /// (for testing too: `-- --waiting`).</summary>
    public void ShowWaiting()
    {
        listWaiting = true;
        hidden = false;
        view!.SelectedTile = null;
        view.SelectedWorker = null;
        ShowInspection();
    }

    // I, ×, the tab: hide the inspector, or show it again; what is picked stays picked (step 26a).
    void ToggleHidden()
    {
        hidden = !hidden;
        ShowInspection();
    }

    // U: a colonist's card turns to its next tab (step 46b; More/Less until then, step 26a, on M until step 43). Past
    // only for a founder.
    void ToggleMore()
    {
        bool past = view!.SelectedWorker is ColonistId id && Home.Pasts.ContainsKey(id);
        cardTab = cardTab switch
        {
            CardTab.Now => CardTab.Skills,
            CardTab.Skills when past => CardTab.Past,
            _ => CardTab.Now,
        };
        ShowInspection();
    }

    // Esc with something picked (step 26a): nothing is picked any more, and the inspector goes.
    void LetGo()
    {
        Choose(Array.Empty<ColonistId>());
        listWaiting = false;
        view!.SelectedTile = null;
        view.SelectedWorker = null;
        ShowInspection();
    }

    bool Picked => view!.SelectedWorker != null || view.SelectedTile != null || listWaiting;

    void ShowInspection()
    {
        Inspection? shown = null;
        ColonistCard? card = null;
        var commands = (IReadOnlyList<Command>)Array.Empty<Command>();
        if (view!.SelectedWorker is ColonistId id && Colony.Work!.Workers.Any(w => w.Id == id))
            card = Inspect.Card(Colony, id, trace);
        else if (view.SelectedTile is var (x, y))
        {
            shown = Inspect.Tile(Colony, x, y, trace);
            commands = Inspect.Commands(Colony, x, y);
        }
        else if (listWaiting)
            shown = WaitingList();
        // The old lines are taken out at once (not only freed at the end of the frame), so the inspector's height can
        // be measured from the new ones (FitInspector).
        foreach (var child in inspector!.GetChildren())
        {
            inspector.RemoveChild(child);
            child.QueueFree();
        }
        ShowCommands(commands);
        // Shown while something is picked and the player has not hidden it; the tab while it is hidden (step 26a).
        bool any = shown != null || card != null;
        side!.Visible = any && !hidden;
        reopen!.Visible = any && hidden;
        // The tabs are for a colonist's card; a tile shows all it has. Past only for a founder: without one, Now.
        bool hasPast = card != null && card.More.Any(l => l.Label == "Past");
        if (cardTab == CardTab.Past && !hasPast)
            cardTab = CardTab.Now;
        tabRow!.Visible = card != null;
        tabButtons[CardTab.Past].Visible = hasPast;
        foreach (var (tab, button) in tabButtons)
            button.ButtonPressed = tab == cardTab;
        if (card != null)
            ShowCard(card);
        else if (shown != null)
        {
            inspectorTitle!.Text = shown.Title;
            inspectorKind!.Text = "I: hide";
            foreach (var line in shown.Lines)
                inspector.AddChild(Line(line.Label + ": " + line.Text, line.Label == "Trace" ? Ledger.Faded : null));
        }
        // Its height, once Godot has laid out the new lines (at the end of this frame).
        Callable.From(FitInspector).CallDeferred();
    }

    // The inspector as tall as what it shows plus its margins, but no taller than the map's area: beyond that it
    // scrolls (step 47d2).
    void FitInspector()
    {
        if (side == null || inspectorColumn == null)
            return;
        var style = side.GetThemeStylebox("panel");
        float wanted = inspectorColumn.GetCombinedMinimumSize().Y + style.GetMargin(Side.Top) + style.GetMargin(Side.Bottom);
        float most = side.GetParentAreaSize().Y;
        float height = most > 0 ? Math.Min(wanted, most) : wanted;
        if (Math.Abs(side.OffsetBottom - height) > 0.5f)
            side.OffsetBottom = height;
    }

    // A line of the inspector, wrapped to its width.
    Label Line(string text, Color? color = null, int size = 14)
    {
        var label = Ledger.Label(text, size, color);
        label.CustomMinimumSize = new Vector2(InspectorWidth - 30, 0);
        return label;
    }

    /// <summary>
    /// A colonist's card (step 26b, UI plan UI-02; in tabs since step 46b). Now: their status and schedule under the
    /// name; what they are doing, and why; what needs seeing to now (lacking, unwell); their needs as bars, a fuller bar
    /// a more pressing need; where they are and what they carry. Skills: their interests, and one short line a skill.
    /// Past (a founder): where they came from and what they told. With F3, the developer's trace under any tab.
    /// </summary>
    void ShowCard(ColonistCard card)
    {
        inspectorTitle!.Text = card.Name;
        inspectorKind!.Text = "COLONIST \u00b7 U: next tab \u00b7 I: hide";
        switch (cardTab)
        {
            case CardTab.Skills:
                ShowSkills(card);
                break;
            case CardTab.Past:
                ShowPast(card);
                break;
            default:
                ShowNow(card);
                break;
        }
        if (card.Diagnostics.Count > 0)
        {
            inspector!.AddChild(Gap());
            inspector.AddChild(Ledger.Heading("Developer's trace (F3)"));
            foreach (var line in card.Diagnostics)
                inspector.AddChild(Line(line.Text, Ledger.Faded, 12));
        }
    }

    void ShowNow(ColonistCard card)
    {
        inspector!.AddChild(Line(card.Status, Ledger.Parchment, 14));
        inspector.AddChild(Line(card.Schedule, Ledger.Faded, 12));
        inspector.AddChild(Gap());
        inspector.AddChild(Ledger.Heading("Doing"));
        inspector.AddChild(Line(card.Doing));
        // Why (step 26c, UI plan UI-03): the short reason under it; hovering over it shows what would help.
        if (card.Why.Player != "")
        {
            var why = Line("ⓘ " + card.Why.Player, Ledger.Faded, 12);
            why.MouseFilter = Control.MouseFilterEnum.Stop;          // so its tooltip shows
            why.TooltipText = card.Why.NextStep != "" ? "What would help: " + card.Why.NextStep : "Nothing needs doing about it.";
            inspector.AddChild(why);
        }
        foreach (var alert in card.Alerts)
            inspector.AddChild(Line(alert.Label + ": " + alert.Text, Ledger.Warning));
        inspector.AddChild(Gap());
        // Needs: counted as deficits (0 not at all, 100 at its limit), so the bar fills as the need grows. The number
        // and the word say it too, so the colour is never the only sign (FP-11).
        inspector.AddChild(Ledger.Heading("Needs: how pressing"));
        foreach (var need in card.Needs)
            inspector.AddChild(NeedRow(need));
        inspector.AddChild(Gap());
        foreach (var line in card.More.Where(l => l.Label is "Where" or "Carrying"))
            inspector.AddChild(Line(line.Label + ": " + line.Text, Ledger.Faded, 12));
    }

    // Skills: the interests, then a short line a skill: "Carpentry · Novice · 70% · enjoys", the full words in its
    // tooltip.
    void ShowSkills(ColonistCard card)
    {
        inspector!.AddChild(Ledger.Heading("Skills: rank · pace"));
        foreach (var line in card.Skills)
        {
            if (line.Label == "Interests")
                continue;
            var label = Line(line.Label + " · " + Inspect.ShortSkill(line.Text));
            label.MouseFilter = Control.MouseFilterEnum.Stop;
            label.TooltipText = line.Label + ": " + line.Text;
            inspector.AddChild(label);
        }
        if (card.Skills.FirstOrDefault(l => l.Label == "Interests") is Line interests)
        {
            inspector.AddChild(Gap());
            inspector.AddChild(Ledger.Heading("Interests"));
            inspector.AddChild(Line(char.ToUpperInvariant(interests.Text[0]) + interests.Text[1..]));
        }
    }

    // Past (step 44a): where they came from, and what they told the colony.
    void ShowPast(ColonistCard card)
    {
        if (card.More.FirstOrDefault(l => l.Label == "Past") is Line past)
        {
            inspector!.AddChild(Ledger.Heading("Came from"));
            inspector.AddChild(Line(char.ToUpperInvariant(past.Text[0]) + past.Text[1..]));
        }
        var told = card.More.Where(l => l.Label == "Told").ToList();
        if (told.Count > 0)
        {
            inspector!.AddChild(Gap());
            inspector.AddChild(Ledger.Heading("What they told"));
            foreach (var line in told)
                inspector.AddChild(Line("\u201c" + line.Text + "\u201d"));
        }
    }

    // A need: its name, a bar filled as far as it is pressing, and its level and word ("35 · wants").
    static Control NeedRow(NeedBar need)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 6);
        var name = Ledger.Label(need.Name, 13);
        name.AutowrapMode = TextServer.AutowrapMode.Off;
        name.CustomMinimumSize = new Vector2(78, 0);
        row.AddChild(name);
        var bar = new ProgressBar
        {
            MinValue = 0, MaxValue = 100, Value = need.Level, ShowPercentage = false,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            CustomMinimumSize = new Vector2(0, 10),
            TooltipText = need.Name + ": " + Math.Round(need.Level) + " of 100, " + need.Word + " (a fuller bar is a more pressing need)",
        };
        bar.AddThemeStyleboxOverride("background", Ledger.Flat(Ledger.Inset));
        bar.AddThemeStyleboxOverride("fill", Ledger.Flat(Ledger.Pressing(need.Pressing)));
        row.AddChild(bar);
        var value = Ledger.Label(Math.Round(need.Level) + " · " + need.Word, 12, need.Pressing >= 2 ? Ledger.Warning : Ledger.Faded);
        value.AutowrapMode = TextServer.AutowrapMode.Off;
        value.CustomMinimumSize = new Vector2(92, 0);
        row.AddChild(value);
        return row;
    }

    static Control Gap() => new Control { CustomMinimumSize = new Vector2(0, 4) };

    // The waiting list as an inspection, and a button per entry under it (made again only when the list changes).
    // The waiting list (J): each thing that waits with its reason and its own Go to button under it (step 47e, the art
    // desk's proposal: no separate list of buttons). They are made in the command box, again only when what they say
    // changes, so a button is not replaced under the mouse.
    Inspection WaitingList()
    {
        var waiting = Inspect.Waiting(Colony);
        var lines = new List<Line>();
        if (waiting.Count == 0)
            lines.Add(new Line("Nothing waits", "every building under way is being worked on, or nothing is planned"));
        string signature = "waiting:" + string.Join("|", waiting.Select(w => w.X + "," + w.Y + w.What + w.Why.Player
                                                                            + (trace ? w.Why.Trace : "")));
        if (signature != shownCommands)
        {
            ClearCommands(signature);
            foreach (var w in waiting)
            {
                var (wx, wy) = (w.X, w.Y);
                var entry = new VBoxContainer();
                entry.AddThemeConstantOverride("separation", 2);
                entry.AddChild(Line(w.What + " (" + wx + ", " + wy + ")"));
                entry.AddChild(Line(w.Why.Player, Ledger.Faded, Ledger.Small));
                if (trace)
                    entry.AddChild(Line("[" + w.Why.Trace + "]", Ledger.Faded, Ledger.Small));
                var button = new Button { Text = "Go to", SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin,
                                          CustomMinimumSize = new Vector2(96, Ledger.CompactHeight),
                                          TooltipText = "Show " + w.What + " at (" + wx + ", " + wy + ") and pick it" };
                button.Pressed += () =>
                {
                    camera!.Position = new Vector2(wx + 0.5f, wy + 0.5f);
                    PickTile(wx, wy);
                };
                entry.AddChild(button);
                if (commandBox!.GetChildCount() > 0)
                    commandBox.AddChild(new HSeparator());       // a line between one and the next
                commandBox.AddChild(entry);
            }
        }
        return new Inspection("Waiting (" + waiting.Count + ")", lines);
    }

    // The picked tile's commands as buttons, each with its key on it.
    void ShowCommands(IReadOnlyList<Command> commands)
    {
        if (listWaiting)
            return;                  // the waiting list keeps its own buttons
        string signature = string.Join("|", commands.Select(c => c.Label)) + "@" + view!.SelectedTile;
        if (signature == shownCommands)
            return;
        ClearCommands(signature);
        foreach (var command in commands)
        {
            var c = command;
            var button = new Button { Text = c.Label + " (" + c.Key + ")", TooltipText = c.Tooltip };
            button.Pressed += () => Do(c);
            commandBox!.AddChild(button);
        }
    }

    void ClearCommands(string signature)
    {
        shownCommands = signature;
        // Taken out at once (not only freed at the end of the frame), so the inspector's height is measured from the
        // new ones (FitInspector).
        foreach (var child in commandBox!.GetChildren())
        {
            commandBox.RemoveChild(child);
            child.QueueFree();
        }
    }

    void Do(Command command)
    {
        if (command.Run == null)
        {
            Aim(command);            // it needs a tile: pick it first
            return;
        }
        command.Run();
        said!.Text = command.Label + ": done.";
        ShowInspection();
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true } key)
            return;
        // With time running on the world map (step 49), only Space and the speed keys reach the colony.
        if (worldMap != null && key.Keycode is not (Key.Space or Key.Key1 or Key.Key2 or Key.Key3 or Key.Key4 or Key.Key5 or Key.Key6))
            return;
        // While building, the arrows, Enter, R, F and Esc are the build tool's (arrows may repeat when held).
        if (BuildKey(key.Keycode))
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (key.Echo)
            return;
        // The picked tile's commands by their keys (P, X, R).
        if (!key.AltPressed && view!.SelectedTile is var (tx, ty) && !listWaiting
            && Inspect.Commands(Colony, tx, ty).FirstOrDefault(c => key.Keycode == (Key)c.Key) is Command command)
        {
            Do(command);
            GetViewport().SetInputAsHandled();
            return;
        }
        switch (key.Keycode)
        {
            case Key.S when key.AltPressed:
                ToggleManage(Manage.Schedules);
                break;
            case Key.W when key.AltPressed:
                ToggleManage(Manage.Work);
                break;
            case Key.Q when key.AltPressed:
                ToggleManage(Manage.Squads);
                break;
            case Key.E when key.AltPressed:
                ToggleManage(Manage.Expeditions);
                break;
            case Key.Escape when managing != Manage.None:
                CloseManage();
                break;
            case Key.Escape when buildPanel != null:
                CloseBuildPanel();
                break;
            case Key.Escape when Picked:
                LetGo();
                break;
            case Key.I when Picked:
                ToggleHidden();
                break;
            case Key.U when Picked:
                ToggleMore();
                break;
            case Key.M when WorldShown:
                OpenWorldMap();
                break;
            case Key.B:
                ToggleBuildPanel();
                break;
            case Key.J:
                ShowWaiting();
                break;
            case Key.F3:
                trace = !trace;
                said!.Text = trace ? "Developer's trace shown (F3 hides it)." : "Developer's trace hidden.";
                ShowInspection();
                break;
            case Key.Space:
                TogglePause();
                break;
            case >= Key.Key1 and <= Key.Key6:
                SetSpeed(Pacer.Speeds[(int)(key.Keycode - Key.Key1)]);
                break;
            case Key.Tab:
                NextWorker();
                break;
            default:
                return;
        }
        GetViewport().SetInputAsHandled();
    }

    // Tab: the colonist after the one picked (the first if none), with the camera on them.
    void NextWorker()
    {
        var workers = Colony.Work!.Workers.ToList();
        if (workers.Count == 0)
            return;
        int at = view!.SelectedWorker is ColonistId id ? workers.FindIndex(w => w.Id == id) : -1;
        PickWorker(workers[(at + 1) % workers.Count].Id, true);
    }

    /// <summary>Runs the colony `minutes` at once (for testing: `-- --run <minutes>`).</summary>
    public void RunFor(int minutes) => Colony.RunMinutes(minutes);

    /// <summary>Shows a message on the bar (a warning about the loaded save).</summary>
    public void Tell(string message)
    {
        if (said == null)
            pending.Add(message);
        else
            said.Text = message;
    }

    readonly List<string> pending = new();

    // ---- Saving ------------------------------------------------------------------------------------------------------

    /// <summary>Saves the colony into the colonies folder; returns what to tell the player.</summary>
    public string Save()
    {
        var now = Colony.Now;
        string file = string.Format("{0}-year-{1}-month-{2:00}-day-{3:00}-{4:00}{5:00}.json", name, Colony.YearOf(now), now.Month,
                                    now.DayOfMonth, now.Hour, now.Minute);
        Directory.CreateDirectory(Saves.ColonyFolder);
        return session.SaveAs(Path.Combine(Saves.ColonyFolder, file)) ? "Saved as " + file : "Could not save: " + session.Reports[^1];
    }
}
