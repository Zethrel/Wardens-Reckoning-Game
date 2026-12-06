// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using Godot;
using WardensReckoning.Colony;

namespace WardensReckoning.UI;

/// <summary>
/// The colony's management panels (step 26e; the layout from ChatGPT's mockups, `colony_management_panels`, 16-11-2026):
/// another file of ColonyScreen.
///
/// - **Schedules** (Alt+S, or the bar's Schedules button), two tabs:
///   - *Assignments*: a row per colonist, with their template (pick another from its list) and its 24 hours, each
///     hour a coloured cell with the block's letter (S Sleep, W Work, M Meals, R Recreation, F Flexible Time), the
///     current hour boxed;
///   - *Templates*: the templates, how many follow each, and an editor. Choose a block, then click hours, or hold the
///     mouse and sweep across them, to paint. Apply keeps the changes, Discard drops them. Standard Day (the content's)
///     is protected: copy it to change it (the maintainer, 16-11-2026).
/// - **Work** (Alt+W): a row per colonist, a column per kind of work, each cell Yes (allowed) or No (forbidden).
///   Click a cell to switch it; "All colonists" switches a whole column, "All work" a whole row (anything not all
///   allowed becomes allowed; all allowed becomes forbidden). Changes apply at once, no confirmation (the maintainer).
///
/// - **Squads** (Alt+Q, step 29c): ColonyScreen.Squads.cs.
///
/// - **Expeditions** (Alt+E, step 44b1): ColonyScreen.Expeditions.cs.
///
/// One panel at a time, over the map's top left; the colony keeps running. Esc closes it. Every change goes through
/// the colony's own commands (Work.SetSchedule, AddSchedule, EditSchedule, RemoveSchedule, Permit), which check it
/// and take effect at the next tick; this file only shows and asks.
/// </summary>
public partial class ColonyScreen
{
    enum Manage { None, Schedules, Work, Squads, Expeditions }

    string expeditionsShown = "";     // the expeditions' stages the panel was drawn for (step 44b1)

    Manage managing;
    PanelContainer? managePanel;
    bool templatesTab;                // Schedules: the Templates tab rather than Assignments
    int shownHour = -1;               // the hour the panel was drawn for, to draw it again when it changes
    string status = "";               // the panel's last message (a refusal, what was done)
    bool statusWarning;

    // The template editor's draft: which template, its name and hours as edited, and whether they differ.
    string? draftId;
    string draftName = "";
    Block[] draftHours = Array.Empty<Block>();
    Block brush = Block.Work;
    bool painting;                    // the mouse button is held over the hours: sweeping paints
    bool deleteAsked;                 // Delete pressed once: pressed again, it deletes

    static readonly Block[] Blocks = { Block.Sleep, Block.Work, Block.Meals, Block.Recreation, Block.Flexible };

    /// <summary>A block's colour in the panels. The letter on each cell says the same (no meaning by colour alone).</summary>
    static Color BlockColour(Block block) => block switch
    {
        // The art desk's colours (step 47d): told apart by lightness and by the letter in each cell, not by red and
        // green (the maintainer is red-green colour blind).
        Block.Sleep => Ledger.Sleep,
        Block.Work => Ledger.Work,
        Block.Meals => Ledger.Meals,
        Block.Recreation => Ledger.Recreation,
        _ => Ledger.Free,
    };

    static string BlockName(Block block) => block == Block.Flexible ? "Flexible Time" : block.ToString();
    static string Letter(Block block) => BlockName(block)[..1];

    // ---- Opening and closing ---------------------------------------------------------------------------------------

    void ToggleManage(Manage which)
    {
        if (managing == which)
            CloseManage();
        else if (DraftChanged && managing == Manage.Schedules)
            Status("Apply or discard the changes to " + draftName + " first.", true);
        else
        {
            CloseBuildPanel();
            managing = which;
            status = "";
            ShowManage();
        }
    }

    // Esc: closes the panel; a draft with changes asks to be applied or discarded first.
    bool CloseManage()
    {
        if (managing == Manage.None)
            return false;
        if (DraftChanged)
        {
            Status("Apply or discard the changes to " + draftName + " first (or Esc again after Discard).", true);
            return true;
        }
        managing = Manage.None;
        managePanel?.QueueFree();
        managePanel = null;
        draftId = null;
        return true;
    }

