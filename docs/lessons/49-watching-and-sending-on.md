# Lesson 49: watching and sending on

Library Review 61 gave expeditions three things, built in this step:

1. **Time on the world map** (X1): a setting, "Keep time running on the world map". On, the colony runs on while the
   world map is open, so a party can be watched on its way; alerts still pause.
2. **Sending on** (X2): a party out on the world map, or at its site, can be sent on to another cell without coming
   home first.
3. **Names** (X3): an expedition may be named when planned, or renamed later.

With it, the map markers' revision 3 (the pale "yours" plate at 32 and 64 px) replaces the 16 files that changed.

## Sending on (`src/Colony/SendOn.cs`)

The trick is to keep **the way it came**. An expedition's `Way` is a list of world cells, and `At` is how far along it
the party is. On the way out, the way so far is `Way.Take(At + 1)`; on the way home the list runs backwards, so it is
`Way.Skip(At).Reverse()`. `Trail` gives either:

```csharp
static List<(int X, int Y)> Trail(Expedition e) => e.Stage == ExpeditionStage.Homeward
    ? e.Way.Skip(e.At).Reverse().ToList()
    : e.Way.Take(e.At + 1).ToList();
```

Sending on finds a new way from the cell the party is in to the new cell (`FindWay`), and joins it on:

```csharp
e.Way = trail.Concat(way.Skip(1)).ToList();
e.At = trail.Count - 1;
```

`Skip(1)` drops the new way's first cell, which is the trail's last. Calling the party back later (`TurnHome`) walks
this whole list backwards, so it comes home the way it came, through every place it has been.

`SendOnPlan` works out what it would take before anything changes: the days of the new way out, the days home from
there, and the days of food and water the party carries. If what it carries would not last the way there and home
(with half a day to spare, as `WhyHome` counts), `Short` says which: the screen asks before sending.

A `record` (`SendOnPlan`) is a small class that only holds values; `with` makes a copy with one value changed, as
`Rename` does with each journal entry: `journal[i] with { Expedition = expedition.Name }`.

## Names follow in the journal

A journal entry now keeps the expedition's number (`JournalEntry.Of`), so renaming an expedition renames its entries
too, even if another expedition once had the same name. The save keeps the number (save version 40).

## Time on the map (`ColonyScreen.OpenWorldMap`)

Until now the map paused the whole game with `GetTree().Paused = true`. With the setting on, nothing is paused: the
colony's own view is hidden and set to `ProcessModeEnum.Disabled` (it takes no clicks and does nothing), the colony
screen still calls `session.Frame` each frame, and the map's markers are put where the parties are now four times a
second (`MapScreen.Refresh`). Only Space and the keys 1 to 6 reach the colony while the map is open, so pressing B on
the map cannot start building under it.

## Exercise

1. In `src/Colony/SendOn.cs`, find `+ 0.5` in `SendOnPlan` (the half day to spare) and make it `+ 2`.
2. Run the tests: `dotnet test`. They still pass: the tests do not depend on the warning.
3. Build and run the game, plan an expedition, and when it is out, send it on: the warning now comes sooner, when the
   food would last less than two days beyond the way. Put it back to `+ 0.5`.
