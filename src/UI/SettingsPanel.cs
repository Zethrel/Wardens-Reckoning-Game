// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using Godot;

namespace WardensReckoning.UI;

/// <summary>
/// The settings, from the main menu or the in-game menu. Changes take effect at once and are saved on Done (or Esc, or
/// ×).
///
/// Laid out as the art desk's proposal shows it (step 47e, mockup 18): one row a setting, its name on the left, its
/// control on the right, and a slider's value after it. The longer explanation of each is in its tooltip (hover over
/// the name or the control). A GridContainer with three columns keeps the rows lined up: name, control, value.
///
/// "Show the whole world" (step 48, library Review 59): from the main menu, the choice for new games; in a game, that
/// game's own choice (`whole`), saved with it. Turning it on in a game asks once, with the warning; it can be turned
/// off again at any time, and the map goes back to what was discovered.
/// </summary>
public partial class SettingsPanel : Control
{
    /// <summary>The words of the warning (library Review 59 W3).</summary>
    public const string WholeWorldWarning = "Shows every people, border and settlement. You will not discover them.";

    readonly WholeWorldChoice? whole;

    public SettingsPanel() : this(null) { }

    /// <summary>`whole`: the game's own "Show the whole world", or null for the choice for new games (the main menu).</summary>
    public SettingsPanel(WholeWorldChoice? whole) => this.whole = whole;

    /// <summary>Called when the panel closes, so whoever opened it can show itself again.</summary>
    public event Action? Closed;

    /// <summary>Called whenever a setting changes, so the map can redraw.</summary>
    public event Action? Changed;

