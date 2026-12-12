# Lesson 63: homelands and settlements

Step 63 ports the generator's peoples, in three parts. This first part (63a) finds where each race comes from, makes
the history's coarser world, and places the settlements:

| New in src/Maker | The generator's | What it gives |
|---|---|---|
| `Races.FindHomelands` | `races.find_homelands` | each race's homelands, by its biomes and places |
| `HistoryWorld.Shrink` | `coarse.shrink_world` | the world region by region, for the history |
| `Settlements.cs` | `settlements.py` | site scores, the settlements, their land and people |
| `Walks.cs` | `grids.steps_out`, `grids.cheapest_owners` | searches spreading from many places at once |

The values are in three new world files: `races.json`, `settlements.json` and `history.json`; `lakes.json` gains
`river_flow` and `min_lake_size`. They are read by the records in `PeopleRules.cs`. Part 63b brings the peoples
themselves (their homes, names and the named places), 63c the factions, their tastes and trade.

## Nullable values: `int?`

A race lives a number of years, but the undead live for ever. In `races.json` that is `"lifespan": null`, and in C#
the record's type is `int?`: an `int` that may also be `null`. Reading it:

```csharp
r["lifespan"]?.GetValue<int>()
```

`?.` only calls `GetValue` when there is something there; otherwise the whole thing is `null`. A sub-race has `"of"`
and no homelands of its own; `Of` is a `string?` for the same reason.

## Scoring the land

Every cell of land gets five scores from 0 to 1: fresh water near, food, a comfortable temperature, flat land, the
coast near. "Near" is counted in steps by a *breadth-first search* (`Grid.StepsOut`): every source cell is 0 steps
away, its eight neighbours 1, theirs 2, and so on. A `Queue` holds the cells waiting: the first in is the first out,
so the search spreads in rings.

The five scores are weighted (`site_weights`: food counts three times, fresh water twice) and averaged. The sum is
added with `Grid.PythonSum` from lesson 62, so the last digit is the generator's.

## Sharing the land: Dijkstra's algorithm

Each settlement takes the land it reaches most cheaply. A step onto a cell costs 1, more for high ground and rivers,
so borders come to rest on ridges and along rivers. `Grid.CheapestOwners` does this with a `PriorityQueue`: a waiting
line that always hands out its cheapest entry first, so every cell is reached first by its cheapest way. Each entry's
priority is a pair, `(Spent, Order)`: when two ways cost the same, the one that joined the line first wins, as in
the generator.

## The history's grid

A map can be 2048 cells across, but the history does not need that detail: towns, borders and marches work as well
on 128 regions per world unit. `HistoryWorld.Factor` says how many map cells make a region (2 for a 256 map, 16 for a
2048 one). `Grid.BlockMean` averages the heights block by block, and the water, climate and biomes are worked out
again on the blocks. The averaging adds each block row by row, as NumPy does, so even this matches to the last digit.

## The tests

`MakerLandTests` (lesson 62) now also checks the homelands, the site scores, the settlements and who holds each cell
on its two worlds. `MakerPeopleTests` checks the history's world: a 256 × 256 map shrunk to 128 regions, and the
settlements on it (`tests/fixtures/make_port_history.py`). All match the generator.

## Exercise

1. Open `content/world/settlements.json` and change `"max_settlements": 30` to `"max_settlements": 20`.
2. In PowerShell, in `D:\Zethrel-Github-Projects\Wardens-Reckoning-game`, run
   `dotnet test --filter "MakerPeopleTests|MakerLandTests"`.
3. Five tests fail. Four compare with the generator, which still places 30 settlements:
   `Every_stage_gives_what_the_generator_gives` (both worlds), `The_settlements_on_the_history_world_are_the_generators`
   and `The_world_files_hold_the_generators_first_values`. The fifth,
   `Each_settlement_holds_land_and_people_and_none_is_too_close_to_another`, expects exactly 30. The others still pass:
   the homelands and the history's world come before the settlements.
4. Put 30 back and run the tests again: all pass.

Which settlements disappear when there are only 20: the best sites or the worst? (Look at the order `ChooseSites`
takes them in.)
