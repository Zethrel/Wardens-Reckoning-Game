# Lesson 54: arriving at the edge, and orders on the world map

Library Review 63 changed two things about expeditions, built in this step:

1. **G1, arriving and leaving by an edge.** A party used to appear in the middle of the site's map. Once there are
   hostiles, the middle is where they will most likely be, so a party now comes in at the edge of the map facing the
   way it came, and **waits there** until you move it or let it go. Leaving, it walks to the edge toward where it goes
   next, and steps off there.
2. **G4, orders on the world map.** Click a party to select it (brackets appear round it), then right-click a cell:
   **Go here** (walk there and wait on the world map) or **Make camp here** (walk there and go onto its own map).

## Which edge (`src/Colony/Visits.cs`)

A party's way on the world map is a list of cells. The last step it took, from `Way[At - 1]` to `Way[At]`, says which
way it was going:

```csharp
internal static (int Dx, int Dy) WorldStep((int X, int Y) from, (int X, int Y) to) =>
    (Math.Sign(to.X - from.X), Math.Sign(to.Y - from.Y));
```

`Math.Sign` gives -1, 0 or 1, as Python's `(x > 0) - (x < 0)` would. Going east is `(1, 0)`, so the party came from
the west: it comes in on the side in direction `(-1, 0)`. `EdgePoint` turns a direction into a tile: the middle of
that side, or the corner for a slant. `OpenNearReaching` then finds the nearest open tile there from which the middle
of the map can be reached on foot, so nobody arrives on a patch cut off by water.

Waiting is the **command** you already know (step 29a, `TakeCommand`): commanded colonists stand where they are. Move
them with commands, or release them, and they live on the site as before. A need at the command limit lets them go by
itself, as at home.

## Walking off (`StartWalkingOut` and `WalkOut`)

Calling a party back, sending it on, or a threat seen nearby no longer takes it off the site at once. It only marks
the expedition: `WalkingOut` is the tick it began. Then every minute `WalkOut` sends each member, under command, to the
edge toward the party's next step on the world map. Once everyone is within a few tiles of it (or cannot reach it), or
after three hours (`WalkOutTicks`), the party leaves the site (`Leave`, as before) and walks on across the world map.

Because the direction is worked out every minute from the expedition's way, a party sent somewhere else while it is
walking off simply turns toward the new edge.

`??=` in `expedition.WalkingOut ??= colony.Now.Tick` means "set it only if it is null": a party already walking off
keeps the time it began.

## Go here, and Make camp here (`SendOn`, `MakeCamp`)

`SendOn` gained a third value, `camp`. An expedition keeps it (`Expedition.Camp`): at the end of its way, `Arrive`
makes a visit only if `Camp` is true; otherwise the party waits on the world map. `MakeCamp` lets a waiting party go
onto the cell's own map later.

On the world map (`MapView`), a right click is a right press let go within 5 pixels; a longer press-and-drag still
moves the map. The colony screen opens a `PopupMenu` (Godot's small menu) with the two orders.

## The save (version 42)

An expedition gains `"camp"` and `"walking_out"`. A party walking off its site still has its visit; a save where one
walks off a site it is not on is refused.

## Exercise

1. In `src/Colony/Visits.cs`, find `WalkOutTicks = 3 * Calendar.TicksPerHour` and make it `1 * Calendar.TicksPerHour`.
2. Run the tests: `dotnet test`. They still pass.
3. Build and run the game, send a party out, release it at its site so it wanders off, and call it back: it walks to
   the edge, and leaves after an hour at most even if it has not got there. Put it back to `3`.
