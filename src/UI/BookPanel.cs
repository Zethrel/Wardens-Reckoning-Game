// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using Godot;
using WardensReckoning.Colony;
using WardensReckoning.World;

namespace WardensReckoning.UI;

/// <summary>
/// The book, to the left of the map: everything that happened up to the year shown, the newest first. Opened for
/// one faction (by clicking it in the list on the right, or one of its towns on the map), it shows that faction's
/// card and only its own entries. "Only the chronicle" leaves the chronicle's sentences, the notable events.
///
/// **In a game** (step 55, library Review 63 G2 and G3) the book is the colony's own record, in tabs: Rumours (what
/// the founders heard), Journal (the expeditions' journal in full, with a filter by expedition), Places and peoples
/// (what the colony has found and met), and World history (the world's book above) only with "Show the whole world".
/// The lines come from ColonyBook (src/Colony), in plain .NET.
/// </summary>
public partial class BookPanel : PanelContainer
{
    /// <summary>The colony whose record the book holds in a game (step 55): the colony, what its founders heard, and
    /// whether the whole world is shown (then the World history tab is there too).</summary>
    public sealed record ColonyPages(WardensReckoning.Colony.Colony Colony, IReadOnlyList<Rumours> Told, bool Whole);

    /// <summary>The book's tabs in a game (step 55).</summary>
    public enum Tab { Rumours, Journal, Places, History }

    /// <summary>One founder's part of the rumours book: their name, where they came from (seen from the middle of the
    /// world), and the reports they heard, each as it was said.</summary>
    public sealed record Rumours(string Name, string From, IReadOnlyList<string> Said);

    // The most entries shown at once: thousands of lines make the panel slow to fill, and no one reads that far.
    const int MostShown = 400;

    readonly ExportedWorld world;
    readonly Func<IReadOnlyList<BookEntry>> entries;
    // The hidden world (step 38, library Review 52): the rumours, the only thing the book holds; null for the whole book.
    readonly IReadOnlyList<Rumours>? rumours;
    // In a game (step 55): the colony's record, in tabs; null on the world viewer.
    readonly ColonyPages? pages;
    Tab tab = Tab.Journal;
    readonly Dictionary<Tab, Button> tabButtons = new();
    readonly List<Control> historyParts = new();     // shown in the World history tab
    Control? rumourParts;                            // the Rumours tab (the reminder and the founders)
    VBoxContainer? journalPage, placesPage;
    OptionButton? journalFilter;
    VBoxContainer? journalLines, placesLines;
    Label? title;
    // The rumours, a founder at a time, in a box that scrolls (step 47e); the reminder stays above it.
    ScrollContainer? rumourScroll;
    Label? reminder;
    VBoxContainer? card;
    RichTextLabel? text;
    CheckBox? chronicleOnly;
    LineEdit? search;
    int year;

    /// <summary>The faction whose history is shown, or null for the whole book.</summary>
    public int? Faction { get; private set; }

    public BookPanel() : this(null!, null!) { }

    /// <summary>`entries` gives the book as it stands (the game adds to it as the years run). With `rumours` (the
    /// hidden world, step 38), the book holds only those, marked as rumours.</summary>
    public BookPanel(ExportedWorld world, Func<IReadOnlyList<BookEntry>> entries, IReadOnlyList<Rumours>? rumours = null,
                     ColonyPages? pages = null)
    {
        this.world = world;
        this.entries = entries;
        this.pages = pages;
        this.rumours = pages?.Told ?? rumours;
    }

    public override void _Ready()
    {
        // A column of the screen's layout (MapScreen): 420 pixels wide, as tall as the room; hidden until opened.
        CustomMinimumSize = new Vector2(420, 0);
        SizeFlagsVertical = SizeFlags.ExpandFill;
        Visible = false;
        var margin = new MarginContainer();
        foreach (var side in new[] { "left", "right", "top", "bottom" })
            margin.AddThemeConstantOverride("margin_" + side, 10);
        AddChild(margin);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 8);
        margin.AddChild(column);

        var top = new HBoxContainer();
        title = new Label { SizeFlagsHorizontal = SizeFlags.ExpandFill, ClipText = true };
        title.AddThemeFontSizeOverride("font_size", 20);
        top.AddChild(title);
        var all = new Button { Text = "Whole book", FocusMode = FocusModeEnum.None,
                               TooltipText = "Every faction's entries" };
        all.Pressed += () => Open(null);
        top.AddChild(all);
        var close = new Button { Text = "×", FocusMode = FocusModeEnum.None, TooltipText = "Close (Esc or B)" };
        close.Pressed += Close;
        top.AddChild(close);
        column.AddChild(top);

