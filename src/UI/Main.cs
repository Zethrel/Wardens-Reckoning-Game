// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using Godot;
using WardensReckoning.Colony;
using WardensReckoning.Sim;
using WardensReckoning.World;

namespace WardensReckoning.UI;

/// <summary>
/// The game's first node (src/UI/Main.tscn): it shows the main menu, and swaps it for the map when a
/// world is opened, or for the colony when one is founded or loaded. Everything on screen is a child of this node.
/// </summary>
public partial class Main : Node
{
    Node? screen;
    bool quitting;
    AudioStreamPlayer? titleMusic;
    Tween? titleFade;

    public override void _Ready()
    {
        GetTree().AutoAcceptQuit = false;
        GetTree().Root.CloseRequested += Quit;
        Settings.Load();
        Settings.Apply();
        // The Warden's Ledger look for every control (step 47a): merged into Godot's default theme, which every control
        // falls back to. (Set on the window only, it did not reach the screens: they hang under this node, and a
        // plain node does not pass a theme on.)
        ThemeDB.GetDefaultTheme().MergeWith(Ledger.Theme());
        // Behind everything, where no screen draws: the ledger's darkest colour, not Godot's grey.
        RenderingServer.SetDefaultClearColor(Ledger.Inset);
        // Started with `-- --world <folder or world.json>`, the game opens that world at once
        // (for testing: Godot passes everything after "--" to the game).
        var arguments = OS.GetCmdlineUserArgs();
        int at = Array.IndexOf(arguments, "--world");
        if (at >= 0 && at + 1 < arguments.Length)
            OpenWorld(arguments[at + 1]);
        else
            ShowMainMenu();
        // `-- --run <years>` runs that many years on the opened world.
        int run = Array.IndexOf(arguments, "--run");
        if (run >= 0 && run + 1 < arguments.Length && screen is MapScreen played && int.TryParse(arguments[run + 1], out int count))
            played.RunYears(count);
        // `-- --save` saves the game into the saves folder, as the in-game menu's Save does (a colony: after
        // --found, into the colonies folder).
        if (Array.IndexOf(arguments, "--save") >= 0 && screen is MapScreen saving)
            GD.Print(saving.SaveNow());
        // `-- --load <save>` loads a saved game.
        int load = Array.IndexOf(arguments, "--load");
        if (load >= 0 && load + 1 < arguments.Length)
            LoadGame(arguments[load + 1]);
        // `-- --year <year>` shows that year of the opened world.
        int pick = Array.IndexOf(arguments, "--year");
        if (pick >= 0 && pick + 1 < arguments.Length && screen is MapScreen map && int.TryParse(arguments[pick + 1], out int year))
            map.CallDeferred(MapScreen.MethodName.PickYear, year);
        // `-- --book <faction>` opens the book at that faction's history (-1: the whole book).
        int opened = Array.IndexOf(arguments, "--book");
        if (opened >= 0 && opened + 1 < arguments.Length && screen is MapScreen reading && int.TryParse(arguments[opened + 1], out int which))
            reading.CallDeferred(MapScreen.MethodName.OpenBook, which);
        // `-- --search <text>` types that in the book's search box (with --book, for testing).
        int sought = Array.IndexOf(arguments, "--search");
        if (sought >= 0 && sought + 1 < arguments.Length && screen is MapScreen searching)
            searching.CallDeferred(MapScreen.MethodName.SearchBook, arguments[sought + 1]);
        // `-- --site <site>` shows that founding site's offer on the world map (with --world, for testing).
        int shown = Array.IndexOf(arguments, "--site");
        if (shown >= 0 && shown + 1 < arguments.Length && screen is MapScreen offering && int.TryParse(arguments[shown + 1], out int offered))
            offering.CallDeferred(MapScreen.MethodName.OpenSiteNumber, offered);
        // `-- --found <site>` founds a colony at that founding site of the opened world (with --world).
        int found = Array.IndexOf(arguments, "--found");
        // `-- --season <0 to 3>` with it: the season it starts in (0 spring, 3 winter).
        int season = Array.IndexOf(arguments, "--season");
        int starting = season >= 0 && season + 1 < arguments.Length && int.TryParse(arguments[season + 1], out int s) && s is >= 0 and < 4 ? s : 0;
        // `-- --arrive <month>,<day>,<hour>,<minute>` with it: the founders arrive at that moment of the colony's first
        // year instead (for testing; e.g. 12,28,23,50 to see the world's new year ten game minutes later, step 43b).
        int arrive = Array.IndexOf(arguments, "--arrive");
        Moment? arrival = null;
        if (arrive >= 0 && arrive + 1 < arguments.Length)
            try
            {
                arrival = arguments[arrive + 1].Split(',').Select(int.Parse).ToArray() is [var month, var day, var hour, var minute]
                    ? new Moment(Calendar.TickOf(1, month, day, hour, minute))
                    : throw new FormatException("four numbers are needed");
            }
            catch (Exception e) when (e is FormatException or OverflowException or ArgumentOutOfRangeException)
            {
                GD.PrintErr("--arrive " + arguments[arrive + 1] + " is ignored: " + e.Message);
            }
        if (found >= 0 && found + 1 < arguments.Length && screen is MapScreen founding && int.TryParse(arguments[found + 1], out int site))
            FoundColony(founding.World, founding.Game, site, starting, WholeWorldAsked, arrival, founding.FoundingParty, founding.FoundingSeed);
        // `-- --found-cell <x>,<y>` founds a colony on the local map the game makes for that world cell (step 44c1, for
        // testing LocalMaker: the map an expedition will find there; with --world).
        int foundCell = Array.IndexOf(arguments, "--found-cell");
        if (foundCell >= 0 && foundCell + 1 < arguments.Length && screen is MapScreen onCell
            && arguments[foundCell + 1].Split(',') is [var cellX, var cellY] && int.TryParse(cellX, out int fx) && int.TryParse(cellY, out int fy))
            FoundColony(onCell.World, onCell.Game, 0, starting, WholeWorldAsked, arrival, onCell.FoundingParty, onCell.FoundingSeed, (fx, fy));
        if (Array.IndexOf(arguments, "--save") >= 0 && screen is ColonyScreen savingColony)
            GD.Print(savingColony.Save());
        // `-- --colony <save>` loads a saved colony.
        int colony = Array.IndexOf(arguments, "--colony");
        if (colony >= 0 && colony + 1 < arguments.Length)
            LoadColony(arguments[colony + 1]);
        // `-- --inspect <x>,<y>` inspects that tile of the colony (with --found or --colony).
        int inspect = Array.IndexOf(arguments, "--inspect");
        if (inspect >= 0 && inspect + 1 < arguments.Length && screen is ColonyScreen looking
            && arguments[inspect + 1].Split(',') is [var ix, var iy] && int.TryParse(ix, out int tx) && int.TryParse(iy, out int ty))
            looking.CallDeferred(ColonyScreen.MethodName.PickTile, tx, ty);
        // For trying the colony screen without a mouse: `-- --build <wall|floor|small_house|stockpile|...>` takes
        // that tool, `-- --place x0,y0,x1,y1` places from one tile to the other (several may follow each other),
        // `-- --preview x0,y0,x1,y1` only shows it, `-- --do <key>,x,y` does the command of that key on the picked tile (a command needing a tile: on (x, y)),
        // `-- --run <minutes>` lets the colony work, `-- --world-cell x,y` opens the world map with that cell's box (step
        // 51a2), `-- --waiting` lists
        // what waits.
        if (screen is ColonyScreen building)
            for (int i = 0; i < arguments.Length - 1; i++)
            {
                string value = arguments[i + 1];
                switch (arguments[i])
                {
                    case "--build":
                        building.PickTool(value);
                        break;
                    case "--place" or "--preview" when value.Split(',').Select(int.Parse).ToArray() is [var x0, var y0, var x1, var y1]:
                        building.PlaceAt(x0, y0, x1, y1, arguments[i] == "--place");
                        break;
                    case "--inspect" when value.Split(',').Select(int.Parse).ToArray() is [var px, var py]:
                        building.PickTile(px, py);
                        break;
                    case "--panel":
                        building.OpenBuildPanel();
                        break;
                    case "--do" when value.Split(',') is [var key, var dx, var dy]:
                        building.DoAt(key[0], int.Parse(dx), int.Parse(dy));
                        break;
                    case "--world-cell" when value.Split(',').Select(int.Parse).ToArray() is [var wx, var wy]:
                        building.CallDeferred(ColonyScreen.MethodName.LookAtWorldCell, wx, wy);
                        break;
                    case "--run" when int.TryParse(value, out int minutes):
                        building.RunFor(minutes);
                        break;
                }
            }
        if (Array.IndexOf(arguments, "--waiting") >= 0 && screen is ColonyScreen listing)
            listing.ShowWaiting();
        // `-- --bench [file]` measures the colony's drawing and quits (step 27b, ColonyScreen.Bench.cs; with --found or
        // --colony).
        int bench = Array.IndexOf(arguments, "--bench");
        if (bench >= 0 && screen is ColonyScreen measuring)
            measuring.Bench(bench + 1 < arguments.Length && !arguments[bench + 1].StartsWith("--") ? arguments[bench + 1] : "bench-colony.md");
        // `-- --speed-bench [file]` measures how fast the colony really runs at 5x, 10x and 20x and quits (step 39,
        // library Review 53; ColonyScreen.SpeedBench.cs; with --found or --colony).
        int speedBench = Array.IndexOf(arguments, "--speed-bench");
        if (speedBench >= 0 && screen is ColonyScreen racing)
            racing.SpeedBench(speedBench + 1 < arguments.Length && !arguments[speedBench + 1].StartsWith("--") ? arguments[speedBench + 1] : "bench-speed.md");
        // `-- --screenshot <file.png>` saves what is on screen after a few frames and quits (for testing).
        int shot = Array.IndexOf(arguments, "--screenshot");
        if (shot >= 0 && shot + 1 < arguments.Length)
            Screenshot(arguments[shot + 1], Array.IndexOf(arguments, "--menu") >= 0);
    }

