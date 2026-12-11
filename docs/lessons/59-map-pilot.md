# Lesson 59: the map pilot

Draft library Review 65 asks for a small trial before the world map is redone (L8): on a colony's world map, compare
two ways of drawing cells (L2) and two ways of drawing the land the colony has not seen (L5), on the same world, at
the same zoom, with the same markers. Two keys switch them:

- **T**, the cells: **colour squares with a grid**, or **picture tiles** (the art desk's sample: forest, grassland,
  cold land, dry land, and a river; other land keeps its square).
- **F**, the land not seen: **broad terrain** (land and sea, lakes and rivers, mountains, and a few broad kinds of
  land), or **parchment**.

Both choices are kept in the settings (`[map_pilot]` in settings.cfg), so a comparison can be picked up again. The
map now opens a little closer (16 screen pixels a cell instead of 11).

## The broad map (`src/World/Pictures.cs`)

What can be known of land from afar is worked out once per world, one value per cell:

```csharp
public enum Broad { Sea, InlandWater, Mountain, Forest, Open, Cold, Dry, Wet }
```

An `enum` is a type with a fixed list of named values, like Python's `enum.Enum`. `BroadMap` fills an array of them:
the water grid says sea (1) or lake and river (2, 3); land high enough is a mountain; the rest goes by its biome's
name (`BroadOf`, a `switch` with `or` patterns: `"taiga" or "rainforest" => Broad.Forest`).

How high is "high enough"? The height grid holds 0 to 65535, and the sea ends at `sea_level` (0.45 of the way up):

```csharp
double above = (height[i] / 65535.0 - sea) / (1 - sea);
```

`above` is 0 at the shore and 1 at the highest possible peak; from `MountainHeight` (0.3) it is a mountain.

## The fog (`Pictures.FogInto`, `MapView.UpdateFog`)

The fog is a picture the size of the map, one pixel a cell, laid over the land: a seen cell is clear (alpha 0), so
the full map shows through; an unseen one is its broad colour, or parchment. `FogInto` takes the question "is this
cell seen?" as a function, `Func<int, int, bool> seen`, so the same code serves the game (the colony's knowledge) and
the tests (a made-up corner):

```csharp
bool Seen(int x, int y) => x < 10 && y < 10;
Pictures.FogInto(rgba, size, broad, Seen, parchment: false);
```

Making the fog again for every frame would waste time, so `MapView` keeps the number of cells seen when it last made
it (`SeenVersion`) and makes it again only when that number changes, or at once when F is pressed (`force: true`).

## Colours for red-green colour blindness (L7)

`BroadColour` gives each kind of land a colour, and the test `No_two_broad_land_colours_are_told_apart_by_hue_alone`
checks that any two kinds of land differ in lightness by at least 20 (of 255). Lightness is worked out as the eye
sees it, green counting most:

```csharp
0.299 * c.R + 0.587 * c.G + 0.114 * c.B
```

This only helps; the maintainer judges with their own eyes.

## The grid and the tiles (`MapView.DrawPilot`)

Only the cells on screen are drawn: the screen's corners are turned back into map cells with the inverse of the map's
transform (`toScreen.AffineInverse()`), and the loops run between them. The grid is drawn in screen pixels, so it is
one pixel wide at any zoom; the tiles are drawn in map units, each `new Rect2(x, y, 1, 1)`, one cell. A tile is drawn
only on a seen cell, so the fog is never painted over.

The sample tiles are read from `assets/map_pilot/<name>_<16 or 48>.png`; until the art desk delivers them, picture
tiles show the squares, and the legend says so.

## Exercise

1. In `src/World/Pictures.cs`, change `MountainHeight` from `0.3` to `0.2`.
2. Run `dotnet test --filter MapPilotTests`: still passing. Build and run the game, found a colony, press M: more grey
   mountains on the broad map. Press F to see the parchment instead, and F again to go back.
3. Put it back to `0.3`.
