# Lesson 49b: settlements at their own size

Until now each settlement's 32-pixel picture was **stretched** to 10 map cells. Zoomed out that is about 26 screen
pixels; zoomed in to 21 pixels a cell it is 210 pixels, and your own colony's marker (64 pixels at most) looked like
the smallest thing on the map. The art desk redrew the humans' and the Hearthfall Commons' settlements at 16, 32 and 64
pixels (the maintainer adopted them on 8 December 2026), and from this step the world map draws settlements the way it
draws the markers: **at their own size, one picture pixel to one screen pixel, never stretched.**

## The pictures (`assets/settlements/`)

The folders mirror the export's own `sprites/` folder, once per size:

```
assets/settlements/16/races/human/city.png
assets/settlements/32/races/human/city.png
assets/settlements/64/factions/hearthfall_commons/hamlet.png
...
```

`manifest.json` beside them lists all 36 with their sha256, and `tests/SettlementArtTests.cs` checks that each file is
the adopted one and square at its size. (A PNG's width and height are stored at bytes 16 to 23 of the file, so the test
reads them without any picture library: `(png[16] << 24) | (png[17] << 16) | ...` puts four bytes together into one
number, the first byte the biggest.)

## Choosing the size (`MapView.DrawTowns`)

The markers already choose 16, 32 or 64 by how many screen pixels one map cell is (`MapMarkers.BucketFor`). The
settlements now share that choice, so it moved up into `DrawTowns`, which draws both:

```csharp
float pixelsPerCell = toScreen.X.Length();
markerSize = MapMarkers.BucketFor(pixelsPerCell, markerSize);
townSide = MapSettlements.ClickSide(markerSize) / pixelsPerCell;
```

`townSide` is how many **map cells** wide a settlement can be clicked: its picture's screen size divided by the pixels
in a cell. Zooming in makes cells bigger on screen, so the same picture covers fewer cells. The old click test,
`MapYear.TownAt(towns, x, y, side)`, works unchanged with this new `side`.

## Finding a picture (`src/UI/MapSettlements.cs`)

`MapYear.SpriteFiles` already says which pictures a settlement may use, in order: a capital's faction set, then its
race's. For each, `MapSettlements.Picture` tries:

1. the game's own art, `res://assets/settlements/<size>/` + the file's place in its set (`MapYear.InSet` turns
   `sprites/races/human/city.png` into `races/human/city.png`);
2. otherwise the export's 32-pixel picture, resized to the size with `Image.Interpolation.Nearest`: every pixel is
   copied or dropped, never blended, so it stays sharp (at 16 px half the pixels are dropped, so it is rougher than
   the art desk's own 16 px pictures; those come for the other sets in later batches).

A ruin is dimmed by the world's `RuinDim` (`Pictures.Dimmed`), as before. Each picture is loaded once and kept in a
`Dictionary`, keyed by file, size and dimming.

`MapSettlements.Draw` centres the picture on its cell, rounding to whole screen pixels so each picture pixel lands on
exactly one screen pixel.

## Exercise

1. In `src/UI/MapSettlements.cs`, find `Math.Max(size, 24)` in `ClickSide` and change `24` to `48`.
2. Build (`dotnet build`) and run the game, open a world and zoom right out: a settlement can now be clicked from
   much further off its picture. Put it back to `24`.
