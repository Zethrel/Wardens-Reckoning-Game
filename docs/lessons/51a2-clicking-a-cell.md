# Lesson 51a2: clicking a cell

Step 51a taught the colony what a world cell holds, but it said so only in the legend, only while picking an
expedition's destination, and only while the mouse was over the cell: a click picked the cell and closed the map
before it could be read. The maintainer chose both ways for every world map opened from a colony:

- **Hover:** the cell under the mouse is outlined, the way there drawn faintly, and one short line in the legend:
  "(90, 120): to the east, about 13 days there and back."
- **Click:** a box opens with the short line and what is known of the cell besides ("A canyon and a road.", "Not seen
  yet.", a camp left there). While picking, the box has a **Head here** button; the cell is picked only then.

## One description, two lengths (`MapScreen.CellWords`)

```csharp
public sealed record CellWords(string Short, string More, IReadOnlyList<(int X, int Y)>? Way);
```

A `record` is a small class that only holds values, like a Python `dataclass(frozen=True)`. `new(at, holds, null)`
makes one where the type is already known from the method's return type (`MapScreen.CellWords DescribeCell(...)`),
so it need not be named again. The hover line uses `Short`, the box `Short` and `More`.

## Who gets the click (`MapView._UnhandledInput`)

A left click is offered to each kind of thing in turn: a party's marker, a founding site, a town. Only when none of
them is there does it reach the new branch:

```csharp
else if (CellLooked != null && (int)Math.Floor(point.X) is int lx && (int)Math.Floor(point.Y) is int ly
         && lx >= 0 && ly >= 0 && lx < world.Size && ly < world.Size)
```

`CellLooked != null` asks whether anyone listens to the event; the world map of a world without a colony does not,
so a click there does what it did before. `is int lx` gives the result a name inside the condition, like Python's
`:=`.

## The chosen cell (`MapView.Chosen`)

The cell whose box is open stays outlined when the mouse moves on. The drawing loops over the two cells, the chosen
one and the one under the mouse, and skips either when it is null:

```csharp
foreach (var marked in new (int X, int Y)?[] { chosenCell, chosenCell == hover ? null : hover })
```

`(int X, int Y)?` is a cell or nothing. Writing the type before `[]` tells C# what the array holds, because from
`chosenCell` and `null` alone it cannot tell.

Any other box (a party's) clears the mark: `ShowBox` sets `map.Chosen = null` first, and `ShowCell` sets it again
after.

## Trying it without a mouse

`-- --world-cell x,y` (with `--world` and `--found`) opens the world map with that cell's box, so a screenshot can show
it: see `Main.cs`.

## Sending a party on from the map (step 51a3)

"Send on to…" in a party's box used to close the world map and open a new one in picking mode: the zoom was lost,
and the new map closed after the pick. Now the open map picks instead (`MapScreen.PickOnMap`): `MapView.PickingCell`
became `{ get; set; }` instead of `{ get; init; }`, so it can change after the map is made, and the map keeps, in
three fields, what a pick is for, how cells are described meanwhile and the legend's line:

```csharp
Func<(int X, int Y), CellWords>? DescribeNow => sendDescribe ?? Describe;
```

`??` gives the right side when the left is null, like Python's `a if a is not None else b`. The box's button is then
**Send here**; Esc stops picking. What came of it is shown in a box on the map (`ShowNote`), and the markers move at
once (`ColonyScreen.Told`).

## Exercise

1. In `src/UI/MapScreen.cs`, find `ShowCell` and change the box's title from `"Cell ("` to `"World cell ("`.
2. Build and run the game, found a colony and press M. Click a cell far away: the box says "Not seen yet." Click your
   colony's own cell: "your colony." and what it holds.
3. Plan an expedition and press "Pick on the world map": a click now opens the box, and **Head here** picks the cell.
   Put the title back.
