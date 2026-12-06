// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using Godot;
using WardensReckoning.Colony;

namespace WardensReckoning.UI;

/// <summary>
/// Building from the colony screen (step 18b, library Review 38): the second file of ColonyScreen (a "partial"
/// class may be written in several files; C# joins them into one).
///
/// Pick what to build in the build panel (B), then on the map:
///
/// - walls, doors and roads: drag a straight line (a click is one tile);
/// - floors, stockpiles and gathering places (step 25d): drag a box;
/// - the well and the small house: click where its top left corner goes; R turns the house, F mirrors it;
/// - take down: drag over what to take down;
/// - fell trees (step 28a): drag a box over the trees to fell (a click is one); leave standing: drag a box over
///   marked trees to unmark them.
///
/// While dragging, every tile shows whether it may go there (ColonyView.Ghost), and the bar says why not. Without a
/// mouse: the arrow keys move the cursor, Enter starts a line or a box and Enter again places it (a well or a house
/// at once). Esc stops building. What is placed only plans it: the colonists build it (Build.cs).
/// </summary>
public partial class ColonyScreen
{
    // How a tool places: along a line, as a box, one thing at the cursor, or a template.
    enum Shape { Line, Box, Single, Template }

    // The tool in hand: what it places ("wall", "small_house"; "stockpile"; "take down") and how.
    // A tool and the build panel's group it is listed under (step 47e, the art desk's proposal: Containers, Buildings,
    // Zones, Orders; before, step 32's Build, Zones, Orders).
    sealed record Tool(string What, string Name, Shape Shape, string Section = "Buildings");

    Tool? tool;
    Command? target;                 // a command waiting for its tile (moving a bedroll), with the tool "target"
    (int X, int Y)? anchor;          // where the drag (or the first Enter) began
    (int X, int Y) cursor;
    int turns;
    bool mirror;
    Control? buildPanel;
    ScrollContainer? buildScroll;
    Control? buildColumn;

    const string Stockpile = "stockpile";
    const string GatheringPlace = "gathering place";   // step 25d
    const string MeetingPlaceTool = "meeting place";    // step 44b1
    const string TakeDown = "take down";
    const string FellTrees = "fell trees";          // step 28a
    const string LeaveTrees = "leave trees";
    const string Target = "target";

    /// <summary>Takes a command that needs a tile (Command.RunAt) in hand: the next tile picked is where it goes.</summary>
    void Aim(Command command)
    {
        target = command;            // first: Pick draws the preview, which asks the command
        Pick(new Tool(Target, command.Label, Shape.Single));
        Tell(command.Label + ": pick the tile (Enter or a click). Esc stops.");
        UpdateGhost();
    }

    /// <summary>Every tool the build panel offers, in its order and its four groups (step 47e, the art desk's proposal;
    /// step 32, library Review 49 M1, had three): Containers (the pieces that hold something: barrel, crate, wash
    /// basin), Buildings (the other pieces of the content, then its templates), Zones (stockpiles, gathering places)
    /// and Orders (taking down, felling, leaving trees standing).</summary>
    IEnumerable<Tool> Tools()
    {
        var content = Colony.Content!;
        // The colony plans its own ice holes, so they are not offered.
        var pieces = content.Pieces.Where(p => !p.Value.OpensIce).ToList();
        foreach (var (id, piece) in pieces.Where(p => p.Value.IsContainer))
            yield return new Tool(id, piece.Name, PieceShape(id, piece), "Containers");
        foreach (var (id, piece) in pieces.Where(p => !p.Value.IsContainer))
            yield return new Tool(id, piece.Name, PieceShape(id, piece));
        foreach (var (id, template) in content.Templates)
            yield return new Tool(id, template.Name, Shape.Template);
        yield return new Tool(Stockpile, "Stockpile", Shape.Box, "Zones");
        yield return new Tool(GatheringPlace, "Gathering place", Shape.Box, "Zones");
        yield return new Tool(MeetingPlaceTool, "Meeting place", Shape.Box, "Zones");
        yield return new Tool(TakeDown, "Take down", Shape.Line, "Orders");
        yield return new Tool(FellTrees, "Fell trees", Shape.Box, "Orders");
        yield return new Tool(LeaveTrees, "Leave trees standing", Shape.Box, "Orders");
    }

