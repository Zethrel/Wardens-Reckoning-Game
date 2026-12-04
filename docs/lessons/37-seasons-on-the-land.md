# Lesson 37: the seasons on the land

From library Review 51 (W3 to W5 and W7, adopted 3 December 2026) and art batch 5 revision 2 (approved 3 December
2026): the land shows the season. Grass is fresh in spring, full in summer, ochre in autumn and dull in a mild
winter; in a cold biome's winter it lies under snow. A new season doesn't flip the map overnight: it spreads tile by
tile over its first ten days.

## The values: `content/construction.json`

```json
"ground_seasons": {
  "change_days": 10,
  "tints": {
    "grass": {
      "spring": { "multiply": [0.96, 1, 0.9], "brightness": 1.12, "saturation": 1.04 },
      "summer": { "multiply": [1, 1, 1], "brightness": 1, "saturation": 1 },
      "autumn": { "multiply": [1, 0.74, 0.56], "brightness": 1.56, "saturation": 0.95 },
      ...
```

- `change_days`: how many days a season takes to spread over the land.
- `tints`: for each land surface and season, how its pictures are recoloured. These are the art desk's values; tune
  them by eye in the game. Water has none: frozen water is lesson 36's ice.

## Recolouring a pixel: `GroundTint.Apply` in `src/Colony/GroundSeasons.cs`

```csharp
double mr = r / 255.0 * R, mg = g / 255.0 * G, mb = b / 255.0 * B;
double light = 0.2126 * mr + 0.7152 * mg + 0.0722 * mb;
...
double t = Math.Clamp(Brightness * (light + Saturation * (m - light)), 0, 1);
return (byte)Math.Floor(255 * t + 0.5);
```

1. Each colour channel becomes a share from 0 to 1 and is multiplied (`multiply`).
2. `light` is how light the colour looks: green counts most, blue least, as our eyes see it.
3. `light + Saturation * (m - light)` pulls each channel towards that grey (`saturation` under 1) or away from it.
4. `Brightness` makes it lighter or darker, `Math.Clamp` keeps it between 0 and 1, and it goes back to 0 to 255,
   rounded half up.

The art desk sent 216 test vectors (every colour of every land surface in every season, worked out by their script).
`GroundSeasonTests.The_tints_match_the_art_desks_test_vectors_to_the_byte` checks the game gets every one exactly.

`byte Byte(double m) { ... }` inside `Apply` is a *local function*: a function inside a function, which can use the
outer one's variables (`light`), as a Python function defined inside another can.

## Tile by tile: `GroundLook`

```csharp
public static Moment Shown(Moment now, int x, int y, int changeDays) =>
    new(Math.Max(0, now.Tick - (long)Lag(x, y, changeDays) * Calendar.TicksPerDay));
```

Each tile *lags* the calendar by its own number of days, 0 to 9, from a hash of the tile (`Lag`). A tile shows the
season of the day it lags to. So on the first day of autumn, the tenth of the tiles with lag 0 show autumn and the
rest still summer; by the tenth day, all autumn. The hash makes the order look scattered, so the season spreads in
patches.

Snow works the same way: in a cold biome, a tile is under snow while the day it shows is in a freezing month. It
arrives over ten days and melts over ten. The water freezes all at once (lesson 36), so for a few days ice lies
between still-green banks: that is how Review 51 adopted it, until weather comes.

`Stamp` writes down what the land shows today as text, one part per lag: `"2,2,1,1,1,..."`. It only changes during
those first days, so the screen paints the ground again only when the stamp changes, not every day.

## Painting it: `src/UI/GroundArt.cs`

```csharp
(string Id, int? Rank, int Season) DrawnAt(Ground ground, int x, int y)
```

For each tile: water is water or ice; land under snow is drawn as `"snow"` with rank 1000, above everything, so its
edges reach over the land still free of it; other land is its own surface, in the season it shows.

While a season spreads, a tile already in the new season is drawn as its own kind of its surface: autumn grass is
`"grass#2"` (2 is autumn's number), one rank step above the grass still in summer. So its grass edge reaches over the
summer grass beside it, and the change spreads in ragged patches instead of square tiles. Every land rank is doubled
to make room for that step (`rank * 2 + 1` for the new season), so grass still outranks rough ground whatever the
season. `SurfaceOf("grass#2")` gives back `"grass"` for the pictures' names.

`Picture(name, surface, fine, season)` recolours a picture the first time it is needed and keeps it. Edges are
recoloured by the season of the tile they reach from: during the change, an autumn tile's grass edge lies over a
summer neighbour in autumn colours.

The flat colours far out are recoloured the same way (`ColonyView.FlatColour`).

## Exercise

1. Set `change_days` to 1. What happens on the first day of autumn now? Which test fails? Put it back to 10.
2. Make autumn grass redder: raise its first `multiply` number, or lower the other two. Start a colony in autumn
   (`-- --season 2`) and let ten days pass (`-- --run 14400`). Then run `dotnet test`: which test fails and why
   (hint: the art desk's vectors)? Put it back.
3. In `GroundArt.cs`, change `SnowRank` to 4 (between rough ground and grass). Start a cold winter and watch the
   snow arrive: what do the edges between snowy and green tiles look like now?

Run `dotnet test` after each change.
