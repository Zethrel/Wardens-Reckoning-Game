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
  (newcomers to an emptying world, and a floor as the last safety net) comes with step 64c: see below.
- **Time:** a whole small world at 256 cells, with 300 years of history, takes 8 to 12 seconds in the cloud, well inside
  Review 65 K8's minute. On the maintainer's PC: not measured yet.

## Step 64c: no world dies out

With K12 (`src/Sim/EmptyWorld.cs`, first values in `content/world/empty_world.json`), measured the same way on 12
December 2026. "Fewest" is the fewest people alive at the end of any year; "Bands" the newcomers that came, "Held on"
the years the floor gave losses back:

| Seed | Settlements alive (of founded) | People alive | Factions alive | Towns alive at 50 / 100 / 150 / 200 / 250 / 300 years | Fewest | Bands | Held on | 300 years |
|---|---|---|---|---|---|---|---|---|
| 7 | 29 of 109 | 21152 | 13 | 81, 93, 97, 8, 22, 29 | 1117 (year 194) | 10 | 0 | 18.9 s |
| 11 | 87 of 89 | 112055 | 19 | 75, 77, 78, 78, 82, 87 | 111837 | 0 | 0 | 5.6 s |
| 23 | 108 of 116 | 117467 | 17 | 78, 88, 101, 109, 106, 108 | 113711 | 0 | 0 | 6.1 s |
| 42 | 66 of 70 | 98890 | 9 | 67, 64, 64, 64, 64, 66 | 87357 | 0 | 0 | 5.7 s |
| 5 | 92 of 111 | 126493 | 19 | 83, 92, 94, 96, 91, 92 | 126493 | 0 | 0 | 7.6 s |
| 99 | 80 of 100 | 108409 | 17 | 74, 74, 73, 75, 81, 80 | 82799 | 0 | 0 | 6.0 s |
| 123 | 81 of 97 | 116040 | 20 | 78, 87, 91, 90, 87, 81 | 115952 | 0 | 0 | 6.7 s |

(People alive here count every standing town's people. A few differ by a handful from the 64b table above; the 64b
code, measured this way, gives the same count as here for seed 11, so the difference is in how 64b's table was
counted, not in the worlds.) The six worlds that lived are unchanged: none falls below a quarter of its people at the start,
so no band comes and the floor never acts. Seed 7 falls to 1,117 people in year 194, just above the floor; ten bands
come from year 186 on, and after 300 years it holds 29 settlements and 13 factions again.

### Across sizes

The seven seeds at 128, 256 and 512 cells (each seed for map and history, "small", 300 years; 12 December 2026, cloud).
"Bands' factions alive" counts the newcomers' factions still holding people at year 300. "Below the line" is the years
the world held fewer than a quarter of its starting people. "Spared years" counts the years in which some standing town
met the rule for ruin, so the floor kept it.

