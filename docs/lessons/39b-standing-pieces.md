# Lesson 39b: what stands, stands in line

The maintainer saw a rock drawn over the top of a wall in front of it (4 December 2026). The art was right; the
order it was drawn in was not.

## The passes: `ColonyView.DrawEverything`

The colony is drawn in passes, and whatever is drawn later lies on top:

1. what lies flat: the ground, floors, roads;
2. markers on the ground: buildings under way, stockpiles, bedrolls;
3. what stands up, **by depth**: whatever stands higher on the screen (further back) first, so whatever is lower
   (in front) is drawn over it;
4. over everything: marks, the cursor, names.

Walls, doors and the other pieces used to be drawn in pass 1, with the floors. Trees and rocks came in pass 3, so
they were always on top, even a rock *behind* a wall. Since art batch 3, a wall stands half a tile tall, so that
showed.

## Gathering what stands: `Upright`

```csharp
readonly List<(float Foot, Action Draw)> upright = new();

void Upright(float foot, Action draw) => upright.Add((foot, draw));
```

- A `List` of *tuples*: each holds where the thing's foot is (its row on the map) and how to draw it.
- `Action` is a method that takes nothing and returns nothing, kept to be run later: like keeping a Python
  `lambda: draw_piece(piece, at)` in a list.
- `() => DrawPiece(piece, at)` is that lambda. It remembers `piece` and `at` from where it was made.

Pass 1 now draws floors and roads straight away, and hands everything else to `Upright` with its foot at the bottom
of its tile (`y + 1`). Pass 2 does the same for the carts, water sources and workplaces, which became their own
methods, `DrawStore` and `DrawSite`.

## Drawing them in line: pass 3

```csharp
var pieces = upright.OrderBy(u => u.Foot).ToList();
...
for (int y = top; y <= treeBottom; y++)
{
    // colonists whose feet are above this row
    for (; nextPiece < pieces.Count && pieces[nextPiece].Foot <= y + 1; nextPiece++)
        pieces[nextPiece].Draw();
    // then the row's trees and rocks
}
```

Row by row, top to bottom: first the colonists standing further back, then the pieces whose feet are on this row,
then the row's trees and rocks. `for (; condition; step)` is a `for` loop with nothing to set up, since
`nextPiece` carries on from the last row: the list is walked once in all, not once per row.

## One thing moved to pass 4

A wall being taken down has a red outline (pass 2). The wall now stands over it in pass 3, so the red outline is
drawn again in pass 4, over everything, or you couldn't see which wall you had marked.

## Exercise

1. In pass 1, add `"wall"` to `piece is "floor" or "road"` so walls are flat again. Build a wall just in front of a
   rock and look. Put it back.
2. A well is two tiles tall, but its foot is given as `y + 1` of its top-left tile. Find where it is drawn
   (`case "well"` in `DrawPiece`). What could be drawn wrongly because of this, and why doesn't it happen (hint:
   what can stand on a well's own tiles)?
3. Move the `for (; nextPiece ...)` loop below the trees and rocks in the row. What changes when a tree and a wall
   are on the same row? Put it back.
