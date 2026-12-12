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

## Round two (step 59b): relief, bigger cells, the sample tiles

After the maintainer's first checks: the colony marker now sits in the middle of its cell (`middleAnchor: true`);
the map zooms in to 96 pixels a cell (was 40) and opens at a size set in Settings ("World map opens at", 32 first);
the art desk's ten sample tiles are in `assets/map_pilot/` for the trial; and **R** turns relief shading on and off.

### Relief shading (`Pictures.ReliefInto`)

A map looks like land when hills catch the light. For each land cell the slope is measured from its neighbours'
heights, east-west and north-south, and turned into the way the ground faces (its *normal*, an arrow standing out of
the ground). The light comes from the north-west and above, as on most maps; the closer the ground faces the light,
the lighter it is:

```csharp
double facing = (-nx - ny + 1) / length / Math.Sqrt(3);
light = Math.Clamp(0.9 + 0.6 * (facing - flat), 0.5, 1);
```

`facing` is the *dot product* of the two arrows, 1 when they point the same way; flat ground gives `flat`, so flat
land is 0.9, and slopes go lighter or darker from there.

The map draws these values as a grey picture over the land with a material that **multiplies** the colours under it
(`CanvasItemMaterial`'s `BlendMode.Mul`): grey 255 leaves a colour as it is, 128 halves it. The picture is drawn
smooth (`TextureFilterEnum.Linear`) instead of in sharp squares, so slopes run across cells like real hillsides.
Under parchment, unseen cells get no relief: hills there would show what the colony does not know (Review 65 L5a).

### Turning a tile

`DrawTextureRect` has a last argument, `transpose`, that swaps a picture's rows and columns: the west-to-east river
then runs north to south. `RunsNorthSouth` asks whether a river cell has water north or south of it and none west or
east.

## Exercise

1. In `src/World/Pictures.cs`, change `MountainHeight` from `0.3` to `0.2`.
2. Run `dotnet test --filter MapPilotTests`: still passing. Build and run the game, found a colony, press M: more grey
   mountains on the broad map. Press F to see the parchment instead, and F again to go back.
3. Put it back to `0.3`.
4. In `src/World/Pictures.cs`, set `ReliefSteepness` to `80`: hills get bolder. Run the game and press M; then
   put it back to `40`.