    // How a piece is placed: a piece bigger than one tile one at a time, floors as a box, the rest along a line.
    static Shape PieceShape(string id, PieceKind piece) =>
        piece.Width > 1 || piece.Height > 1 ? Shape.Single : id == "floor" ? Shape.Box : Shape.Line;

    /// <summary>Opens or closes the build panel (B): a column of buttons over the map's top left corner, as tall as
    /// fits above the bar and scrolling if there are more (at a large interface size). The first has the keyboard's
    /// focus: the arrows move between them (scrolling with them), Enter picks one.</summary>
    void ToggleBuildPanel()
    {
        if (buildPanel != null)
        {
            CloseBuildPanel();
            return;
        }
        var panel = new PanelContainer { Position = new Vector2(8, 8) };
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true };
        panel.AddChild(scroll);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 2);
        scroll.AddChild(column);
        column.AddChild(Ledger.Label("Build (B)", 16));
        Button? first = null;
        string? section = null;
        foreach (var t in Tools())
        {
            // A heading where a group begins: small brass capitals, not a button. A label takes no focus, so the arrows
            // go from the last button of one group to the first of the next, as one list.
            if (t.Section != section)
            {
                if (section != null)
                    column.AddChild(new Control { CustomMinimumSize = new Vector2(0, 4) });     // a little room above
                section = t.Section;
                column.AddChild(Ledger.Heading(section));
            }
            var picked = t;
            var button = new Button { Text = t.Name, Alignment = HorizontalAlignment.Left,
                                      TooltipText = Hint(t) };
            button.Pressed += () => Pick(picked);
            column.AddChild(button);
            first ??= button;
        }
        hudLayer!.AddChild(panel);
        buildPanel = panel;
        buildScroll = scroll;
        buildColumn = column;
        FitBuildPanel();
        first?.GrabFocus();
    }

    /// <summary>Keeps the build panel as tall as its buttons but above the bar (each frame: the bar may wrap onto a
    /// second line, or the interface size change).</summary>
    void FitBuildPanel()
    {
        if (buildScroll == null || buildColumn == null || buildPanel == null)
            return;
        var needed = buildColumn.GetCombinedMinimumSize();
        float room = bar!.GetGlobalRect().Position.Y - 16 - buildPanel.Position.Y;
        var size = new Vector2(needed.X + 16, Math.Max(80, Math.Min(needed.Y, room)));
        if (buildScroll.CustomMinimumSize != size)
        {
            buildScroll.CustomMinimumSize = size;
            buildPanel.ResetSize();         // shrink back too, not only grow
        }
    }

    /// <summary>Opens the build panel (for testing: `-- --panel x`).</summary>
    public void OpenBuildPanel()
    {
        if (buildPanel == null)
            ToggleBuildPanel();
    }

    void CloseBuildPanel()
    {
        buildPanel?.QueueFree();
        buildPanel = null;
        buildScroll = null;
        buildColumn = null;
    }

    // What a tool does, in a sentence (the button's tooltip, and the bar's words while it is in hand).
    static string Hint(Tool t) => t.Shape switch
    {
        Shape.Line when t.What == TakeDown => "Drag over what to take down. Esc stops.",
        Shape.Line => "Drag a straight line of " + t.Name.ToLowerInvariant() + " (a click is one). Esc stops.",
        Shape.Box when t.What == Stockpile => "Drag the stockpile's area. Esc stops.",
        Shape.Box when t.What == FellTrees => "Drag a box over the trees to fell (a click is one). Esc stops.",
        Shape.Box when t.What == LeaveTrees => "Drag a box over marked trees to leave them standing. Esc stops.",
        Shape.Box when t.What == GatheringPlace => "Drag the gathering place's area: talks happen there more often. Esc stops.",
        Shape.Box when t.What == MeetingPlaceTool => "Drag the meeting place's area: expeditions gather there before they set out. Esc stops.",
        Shape.Box => "Drag a box of " + t.Name.ToLowerInvariant() + ". Esc stops.",
        Shape.Template => "Click where its top left corner goes. R turns it, F mirrors it. Esc stops.",
        _ => "Click where its top left corner goes. Esc stops.",
    };

    /// <summary>Takes a tool in hand (for testing too: `-- --build wall`).</summary>
    public void PickTool(string what)
    {
        if (Tools().FirstOrDefault(t => t.What == what) is Tool t)
            Pick(t);
    }

    void Pick(Tool t)
    {
        CloseBuildPanel();
        tool = t;
        anchor = null;
        turns = 0;
        mirror = false;
        camera!.ArrowsMove = false;
        cursor = TileUnderMouse() ?? cursor;
        Tell(t.Name + ": " + Hint(t));
        UpdateGhost();
    }

    void PutDown()
    {
        tool = null;
        target = null;
        anchor = null;
        camera!.ArrowsMove = true;
        view!.Ghost = Array.Empty<(int, int, bool)>();
        view.Cursor = null;
        Tell("");
    }

    (int X, int Y)? TileUnderMouse()
    {
        var point = view!.GetGlobalMousePosition();
        var tile = ((int)Math.Floor(point.X), (int)Math.Floor(point.Y));
        return Colony.Ground!.Inside(tile.Item1, tile.Item2) ? tile : null;
    }

    /// <summary>With the tool in hand, places from (x0, y0) to (x1, y1) as a drag would (for testing: `-- --place
    /// x0,y0,x1,y1`); with only (x0, y0) given twice, shows the preview there without placing.</summary>
    public void PlaceAt(int x0, int y0, int x1, int y1, bool place)
    {
        if (tool == null)
            return;
        anchor = (x0, y0);
        cursor = (x1, y1);
        if (place)
            Place();
        else
            UpdateGhost();
    }

    /// <summary>Does the picked tile's command with key `key` (for testing: `-- --do M,x,y`); one that needs a tile
    /// is done on (x, y).</summary>
    public void DoAt(char key, int x, int y)
    {
        if (view!.SelectedTile is not var (tx, ty) || Inspect.Commands(Colony, tx, ty).FirstOrDefault(c => c.Key == key) is not Command command)
            return;
        Do(command);
        if (command.Run == null)
            PlaceAt(x, y, x, y, true);
    }

    // ---- The mouse and the keys, while building ---------------------------------------------------------------

    void OnPressed(Vector2 point)
    {
        if (tool == null)
        {
            if (!StartSelecting(point))      // step 29a: perhaps the start of a box, or Shift adding to the selection
                OnMapClick(point);
            return;
        }
        if (TileUnderMouse() is var (x, y))
        {
            cursor = (x, y);
            anchor = (x, y);
            UpdateGhost();
        }
    }

    void OnReleased(Vector2 point)
    {
        if (tool == null)
        {
            EndSelecting();                  // step 29a: a box selects those in it
            return;
        }
        if (anchor == null)
            return;
        if (TileUnderMouse() is var (x, y))
            cursor = (x, y);
        Place();
    }

    void OnMoved(Vector2 point)
    {
        if (tool == null)
        {
            Hover(point);                    // step 26d: what is under the mouse, marked (ColonyScreen.Notices.cs)
            DragSelecting(point);            // step 29a: a box to select colonists
            return;
        }
        if (TileUnderMouse() is not var (x, y) || (x, y) == cursor)
            return;
        cursor = (x, y);
        UpdateGhost();
    }

    /// <summary>The keys while building: arrows move the cursor, Enter starts and finishes, R and F turn and
    /// mirror, Esc stops. True if the key was one of them.</summary>
    bool BuildKey(Key key)
    {
        if (tool == null)
            return false;
        var ground = Colony.Ground!;
        (int dx, int dy) = key switch
        {
            Key.Left => (-1, 0),
            Key.Right => (1, 0),
            Key.Up => (0, -1),
            Key.Down => (0, 1),
            _ => (0, 0),
        };
        if ((dx, dy) != (0, 0))
        {
            cursor = (Math.Clamp(cursor.X + dx, 0, ground.Width - 1), Math.Clamp(cursor.Y + dy, 0, ground.Height - 1));
            camera!.Position = new Vector2(cursor.X + 0.5f, cursor.Y + 0.5f);
            UpdateGhost();
            return true;
        }
        switch (key)
        {
            case Key.Enter or Key.KpEnter:
                if (anchor == null && tool.Shape is Shape.Line or Shape.Box)
                {
                    anchor = cursor;
                    UpdateGhost();
                }
                else
                {
                    anchor ??= cursor;
                    Place();
                }
                return true;
            case Key.R when tool.Shape == Shape.Template:
                turns = (turns + 1) % 4;
                UpdateGhost();
                return true;
            case Key.F when tool.Shape == Shape.Template:
                mirror = !mirror;
                UpdateGhost();
                return true;
            case Key.Escape:
                PutDown();
                return true;
        }
        return false;
    }

    // ---- What would be placed, and placing it -------------------------------------------------------------

    // The tiles the tool covers now: from the anchor (or the cursor, before a drag) to the cursor.
    IReadOnlyList<(int X, int Y)> Covered()
    {
        var from = anchor ?? cursor;
        return tool!.Shape switch
        {
            Shape.Line => Shapes.Line(from.X, from.Y, cursor.X, cursor.Y),
            Shape.Box => Shapes.Box(from.X, from.Y, cursor.X, cursor.Y).Tiles.ToList(),
            _ => new[] { cursor },
        };
    }

    // Every tile as it would be, each one checked, and what the bar says about it.
    (IReadOnlyList<(int X, int Y, bool Ok)> Tiles, string Says) Look()
    {
        var work = Colony.Work!;
        var t = tool!;
        if (t.What == Target)
        {
            var check = target?.CheckAt?.Invoke(cursor.X, cursor.Y) ?? new Placement(false, "Nothing to place.");
            return (new[] { (cursor.X, cursor.Y, check.Ok) }, check.Ok ? t.Name + " here" : "Not here: " + check.Why);
        }
        if (t.What == Stockpile)
        {
            var from = anchor ?? cursor;
            var area = Shapes.Box(from.X, from.Y, cursor.X, cursor.Y);
            var check = work.CheckStockpile(area);
            return (area.Tiles.Select(p => (p.X, p.Y, check.Ok)).ToList(),
                    check.Ok ? "Stockpile, " + area.Width + " by " + area.Height : "Not here: " + check.Why);
        }
        if (t.What == MeetingPlaceTool)
        {
            var from = anchor ?? cursor;
            var area = Shapes.Box(from.X, from.Y, cursor.X, cursor.Y);
            var check = work.CheckMeetingPlace(area);
            return (area.Tiles.Select(p => (p.X, p.Y, check.Ok)).ToList(),
                    check.Ok ? "Meeting place, " + area.Width + " by " + area.Height : "Not here: " + check.Why);
        }
        if (t.What == GatheringPlace)
        {
            var from = anchor ?? cursor;
            var area = Shapes.Box(from.X, from.Y, cursor.X, cursor.Y);
            var check = work.CheckGathering(area);
            return (area.Tiles.Select(p => (p.X, p.Y, check.Ok)).ToList(),
                    check.Ok ? "Gathering place, " + area.Width + " by " + area.Height : "Not here: " + check.Why);
        }
        if (t.What is FellTrees or LeaveTrees)
        {
            // Only the trees count: the other tiles of the box are left out of the ghost, not shown as refused.
            var trees = Covered().Where(p => Colony.Ground!.ObstacleAt(p.X, p.Y) is string o && Colony.Content!.Trees.ContainsKey(o)).ToList();
            var tiles = trees.Select(p => (p.X, p.Y, t.What == FellTrees ? work.CheckFell(p.X, p.Y).Ok : Marked(p.X, p.Y) != null)).ToList();
            int n = tiles.Count(p => p.Item3);
            string what = t.What == FellTrees ? "Fell " : "Leave standing: ";
            return (tiles, n == 0 ? (t.What == FellTrees ? "No tree there to mark." : "No marked tree there.") : what + n + (n == 1 ? " tree" : " trees"));
        }
        if (t.What == TakeDown)
        {
            var tiles = Covered().Select(p => (p.X, p.Y, Inspect.Commands(Colony, p.X, p.Y).Any(c => c.Label == "Take down"))).ToList();
            int n = tiles.Count(p => p.Item3);
            return (tiles, n == 0 ? "Nothing there can be taken down." : "Take down " + n + (n == 1 ? " piece" : " pieces"));
        }
        IReadOnlyList<Preview> preview = t.Shape == Shape.Template
            ? work.CheckTemplate(t.What, cursor.X, cursor.Y, turns, mirror)
            : t.Shape == Shape.Single ? work.CheckAll(t.What, new[] { cursor }) : work.CheckAll(t.What, Covered());
        int ok = preview.Count(p => p.Placement.Ok);
        string says = t.Shape == Shape.Template
            ? t.Name + (ok == preview.Count ? "" : ": not here, " + preview.First(p => !p.Placement.Ok).Placement.Why)
              + " (turned " + turns * 90 + "°" + (mirror ? ", mirrored" : "") + ")"
            : t.Name + " x " + ok + (ok < preview.Count ? "; " + (preview.Count - ok) + " cannot: " + preview.First(p => !p.Placement.Ok).Placement.Why : "");
        if (preview.FirstOrDefault(p => p.Placement.Ok && p.Placement.Warning != null) is Preview warned)
            says += " " + warned.Placement.Warning;
        return (preview.Select(p => (p.X, p.Y, p.Placement.Ok)).ToList(), says);
    }

    // The felling marked on a tile (not yet felled), or null.
    Project? Marked(int x, int y) =>
        Colony.Work!.Projects.FirstOrDefault(p => p.Felling && !p.Cancelled && p.X == x && p.Y == y);

    // Unmarks a tree (it stays standing).
    bool Unmark(Project p)
    {
        Colony.Work!.CancelBuild(p.Id);
        return true;
    }

    void UpdateGhost()
    {
        if (tool == null)
            return;
        var (tiles, says) = Look();
        view!.Ghost = tiles;
        view.Cursor = cursor;
        said!.Text = says;
    }

    // Places what the tool covers, says what came of it, and keeps the tool in hand for the next.
    void Place()
    {
        var work = Colony.Work!;
        var t = tool!;
        string result;
        if (t.What == Target && target is Command { CheckAt: not null, RunAt: not null } aimed)
        {
            var check = aimed.CheckAt(cursor.X, cursor.Y);
            if (!check.Ok)
            {
                anchor = null;
                said!.Text = "Not here: " + check.Why;
                return;
            }
            aimed.RunAt(cursor.X, cursor.Y);
            PutDown();                   // a one-off: done once it is placed
            said!.Text = aimed.Label + ": done.";
            ShowInspection();
            return;
        }
        if (t.What == Stockpile)
        {
            var from = anchor ?? cursor;
            var (pile, check) = work.PlaceStockpile(Shapes.Box(from.X, from.Y, cursor.X, cursor.Y));
            result = pile != null ? pile.Name + " laid." : "Not here: " + check.Why;
        }
        else if (t.What == GatheringPlace)
        {
            var from = anchor ?? cursor;
            var (gathering, check) = work.PlaceGathering(Shapes.Box(from.X, from.Y, cursor.X, cursor.Y));
            result = gathering != null ? gathering.Name + " marked." : "Not here: " + check.Why;
        }
        else if (t.What == MeetingPlaceTool)
        {
            var from = anchor ?? cursor;
            var (place, check) = work.PlaceMeetingPlace(Shapes.Box(from.X, from.Y, cursor.X, cursor.Y));
            result = place != null ? place.Name + " marked." : "Not here: " + check.Why;
        }
        else if (t.What is FellTrees or LeaveTrees)
        {
            int n = 0;
            foreach (var (x, y) in Covered())
                if (t.What == FellTrees ? work.Fell(x, y).Project != null : Marked(x, y) is Project p && Unmark(p))
                    n++;
            result = n == 0 ? (t.What == FellTrees ? "No tree there to mark." : "No marked tree there.")
                : n + (n == 1 ? " tree " : " trees ") + (t.What == FellTrees ? "marked for felling." : "left standing.");
        }
        else if (t.What == TakeDown)
        {
            int n = 0;
            foreach (var (x, y) in Covered())
                if (Inspect.Commands(Colony, x, y).FirstOrDefault(c => c.Label == "Take down") is Command down)
                {
                    down.Run!();
                    n++;
                }
            result = n == 0 ? "Nothing there can be taken down." : n + (n == 1 ? " piece" : " pieces") + " to take down.";
        }
        else if (t.Shape == Shape.Template)
        {
            var (projects, placement) = work.PlanTemplate(t.What, cursor.X, cursor.Y, turns, mirror);
            result = placement.Ok ? t.Name + " planned: " + projects.Count + " pieces." + (placement.Warning is string w ? " " + w : "")
                                  : "Not here: " + placement.Why;
        }
        else
        {
            var tiles = t.Shape == Shape.Single ? new[] { cursor } : Covered();
            var (planned, refused) = work.PlanAll(t.What, tiles);
            result = planned + " " + t.Name.ToLowerInvariant() + (planned == 1 ? "" : " pieces") + " planned."
                     + (refused != null ? " Not at " + refused : "");
        }
        anchor = null;
        UpdateGhost();
        said!.Text = result;
        ShowInspection();
    }
}
