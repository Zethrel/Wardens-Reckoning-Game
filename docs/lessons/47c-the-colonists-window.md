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

## Exercise

1. Change `ColonistRowsShown` to `2`. Build and open the window: the third colonist needs the scroll bar. Put it back.
2. Add the most pressing need to each row (`Colony.Work!.Workers` → each worker's `Needs`). Is the row still easy to
   read at 380 pixels wide?