    async void Screenshot(string file, bool menu)
    {
        for (int i = 0; i < 10; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        // `-- --shot-wait <seconds>` waits longer first (step 59c: the painted map takes a second or two to make).
        int wait = Array.IndexOf(OS.GetCmdlineUserArgs(), "--shot-wait");
        if (wait >= 0 && wait + 1 < OS.GetCmdlineUserArgs().Length && double.TryParse(OS.GetCmdlineUserArgs()[wait + 1], System.Globalization.CultureInfo.InvariantCulture, out double seconds))
            await ToSignal(GetTree().CreateTimer(seconds, processAlways: true), SceneTreeTimer.SignalName.Timeout);
        if (menu)
            Input.ParseInputEvent(new InputEventAction { Action = "ui_cancel", Pressed = true });
        for (int i = 0; i < 10; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        GetViewport().GetTexture().GetImage().SavePng(file);
        Quit();
    }

    internal SessionMusic? Music { get; private set; }

    void Show(Node next)
    {
        if (next is not ColonyScreen && Music != null)
        {
            Music.Screen = null;
            RemoveChild(Music);
            Music.QueueFree();
            Music = null;
        }
        screen?.QueueFree();
        screen = next;
        AddChild(next);
    }

    /// <summary>The colony screen of `session` showing its colony at home, or the site of expedition `visit` (step
    /// 44c2b): switching maps makes a new screen; the session, and both maps, run on as they were.</summary>
    public void ShowColony(Session session, string name, CaravanId? visit, string? message = null, bool newlyFounded = false)
    {
        var shown = new ColonyScreen(this, session, name, visit);
        if (Music?.Session != session)
        {
            if (Music != null)
            {
                RemoveChild(Music);
                Music.QueueFree();
            }
            FadeTitleMusic();
            Music = new SessionMusic { Session = session, FoundingCuePending = newlyFounded };
            AddChild(Music);
        }
        Music!.Screen = shown;
        Show(shown);
        if (message != null)
            shown.Tell(message);
    }

    public void ShowMainMenu(string message = "")
    {
        GetTree().Paused = false;
        Show(new MainMenu(this, message));
        PlayTitleMusic();
    }

    /// <summary>Opens the exported world in `path` (its folder or its world.json); back to the menu with the reason if it cannot.</summary>
    public void OpenWorld(string path)
    {
        ExportedWorld world;
        try
        {
            world = ExportedWorld.Read(path);
        }
        catch (Exception e) when (e is WorldFileException or IOException or UnauthorizedAccessException)
        {
            ShowMainMenu("That world could not be opened: " + e.Message);
            return;
        }
        Settings.LastWorld = Path.Combine(world.Folder, "world.json");
        Settings.Save();
        // A world exported with "continue" starts a new game on it; an older one can only be looked at.
        Game? game = null;
        string note = "";
        try
        {
            game = new Game(world, SeedFromArguments() ?? Game.NewSeed()) { WholeWorld = WholeWorldAsked };
        }
        catch (WorldFileException e)
        {
            note = "Only to look at: " + e.Message;
        }
        // The founders are drawn by the colony's seed, chosen now, so they are the same at every site (step 44a).
        Show(new MapScreen(this, world, game, note, game?.WholeWorld ?? WholeWorldAsked) { FoundingSeed = SeedFromArguments() ?? Game.NewSeed() });
    }

    /// <summary>Whether a new game shows the whole world (step 38, library Review 52 K3): the main menu's "Show the
    /// whole world", or `-- --whole-world` for testing.</summary>
    static bool WholeWorldAsked => Settings.ShowWholeWorld || Array.IndexOf(OS.GetCmdlineUserArgs(), "--whole-world") >= 0;

    /// <summary>Loads a saved game; back to the main menu with the reason if it cannot.</summary>
    /// <summary>Shows the map screen of `game` again, as it now shows the world (step 48: after "Show the whole world"
    /// was turned on or off in its settings), with the same founders (`foundingSeed`).</summary>
    public void ShowWorld(Game game, long foundingSeed)
    {
        GetTree().Paused = false;
        Show(new MapScreen(this, game.World, game, "", game.WholeWorld) { FoundingSeed = foundingSeed });
    }

    public void LoadGame(string path)
    {
        Game game;
        try
        {
            game = SaveFile.Read(path);
        }
        catch (Exception e) when (e is WorldFileException or IOException or UnauthorizedAccessException)
        {
            ShowMainMenu("That game could not be loaded: " + e.Message);
            return;
        }
        GetTree().Paused = false;
        Show(new MapScreen(this, game.World, game, "", game.WholeWorld) { FoundingSeed = SeedFromArguments() ?? Game.NewSeed() });
    }

    /// <summary>The colony's content (content/*.json in the game's folder), checked; null, with the main menu
    /// showing why, if it has problems.</summary>
    /// <summary>The colony's content once read without trouble (for screens that show what it says), else null.</summary>
    public Content? Content => content ??= TryContent();
    Content? content;

    static Content? TryContent()
    {
        try
        {
            return Content.Load(ProjectSettings.GlobalizePath("res://content"));
        }
        catch (Exception e) when (e is ContentException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>The colony's content, or null (and the main menu with the reason) if it can't be read.</summary>
    Content? LoadContent()
    {
        try
        {
            return Content.Load(ProjectSettings.GlobalizePath("res://content"));
        }
        catch (Exception e) when (e is ContentException or IOException or UnauthorizedAccessException)
        {
            ShowMainMenu("The colony's content could not be read: " + e.Message);
            return null;
        }
    }

    /// <summary>
    /// Founds a colony at founding site `site` of `world` (step 18a): the founders arrive on its local map at 08:00
    /// on the first day of the colony's first year, with the colony's own seed (drawn at random, or `-- --seed`).
    /// It joins `game`, the world as the map showed it (step 42, library Review 56): its first year is the one after
    /// the world's last, and the world runs on beside it; with no game (a world that cannot run on), the world
    /// stands still. Back to the main menu with the reason if the map cannot be read.
    /// </summary>
    public void FoundColony(ExportedWorld world, Game? game, int site, int season = 0, bool whole = false, Moment? arrival = null,
                            IReadOnlyList<Founder>? founders = null, long? seed = null, (int X, int Y)? cell = null)
    {
        if (LoadContent() is not Content content)
            return;
        Colony.Colony colony;
        try
        {
            // A founding site's map from the export, or (`cell`, `-- --found-cell`) the map the game makes for a cell.
            var map = cell is (int cx, int cy)
                ? (cx >= 0 && cy >= 0 && cx < world.Size && cy < world.Size ? LocalMaker.Make(world, cx, cy, content.Local)
                                                                              : throw new ArgumentException("no cell " + cx + "," + cy + " on this world"))
                : world.LocalMap(site);
            long colonySeed = seed ?? SeedFromArguments() ?? Game.NewSeed();
            // It begins in the season the player chose (step 33, library Review 50 S1), spring by default.
            // (`arrival`: another moment of the first year, for testing; `-- --arrive`.) The founders are those the
            // map drew (step 44a), with their own names.
            colony = Founding.Found(colonySeed, arrival ?? Founding.Start(season), content, map,
                                    founders?.Select(f => f.Past.Name).ToList()).Colony;
            if (founders != null && cell is (int ax, int ay))
                Founders.Arrive(colony, founders, world.Size, ax, ay);
            else if (founders != null && world.FoundingSites.FirstOrDefault(s => s.Site == site) is FoundingSite at)
                Founders.Arrive(colony, founders, world.Size, at.X, at.Y);
            // What it knows of the world (step 38): the whole world only if the game shows it.
            colony.Knowledge = new WorldKnowledge(whole);
            // Its years follow the world's (step 42).
            colony.Join(game, game?.Year ?? world.Years);
        }
        catch (Exception e) when (e is WorldFileException or ArgumentException or IOException)
        {
            ShowMainMenu("The colony could not be founded: " + e.Message);
            return;
        }
        Play(colony, newlyFounded: true);
    }

    /// <summary>
    /// Loads a saved colony. A save changed outside the game is only loaded if the player says so (library Review
    /// 35): they are asked first. Back to the main menu with the reason if it cannot be loaded.
    /// </summary>
    public void LoadColony(string path, bool acceptChanged = false)
    {
        if (LoadContent() is not Content content)
            return;
        Opened opened;
        try
        {
            opened = ColonySave.Open(path, content, acceptChanged);
        }
        catch (ColonySaveChangedException e)
        {
            var ask = new ConfirmationDialog
            {
                Title = "This save was changed",
                DialogText = e.Message + "\n\nLoad it anyway?",
                OkButtonText = "Load it",
                CancelButtonText = "Do not load",
                ProcessMode = ProcessModeEnum.Always,
            };
            ask.Confirmed += () => LoadColony(path, true);
            AddChild(ask);
            ask.PopupCentered();
            return;
        }
        catch (ColonySaveException e)
        {
            ShowMainMenu("That colony could not be loaded: " + e.Message);
            return;
        }
        Play(opened.Colony, opened.Warnings);
    }

    // The colony screen for `colony`, its autosaves in a folder of their own, any warnings shown on its bar.
    void Play(Colony.Colony colony, IReadOnlyList<string>? warnings = null, bool newlyFounded = false)
    {
        GetTree().Paused = false;
        string name = "colony-" + colony.Seed;
        var session = new Session(colony, Saves.AutosavesOf(name));
        ShowColony(session, name, null, newlyFounded: newlyFounded);
        var shown = (ColonyScreen)screen!;
        foreach (var warning in warnings ?? Array.Empty<string>())
            shown.Tell(warning);
    }

    // `-- --seed <number>` starts the game with that seed (for testing).
    static long? SeedFromArguments()
    {
        var arguments = OS.GetCmdlineUserArgs();
        int at = Array.IndexOf(arguments, "--seed");
        return at >= 0 && at + 1 < arguments.Length && long.TryParse(arguments[at + 1], out long seed) ? seed : null;
    }

    void PlayTitleMusic()
    {
        titleFade?.Kill();
        titleFade = null;
        if (titleMusic == null)
        {
            string path = "res://assets/music/" + Soundtrack.Tracks[Soundtrack.Title].File + ".ogg";
            if (!ResourceLoader.Exists(path) || ResourceLoader.Load<AudioStreamOggVorbis>(path) is not { } stream)
                return;
            stream.Loop = true;
            titleMusic = new AudioStreamPlayer { Bus = "Music", Stream = stream, ProcessMode = ProcessModeEnum.Always };
            AddChild(titleMusic);
        }
        titleMusic.VolumeDb = 0;
        if (!titleMusic.Playing)
            titleMusic.Play();
    }

    void FadeTitleMusic()
    {
        if (titleMusic?.Playing != true)
            return;
        titleFade?.Kill();
        titleFade = CreateTween().SetPauseMode(Tween.TweenPauseMode.Process).SetIgnoreTimeScale(true);
        titleFade.TweenMethod(Callable.From<float>(gain => titleMusic.VolumeDb = Mathf.LinearToDb(Mathf.Max(gain, 0.0001f))),
                             Mathf.DbToLinear(titleMusic.VolumeDb), 0.0f, 1);
        titleFade.TweenCallback(Callable.From(titleMusic.Stop));
    }

    public async void Quit()
    {
        if (quitting)
            return;
        quitting = true;
        Music?.StopPlayback();
        titleFade?.Kill();
        titleMusic?.Stop();

        // Let the audio server retire its playback objects before the scene tree shuts down.
        var tree = GetTree();
        double drain = Math.Max(0.1, AudioServer.GetTimeToNextMix() + AudioServer.GetOutputLatency());
        await ToSignal(tree.CreateTimer(drain, processAlways: true, ignoreTimeScale: true), SceneTreeTimer.SignalName.Timeout);
        tree.Quit();
    }
}
