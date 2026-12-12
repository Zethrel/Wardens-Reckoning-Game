# Lesson 62: the rest of the land

Step 62 finishes the land of the world maker: what dry land looks like, which lakes are salt, the deltas, the
biomes, the landforms, the coasts, and where the mines and caves are. Each is a port of one part of the generator:

| New in src/Maker | The generator's | What it gives |
|---|---|---|
| `Landforms.ShapeDryLands` | `landforms.shape_dry_lands` | mesas terraced into dry uplands, gullies cut into badlands |
| `Water.BalanceLakes` | `water.balance_lakes` | each lake fresh, salt or mineral; dried beds and salt flats |
| `Deltas.cs` | `deltas.py` | new land at big river mouths, crossed by channels |
| `Climate.BiomeMap` | `climate.biome_map` | each land cell's biome |
| `Landforms.Find` | `landforms.find_landforms` | canyons, gorges, inland cliffs, mesas, badlands |
| `Coasts.cs` | `coasts.py` | beaches, cliffs, tidal flats, reefs, bays, capes, harbours, atolls |
| `Geology.cs` | `geology.py` | mines of fourteen resources, and cave entrances |

Their values are in four new world files: `landforms.json`, `coasts.json`, `biomes.json` and `geology.json`, read
by the records in `LandRules.cs`.

## Lists inside a world file

`biomes.json` and `geology.json` hold lists, not just numbers:

```json
{"name": "bog", "temperature": [-5, 6], "rainfall": [600, 100000], "wet": true, "colour": [105, 95, 75]}
```

`BiomeRules.Read` turns each into a `Biome` record. A biome's height range is optional, so its type is
`(double Low, double High)?`: the `?` means it may be `null`. Reading a biome, the code checks it like this:

```csharp
if (biome.Height is var (low, high) && !(low <= metres[r, c] && metres[r, c] < high))
    continue;
```

`is var (low, high)` only matches when there is a value, and takes it apart into two variables at the same time.

The order of the list matters: a cell gets the *first* biome that fits it. That is why `monsoon_forest`, which fits
any temperature and any rain, is last: it takes whatever no other biome took.

## How a lake turns salt

`BalanceLakes` visits the lakes from the highest to the lowest. For each, it compares two numbers: what reaches the
lake (the flow where it spills out) and what the sun takes from its whole surface. If enough comes in, the lake stays
full and fresh. If not, the lake sinks: its lowest cells keep their water as far as what comes in can pay for, the
rest of its bed dries, and the lower half of that becomes a salt flat. The river below it then loses all the water
the lake used to send.

## Adding up the way the generator does

Adding decimals on a computer rounds a little at every step, so the order of the sums changes the last digit:

```csharp
0.1 + 0.1 + 0.1 + 0.1 + 0.1 + 0.1 + 0.1 + 0.1 + 0.1 + 0.1   // 0.9999999999999999
```

The generator adds with NumPy's `sum()` (in pairs of blocks) or Python's own `sum()` (one after another, but keeping a
running correction for what was rounded off). When the lake compares its two sums, a last digit could make it fresh in
one program and salt in the other. So `Grid.PairwiseSum` and `Grid.PythonSum` add exactly as those two do. The test
`Sums_are_added_as_the_generator_adds_them` shows the difference with the ten tenths above.

## Areas and flood fills

Bays, capes, mesas and lakes are *areas*: cells of the same kind touching each other. `Grid.Areas` finds them with a
flood fill: start at a cell, put its neighbours of the same kind on a pile (a `Stack`), take the top one off, put its
neighbours on, and so on. It keeps the generator's order exactly, because a bay's marked cell is "the first cell
furthest inside it", and "first" depends on the order the cells were found in.

## The tests

`tests/MakerLandTests.cs` checks two small worlds the generator saved (`tests/fixtures/make_port_land.py`):
`port/land` (seed 19, 160 × 160, with mesas, canyons, a delta and an atoll) and `port/land-lakes` (seed 5, 128 ×
128, with salt and mineral lakes). `MakerLandCheck.cs` runs every stage on the generator's input for that stage and
compares the result: every height, lake, delta channel, biome, landform, coast, bay, harbour, mine and cave. All match.
A second test makes sure the two worlds really hold each kind of thing, since a check that finds no mesa to compare
proves nothing about mesas.

## Exercise

1. Open `content/world/coasts.json` and change `"reef_warmth": 21` to `"reef_warmth": 15`, so reefs grow in cooler
   sea.
2. In PowerShell, in `D:\Zethrel-Github-Projects\Wardens-Reckoning-game`, run
   `dotnet test --filter MakerLandTests`.
3. Both worlds of `Every_stage_gives_what_the_generator_gives` now fail, and the message lists what changed: cells
   that are reef (4) where the generator has none (0), and more atolls (seamounts in cooler sea now count). Every stage
   before the coasts still matches.
4. Put 21 back and run the tests again: all pass.

Then look at `biomes.json`: what would happen to the meadows if you moved `prairie` below `meadow` in the list?