        // The tabs, in a game (step 55): one button each, the one shown pressed.
        if (pages != null)
        {
            var tabs = new HFlowContainer();
            tabs.AddThemeConstantOverride("h_separation", 4);
            foreach (var (which, label) in new[] { (Tab.Rumours, "Rumours"), (Tab.Journal, "Journal"),
                                                   (Tab.Places, "Places and peoples"), (Tab.History, "World history") })
            {
                if (which == Tab.History && !pages.Whole)
                    continue;               // the world's history only with the whole world shown (G2)
                var button = new Button { Text = label, ToggleMode = true, FocusMode = FocusModeEnum.None };
                button.Pressed += () => ShowTab(which);
                tabButtons[which] = button;
                tabs.AddChild(button);
            }
            column.AddChild(tabs);
        }

        card = new VBoxContainer();
        column.AddChild(card);

        // On the world viewer it starts ticked (step 55b, library Review 63a): the notable events first.
        chronicleOnly = new CheckBox { Text = "Only the chronicle", FocusMode = FocusModeEnum.None, ButtonPressed = pages == null,
                                       TooltipText = "Only the notable events the chronicle tells" };
        chronicleOnly.Toggled += _ => Refresh();
        column.AddChild(chronicleOnly);

        // What to look for: text, a year ("315") or a span of years ("310-320"). The book changes as you type.
        search = new LineEdit { PlaceholderText = "Search: text, a year, or 310-320", ClearButtonEnabled = true,
                                TooltipText = "Text anywhere in an entry, a year, or a span of years like 310-320" };
        search.TextChanged += _ => Refresh();
        search.TextSubmitted += _ => search.ReleaseFocus();     // Enter: back to the map's keys
        column.AddChild(search);

