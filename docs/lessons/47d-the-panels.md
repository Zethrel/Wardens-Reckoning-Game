# Lesson 47d: the panels, as the art desk drew them

Step 47d brings four screens in line with the art desk's proposal (adopted 6 December 2026).

## The founding offer (`MapScreen.OpenSite`)

The title, then a brass line with the land and where it is ("MONSOON FOREST · WORLD (61, 141)"), the water, and the
season to arrive in. Then "FOUNDERS & WHAT THEY HEARD" in a box of its own that scrolls, and at the bottom, side by
side, **Found a colony here** and **Not here**. The buttons stay put however many rumours there are.

"Found a colony here" is drawn filled brass, like a pressed button, because it is the action the screen is for:

```csharp
found.AddThemeStyleboxOverride("normal", (StyleBox)found.GetThemeStylebox("pressed").Duplicate());
```

`GetThemeStylebox("pressed")` gets the theme's look for a pressed button (lesson 47a), and the button wears it all
the time. `Duplicate()` makes a copy, so changing it later wouldn't change every pressed button in the game.

## The alerts (`ColonyScreen.Notices.cs`)

Each strip now says how serious it is in a word as well as a symbol: **! URGENT**, **• WATCH**, **· NOTICE**, and
**NEW** in front while it is new. Its edge is lighter the more serious it is. Nothing depends on colour alone.

## The inspector's head

Under the name, a line saying what it is and its keys: "COLONIST · U: next tab · I: hide" (for a tile: "I: hide").

## Schedules and Work (`ColonyScreen.Manage.cs`)

The schedule's blocks take the art desk's colours (`Ledger.Sleep`, `Ledger.Work`...). They differ in lightness, and
every cell has its letter (S, W, M, R, F). The colours that used to be there leaned on red and green.

In the Work grid, **Yes** is filled brass with dark words (like anything chosen), **No** is dark with faded words,
and **Some** is outlined in brass. The word says it every time.

## The inspector as tall as what it shows (step 47d2)

The maintainer picked a grass tile and got a panel reaching from the top of the map to the bar, for two lines. Now
the inspector hangs from the top right (`LayoutPreset.TopRight`) and `FitInspector` sets its height:

```csharp
float wanted = inspectorColumn.GetCombinedMinimumSize().Y + style.GetMargin(Side.Top) + style.GetMargin(Side.Bottom);
float most = side.GetParentAreaSize().Y;
side.OffsetBottom = most > 0 ? Math.Min(wanted, most) : wanted;
```

`GetCombinedMinimumSize()` is how tall the lines need to be; the panel's margins are added; it is never taller than the
map's area, and beyond that it scrolls. It's called with `CallDeferred`, at the end of the frame, once Godot has laid
out the new lines. That's also why the old lines are now taken out at once (`RemoveChild`) instead of only being
freed at the end of the frame: otherwise they would still count in the height.

## Exercise

1. In `Toggle`, make "No" look like "Some" (outlined in brass). Can you still tell Yes from No at a glance? Put it
   back.
2. In `AlertRow`, take the words (URGENT, WATCH, NOTICE) out and keep only the symbols. Which is easier to read for
   you?
