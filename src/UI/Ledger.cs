// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using Godot;

namespace WardensReckoning.UI;

/// <summary>
/// The "Warden's Ledger" look (step 26b; the maintainer's visual direction, docs/ui-plan.md): charcoal panels,
/// parchment text, muted brass for what is chosen and for headings, information laid out like a settlement
/// administrator's records. Since step 47a its colours and sizes are the art desk's proposal of 6 Dec 2026, adopted by
/// the maintainer (tokens.json in the proposal), and `Theme` gives every control of the game the same look.
///
/// The colours are chosen so that nothing is told apart by red against green: what matters also differs in lightness,
/// a symbol or a word (the maintainer is red-green colour blind; the proposal checked every screen through deuteranopia
/// and protanopia simulations).
/// </summary>
public static class Ledger
{
    // ---- The art desk's tokens (step 47a) --------------------------------------------------------------------------

    /// <summary>Main panels, the inspector, the bottom bar.</summary>
    public static readonly Color Charcoal = Color.FromHtml("#242522");
    /// <summary>Ordinary buttons, alternating list rows.</summary>
    public static readonly Color CharcoalLight = Color.FromHtml("#30322D");
    /// <summary>Empty need bars, inputs, tooltips.</summary>
    public static readonly Color Inset = Color.FromHtml("#1B1D1A");
    /// <summary>Thin outlines and dividers.</summary>
    public static readonly Color Border = Color.FromHtml("#706B59");
    /// <summary>What is chosen, headings, alerts to watch.</summary>
    public static readonly Color Brass = Color.FromHtml("#C5AA73");
    /// <summary>Body text, the words on ordinary buttons.</summary>
    public static readonly Color Parchment = Color.FromHtml("#F0E7D2");
    /// <summary>Supporting words, readable disabled labels, the developer's trace.</summary>
    public static readonly Color Faded = Color.FromHtml("#B9B6A9");
    /// <summary>Words on a chosen (brass) button.</summary>
    public static readonly Color Ink = Color.FromHtml("#211F1B");
    /// <summary>An ordinary button under the mouse.</summary>
    public static readonly Color Hover = Color.FromHtml("#42453D");
    /// <summary>The keyboard's focus ring, the edge of a drag selection.</summary>
    public static readonly Color Focus = Color.FromHtml("#E8D6A6");
    /// <summary>What needs seeing to now: the lightest accent, always with a symbol or a word beside it.</summary>
    public static readonly Color Warning = Color.FromHtml("#F4DFB5");

    /// <summary>The schedule's blocks (each also has its letter: S, W, M, R, F).</summary>
    public static readonly Color Sleep = Color.FromHtml("#3D536D"), Work = Color.FromHtml("#655233"),
                                 Meals = Color.FromHtml("#4F5A64"), Recreation = Color.FromHtml("#4D515C"),
                                 Free = Color.FromHtml("#45463F");

    // Sizes at 100% (step 47a): body 14, controls 13, lesser 12, headings 16 to 18; a button 28 high (24 at least).
    public const int Body = 14, Control = 13, Small = 12, ButtonHeight = 28, CompactHeight = 24;

    /// <summary>A need bar's colour by how pressing it is (0 fine ... 4 critical, NeedBar.Pressing): from a dark
    /// blue-grey to a light beige, so a more pressing need is lighter as well as longer, which reads the same for a
    /// red-green colour-blind eye (step 47a, replacing green to red). The number and the word say it too (FP-11).</summary>
    public static Color Pressing(int pressing) => pressing switch
    {
        0 => Color.FromHtml("#687C91"),
        1 => Color.FromHtml("#8E9B9F"),
        2 => Color.FromHtml("#B3B5A4"),
        3 => Color.FromHtml("#D7C59D"),
        _ => Color.FromHtml("#F4DFB5"),
    };