        text = new RichTextLabel { BbcodeEnabled = false, ScrollActive = true, SelectionEnabled = true,
                                   SizeFlagsVertical = SizeFlags.ExpandFill, FocusMode = FocusModeEnum.None };
        text.AddThemeFontSizeOverride("normal_font_size", 13);
        column.AddChild(text);
        historyParts.AddRange(new Control[] { all, card, chronicleOnly, search, text });
        if (pages != null)
        {
            // The Journal tab (G3): a filter by expedition, then every entry, the newest first.
            journalPage = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
            journalPage.AddThemeConstantOverride("separation", 6);
            journalFilter = new OptionButton { FocusMode = FocusModeEnum.None, TooltipText = "Show one expedition's entries, or all" };
            journalFilter.ItemSelected += _ => FillJournal();
            journalPage.AddChild(journalFilter);
            journalLines = Lines(journalPage);
            column.AddChild(journalPage);
            // The Places and peoples tab.
            placesPage = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
            placesLines = Lines(placesPage);
            column.AddChild(placesPage);
        }
        if (rumours != null)
        {
            all.Visible = chronicleOnly.Visible = search.Visible = text.Visible = false;      // nothing else to read yet
            // The rumours book (step 47e, the art desk's proposal): a reminder that stays put, then a founder at a
            // time: their name, where they came from, and what they heard in quotation marks, as on the founding screen.
            var rumourPage = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
            rumourParts = rumourPage;
            column.AddChild(rumourPage);
            reminder = Ledger.Label("What the founders heard before setting out. Rumours, not knowledge: they may be out of date, or wrong.",
                                    Ledger.Small, Ledger.Warning);
            rumourPage.AddChild(reminder);
            rumourScroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
                                                 SizeFlagsVertical = SizeFlags.ExpandFill };
            var told = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            told.AddThemeConstantOverride("separation", 2);
            rumourScroll.AddChild(told);
            rumourPage.AddChild(rumourScroll);
            foreach (var founder in rumours)
            {
                var name = Ledger.Label(founder.Name, Ledger.Body + 1);
                told.AddChild(name);
                told.AddChild(Ledger.Label(founder.From, Ledger.Small, Ledger.Faded));
                foreach (var said in founder.Said)
                {
                    var words = Ledger.Label("\u201c" + said + "\u201d", Ledger.Body - 1);
                    told.AddChild(words);
                }
                if (founder.Said.Count == 0)
                    told.AddChild(Ledger.Label("Heard nothing worth telling.", Ledger.Body - 1, Ledger.Faded));
                told.AddChild(new Control { CustomMinimumSize = new Vector2(0, 8) });
            }
            if (rumours.Count == 0)
                told.AddChild(Ledger.Label("No word of anyone.", Ledger.Body - 1, Ledger.Faded));
        }
    }

    /// <summary>Opens the book: for `faction`'s history, or the whole book if null. In a game, a faction opens the
    /// World history tab (there only with the whole world); otherwise the tab shown last.</summary>
    public void Open(int? faction)
    {
        Faction = faction;
        Visible = true;
        if (pages != null && faction != null && pages.Whole)
            tab = Tab.History;
        if (pages != null)
            ShowTab(tab);
        else
            Refresh();
    }

    /// <summary>In a game: opens the book at tab `which` (step 55: "Read the journal" opens the Journal).</summary>
    public void ShowTab(Tab which)
    {
        if (pages == null)
            return;
        if (which == Tab.History && !pages.Whole)
            which = Tab.Journal;
        tab = which;
        Visible = true;
        foreach (var (t, button) in tabButtons)
            button.SetPressedNoSignal(t == which);
        foreach (var part in historyParts)
            part.Visible = which == Tab.History;
        if (rumourParts != null)
            rumourParts.Visible = which == Tab.Rumours;
        journalPage!.Visible = which == Tab.Journal;
        placesPage!.Visible = which == Tab.Places;
        title!.RemoveThemeColorOverride("font_color");
        switch (which)
        {
            case Tab.Rumours:
                title.Text = "Rumours";
                break;
            case Tab.Journal:
                title.Text = "Journal";
                FillJournal(refilter: true);
                break;
            case Tab.Places:
                title.Text = "Places and peoples";
                FillPlaces();
                break;
            case Tab.History:
                Refresh();
                break;
        }
    }

    // A box of lines that scrolls, filling the rest of `page`.
    static VBoxContainer Lines(VBoxContainer page)
    {
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
                                           SizeFlagsVertical = SizeFlags.ExpandFill };
        var lines = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        lines.AddThemeConstantOverride("separation", 6);
        scroll.AddChild(lines);
        page.AddChild(scroll);
        return lines;
    }

    static void Clear(Node box)
    {
        foreach (var child in box.GetChildren())
        {
            box.RemoveChild(child);
            child.QueueFree();
        }
    }

    // The Journal tab (G3): the filter's expeditions (kept as chosen when it can be), then the entries, newest first,
    // the date small above each.
    void FillJournal(bool refilter = false)
    {
        var colony = pages!.Colony;
        var filter = journalFilter!;
        if (refilter)
        {
            long chosen = filter.Selected > 0 ? filter.GetItemId(filter.Selected) : -1;
            filter.Clear();
            filter.AddItem("All expeditions", 0);
            foreach (var (id, name) in ColonyBook.Expeditions(colony))
                filter.AddItem(name, (int)id.Value);
            int at = chosen > 0 ? filter.GetItemIndex((int)chosen) : 0;
            filter.Select(at < 0 ? 0 : at);
        }
        CaravanId? only = filter.Selected > 0 ? new CaravanId(filter.GetItemId(filter.Selected)) : null;
        Clear(journalLines!);
        var lines = ColonyBook.Journal(colony, only);
        foreach (var line in lines.Take(MostShown))
        {
            var entry = new VBoxContainer();
            entry.AddThemeConstantOverride("separation", 0);
            entry.AddChild(Ledger.Label(line.When, Ledger.Small, Ledger.Faded));
            entry.AddChild(Ledger.Label(line.Expedition + " " + line.Text, Ledger.Body - 1));
            journalLines!.AddChild(entry);
        }
        if (lines.Count > MostShown)
            journalLines!.AddChild(Ledger.Label("(the newest " + MostShown + " of " + lines.Count + " entries)", Ledger.Small, Ledger.Faded));
        if (lines.Count == 0)
            journalLines!.AddChild(Ledger.Label("Nothing written down yet: the journal tells what expeditions did.", Ledger.Body - 1, Ledger.Faded));
    }

    // The Places and peoples tab: the settlements and ruins found, then the peoples met.
    void FillPlaces()
    {
        var colony = pages!.Colony;
        int shownYear = colony.World is WardensReckoning.Sim.Game game ? game.Year : year;
        Clear(placesLines!);
        void Part(string heading, List<string> lines, string none)
        {
            placesLines!.AddChild(Ledger.Label(heading, Ledger.Body + 1));
            foreach (var line in lines)
                placesLines.AddChild(Ledger.Label(line, Ledger.Body - 1));
            if (lines.Count == 0)
                placesLines.AddChild(Ledger.Label(none, Ledger.Body - 1, Ledger.Faded));
            placesLines.AddChild(new Control { CustomMinimumSize = new Vector2(0, 6) });
        }
        Part("Places", ColonyBook.Places(colony, world, shownYear), "None found yet: expeditions find the settlements and ruins they pass.");
        Part("Peoples", ColonyBook.Peoples(colony, world), "None met yet.");
    }

    public void Close() => Visible = false;

    /// <summary>Puts `typed` in the search box, as if typed there.</summary>
    public void SetSearch(string typed)
    {
        if (search == null)
            return;
        search.Text = typed;
        Refresh();
    }

    public void Toggle()
    {
        if (Visible)
            Close();
        else
            Open(pages != null ? null : Faction);
    }

    /// <summary>Shows the book as it stood in `year` (the year on the map).</summary>
    public void ShowYear(int shown)
    {
        year = shown;
        if (Visible)
            Refresh();
    }

    void Refresh()
    {
        if (text == null || pages != null && tab != Tab.History)
            return;                  // in a game, only the World history tab is the world's book
        if (rumours != null && pages == null)
        {
            title!.Text = "Rumours";
            title.RemoveThemeColorOverride("font_color");
            return;                  // made once, in _Ready: the rumours do not change
        }
        foreach (var child in card!.GetChildren())
            child.QueueFree();
        if (Faction is int f)
            ShowCard(Book.Card(world, f, year));
        else
        {
            title!.Text = "The book, to year " + year;
            title.RemoveThemeColorOverride("font_color");
        }

        var asked = Book.Search.Parse(search!.Text);
        // Repeated lines merged into one (step 55b, library Review 63a).
        var shown = Book.Merge(Book.Read(entries(), year, Faction, chronicleOnly!.ButtonPressed, asked), world);
        var lines = new System.Text.StringBuilder();
        foreach (var entry in shown.Take(MostShown))
            lines.Append(entry.Year).Append("   ").Append(entry.Shown).Append('\n');
        if (shown.Count > MostShown)
            lines.Append("\n(the newest ").Append(MostShown).Append(" of ").Append(shown.Count)
                 .Append(" entries: move the year back to read further)\n");
        if (shown.Count == 0)
            lines.Append(asked == null ? "Nothing written down yet." : "Nothing found.");
        text.Text = lines.ToString();
        text.ScrollToLine(0);
    }

    void ShowCard(FactionCard faction)
    {
        title!.Text = faction.Name;
        title.AddThemeColorOverride("font_color", Color.Color8(faction.Red, faction.Green, faction.Blue).Lightened(0.3f));
        void Line(string label, string? value)
        {
            if (string.IsNullOrEmpty(value))
                return;
            var row = new HBoxContainer();
            var name = new Label { Text = label, CustomMinimumSize = new Vector2(110, 0) };
            name.AddThemeColorOverride("font_color", Ledger.Faded);
            name.AddThemeFontSizeOverride("font_size", 13);
            row.AddChild(name);
            var said = new Label { Text = value, AutowrapMode = TextServer.AutowrapMode.WordSmart,
                                   SizeFlagsHorizontal = SizeFlags.ExpandFill };
            said.AddThemeFontSizeOverride("font_size", 13);
            row.AddChild(said);
            card!.AddChild(row);
        }
        Line("Path", faction.Path);
        Line("Ruler", faction.Ruler);
        Line("Belief", faction.Belief);
        Line("Government", faction.Government);
        Line("Capital", faction.Capital);
        Line("Came to be", "year " + faction.From + (faction.Parent != null ? ", breaking from the " + faction.Parent : ""));
        Line("People", faction.People.ToString("N0") + (faction.People == 0 && faction.Peak > 0 ? " (fallen)" : "")
                       + "; most " + faction.Peak.ToString("N0") + " in year " + faction.PeakYear);
        card!.AddChild(new PeopleGraph(faction.PeopleByYear, Color.Color8(faction.Red, faction.Green, faction.Blue))
                       { CustomMinimumSize = new Vector2(0, 60) });
    }

    public override void _Input(InputEvent @event)
    {
        // Esc closes the book before it opens the in-game menu.
        if (Visible && @event.IsActionPressed("ui_cancel"))
        {
            Close();
            GetViewport().SetInputAsHandled();
        }
    }
}

/// <summary>A small line of a faction's people over the years, for its card.</summary>
public partial class PeopleGraph : Control
{
    readonly IReadOnlyList<int> people;
    readonly Color colour;

    public PeopleGraph() : this(Array.Empty<int>(), Colors.White) { }

    public PeopleGraph(IReadOnlyList<int> people, Color colour)
    {
        this.people = people;
        this.colour = colour;
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), new Color(0, 0, 0, 0.25f));
        int most = people.Count == 0 ? 0 : people.Max();
        if (people.Count < 2 || most == 0)
            return;
        var points = new Vector2[people.Count];
        for (int i = 0; i < people.Count; i++)
            points[i] = new Vector2(Size.X * i / (people.Count - 1), Size.Y - 2 - (Size.Y - 4) * people[i] / most);
        DrawPolyline(points, colour.Lightened(0.2f), 1.5f, true);
    }
}