    // Draws the open panel again: after a change, or when the hour turns (the current hour's box moves).
    void ShowManage()
    {
        managePanel?.QueueFree();
        managePanel = null;
        if (managing == Manage.None)
            return;
        shownHour = Colony.Now.Hour;
        var panel = new PanelContainer { Position = new Vector2(8, 8), MouseFilter = Control.MouseFilterEnum.Stop };
        panel.AddThemeStyleboxOverride("panel", Ledger.Panel());
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 8);
        panel.AddChild(column);
        if (managing == Manage.Schedules)
            BuildSchedules(column);
        else if (managing == Manage.Squads)
            BuildSquads(column);                       // step 29c, ColonyScreen.Squads.cs
        else if (managing == Manage.Expeditions)
            BuildExpeditions(column);                  // step 44b1, ColonyScreen.Expeditions.cs
        else
            BuildWork(column);
        hudLayer!.AddChild(panel);
        managePanel = panel;
    }

    // Called each frame: draws the panel again when the hour has turned; stops painting when the button is let go.
    void FollowManage()
    {
        if (managing != Manage.None && Colony.Now.Hour != shownHour)
            ShowManage();
        // The Expeditions panel is drawn again when an expedition moves on to its next stage (or ends), reaches another
        // cell on the world map, or camps or sets off again.
        if (managing == Manage.Expeditions)
        {
            string stages = string.Join("|", Colony.Work!.Expeditions.Select(e => e.Id.Value + ":" + e.Stage + ":" + e.At + ":" + e.Camping))
                            + "#" + Colony.Work.Journal.Count;
            if (stages != expeditionsShown)
            {
                expeditionsShown = stages;
                ShowManage();
            }
        }
        if (painting && !Input.IsMouseButtonPressed(MouseButton.Left))
            painting = false;
    }

    // The panel's title row: the name, a line of help, and × to close.
    void Head(VBoxContainer column, string title, string help, string key)
    {
        var head = new HBoxContainer();
        var words = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        words.AddChild(Words(title + " (" + key + ")", 22));
        words.AddChild(Words(help, 13, Ledger.Faded));
        head.AddChild(words);
        var close = new Button { Text = "×", TooltipText = "Close (Esc)", SizeFlagsVertical = Control.SizeFlags.ShrinkBegin };
        close.Pressed += () => CloseManage();
        head.AddChild(close);
        column.AddChild(head);
    }

    // Words on one line (Ledger.Label wraps, which in a row of a grid squeezes them to a letter a line).
    static Label Words(string text, int size = 14, Color? color = null)
    {
        var label = Ledger.Label(text, size, color);
        label.AutowrapMode = TextServer.AutowrapMode.Off;
        return label;
    }

    void Status(string text, bool warning = false)
    {
        status = text;
        statusWarning = warning;
        ShowManage();
    }

    void StatusLine(VBoxContainer column)
    {
        if (status.Length > 0)
            column.AddChild(Words(status, 13, statusWarning ? Ledger.Warning : Ledger.Brass));
    }

    // A cell: a small coloured box with a letter, its tooltip the full words.
    static PanelContainer Cell(Block block, string tooltip, bool now)
    {
        var box = new StyleBoxFlat { BgColor = BlockColour(block) };
        box.SetCornerRadiusAll(3);
        if (now)
        {
            box.BorderColor = Ledger.Brass;
            box.SetBorderWidthAll(2);
        }
        var cell = new PanelContainer { CustomMinimumSize = new Vector2(30, 30), TooltipText = tooltip, MouseFilter = Control.MouseFilterEnum.Stop };
        cell.AddThemeStyleboxOverride("panel", box);
        var letter = Words(Letter(block), 13);
        letter.HorizontalAlignment = HorizontalAlignment.Center;
        letter.VerticalAlignment = VerticalAlignment.Center;
        letter.AutowrapMode = TextServer.AutowrapMode.Off;
        cell.AddChild(letter);
        return cell;
    }

    // The row of hour numbers over the cells, the current one in brass.
    GridContainer HourHeads(GridContainer grid, int leading)
    {
        for (int i = 0; i < leading; i++)
            grid.AddChild(new Control());
        for (int h = 0; h < Calendar.HoursPerDay; h++)
        {
            var label = Words(h.ToString("00"), 11, h == Colony.Now.Hour ? Ledger.Brass : Ledger.Faded);
            label.HorizontalAlignment = HorizontalAlignment.Center;
            label.AutowrapMode = TextServer.AutowrapMode.Off;
            grid.AddChild(label);
        }
        return grid;
    }

    void Legend(VBoxContainer column)
    {
        var legend = new HBoxContainer();
        legend.AddThemeConstantOverride("separation", 14);
        foreach (var block in Blocks)
        {
            legend.AddChild(Cell(block, BlockName(block), false));
            legend.AddChild(Words(BlockName(block), 13));
        }
        column.AddChild(legend);
    }

    // ---- Schedules -------------------------------------------------------------------------------------------------

    void BuildSchedules(VBoxContainer column)
    {
        Head(column, "Schedules", "Assign a template to a colonist, or edit the templates' hours.", "Alt+S");
        var tabs = new HBoxContainer();
        var now = Words(Colony.Now.Clock[..5] + " now", 14, Ledger.Brass);
        foreach (var (name, templates) in new[] { ("Assignments", false), ("Templates", true) })
        {
            var tab = new Button { Text = name, ToggleMode = true, ButtonPressed = templatesTab == templates,
                                   TooltipText = templates ? "Make and edit schedule templates" : "Choose each colonist's template" };
            bool which = templates;
            tab.Pressed += () =>
            {
                if (templatesTab != which && DraftChanged)
                {
                    Status("Apply or discard the changes to " + draftName + " first.", true);
                    return;
                }
                templatesTab = which;
                status = "";
                ShowManage();
            };
            tabs.AddChild(tab);
        }
        var gap = new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        tabs.AddChild(gap);
        tabs.AddChild(now);
        column.AddChild(tabs);
        if (templatesTab)
            BuildTemplates(column);
        else
            BuildAssignments(column);
        Legend(column);
        StatusLine(column);
    }

    void BuildAssignments(VBoxContainer column)
    {
        var work = Colony.Work!;
        if (work.Workers.Count == 0)
        {
            column.AddChild(Words("No colonists to schedule.", 14, Ledger.Faded));
            return;
        }
        var grid = new GridContainer { Columns = 2 + Calendar.HoursPerDay };
        grid.AddThemeConstantOverride("h_separation", 3);
        grid.AddThemeConstantOverride("v_separation", 3);
        grid.AddChild(Ledger.Heading("Colonist"));
        grid.AddChild(Ledger.Heading("Template"));
        HourHeads(grid, 0);
        var templates = work.Schedules;
        foreach (var w in work.Workers)
        {
            var name = Words(w.Name, 14);
            name.CustomMinimumSize = new Vector2(90, 0);
            grid.AddChild(name);
            var pick = new OptionButton { TooltipText = "Assign a schedule to " + w.Name, CustomMinimumSize = new Vector2(170, 0) };
            for (int i = 0; i < templates.Count; i++)
            {
                pick.AddItem(templates[i].Name, i);
                if (templates[i].Id == w.Schedule)
                    pick.Selected = i;
            }
            var (id, who) = (w.Id, w.Name);
            pick.ItemSelected += index =>
            {
                var chosen = templates[(int)index];
                work.SetSchedule(id, chosen.Id);
                Status(who + " now follows " + chosen.Name + ".");
            };
            grid.AddChild(pick);
            var hours = work.ScheduleOf(w.Schedule)!.Hours;
            for (int h = 0; h < Calendar.HoursPerDay; h++)
                grid.AddChild(Cell(hours[h], w.Name + ", " + h.ToString("00") + ":00–" + ((h + 1) % 24).ToString("00") + ":00, "
                                              + BlockName(hours[h]) + (h == Colony.Now.Hour ? " (now)" : ""), h == Colony.Now.Hour));
        }
        column.AddChild(grid);
        column.AddChild(Words("Choose a template in a colonist's row. Edit its hours in Templates.", 12, Ledger.Faded));
    }

    bool DraftChanged =>
        draftId != null && Colony.Work!.ScheduleOf(draftId) is Schedule saved
        && (saved.Name != draftName || !saved.Hours.SequenceEqual(draftHours));

    // Starts editing a template: the draft is a copy of it.
    void Edit(string id)
    {
        var schedule = Colony.Work!.ScheduleOf(id)!;
        draftId = id;
        draftName = schedule.Name;
        draftHours = schedule.Hours.ToArray();
        deleteAsked = false;
    }

    // A name not yet taken: `name`, or "name 2", "name 3"...
    string FreeName(string name)
    {
        var taken = Colony.Work!.Schedules.Select(s => s.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (!taken.Contains(name))
            return name;
        int n = 2;
        while (taken.Contains(name + " " + n))
            n++;
        return name + " " + n;
    }

    void BuildTemplates(VBoxContainer column)
    {
        var work = Colony.Work!;
        if (draftId == null || work.ScheduleOf(draftId) == null)
            Edit(work.Schedules[0].Id);
        var body = new HBoxContainer();
        body.AddThemeConstantOverride("separation", 16);
        column.AddChild(body);

        // The list of templates, and New.
        var list = new VBoxContainer { CustomMinimumSize = new Vector2(200, 0) };
        list.AddChild(Ledger.Heading("Templates"));
        foreach (var t in work.Schedules)
        {
            var id = t.Id;
            var button = new Button { Text = t.Name + " · " + work.UsersOf(t.Id), ToggleMode = true, ButtonPressed = t.Id == draftId,
                                      TooltipText = t.Name + ": followed by " + work.UsersOf(t.Id) + (work.Protected(t.Id) ? " (protected: copy it to change it)" : "") };
            button.Pressed += () =>
            {
                if (id == draftId)
                {
                    ShowManage();          // already open: keep its unsaved changes, just keep the button pressed
                    return;
                }
                if (DraftChanged)
                {
                    Status("Apply or discard the changes to " + draftName + " first.", true);
                    return;
                }
                Edit(id);
                status = "";
                ShowManage();
            };
            list.AddChild(button);
        }
        var fresh = new Button { Text = "New from Standard Day", TooltipText = "Make a new template with Standard Day's hours" };
        fresh.Pressed += () => Copy(work.Schedules[0], "New schedule");
        list.AddChild(fresh);
        body.AddChild(list);

        // The editor.
        var editor = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        editor.AddThemeConstantOverride("separation", 8);
        body.AddChild(editor);
        bool locked = work.Protected(draftId!);
        int users = work.UsersOf(draftId!);
        var nameRow = new HBoxContainer();
        var nameEdit = new LineEdit { Text = draftName, Editable = !locked, MaxLength = Work.ScheduleNameLength,
                                      CustomMinimumSize = new Vector2(260, 0), TooltipText = locked ? "Standard Day can't be renamed" : "The template's name" };
        // The Apply and Discard buttons and the "Unsaved changes" note are made further down; typing a name updates
        // them in place (rebuilding the panel would take the cursor out of the box).
        Button? apply = null, discard = null;
        Label? unsaved = null;
        nameEdit.TextChanged += text =>
        {
            draftName = text;
            discard!.Disabled = !DraftChanged;
            apply!.Disabled = !DraftChanged || locked;
            unsaved!.Visible = DraftChanged;
        };
        nameEdit.TextSubmitted += _ => ShowManage();
        nameRow.AddChild(nameEdit);
        nameRow.AddChild(Words("Used by " + users + (users == 1 ? " colonist" : " colonists"), 13, Ledger.Faded));
        editor.AddChild(nameRow);

        if (locked)
            editor.AddChild(Words(draftName + " is protected: copy it to make your own.", 13, Ledger.Brass));
        else
        {
            editor.AddChild(Ledger.Heading("Choose a block"));
            var brushes = new HBoxContainer();
            foreach (var block in Blocks)
            {
                var b = block;
                var pick = new Button { Text = Letter(block) + "  " + BlockName(block), ToggleMode = true, ButtonPressed = brush == block,
                                        TooltipText = "Paint " + BlockName(block) + " into the hours" };
                pick.AddThemeStyleboxOverride("normal", Ledger.Flat(BlockColour(block).Darkened(0.2f)));
                pick.AddThemeStyleboxOverride("pressed", Ledger.Flat(BlockColour(block).Lightened(0.15f)));
                pick.Pressed += () =>
                {
                    brush = b;
                    ShowManage();
                };
                brushes.AddChild(pick);
            }
            editor.AddChild(brushes);
            editor.AddChild(Words("Click an hour, or hold the button and sweep across the hours, to paint.", 12, Ledger.Faded));
        }

        var grid = HourHeads(new GridContainer { Columns = Calendar.HoursPerDay }, 0);
        grid.AddThemeConstantOverride("h_separation", 3);
        for (int h = 0; h < Calendar.HoursPerDay; h++)
        {
            var cell = Cell(draftHours[h], draftName + ", " + h.ToString("00") + ":00, " + BlockName(draftHours[h])
                                           + (locked ? "" : ": click to paint " + BlockName(brush)), h == Colony.Now.Hour);
            if (!locked)
            {
                int hour = h;
                cell.GuiInput += input =>
                {
                    if (input is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true })
                    {
                        painting = true;
                        Paint(hour);
                    }
                };
                cell.MouseEntered += () =>
                {
                    if (painting)
                        Paint(hour);
                };
            }
            grid.AddChild(cell);
        }
        editor.AddChild(grid);

        // Copy, Delete; Discard and Apply.
        var actions = new HBoxContainer();
        var copy = new Button { Text = "Copy", TooltipText = "Make a new template from " + draftName };
        var source = work.ScheduleOf(draftId!)!;
        copy.Pressed += () => Copy(source, "Copy of " + source.Name);
        actions.AddChild(copy);
        string? cannotDelete = locked ? draftName + " is protected" : users > 0 ? "In use by " + users + (users == 1 ? " colonist" : " colonists") : null;
        var delete = new Button { Text = deleteAsked ? "Really delete " + source.Name + "?" : "Delete", Disabled = cannotDelete != null,
                                  TooltipText = cannotDelete ?? "Delete " + source.Name };
        delete.Pressed += () =>
        {
            if (!deleteAsked)
            {
                deleteAsked = true;
                ShowManage();
                return;
            }
            try
            {
                work.RemoveSchedule(source.Id);
                draftId = null;
                Status(source.Name + " deleted.");
            }
            catch (ArgumentException e)
            {
                Status(e.Message, true);
            }
        };
        actions.AddChild(delete);
        if (cannotDelete != null)
            actions.AddChild(Words(cannotDelete, 13, Ledger.Faded));
        actions.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        unsaved = Words("Unsaved changes", 13, Ledger.Brass);
        unsaved.Visible = DraftChanged;
        actions.AddChild(unsaved);
        discard = new Button { Text = "Discard", Disabled = !DraftChanged, TooltipText = "Go back to the saved hours and name" };
        discard.Pressed += () =>
        {
            Edit(source.Id);
            Status("Changes to " + source.Name + " discarded.");
        };
        actions.AddChild(discard);
        apply = new Button { Text = "Apply", Disabled = !DraftChanged || locked,
                                 TooltipText = "Keep the changes: everyone following " + source.Name + " follows them from now" };
        apply.Pressed += () =>
        {
            try
            {
                work.EditSchedule(source.Id, draftName, draftHours);
                Edit(source.Id);
                Status(draftName + " applied" + (users > 0 ? ": " + users + (users == 1 ? " colonist follows" : " colonists follow") + " it from now." : "."));
            }
            catch (ArgumentException e)
            {
                Status(e.Message, true);         // the draft stays, to be put right
            }
        };
        actions.AddChild(apply);
        editor.AddChild(actions);
    }

    void Paint(int hour)
    {
        if (draftHours[hour] == brush)
            return;
        draftHours[hour] = brush;
        deleteAsked = false;
        ShowManage();
    }

    // A new template: `from`'s hours under a free name like `name`; then it is the one edited.
    void Copy(Schedule from, string name)
    {
        if (DraftChanged)
        {
            Status("Apply or discard the changes to " + draftName + " first.", true);
            return;
        }
        try
        {
            var made = Colony.Work!.AddSchedule(FreeName(name), from.Hours);
            Edit(made.Id);
            templatesTab = true;
            Status(made.Name + " made from " + from.Name + ".");
        }
        catch (ArgumentException e)
        {
            Status(e.Message, true);
        }
    }

    // ---- Work permissions ------------------------------------------------------------------------------------------

    // A kind of work in the player's words: the content's workshop name, or build, fell trees, care, haul.
    string KindName(string kind) => kind switch
    {
        Work.BuildWork => "Build",
        Work.FellWork => "Fell trees",
        Work.CareWork => "Care",
        Work.HaulWork => "Haul",
        _ => Colony.Content!.Workshops.TryGetValue(kind, out var shop) ? shop.Name : kind,
    };

    // A Yes / No / Some button (step 47d, the art desk's proposal): Yes filled brass with dark words, as anything
    // chosen is; No dark with faded words; Some outlined in brass. The word always says it (not red against green).
    static Button Toggle(string word, string tooltip, Action pressed)
    {
        var button = new Button { Text = word, TooltipText = tooltip, CustomMinimumSize = new Vector2(84, Ledger.ButtonHeight) };
        StyleBoxFlat Box(Color bg, Color edge)
        {
            var box = Ledger.Flat(bg);
            box.BorderColor = edge;
            box.SetBorderWidthAll(1);
            return box;
        }
        var (normal, font) = word switch
        {
            "Yes" => (Box(Ledger.Brass, Ledger.Brass), Ledger.Ink),
            "No" => (Box(Ledger.Inset, Ledger.Border), Ledger.Faded),
            _ => (Box(Ledger.CharcoalLight, Ledger.Brass), Ledger.Parchment),
        };
        button.AddThemeStyleboxOverride("normal", normal);
        var hover = (StyleBoxFlat)normal.Duplicate();
        hover.BorderColor = Ledger.Focus;
        button.AddThemeStyleboxOverride("hover", hover);
        button.AddThemeColorOverride("font_color", font);
        button.AddThemeColorOverride("font_hover_color", font);
        button.Pressed += pressed;
        return button;
    }

    void BuildWork(VBoxContainer column)
    {
        Head(column, "Work permissions", "Choose which kinds of work each colonist may do.", "Alt+W");
        var work = Colony.Work!;
        var workers = work.Workers.ToList();
        if (workers.Count == 0)
        {
            column.AddChild(Words("No colonists to assign work to.", 14, Ledger.Faded));
            return;
        }
        var kinds = work.Kinds.ToList();
        var grid = new GridContainer { Columns = kinds.Count + 2 };
        grid.AddThemeConstantOverride("h_separation", 6);
        grid.AddThemeConstantOverride("v_separation", 4);
        grid.AddChild(Ledger.Heading("Colonist"));
        foreach (var kind in kinds)
            grid.AddChild(Words(KindName(kind), 13));
        grid.AddChild(Words("All work", 13, Ledger.Faded));

        // Whether everyone in `who` may do every kind in `what`: "Yes", "No" (none), or "Some".
        string State(IEnumerable<Worker> who, IEnumerable<string> what)
        {
            var allowed = who.SelectMany(w => what.Select(k => !w.Forbidden.Contains(k))).ToList();
            return allowed.All(a => a) ? "Yes" : allowed.Any(a => a) ? "Some" : "No";
        }
        // Sets every pair in `who` × `what`: anything not all allowed becomes allowed; all allowed, forbidden.
        void Set(IReadOnlyList<Worker> who, IReadOnlyList<string> what, string said)
        {
            bool allow = State(who, what) != "Yes";
            foreach (var w in who)
                foreach (var k in what)
                    work.Permit(w.Id, k, allow);
            Status((allow ? "Allowed " : "Forbidden ") + said + ".");
        }

        grid.AddChild(Words("All colonists", 14));
        foreach (var kind in kinds)
        {
            var k = kind;
            bool allow = State(workers, new[] { k }) != "Yes";
            grid.AddChild(Toggle(State(workers, new[] { k }), (allow ? "Allow " : "Forbid ") + KindName(k) + " for all " + workers.Count + " colonists",
                                 () => Set(workers, new[] { k }, KindName(k) + " for everyone")));
        }
        grid.AddChild(new Control());
        foreach (var w in workers)
        {
            grid.AddChild(Words(w.Name, 14));
            var who = new[] { w };
            foreach (var kind in kinds)
            {
                var k = kind;
                bool allowed = !w.Forbidden.Contains(k);
                grid.AddChild(Toggle(allowed ? "Yes" : "No", (allowed ? "Forbid " : "Allow ") + w.Name + (allowed ? " from " : " to ") + KindName(k).ToLowerInvariant(),
                                     () => Set(who, new[] { k }, KindName(k) + " for " + w.Name)));
            }
            bool all = State(who, kinds) == "Yes";
            grid.AddChild(Toggle(State(who, kinds), (all ? "Forbid all " : "Allow all ") + kinds.Count + " kinds of work for " + w.Name,
                                 () => Set(who, kinds, "all work for " + w.Name)));
        }
        column.AddChild(grid);
        var legend = new HBoxContainer();
        legend.AddThemeConstantOverride("separation", 16);
        legend.AddChild(Words("Yes: allowed · No: forbidden · Some: mixed across the row or column", 12, Ledger.Faded));
        column.AddChild(legend);
        column.AddChild(Words("Changes apply as you make them. A job of a kind newly forbidden goes back to be taken by someone else.", 12, Ledger.Faded));
        StatusLine(column);
    }
}
