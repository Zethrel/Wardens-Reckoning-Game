// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using Godot;
using WardensReckoning.Colony;

namespace WardensReckoning.UI;

/// <summary>
/// Command on the colony screen (step 29a, library Review 46, Daily Life §14.4; laid out after the art desk's mockup
/// "Command on the map"):
///
/// - **Selecting.** A left click on a colonist selects them; dragging a box with the left button selects everyone
///   whose feet are inside it; Shift and a click adds a colonist to the selection or takes them out. The selected
///   have four corner brackets. A click on a tile, or Esc, selects nobody.
/// - **The selection's bar** (bottom left, while anyone is selected): how many are selected, the Command button and
///   how many of them are under command. Command takes those not yet under command; when all of them are, the same
///   button says Release and releases them (the maintainer, C5: the same button).
/// - **Moving.** A right click on a tile sends the selected colonists under command there (Work.Send); a right click
///   with nobody selected under command does nothing. What could not be done is said on the bar.
/// - **Directed work** (step 29b). With one colonist selected, a right click on work (a building under way, a tree
///   marked for felling, a workshop's order) sends them to do it next (Work.Direct), under command or not; refused,
///   with the reason on the bar, if they may not, can't reach it, or are too hungry, thirsty or tired.
/// - **The counter** (beside it, whenever anyone is under command): "Under command: N" and Release all.
/// - **Abundantly clear** (D2, C4): a brass pennant over the head and a brass name plate (ColonyView), the pennant on
///   the colonist's button in the bar, and "Under command (since 08:14)" in the inspector.
///
/// Every order goes to the colony at once and counts from its next tick, like the other controls.
/// </summary>
public partial class ColonyScreen
{
    // The selection, in the order it was made.
    readonly List<ColonistId> chosen = new();
    // A left drag on the map: where it began (tiles, and screen pixels), and whether it has become a box.
    Vector2? dragFrom;
    Vector2 dragFromScreen;
    bool dragging;
    const float DragSlack = 6;               // screen pixels before a left press becomes a box

    HBoxContainer? commandRow;
    PanelContainer? selectionPanel, counterPanel;
    Label? selectionCount, selectionCommanded, counterLabel;
    Button? commandButton;
    // Each colonist's button on the bar, to mark it while they are under command.
    readonly Dictionary<ColonistId, Button> colonistButtons = new();
    static Texture2D? pennantIcon;

    void MakeCommandBar(Control middle)
    {
        commandRow = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        commandRow.AddThemeConstantOverride("separation", 8);
        commandRow.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomLeft);
        commandRow.GrowVertical = Control.GrowDirection.Begin;
        commandRow.OffsetLeft = 8;
        commandRow.OffsetBottom = -8;
        middle.AddChild(commandRow);

        selectionPanel = Small(commandRow);
        var sel = new HBoxContainer();
        sel.AddThemeConstantOverride("separation", 10);
        selectionPanel.AddChild(sel);
        selectionCount = Ledger.Label("", 14, Ledger.Parchment);
        selectionCount.VerticalAlignment = VerticalAlignment.Center;
        selectionCount.AutowrapMode = TextServer.AutowrapMode.Off;
        sel.AddChild(selectionCount);
        commandButton = new Button { Text = "Command", FocusMode = Control.FocusModeEnum.None, Icon = Pennant() };
        commandButton.Pressed += CommandSelected;
        sel.AddChild(commandButton);
        selectionCommanded = Ledger.Label("", 13, Ledger.Faded);
        selectionCommanded.VerticalAlignment = VerticalAlignment.Center;
        selectionCommanded.AutowrapMode = TextServer.AutowrapMode.Off;
        sel.AddChild(selectionCommanded);

