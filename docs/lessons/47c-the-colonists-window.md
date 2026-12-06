# Lesson 47c: the Colonists window

The maintainer's decision of 6 December 2026: the Colonists button opens a **window** instead of a list that grows
upwards. You can drag it anywhere, it stays open while the game plays, and it scrolls once there are more than ten
colonists. Each row shows the name, a pennant (⚑) if they're under command, and what they're doing. Click a row to
pick that colonist. The game remembers where the window stood and whether it was open.

The code is in its own file, `src/UI/ColonyScreen.Colonists.cs`, a `partial` piece of the colony screen like the
alerts (`ColonyScreen.Notices.cs`). `partial class` lets one class be written across several files.

## Dragging by the title

```csharp
head.GuiInput += DragColonists;

void DragColonists(InputEvent input)
{
    if (input is InputEventMouseButton { ButtonIndex: MouseButton.Left } button)
        draggingColonists = button.Pressed;
    else if (input is InputEventMouseMotion motion && draggingColonists)
        colonistsWindow!.Position += motion.Relative;
}
```

`GuiInput` is every mouse or key event that reaches the title row. Pressing the left button starts a drag, letting
go ends it, and while it's held each mouse movement (`motion.Relative`, how far the mouse moved) moves the window by
as much. `{ ButtonIndex: MouseButton.Left }` is a *property pattern*: it matches only a left-button event.

`KeepColonistsOnScreen` then clamps the position so the window can never be dragged out of sight
(`Math.Clamp(value, least, most)`, like Python's `min(max(value, least), most)`).

## Ten rows, then scrolling

```csharp
colonistsScroll!.CustomMinimumSize = new Vector2(ColonistsWidth, Math.Min(lines.Count, ColonistRowsShown) * rowHeight);
```

The rows sit in a `ScrollContainer`, which is as tall as up to ten rows; with more, a scroll bar appears and the
window stays the same size.

## Written again only when something changed

`ShowColonists` runs four times a second (with the inspector), but builds the rows again only when a *signature* of
what they say has changed: every name, pennant and task, and who is picked. Rebuilding every time would replace a
button while you're clicking it.

## Remembered: `Settings`

```csharp
public static bool ColonistsOpen { get; set; }
public static (int X, int Y) ColonistsAt { get; set; } = (16, 16);
```

Saved under `[colony]` in settings.cfg when the window opens, closes or is let go after a drag.

## Two fixes after the maintainer's check (step 47c2)

- **The window came back in the corner.** At the start the map's area has no size yet (Godot lays it out a moment
  later), so keeping the window "on the screen" clamped it to (0, 0). `KeepColonistsOnScreen` now does nothing while
  the area has no size, and runs again whenever the area changes size (`middle.Resized`).
- **The rows say the task without its places**: `Inspect.ShortTask` removes "(126, 128)" and the word before it
  ("at", "to"...), so "fetch water for the founders' barrel at (126, 128)" reads "fetch water for the founders'
  barrel". The tooltip still has every word. The Colonists button is also drawn pressed when the window was already
  open at the start.

## Exercise

1. Change `ColonistRowsShown` to `2`. Build and open the window: the third colonist needs the scroll bar. Put it back.
2. Add the most pressing need to each row (`Colony.Work!.Workers` → each worker's `Needs`). Is the row still easy to
   read at 380 pixels wide?
