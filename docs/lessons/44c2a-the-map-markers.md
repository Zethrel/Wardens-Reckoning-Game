# Lesson 44c2a: the map markers

The world map's own shapes (a brass square for the colony, rings, triangles, white diamonds) are replaced by the art
desk's markers, adopted on 7 December 2026: revision 2's 16-pixel pictures and version 1's 32- and 64-pixel ones, in
`assets/markers/16`, `32` and `64`.

| Marker | What it shows | Pictures |
|---|---|---|
| M1 | Your colony | `M1_colony_normal` |
| M2 | A party | walking, camping (stopped for the night), waiting (where it headed), homeward |
| M3 | Where an expedition heads | planned, reached (a party is there) |
| M4 | A route | drawn as lines, not pictures |
| M5 | The cell being picked | brackets, or brackets with a cross when no way by land reaches it |
| M6 | A founding site | normal, hover (the mouse is on it), chosen (open on the right); the number written on it |

## Pixels, not map cells (`src/UI/MapMarkers.cs`)

Until now everything on the map was drawn in *map cells*: one cell is one unit, and the camera's zoom makes a cell
bigger or smaller on screen. A marker drawn that way grows and shrinks with the zoom, and a pixel picture stretched to
a size that isn't a whole multiple of itself looks smeared.

So the markers are drawn in *screen pixels*. In `MapView.DrawMarkers`:

```csharp
var toScreen = layer.GetGlobalTransformWithCanvas();
layer.DrawSetTransformMatrix(toScreen.AffineInverse());
```

`toScreen` is the sum of everything that moves the map: where the camera looks and how far it zooms. It turns a map
point into a screen point (`toScreen * point`). Drawing with its *inverse* undoes all that, so from then on the layer
draws in plain screen pixels, and each marker is drawn at its own size, one picture pixel to one screen pixel.

Because the markers no longer follow the zoom by themselves, the map draws them again whenever it moves (`_Process`
compares `toScreen` with the last one).

## Three sizes (`MapMarkers.BucketFor`)

Zoomed out, 16-pixel pictures; zoomed in to 4 screen pixels a cell, 32; to 16 pixels a cell, 64. Near a boundary the
size only changes once the zoom is a tenth past it (the `switch` with `when`), so scrolling to and fro there doesn't
make the markers flicker.

A `switch` *expression* picks the first line whose pattern fits: `16 when pixelsPerCell < To32 * Margin => 16` means
"if the current size is 16 and the zoom is still below the boundary plus a tenth, stay 16". `_ => plain` is the
line for everything else.

## Routes start at the marker's edge (`MapMarkers.FromEdge`)

A party's way ahead used to start at the party's middle and run under its picture. On the 16-pixel pictures the
light plate along the bottom then looked like part of the route (a note in the review of revision 2). `FromEdge` cuts
the start of the way off where it is inside the marker's box, so the line starts at the box's edge. It walks along the
first segment that leaves the box, halving the step each time (a *binary search*), to find where it crosses the edge.

## Exercise

1. In `MapMarkers.cs`, change `const float To32 = 4, To64 = 16;` to `To32 = 3, To64 = 10`.
2. Build and open a world (`dotnet build`, then run the game). Zoom in on the founding sites: the tags change to the
   larger pictures sooner.
3. Put the values back.
