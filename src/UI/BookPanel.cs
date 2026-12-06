// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using Godot;
using WardensReckoning.World;

namespace WardensReckoning.UI;

/// <summary>
/// The book, to the left of the map: everything that happened up to the year shown, the newest first. Opened for
/// one faction (by clicking it in the list on the right, or one of its towns on the map), it shows that faction's
/// card and only its own entries. "Only the chronicle" leaves the chronicle's sentences, the notable events.
/// </summary>
public partial class BookPanel : PanelContainer
{
    /// <summary>One founder's part of the rumours book: their name, where they came from (seen from the middle of the
    /// world), and the reports they heard, each as it was said.</summary>
    public sealed record Rumours(string Name, string From, IReadOnlyList<string> Said);

    // The most entries shown at once: thousands of lines make the panel slow to fill, and no one reads that far.
    const int MostShown = 400;

    readonly ExportedWorld world;
    readonly Func<IReadOnlyList<BookEntry>> entries;
    // The hidden world (step 38, library Review 52): the rumours, the only thing the book holds; null for the whole book.
    readonly IReadOnlyList<Rumours>? rumours;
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
    public BookPanel(ExportedWorld world, Func<IReadOnlyList<BookEntry>> entries, IReadOnlyList<Rumours>? rumours = null)
    {
        this.world = world;
        this.entries = entries;
        this.rumours = rumours;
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

        card = new VBoxContainer();
        column.AddChild(card);

        chronicleOnly = new CheckBox { Text = "Only the chronicle", FocusMode = FocusModeEnum.None,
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
        if (rumours != null)
        {
            all.Visible = chronicleOnly.Visible = search.Visible = text.Visible = false;      // nothing else to read yet
            // The rumours book (step 47e, the art desk's proposal): a reminder that stays put, then a founder at a
            // time: their name, where they came from, and what they heard in quotation marks, as on the founding screen.
            reminder = Ledger.Label("What the founders heard before setting out. Rumours, not knowledge: they may be out of date, or wrong.",
                                    Ledger.Small, Ledger.Warning);
            column.AddChild(reminder);
            rumourScroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
                                                 SizeFlagsVertical = SizeFlags.ExpandFill };
            var told = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            told.AddThemeConstantOverride("separation", 2);
            rumourScroll.AddChild(told);
            column.AddChild(rumourScroll);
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

    /// <summary>Opens the book: for `faction`'s history, or the whole book if null.</summary>
    public void Open(int? faction)
    {
        Faction = faction;
        Visible = true;
        Refresh();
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
            Open(Faction);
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
        if (text == null)
            return;
        if (rumours != null)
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
        var shown = Book.Read(entries(), year, Faction, chronicleOnly!.ButtonPressed, asked);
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