    GridContainer? grid;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        ProcessMode = ProcessModeEnum.Always;           // it works while the game is paused
        var centre = new CenterContainer();
        centre.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(centre);
        var panel = new PanelContainer { CustomMinimumSize = new Vector2(680, 0) };
        var style = Ledger.Panel();
        style.SetContentMarginAll(16);
        panel.AddThemeStyleboxOverride("panel", style);
        centre.AddChild(panel);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 12);
        panel.AddChild(column);

        // The title, and × to close.
        var head = new HBoxContainer();
        var title = Ledger.Label("Settings", 20);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        head.AddChild(title);
        var close = new Button { Text = "×", TooltipText = "Close (Esc)", FocusMode = FocusModeEnum.None,
                                 CustomMinimumSize = new Vector2(Ledger.ButtonHeight, Ledger.ButtonHeight) };
        close.Pressed += Close;
        head.AddChild(close);
        column.AddChild(head);

        grid = new GridContainer { Columns = 3 };
        grid.AddThemeConstantOverride("h_separation", 16);
        grid.AddThemeConstantOverride("v_separation", 10);
        column.AddChild(grid);

        var fullscreen = OnOff("Fullscreen", Settings.Fullscreen, "Fill the whole screen", "On", on =>
        {
            Settings.Fullscreen = on;
            Settings.Apply();
            Changed?.Invoke();
        });

        // The window's size (step 46): used when not fullscreen. Inside the editor's Game tab (step 46c) the editor
        // decides the size: the choice is kept, but not used there.
        bool embedded = Engine.IsEmbeddedInEditor();
        var window = new OptionButton { Disabled = Settings.Fullscreen || embedded };
        foreach (var (w, h) in Settings.WindowSizes)
            window.AddItem(w + " × " + h);
        window.Selected = Math.Max(0, Array.IndexOf(Settings.WindowSizes, Settings.WindowSize));
        window.ItemSelected += index =>
        {
            Settings.WindowSize = Settings.WindowSizes[(int)index];
            Settings.Apply();
            Changed?.Invoke();
        };
        Row("Window size", window, null, embedded ? "The game runs inside the editor's Game tab, which decides its size. Run the game on its own to use this."
                                                   : "The window's size when not fullscreen");
        fullscreen.Toggled += on => window.Disabled = on || embedded;

        // Sound (step 56, library Review 64 H11): the master volume and the music's; ambience and work sounds get their
        // own sliders when those sounds come.
        Slider("Master volume", 0, 1, 0.05, Settings.MasterVolume, v => Math.Round(v * 100) + "%",
               "The volume of everything the game plays", v => { Settings.MasterVolume = v; Settings.ApplyVolumes(); });
        Slider("Music volume", 0, 1, 0.05, Settings.MusicVolume, v => Math.Round(v * 100) + "%",
               "The music's volume", v => { Settings.MusicVolume = v; Settings.ApplyVolumes(); });
        Slider("Border strength", 0, 255, 1, Settings.BorderAlpha, v => v.ToString("0"),
               "How strongly the factions' borders are drawn on the world map", v =>
        {
            Settings.BorderAlpha = (int)v;
            Changed?.Invoke();
        });
        Slider("World map opens at", 16, 96, 8, Settings.MapOpenZoom, v => v.ToString("0") + " px a cell",
               "How close the world map opens over the colony: screen pixels a map cell", v => Settings.MapOpenZoom = (int)v);
        Slider("Interface size", 0.75, 2, 0.25, Settings.InterfaceSize, v => Math.Round(v * 100) + "%",
               "How large the words and buttons are", v =>
        {
            Settings.InterfaceSize = v;
            Settings.Apply();
        });
        Slider("Years a second", 0.5, 20, 0.5, Settings.YearsPerSecond, v => v.ToString("0.#"),
               "How many years of history play a second on the world map", v => Settings.YearsPerSecond = v);
        // Canopy fading (step 27b): how much the crowns in front of a colonist you look at may hide of them, and how
        // see-through every crown is with the bar's Trees button on (or V held).
        Slider("Canopy opacity", 0.1, 0.9, 0.05, Settings.CanopyOpacity, v => Math.Round(v * 100) + "%",
               "Trees in front of a colonist you look at hide at most this much of them", v => Settings.CanopyOpacity = v);
        Slider("Trees-mode opacity", 0.1, 1, 0.05, Settings.SeeThroughOpacity, v => Math.Round(v * 100) + "%",
               "Seeing through the trees (the Trees button, or hold V): how solid the crowns are", v => Settings.SeeThroughOpacity = v);

        OnOff("Reduced Motion", Settings.ReducedMotion, "Fades jump instead of gliding", "On",
              on => Settings.ReducedMotion = on);
        // Step 41, library Review 55: the game pauses by itself on a new serious or middle alert.
        OnOff("Pause on alerts", Settings.PauseOnAlerts, "A new serious or middle alert pauses the game",
              "On · new serious and middle alerts", on => Settings.PauseOnAlerts = on);
        // Step 49, library Review 61 X1: watch parties travel with time running on the world map.
        OnOff("Keep time running on the world map", Settings.KeepTimeOnMap,
              "On: the colony runs on while the world map is open (Space and 1-6 work there); alerts still pause",
              "On · watch your parties travel", on => Settings.KeepTimeOnMap = on);
        WholeWorldRow();

        // Done, the chosen action, at the bottom right.
        var footer = new HBoxContainer();
        footer.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        var done = Ledger.Chosen(new Button { Text = "Done", CustomMinimumSize = new Vector2(140, 36), TooltipText = "Save and close" });
        done.Pressed += Close;
        footer.AddChild(done);
        column.AddChild(new Control { CustomMinimumSize = new Vector2(0, 8) });
        column.AddChild(footer);
        done.GrabFocus();
    }

    // "Show the whole world": for new games from the main menu; this game's own in a game, asking once when turned on.
    void WholeWorldRow()
    {
        if (whole == null)
        {
            OnOff("Show the whole world", Settings.ShowWholeWorld, "For new games. " + WholeWorldWarning, "On · new games",
                  on => Settings.ShowWholeWorld = on);
            return;
        }
        CheckBox? box = null;
        box = OnOff("Show the whole world", whole.Get(), "In this game. " + WholeWorldWarning, "On · this game", on =>
        {
            if (!on)
            {
                whole.Set(false);
                return;
            }
            // Turned on: asked once, with the warning. "Cancel" leaves it off.
            var ask = new ConfirmationDialog { Title = "Show the whole world?", DialogText = WholeWorldWarning,
                                               OkButtonText = "Show it", CancelButtonText = "Cancel" };
            ask.Confirmed += () => whole.Set(true);
            ask.Canceled += () =>
            {
                box!.SetPressedNoSignal(false);
                box.Text = "Off";
            };
            AddChild(ask);
            ask.PopupCentered();
        });
    }

    // One row of the grid: the setting's name, its control, and its value (or nothing). The tooltip on both.
    void Row(string name, Control control, Label? value, string tooltip)
    {
        var label = Ledger.Label(name, Ledger.Body);
        label.AutowrapMode = TextServer.AutowrapMode.Off;
        label.CustomMinimumSize = new Vector2(200, Ledger.ButtonHeight);
        label.VerticalAlignment = VerticalAlignment.Center;
        label.MouseFilter = MouseFilterEnum.Stop;           // so its tooltip shows
        label.TooltipText = tooltip;
        grid!.AddChild(label);
        control.TooltipText = tooltip;
        control.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        control.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        control.CustomMinimumSize = new Vector2(320, Ledger.ButtonHeight);
        grid.AddChild(control);
        grid.AddChild(value ?? new Control { CustomMinimumSize = new Vector2(60, 0) });
    }

    // A slider row: its value written after it as it moves.
    void Slider(string name, double min, double max, double step, double now, Func<double, string> shown, string tooltip,
                Action<double> changed)
    {
        var slider = new HSlider { MinValue = min, MaxValue = max, Step = step, Value = now };
        var value = Ledger.Label(shown(now), Ledger.Body);
        value.AutowrapMode = TextServer.AutowrapMode.Off;
        value.CustomMinimumSize = new Vector2(60, 0);
        value.VerticalAlignment = VerticalAlignment.Center;
        slider.ValueChanged += v =>
        {
            changed(v);
            value.Text = shown(v);
        };
        Row(name, slider, value, tooltip);
    }

    // An on/off row: a check box across the control's column, saying On or Off in words (not by the box alone).
    CheckBox OnOff(string name, bool now, string tooltip, string onWords, Action<bool> changed)
    {
        var box = new CheckBox { ButtonPressed = now, Text = now ? onWords : "Off" };
        box.Toggled += on =>
        {
            box.Text = on ? onWords : "Off";
            changed(on);
        };
        Row(name, box, null, tooltip);
        return box;
    }

    void Close()
    {
        Settings.Save();
        Closed?.Invoke();
        QueueFree();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event.IsActionPressed("ui_cancel"))
        {
            GetViewport().SetInputAsHandled();
            Close();
        }
    }
}

/// <summary>A game's own "Show the whole world" (step 48, library Review 59): how to read it and how to change it.
/// The map screen gives the game's; a colony gives its own (what it knows of the world, and its world's).</summary>
public sealed record WholeWorldChoice(Func<bool> Get, Action<bool> Set);