    /// <summary>
    /// The game's theme (step 47a): how every button, panel, list, slider, scroll bar, tooltip and text field looks,
    /// set once on the game's window (Main), so each screen gets the look without styling each control. Godot's built-in
    /// font (the maintainer's choice), at the proposal's sizes.
    /// </summary>
    public static Theme Theme()
    {
        var theme = new Theme { DefaultFontSize = Body };

        // Buttons (and their kin): raised, lighter under the mouse, filled brass when pressed or chosen, a 2-pixel
        // light ring for the keyboard's focus.
        StyleBoxFlat Box(Color bg, Color? edge = null, int width = 1)
        {
            var box = new StyleBoxFlat { BgColor = bg, BorderColor = edge ?? Border };
            box.SetBorderWidthAll(width);
            box.SetCornerRadiusAll(3);
            box.ContentMarginLeft = box.ContentMarginRight = 10;
            box.ContentMarginTop = box.ContentMarginBottom = 4;
            return box;
        }
        var focus = new StyleBoxFlat { DrawCenter = false, BorderColor = Focus };
        focus.SetBorderWidthAll(2);
        focus.SetCornerRadiusAll(3);
        foreach (string type in new[] { "Button", "OptionButton", "MenuButton", "CheckButton" })
        {
            theme.SetStylebox("normal", type, Box(CharcoalLight));
            theme.SetStylebox("hover", type, Box(Hover));
            theme.SetStylebox("pressed", type, Box(Brass, Brass));
            theme.SetStylebox("hover_pressed", type, Box(Brass, Focus));
            theme.SetStylebox("disabled", type, Box(Inset));
            theme.SetStylebox("focus", type, focus);
            theme.SetColor("font_color", type, Parchment);
            theme.SetColor("font_hover_color", type, Parchment);
            theme.SetColor("font_focus_color", type, Parchment);
            theme.SetColor("font_pressed_color", type, Ink);
            theme.SetColor("font_hover_pressed_color", type, Ink);
            theme.SetColor("font_disabled_color", type, Faded);
            theme.SetFontSize("font_size", type, Control);
        }
        // A check box: no box of its own around the words, the words in parchment.
        var none = new StyleBoxEmpty();
        foreach (string state in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled" })
            theme.SetStylebox(state, "CheckBox", none);
        theme.SetStylebox("focus", "CheckBox", focus);
        foreach (string colour in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_hover_pressed_color", "font_focus_color" })
            theme.SetColor(colour, "CheckBox", Parchment);
        theme.SetColor("font_disabled_color", "CheckBox", Faded);
        theme.SetFontSize("font_size", "CheckBox", Control);

        // Words.
        theme.SetColor("font_color", "Label", Parchment);
        theme.SetFontSize("font_size", "Label", Body);

        // Panels and pop-ups: charcoal, a thin edge, small corners, all opaque.
        var panel = Box(Charcoal);
        panel.SetContentMarginAll(12);
        theme.SetStylebox("panel", "PanelContainer", panel);
        theme.SetStylebox("panel", "Panel", panel);
        theme.SetStylebox("panel", "PopupPanel", panel);
        theme.SetStylebox("panel", "PopupMenu", panel);
        theme.SetStylebox("hover", "PopupMenu", Box(Hover, Hover));
        theme.SetColor("font_color", "PopupMenu", Parchment);
        theme.SetColor("font_hover_color", "PopupMenu", Parchment);
        theme.SetColor("font_disabled_color", "PopupMenu", Faded);
        theme.SetFontSize("font_size", "PopupMenu", Control);

        // Tooltips: dark inset, parchment words.
        var tip = Box(Inset, Brass);
        tip.SetContentMarginAll(8);
        theme.SetStylebox("panel", "TooltipPanel", tip);
        theme.SetColor("font_color", "TooltipLabel", Parchment);
        theme.SetFontSize("font_size", "TooltipLabel", Small);

        // Text fields.
        theme.SetStylebox("normal", "LineEdit", Box(Inset));
        theme.SetStylebox("focus", "LineEdit", focus);
        theme.SetColor("font_color", "LineEdit", Parchment);
        theme.SetColor("font_placeholder_color", "LineEdit", Faded);
        theme.SetFontSize("font_size", "LineEdit", Body);

        // Lists (the founding sites, the factions).
        theme.SetStylebox("panel", "ItemList", Box(Charcoal));
        theme.SetStylebox("selected", "ItemList", Box(Brass, Brass));
        theme.SetStylebox("selected_focus", "ItemList", Box(Brass, Focus));
        theme.SetStylebox("hovered", "ItemList", Box(Hover, Hover));
        theme.SetColor("font_color", "ItemList", Parchment);
        theme.SetColor("font_selected_color", "ItemList", Ink);
        theme.SetColor("font_hovered_color", "ItemList", Parchment);
        theme.SetFontSize("font_size", "ItemList", Control);

        // Sliders: a thin dark rail, brass where it is filled.
        foreach (string type in new[] { "HSlider", "VSlider" })
        {
            var rail = new StyleBoxFlat { BgColor = Inset, BorderColor = Border };
            rail.SetBorderWidthAll(1);
            rail.SetCornerRadiusAll(2);
            rail.ContentMarginTop = rail.ContentMarginBottom = 2;
            theme.SetStylebox("slider", type, rail);
            var filled = new StyleBoxFlat { BgColor = Brass };
            filled.SetCornerRadiusAll(2);
            filled.ContentMarginTop = filled.ContentMarginBottom = 2;
            theme.SetStylebox("grabber_area", type, filled);
            theme.SetStylebox("grabber_area_highlight", type, filled);
        }

        // Scroll bars: a dark rail, the thumb in the border's colour, brass under the mouse.
        foreach (string type in new[] { "VScrollBar", "HScrollBar" })
        {
            var rail = new StyleBoxFlat { BgColor = Inset };
            rail.SetCornerRadiusAll(3);
            rail.SetContentMarginAll(3);
            theme.SetStylebox("scroll", type, rail);
            var thumb = new StyleBoxFlat { BgColor = Border };
            thumb.SetCornerRadiusAll(3);
            thumb.SetContentMarginAll(3);
            theme.SetStylebox("grabber", type, thumb);
            var bright = (StyleBoxFlat)thumb.Duplicate();
            bright.BgColor = Brass;
            theme.SetStylebox("grabber_highlight", type, bright);
            theme.SetStylebox("grabber_pressed", type, bright);
        }

        // Progress bars: dark track, brass fill.
        theme.SetStylebox("background", "ProgressBar", Flat(Inset));
        theme.SetStylebox("fill", "ProgressBar", Flat(Brass));
        theme.SetColor("font_color", "ProgressBar", Parchment);
        return theme;
    }

    /// <summary>A charcoal panel with a thin edge and small corners (step 47a: 1 pixel, 3 pixels).</summary>
    public static StyleBoxFlat Panel()
    {
        var box = new StyleBoxFlat { BgColor = Charcoal, BorderColor = Border };
        box.SetBorderWidthAll(1);
        box.SetCornerRadiusAll(3);
        box.SetContentMarginAll(10);
        return box;
    }

    /// <summary>A flat box of one colour, for a bar's track or its fill.</summary>
    public static StyleBoxFlat Flat(Color color)
    {
        var box = new StyleBoxFlat { BgColor = color };
        box.SetCornerRadiusAll(3);
        return box;
    }

    /// <summary>A label in the ledger's colours: `size` points, `color` (parchment if not given).</summary>
    public static Label Label(string text, int size = 14, Color? color = null)
    {
        var label = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color ?? Parchment);
        return label;
    }

    /// <summary>Makes `button` the chosen action of its window ("Found a colony here", "Done"): filled brass with dark
    /// ink, as a pressed button looks, while its words say what it does.</summary>
    public static Button Chosen(Button button)
    {
        button.AddThemeStyleboxOverride("normal", (StyleBox)button.GetThemeStylebox("pressed").Duplicate());
        foreach (var state in new[] { "font_color", "font_hover_color", "font_focus_color", "font_pressed_color" })
            button.AddThemeColorOverride(state, Ink);
        return button;
    }

    /// <summary>A small brass heading over a group ("NEEDS").</summary>
    public static Label Heading(string text)
    {
        var label = Label(text.ToUpperInvariant(), 12, Brass);
        label.AutowrapMode = TextServer.AutowrapMode.Off;
        return label;
    }
}