        counterPanel = Small(commandRow);
        var count = new HBoxContainer();
        count.AddThemeConstantOverride("separation", 10);
        counterPanel.AddChild(count);
        var icon = new TextureRect { Texture = Pennant(), StretchMode = TextureRect.StretchModeEnum.KeepCentered };
        count.AddChild(icon);
        counterLabel = Ledger.Label("", 14, Ledger.Brass);
        counterLabel.VerticalAlignment = VerticalAlignment.Center;
        counterLabel.AutowrapMode = TextServer.AutowrapMode.Off;
        count.AddChild(counterLabel);
        var all = new Button { Text = "Release all", FocusMode = Control.FocusModeEnum.None };
        all.Pressed += () =>
        {
            int n = Colony.Work!.UnderCommand.Count();
            Colony.Work.ReleaseAll();
            said!.Text = n == 1 ? "Released 1 colonist." : "Released " + n + " colonists.";
            ShowCommandBar();
        };
        count.AddChild(all);
        ShowCommandBar();
    }

    static PanelContainer Small(Container row)
    {
        var panel = new PanelContainer { Visible = false };
        var style = Ledger.Panel();
        style.SetContentMarginAll(6);
        panel.AddThemeStyleboxOverride("panel", style);
        row.AddChild(panel);
        return panel;
    }

    // The pennant as a little picture (for buttons and the counter): drawn once, pixel by pixel, 12 × 16.
    static Texture2D Pennant()
    {
        if (pennantIcon != null)
            return pennantIcon;
        var image = Image.CreateEmpty(12, 16, false, Image.Format.Rgba8);
        var ink = new Color(0.08f, 0.08f, 0.08f);
        for (int y = 0; y < 16; y++)
        {
            image.SetPixel(1, y, ink);
            image.SetPixel(2, y, ink);
        }
        for (int y = 0; y < 8; y++)
            for (int x = 3; x < 12; x++)
            {
                // A swallow tail: the notch at the flag's right, deepest in the middle.
                int notch = 3 - Math.Abs(y - 3) - (y >= 4 ? 1 : 0);
                if (x >= 12 - Math.Max(0, notch))
                    continue;
                bool edge = y == 0 || y == 7 || x == 11 - Math.Max(0, notch);
                image.SetPixel(x, y, edge ? ink : Ledger.Brass);
            }
        pennantIcon = ImageTexture.CreateFromImage(image);
        return pennantIcon;
    }

    // The selection's bar, the counter and the colonists' buttons, as the colony now is (each frame: cheap).
    void ShowCommandBar()
    {
        if (selectionPanel == null)
            return;                                       // not made yet
        var work = Colony.Work!;
        chosen.RemoveAll(id => work.Workers.All(w => w.Id != id));
        view!.Chosen = chosen.ToArray();
        var selected = work.Workers.Where(w => chosen.Contains(w.Id)).ToList();
        int commanded = selected.Count(w => w.CommandSince != null);
        selectionPanel!.Visible = selected.Count > 0;
        if (selected.Count > 0)
        {
            selectionCount!.Text = selected.Count == 1 ? selected[0].Name : selected.Count + " selected";
            bool release = commanded == selected.Count;
            commandButton!.Text = release ? "Release" : "Command";
            commandButton.TooltipText = release
                ? (selected.Count == 1 ? "Release " + selected[0].Name + ": back to their schedule" : "Release the selected colonists under command")
                : (selected.Count == 1 ? "Put " + selected[0].Name + " under command" : "Put the selected colonists under command") + " (right-click a tile to move them)";
            selectionCommanded!.Text = commanded == 0 ? "" : commanded == selected.Count && selected.Count == 1 ? "under command" : commanded + " under command";
        }
        int all = work.UnderCommand.Count();
        counterPanel!.Visible = all > 0;
        counterLabel!.Text = "Under command: " + all;
        foreach (var w in work.Workers)
            if (colonistButtons.TryGetValue(w.Id, out var button))
            {
                bool under = w.CommandSince != null;
                if ((button.Icon != null) != under)
                {
                    button.Icon = under ? Pennant() : null;
                    button.TooltipText = under ? w.Name + " is under command (Tab: the next colonist)" : "Inspect " + w.Name + " (Tab: the next colonist)";
                }
            }
    }

    // The Command button: those selected not yet under command are taken; when all are, it releases them.
    void CommandSelected()
    {
        var work = Colony.Work!;
        var selected = work.Workers.Where(w => chosen.Contains(w.Id)).ToList();
        if (selected.Count == 0)
            return;
        if (selected.All(w => w.CommandSince != null))
        {
            foreach (var w in selected)
                work.Release(w.Id);
            said!.Text = selected.Count == 1 ? selected[0].Name + " released." : "Released " + selected.Count + " colonists.";
        }
        else
        {
            var refused = selected.Where(w => w.CommandSince == null).Select(w => work.TakeCommand(w.Id)).OfType<string>().ToList();
            said!.Text = refused.Count == 0 ? "Under command: right-click a tile to move them." : string.Join(" ", refused);
        }
        ShowCommandBar();
        ShowInspection();
    }

    // A right click on the map. With one colonist selected, on work (a building under way, a tree marked for
    // felling, a workshop's order): they are sent to do it next (step 29b), under command or not. Otherwise the
    // selected colonists under command go there (step 29a); a right click with nobody selected under command does
    // nothing (C2).
    void OnRightClick(Vector2 point)
    {
        if (tool != null)
            return;
        var work = Colony.Work!;
        var (x, y) = ((int)Math.Floor(point.X), (int)Math.Floor(point.Y));
        if (!Colony.Ground!.Inside(x, y))
            return;
        // Work there at all, also work someone is carrying goods for: Direct says why it can't be given.
        if (chosen.Count == 1 && work.JobsAt(x, y, carried: true).Count > 0)
        {
            var w = work.Worker(chosen[0]);
            said!.Text = work.Direct(w.Id, x, y) ?? w.Name + " is on it.";
            ShowInspection();
            return;
        }
        var ids = chosen.Where(id => work.Workers.Any(w => w.Id == id && w.CommandSince != null)).ToList();
        if (ids.Count == 0)
            return;
        said!.Text = work.Send(ids, x, y) ?? (ids.Count == 1 ? "On the way." : ids.Count + " on the way.");
    }

    // ---- Selecting ----------------------------------------------------------------------------------------------------

    /// <summary>Selects exactly these colonists (or nobody).</summary>
    void Choose(IEnumerable<ColonistId> ids)
    {
        // Made into a list first: `ids` may be built from `chosen` itself (Shift and a box add to it), and that would be
        // read only after the Clear below, when it is already empty.
        var picked = ids.Distinct().ToList();
        chosen.Clear();
        chosen.AddRange(picked);
        ShowCommandBar();
    }

    // The left button went down on the map with no build tool: a click now (picks as before), perhaps the start of a
    // box. With Shift held it is never a click (a click on a tile would select nobody, and the box is to add to the
    // selection): what it does is decided when the button comes up (EndSelecting).
    bool StartSelecting(Vector2 point)
    {
        dragFrom = point;
        dragFromScreen = GetViewport().GetMousePosition();
        dragging = false;
        shiftPress = Input.IsKeyPressed(Key.Shift);
        return shiftPress;                                // true: handled, no click
    }

    // Whether the left press that began this was made with Shift held.
    bool shiftPress;

    // The mouse moved with the left button down: past a few pixels, a box.
    void DragSelecting(Vector2 point)
    {
        if (dragFrom is not Vector2 from || !Input.IsMouseButtonPressed(MouseButton.Left))
            return;
        if (!dragging && GetViewport().GetMousePosition().DistanceTo(dragFromScreen) < DragSlack)
            return;
        dragging = true;
        view!.DragBox = new Rect2(new Vector2(Math.Min(from.X, point.X), Math.Min(from.Y, point.Y)),
                                  new Vector2(Math.Abs(point.X - from.X), Math.Abs(point.Y - from.Y)));
    }

    // The left button came up: a box selects whoever's feet are in it (the one picked in the inspector too, if only
    // one); a click has already picked.
    void EndSelecting()
    {
        // Shift and a click, no box: the colonist under the mouse is added to the selection, or taken out of it.
        if (!dragging && shiftPress && dragFrom is Vector2 at && view!.WorkerUnder(at.X, at.Y) is Worker w)
        {
            if (!chosen.Remove(w.Id))
                chosen.Add(w.Id);
            ShowCommandBar();
        }
        if (dragging && view!.DragBox is Rect2 box)
        {
            var inside = view.WorkersIn(box);
            if (shiftPress)
                Choose(chosen.Concat(inside));
            else
                Choose(inside);
            // The inspector shows the first of them (the press that began the box picked a tile).
            if (chosen.Count > 0)
                PickWorker(chosen[0], false, keepChoice: true);
            if (chosen.Count > 1)
                said!.Text = chosen.Count + " selected: Command puts them under command.";
        }
        dragFrom = null;
        dragging = false;
        shiftPress = false;
        view!.DragBox = null;
    }
}
