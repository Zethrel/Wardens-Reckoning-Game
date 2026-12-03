# Lesson 35: the ground drawn

From library Review 50 (G1 to G5, adopted 3 December 2026) and art batch 4 (revision 4, approved 3 December 2026):
from the trees' zoom up, the ground is drawn as pictures instead of flat colours. Every surface has four tiles, and
where two surfaces meet, the higher-ranked one reaches over the edge onto the other. Zoomed further out, the ground
stays the flat colours it always was.

## The ranks: `content/construction.json`

```json
{ "id": "road", "name": "Road", "speed": 1.0, "edge_rank": null },
{ "id": "grass", "name": "Grass", "speed": 0.8, "edge_rank": 5 },
{ "id": "rough", "name": "Rough ground", "speed": 0.55, "edge_rank": 4 },
{ "id": "snow", ... "edge_rank": 3 },  { "id": "mud", ... "edge_rank": 2 },
{ "id": "sand", ... "edge_rank": 1 },  { "id": "fresh_water", ... "edge_rank": 0 }, ...
```

- `edge_rank`: where two surfaces meet, the higher rank draws its edge onto the lower. Grass (5) grows over
  everything; water (0) never reaches out of its banks.
- `null` means "no edges at all": the road gives none and gets none, so it keeps its own clean line.
- `Content.cs` reads it as `int?`, a whole number that may be missing (Python's `int | None`). A rank below 0 is
  refused, and so is a surface that leaves the key out: write `null` when you mean none.

## Which edges go where: `GroundEdges.At` in `src/Colony/GroundEdges.cs`

For one tile, it looks at the 8 tiles around it and keeps the surfaces that rank higher than this tile's own:

```csharp
var higher = new SortedSet<(int Rank, string Id)>();
...
    && ground.SurfaceAt(x + dx, y + dy) is { EdgeRank: int rank } other && rank > own)
    higher.Add((rank, other.Id));
```

`is { EdgeRank: int rank } other` is a *property pattern*: "if the surface's `EdgeRank` holds a number, call that
number `rank` and the surface `other`". A `SortedSet` keeps its items in order and without repeats, like Python's
`sorted(set(...))` that stays sorted as you add. Tuples sort by their first part, so the lowest rank comes first and
is drawn first: the highest lies on top.

For each of those surfaces:

```csharp
foreach (var (piece, dx, dy) in Sides)
    if (Is(dx, dy))
        yield return (id, piece);
foreach (var (piece, dx, dy) in Corners)
    if (Is(dx, dy) && !Is(dx, 0) && !Is(0, dy))
        yield return (id, piece);
```

- A **side** piece (`n`, `e`, `s`, `w`) for every side it shares with that surface.
- A **corner** piece (`ne`, ...) only where the corner tile is that surface but neither side next to it is. When a
  side is there, its edge already reaches into that corner.

`yield return` makes this a *generator*, just as `yield` does in Python: the pieces come out one by one as they are
asked for. This is plain game logic, with no Godot in it, so `tests/GroundEdgeTests.cs` tests it.

## Painting in blocks: `src/UI/GroundArt.cs`

Drawing every tile and every edge as its own picture would be thousands of pictures a frame. So the ground is
painted in **blocks** of 8 x 8 tiles: each block once, into one picture, which the camera then stretches.

```csharp
image.BlitRect(tile, whole, at);       // the tile's own picture, copied as it is
...
image.BlendRect(edge, whole, at);      // an edge laid over it, see-through where the edge is
```

- `Variant(x, y, 0, 4)` picks one of the four tiles. It's a *hash* of the tile's place, not dice: the same tile
  always gets the same picture, and drawing never touches the world's seeds.
- Each edge piece has two pictures; `Variant(x, y, 7, 2)` picks one, with another salt (7) so it doesn't follow
  the tile's choice.
- Compact pictures (32 pixels a tile) are used below 48 screen pixels a tile, fine ones (64) from there up.

### What is kept

```csharp
const int Kept = 256;
const int PaintedPerFrame = 6;
```

- A painted block is kept for the next frames. `Kept` is how much: 256 compact blocks, 64 MB. A fine block is
  four times as big and counts as 4.
- When more is on screen at once (a large window, zoomed out to the trees' zoom), twice what was shown in the last
  frame is kept instead. Without that, the blocks in view would be thrown out and painted again every frame.
- `DropOldest` drops the blocks drawn longest ago, never one drawn in this frame.
- At most `PaintedPerFrame` new blocks are painted a frame, so moving the camera never stalls. A block not painted
  yet is drawn in flat colours for that frame and fills in a frame or two later.

## In the view: `ColonyView.DrawEverything`

```csharp
if (groundArt.BlockAt(bx, by, pixels >= 48) is ImageTexture block)
{
    DrawTextureRect(block, new Rect2(bx * b, by * b, b, b), false);
    painted.Add((bx, by));
}
```

The blocks are drawn over the flat ground picture. Where a block is drawn, the tile loop skips the flat colour
under trees and rocks and the surface symbols: the picture already shows the ground. If any surface's four tiles
are missing, the game warns once and draws the ground flat everywhere.

## Drawing time

Measured in the cloud with `-- --bench` (software rendering, so only the difference between the two counts):
`_Draw` on the processor went from 2.04 to 1.14 ms at 16 pixels a tile, and from 0.87 to 0.51 at 32, because the
surface symbols and colours are no longer drawn tile by tile. The software renderer took about 8 ms more a frame
for the extra full-screen layer; a real graphics card should hardly notice it. That is for your PC to show.

## Exercise

1. In `content/construction.json`, give sand the rank 6. Where a beach meets grass, which one now reaches over the
   other? Work it out first, then run the game and look at a shore. Run `dotnet test`: two tests in
   `GroundEdgeTests` fail. Which, and why does each fail? Put it back to 1.
2. Set the road's `edge_rank` to 9. The road has no edge pictures (`road_edge_n.png` and so on don't exist). What
   does `GroundArt.Paint` do when it can't find one? Find the line. Put it back to `null`.
3. In `GroundArt.cs`, set `PaintedPerFrame` to 1 and scroll quickly across the map at the trees' zoom. What do you
   see? Then set it to 100: what happens to a frame when you jump to a new place? Put it back to 6.

Run `dotnet test` after each change.
