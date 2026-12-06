# Lesson 47a: one theme for the whole game

The art desk proposed a look for the interface on 6 December 2026, and the maintainer adopted it, with one change
(the colonists behind one button, step 47b). Step 47a is its foundation: the proposal's colours and sizes, applied
to every control of the game at once.

## The colours: `src/UI/Ledger.cs`

```csharp
public static readonly Color Charcoal = Color.FromHtml("#242522");
public static readonly Color Brass = Color.FromHtml("#C5AA73");
public static readonly Color Parchment = Color.FromHtml("#F0E7D2");
```

`Color.FromHtml` reads the colour the way the art desk wrote it, as hex. The names the screens already used
(`Charcoal`, `Parchment`, `Faded`...) keep their names with the new values, so every screen's own touches change
with them.

**The need bars.** They used to run from green to red, which the maintainer, red-green colour blind, can't tell apart
well. Now they run from a dark blue-grey to a light beige: a more pressing need is *lighter* as well as longer. The
number and the word beside each bar still say it too.

## The theme: `Ledger.Theme()`

A Godot `Theme` holds how each kind of control looks: a style box for each state of a button, a colour for each
kind of text, sizes. For example:

```csharp
theme.SetStylebox("normal", type, Box(CharcoalLight));
theme.SetStylebox("pressed", type, Box(Brass, Brass));
theme.SetColor("font_pressed_color", type, Ink);
```

A pressed button (or a chosen tab, or the chosen speed) is filled brass with dark words, so "chosen" doesn't depend on
colour alone: it's a filled box against an outlined one. The keyboard's focus is a 2-pixel light ring.

## Giving it to every control: `Main._Ready`

```csharp
ThemeDB.GetDefaultTheme().MergeWith(Ledger.Theme());
```

The first try set the theme on the game's window (`GetTree().Root.Theme = ...`). It did nothing, because a theme only
passes from a control or window to the controls under it, and the screens hang under `Main`, which is a plain
`Node`: the chain breaks there. Merging into Godot's *default* theme works instead, because every control falls back
to that one.

The font is Godot's built-in one (the maintainer's choice), at the proposal's sizes: body 14, controls 13, lesser 12.

## Exercise

1. In `Ledger.cs`, change `Brass` to `#8FB3C9` (a steel blue). Build and look at the tabs, the chosen speed and the
   headings. Then put it back.
2. Change `Control = 13` to `Control = 16`. Which buttons grow? Which don't, and why? (Some screens set their own
   size on a control, which wins over the theme.)
