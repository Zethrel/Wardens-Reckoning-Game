# The game's world maker, measured

Library Review 65 K3 (option B): the port keeps the generator's *behaviour*, not its numbers, so the two are compared
by measures. The generator's are in its `docs/port-reference.md` (seven seeds, small worlds, 256 cells, 300 years, each
seed used for the map and the history). These are the game's, as of step 64b (12 December 2026), measured in the cloud
with `WorldMaker.Make`, `WorldFile.Write` and 300 years of the game's history (`Sim.YearCore`):

| Seed | Land | Settlements alive (of founded) | People alive | Factions alive | Towns alive at 50 / 100 / 150 / 200 / 250 / 300 years | Make | Write | 300 years |
|---|---|---|---|---|---|---|---|---|
| 7 | 0.360 | 0 of 109 | 0 | 0 | 81, 93, 97, 0, 0, 0 | 1.7 s | 0.5 s | 6.8 s |
| 11 | 0.332 | 87 of 89 | 112056 | 19 | 75, 77, 78, 78, 82, 87 | 1.1 s | 0.4 s | 5.2 s |
| 23 | 0.330 | 108 of 116 | 117462 | 17 | 78, 88, 101, 109, 106, 108 | 1.1 s | 0.3 s | 7.2 s |
| 42 | 0.330 | 66 of 70 | 98893 | 9 | 67, 64, 64, 64, 64, 66 | 1.3 s | 0.3 s | 5.7 s |
| 5 | 0.364 | 92 of 111 | 126493 | 19 | 83, 92, 94, 96, 91, 92 | 1.7 s | 0.4 s | 9.8 s |
| 99 | 0.327 | 80 of 100 | 108411 | 17 | 74, 74, 73, 75, 81, 80 | 1.3 s | 0.3 s | 7.7 s |
| 123 | 0.327 | 81 of 97 | 116040 | 20 | 78, 87, 91, 90, 87, 81 | 1.2 s | 0.2 s | 8.4 s |

Land counts every cell that is not sea (lakes too), so it runs a little above the generator's share of land and river
cells. The same seed gives another world than the generator's (the game's dice make other plates), so the rows are
compared as a whole, not seed by seed.

## What it shows

- **Land:** 0.33 to 0.36 of the map, near the generator's 0.30 to 0.35.
- **Settlements:** 66 to 108 alive after 300 years where a world lives, in the generator's 50 to 120.
- **Factions:** 9 to 20 alive, a little above the generator's 4 to 16.
- **A world that dies out:** seed 7 empties between years 150 and 200, as the generator's seeds 99 and 123 do. K12
  (newcomers to an emptying world, and a floor as the last safety net) comes with step 64c.
- **Time:** a whole small world at 256 cells, with 300 years of history, takes 8 to 12 seconds in the cloud, well inside
  Review 65 K8's minute. On the maintainer's PC: not measured yet.
