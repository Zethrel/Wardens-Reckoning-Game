# Lesson 43: the world map on the colony bar

From library Review 57 (adopted 5 December 2026). The world map was in the Esc menu (lesson 42). It's now a
**World** button on the colony bar, with the key **M**, because players will later send out expeditions and trade
from it. For now it's there only when the whole world is shown. The colony waits while the map is open.

M used to be **More** in the inspector. More is now **U**.

## Opening and closing: `ColonyScreen.cs`

```csharp
bool WorldShown => Colony.World != null && Colony.Knowledge.Whole;

void OpenWorldMap()
{
    if (worldMap != null || Colony.World is not WardensReckoning.Sim.Game world)
        return;
    GetTree().Paused = true;
    worldMap = new MapScreen(main, world.World, world, "", true, CloseWorldMap);
    AddChild(worldMap);
}

void CloseWorldMap()
{
    worldMap?.QueueFree();
    worldMap = null;
    GetTree().Paused = false;
}
```

- `WorldShown` is a property written with `=>`: it is worked out every time it is read, like a Python
  `@property` that returns one expression.
- `Colony.World is not ... Game world` checks the type and gives it a name in one go: if `World` is a `Game`, it's
  called `world` from there on; if it's null, the method returns.
- `GetTree().Paused = true` pauses the whole game, the same way the Esc menu does. The colony screen stops running
  its `_Process`, so no ticks run (Review 57 M2). The speed itself isn't touched, so when the map closes the colony
  carries on at the speed it had.
- The map keeps working while everything else is paused, because its look-only mode sets
  `ProcessMode = ProcessModeEnum.Always` (lesson 42).
- `CloseWorldMap` is handed to the map as its `back`: the map calls it on Back, Esc or M.

## The keys

In `_UnhandledKeyInput`:

```csharp
case Key.U when Picked:
    ToggleMore();
    break;
case Key.M when WorldShown:
    OpenWorldMap();
    break;
```

`case ... when ...` only matches when the condition after `when` is true too. So M does nothing in a hidden world,
and the key falls through to the `default:` branch at the end.

Closing is the map's job: while the game is paused, the colony screen gets no keys at all. In `MapScreen`:

```csharp
if (back != null && key.Keycode is Key.Escape or Key.M)
```

`is Key.Escape or Key.M` reads like English: the key is Escape or M.

## Exercise

1. Change the button's text from "World" to "Map" (the `Bar(row, "World", ...)` line). Build and look at the bar.
2. Make the map *not* pause the colony: remove both `GetTree().Paused = ...` lines. Build, open the map at 20x,
   wait a few seconds and close it. How far did the clock move? Then press Space while the map is open: what
   happens, and why? (The colony screen gets keys again.) Put both lines back.
