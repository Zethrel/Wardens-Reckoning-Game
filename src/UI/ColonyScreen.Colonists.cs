// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using Godot;
using WardensReckoning.Colony;

namespace WardensReckoning.UI;

/// <summary>
/// The Colonists window (step 47c, the maintainer's decision of 6 Dec 2026): opened and closed by the bar's Colonists
/// button, a window over the map that can be dragged by its title anywhere on the screen. One row a colonist: their
/// name, a pennant if they are under command, and what they are doing now. It scrolls when there are more than ten,
/// so a colony that grows (later, newcomers join) keeps it the same size. It stays open while the game plays, and is
/// written again four times a second, with the inspector. A row picks that colonist (the picked one's row is filled
/// brass). Where it stands and whether it is open are kept in the settings, so it comes back as it was left.
/// </summary>
public partial class ColonyScreen
{
    const int ColonistRowsShown = 10;
    const float ColonistsWidth = 380;

    PanelContainer? colonistsWindow;
    Label? colonistsTitle;
    VBoxContainer? colonistRows;
    ScrollContainer? colonistsScroll;
    Button? colonistsButton;
    bool draggingColonists;
    string colonistsShown = "";

    void MakeColonistsWindow(Control middle)
    {
        colonistsWindow = new PanelContainer { Visible = false, MouseFilter = Control.MouseFilterEnum.Stop };
        middle.AddChild(colonistsWindow);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 6);
        colonistsWindow.AddChild(column);

        // The title, which is where it is dragged from, and × to close it.
        var head = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Stop, MouseDefaultCursorShape = Control.CursorShape.Move,
                                       TooltipText = "Drag to move" };
        column.AddChild(head);
        colonistsTitle = Ledger.Label("Colonists", 16);
        colonistsTitle.AutowrapMode = TextServer.AutowrapMode.Off;
        colonistsTitle.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        colonistsTitle.MouseFilter = Control.MouseFilterEnum.Ignore;     // the head takes the mouse, for dragging
        head.AddChild(colonistsTitle);
        var close = new Button { Text = "×", TooltipText = "Close", FocusMode = Control.FocusModeEnum.None };
        close.Pressed += ToggleColonists;
        head.AddChild(close);
        head.GuiInput += DragColonists;

        colonistsScroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
                                                CustomMinimumSize = new Vector2(ColonistsWidth, 0) };
        column.AddChild(colonistsScroll);
        colonistRows = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        colonistRows.AddThemeConstantOverride("separation", 2);
        colonistsScroll.AddChild(colonistRows);

        colonistsWindow.Position = new Vector2(Settings.ColonistsAt.X, Settings.ColonistsAt.Y);
        if (Settings.ColonistsOpen)
            ToggleColonists();
        // Kept on the screen when the map's area changes size (a new window size, a larger interface size).
        middle.Resized += () => { if (colonistsWindow.Visible) KeepColonistsOnScreen(); };
    }

    // The bar's Colonists button: opens the window, or closes it.
    void ToggleColonists()
    {
        bool open = !colonistsWindow!.Visible;
        colonistsWindow.Visible = open;
        if (colonistsButton != null)
            colonistsButton.ButtonPressed = open;
        Settings.ColonistsOpen = open;
        Settings.Save();
        if (open)
        {
            colonistsShown = "";
            ShowColonists();
            KeepColonistsOnScreen();
        }
    }

    // Dragged by its title: moves with the mouse while the left button is held, kept on the screen; where it is let go
    // is kept.
    void DragColonists(InputEvent input)
    {
        if (input is InputEventMouseButton { ButtonIndex: MouseButton.Left } button)
        {
            draggingColonists = button.Pressed;
            if (!button.Pressed)
            {
                Settings.ColonistsAt = ((int)colonistsWindow!.Position.X, (int)colonistsWindow.Position.Y);
                Settings.Save();
            }
            GetViewport().SetInputAsHandled();
        }
        else if (input is InputEventMouseMotion motion && draggingColonists)
        {
            colonistsWindow!.Position += motion.Relative;
            KeepColonistsOnScreen();
            GetViewport().SetInputAsHandled();
        }
    }

    // Inside the map's area, whatever the window's size (a smaller window, a larger interface size).
    void KeepColonistsOnScreen()
    {
        // Not before the area has a size: at the start it has none yet, and the window was pushed into the corner
        // (step 47c2, the maintainer saw it come back at the top left).
        var area = colonistsWindow!.GetParentAreaSize();
        if (area.X <= 0 || area.Y <= 0)
            return;
        var size = colonistsWindow.Size;
        colonistsWindow.Position = new Vector2(Math.Clamp(colonistsWindow.Position.X, 0, Math.Max(0, area.X - size.X)),
                                               Math.Clamp(colonistsWindow.Position.Y, 0, Math.Max(0, area.Y - size.Y)));
    }

    // The rows, written again when what they say changes (so a row is not replaced under the mouse).
    void ShowColonists()
    {
        var work = Colony.Work!;
        int under = work.Workers.Count(w => w.CommandSince != null);
        if (colonistsButton != null)
        {
            string text = "Colonists (" + work.Workers.Count + ")" + (under > 0 ? " ⚑" + under : "");
            if (colonistsButton.Text != text)
                colonistsButton.Text = text;
        }
        if (colonistsWindow is not { Visible: true })
            return;
        var picked = view!.SelectedWorker;
        var lines = work.Workers.Select(w => (w.Id, Text: (w.CommandSince != null ? "⚑ " : "") + w.Name, Doing: work.Doing(w.Id),
                                              Under: w.CommandSince != null)).ToList();
        // The row says the task without its places (step 47c2); the tooltip has all of it.
        string signature = string.Join("|", lines.Select(l => l.Id.Value + l.Text + Inspect.ShortTask(l.Doing))) + "#" + picked?.Value;
        if (signature == colonistsShown)
            return;
        colonistsShown = signature;
        colonistsTitle!.Text = "Colonists (" + lines.Count + ")" + (under > 0 ? " · ⚑ " + under + " under command" : "");
        foreach (var child in colonistRows!.GetChildren())
            child.QueueFree();
        foreach (var line in lines)
        {
            var id = line.Id;
            var row = new Button
            {
                Text = line.Text + "  ·  " + Inspect.ShortTask(line.Doing), Alignment = HorizontalAlignment.Left, ToggleMode = true,
                ButtonPressed = picked == id, FocusMode = Control.FocusModeEnum.None, ClipText = true,
                CustomMinimumSize = new Vector2(0, Ledger.ButtonHeight), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                TooltipText = line.Text + (line.Under ? " (under command)" : "") + ": " + line.Doing,
            };
            row.Pressed += () => PickWorker(id, true);
            colonistRows.AddChild(row);
        }
        // Up to ten rows show; more scroll.
        float rowHeight = Ledger.ButtonHeight + 2;
        colonistsScroll!.CustomMinimumSize = new Vector2(ColonistsWidth, Math.Min(lines.Count, ColonistRowsShown) * rowHeight);
        colonistsWindow.ResetSize();
    }
}