| Size | Seed | People at start | People alive | Settlements alive (of founded) | Factions alive | Bands' factions alive | Fewest (year) | Below the line | Bands | Held on | Spared years | Time |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| 128 | 7 | 111748 | 46409 | 39 of 66 | 9 | 0 | 41271 (y222) | 0 | 0 | 0 | 0 | 16 s |
| 128 | 11 | 130494 | 89376 | 73 of 75 | 10 | 0 | 68886 (y102) | 0 | 0 | 0 | 0 | 8 s |
| 128 | 23 | 157594 | 83888 | 70 of 86 | 17 | 0 | 82694 (y287) | 0 | 0 | 0 | 0 | 8 s |
| 128 | 42 | 199811 | 93404 | 95 of 105 | 21 | 0 | 84872 (y176) | 0 | 0 | 0 | 0 | 13 s |
| 128 | 5 | 159991 | 93068 | 76 of 92 | 15 | 0 | 90204 (y287) | 0 | 0 | 0 | 0 | 8 s |
| 128 | 99 | 153965 | 91591 | 78 of 91 | 24 | 0 | 88733 (y247) | 0 | 0 | 0 | 0 | 9 s |
| 128 | 123 | 145439 | 138157 | 104 of 110 | 21 | 0 | 132437 (y260) | 0 | 0 | 0 | 0 | 9 s |
| 256 | 7 | 147491 | 21152 | 29 of 109 | 13 | 9 | 1117 (y194) | 116 | 10 | 0 | 1 | 20 s |
| 256 | 11 | 126934 | 112055 | 87 of 89 | 19 | 0 | 111837 (y89) | 0 | 0 | 0 | 0 | 8 s |
| 256 | 23 | 131786 | 117467 | 108 of 116 | 17 | 0 | 113711 (y77) | 0 | 0 | 0 | 0 | 9 s |
| 256 | 42 | 171245 | 98890 | 66 of 70 | 9 | 0 | 87357 (y162) | 0 | 0 | 0 | 0 | 7 s |
| 256 | 5 | 165452 | 126493 | 92 of 111 | 19 | 0 | 126493 (y300) | 0 | 0 | 0 | 0 | 11 s |
| 256 | 99 | 133752 | 108409 | 80 of 100 | 17 | 0 | 82799 (y154) | 0 | 0 | 0 | 0 | 9 s |
| 256 | 123 | 145629 | 116040 | 81 of 97 | 20 | 0 | 115952 (y296) | 0 | 0 | 0 | 0 | 9 s |
| 512 | 7 | 132073 | 73745 | 83 of 97 | 20 | 0 | 51426 (y212) | 0 | 0 | 0 | 0 | 24 s |
| 512 | 11 | 122401 | 24133 | 32 of 48 | 16 | 8 | 1000 (y3) | 295 | 16 | 12 | 8 | 7 s |
| 512 | 23 | 148238 | 160479 | 78 of 81 | 9 | 0 | 142995 (y69) | 0 | 0 | 0 | 0 | 10 s |
| 512 | 42 | 174194 | 158640 | 89 of 92 | 18 | 0 | 128444 (y106) | 0 | 0 | 0 | 0 | 11 s |
| 512 | 5 | 155177 | 143069 | 96 of 106 | 19 | 0 | 108166 (y123) | 0 | 0 | 0 | 0 | 13 s |
| 512 | 99 | 138108 | 130128 | 83 of 96 | 18 | 0 | 102833 (y124) | 0 | 0 | 0 | 0 | 10 s |
| 512 | 123 | 145986 | 115125 | 90 of 100 | 19 | 0 | 114491 (y287) | 0 | 0 | 0 | 0 | 8 s |

Two of the 21 worlds emptied, and both times the cause was the same: **the great dying** (happenings.json
`the_great_dying`: reach "world", 99.5% of the people die, chance 0.0003 a year before the era's temper, so roughly one
world in eleven over 300 years). Seed 7 at 256 was struck in year 185 (136,386 people to 3,085); its towns, now a dozen
people each, fell into ruin together nine years later, after ten years below the ruin size (`ruin_years`). Seed 11 at
512 was struck in year 3 and was held at the floor (1,000 people) for its first years, then filled by 16 bands. In the
other 19, the world never came near the line, so neither part acted.

## Step 64d: founding sites and regions

The seven seeds at 256 cells, 300 years, finished by `AfterHistory` (12 December 2026, cloud). "Water" is what each
site's map was moved to (`ToWater`); "Folder" the whole world folder, the history save and site maps included:

| Seed | Founding sites | With fresh water | Water | Regions named | Folder |
|---|---|---|---|---|---|
| 7 | 24 | 10 | stream 10, sea 3, none 11 | 14 | 11.9 MB |
| 11 | 10 | 3 | stream 3, sea 1, none 6 | 12 | 8.6 MB |
| 23 | 4 | 1 | stream 1, sea 3 | 14 | 8.5 MB |
| 42 | 24 | 10 | stream 10, sea 4, none 10 | 12 | 12.2 MB |
| 5 | 24 | 8 | stream 8, sea 9, none 7 | 22 | 11.4 MB |
| 99 | 24 | 9 | stream 9, sea 2, none 13 | 12 | 13.0 MB |
| 123 | 17 | 5 | stream 5, sea 5, none 7 | 11 | 10.1 MB |

The generator's (its docs/port-reference.md): 10 to 24 sites, 0 to 7 with fresh water. The game's are 4 to 24, 1 to
10 with fresh water: fewer sites on one world (seed 23), and more by fresh water, every one of them by a stream (why
the game's worlds give more stream sites is not measured yet). No site of the seven lies by a river or a lake.
