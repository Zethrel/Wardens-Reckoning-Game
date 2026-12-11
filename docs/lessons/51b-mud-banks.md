# Lesson 51b: mud banks

Library Review 62 F6: fresh water (a river, a brook, a fresh lake) has a bank of **mud** along it, two to four tiles
wide; the sea has sand and no mud. The generator's local maps (`north/local.py`) and the game's own
(`src/Colony/LocalMaker.cs`) make the same banks, tile for tile.

## How wide the bank is

The width wanders along the water, so the bank is not a ruled line. A smooth noise, the same kind the rough ground
uses, gives each tile a number from 0 to 1, and the width there is

```csharp
low + widths[i / n, i % n] * (high - low)
```

with `low` 2 and `high` 4 from `content/local_maps.json` (`"mud_bank": [2, 4]`). `mud_bank_scale` (12) is how many
tiles one bump of the noise spans: smaller makes the bank's edge more ragged.

`widths[i / n, i % n]`: the map's tiles are kept in one long array, row after row, so tile number `i` is in row
`i / n` and column `i % n` (`/` between two `int`s in C# drops the remainder, like Python's `//`).

## Growing out from the water

```csharp
var reached = (bool[])fresh.Clone();
for (int step = 1; step <= (int)Math.Ceiling(high); step++)
{
    reached = Near(reached, n, 1);
    for (int i = 0; i < n * n; i++)
        if (reached[i] && !wet[i] && !beach[i] && step <= low + widths[i / n, i % n] * (high - low))
            surface[i] = "mud";
}
```

`reached` starts as the fresh water itself. Each turn of the loop grows it one tile across every side (`Near`), so
after `step` turns it holds every tile at most `step` steps from the water. A dry tile reached at step 3 becomes mud
if the width there is at least 3. `(bool[])fresh.Clone()` makes a copy, so growing `reached` leaves `fresh` alone.

The noise is seeded with `seedHere + 3`, the generator's own number, so both make the same banks: the test world's
lake shores came out identical, 632 to 684 mud tiles a map. (River maps differ between the two anyway, because the
game rolls its own dice for the river's width and side.)

## Exercise

1. In `content/local_maps.json`, change `"mud_bank": [2, 4]` to `[6, 10]`.
2. Run the tests: `dotnet test`. `Fresh_water_has_banks_of_mud_two_to_four_tiles_wide_and_the_sea_none` fails,
   because mud now lies more than four steps from the water.
3. Run the game and found a colony by a river: the mud is wide. Put it back to `[2, 4]`.
