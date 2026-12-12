# Lesson 64b: the first years

The second part of step 64 runs a made world's history, and puts what the history made back on a finer map:

| New | What it does |
|---|---|
| `WorldMaker.MakeWithHistory` | makes a world, writes it at year 0, reads it back, sets up year 0, and runs its years |
| `src/Maker/FineView.cs` | puts the history's world (towns, mines, places, routes, borders) on the map's cells |
| `docs/port-measures.md` | the game's worlds measured, beside the generator's |

## Two grids

A map can be drawn finely (256 cells across, or 2048), but the history runs on 128 regions per world unit (lesson 63).
When the map is finer, every region covers a block of map cells, and what the history made must be put back on the
map. `FineView` does it the generator's way:

- a **town** stands on the best site (the map's own site score) among its region's cells, not one another town took;
- a **mine** on the land nearest its region's middle; a **river's name** at the river mouth nearest it; a **lake's** on
  the lake; a **peak's** on its region's highest cell;
- a **route** runs through the middles of its regions, its corners rounded (each straight piece is cut a quarter from
  each end), drawn as lines of cells;
- **borders**: each map cell looks up the region at its own place moved a little by smooth noise, so the edge between
  two holders wanders instead of following the blocks.

## Callbacks: `Action<int>`

`MakeWithHistory` takes `Action<int>? progress = null`. An `Action<int>` is a method that takes an `int` and returns
nothing, passed as a value. After each year the maker calls it with the year's number:

```csharp
progress?.Invoke(year);
```

`?.` calls it only when one was given. The test passes `told.Add`, a list's own Add method, and checks the list holds
1 to 25 afterwards. Step 65's "New world" screen will pass a method that moves its progress bar.

## The tests

`MakerFineTests` makes the same world as the generator at 256 × 256 (given its land and dice) and checks every town,
mine, place and route stands on the generator's cells, and that both grids of who holds and farms each cell match it
cell for cell, bent borders and all (`tests/fixtures/port/start-256`). `MakerHistoryTests` makes whole worlds with
their history: each year is told, the same two seeds give the same world and the same years, another history seed
gives the same land but another history, and a world of 256 cells lands near the generator's measures after 300 years.

## Exercise

1. In `src/Maker/FineView.cs`, find `public const double Bend = 0.6`. Change it to `0.0`: borders no longer bend.
2. In PowerShell, in `D:\Zethrel-Github-Projects\Wardens-Reckoning-game`, run `dotnet test --filter MakerFineTests`.
3. `Who_holds_and_farms_each_cell_has_the_generators_bent_borders` fails for both grids and says how many cells
   differ: those near a border. The towns, mines, places and routes still match: they do not bend.
4. Put `0.6` back.
