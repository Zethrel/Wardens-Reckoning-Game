# Lesson 64a: the world at year 0

Steps 60 to 63 made every part of a world. This step puts them together and hands the world to the game's history:

| New | What it does |
|---|---|
| `src/Maker/WorldMaker.cs` | `WorldMaker.Make`: every stage, in the generator's order, from the plates to the routes |
| `src/Maker/WorldFile.cs` | writes the made world as the generator's export does: world.json and the grids as PNG pictures |
| `src/Maker/Attunement.cs` | attunement's patches at the start |
| `src/Sim/HistoryStart.cs` | year 0: rulers, governments, beliefs, the first threats, learned paths, food, natures |
| `src/World/Grid.cs` | `Grid.Write`: a grey PNG picture of whole numbers |
| `content/world/*.json` | the history's settings as world files: leaders, war, trade, threats and the rest |

## Why the export's format

The game already reads exported worlds: `ExportedWorld.Read` reads world.json and the grids, and Sim's `Game` goes on
from its `"continue"`. So the maker writes exactly that format, at year 0, and the game reads it the way it reads any
export. Nothing in the map, the colony or the years after had to change. Library Review 65 K4 asks for this too: a made
world is kept in the same format.

## Writing JSON

world.json is built as a tree of `JsonObject` (a `{...}` with named values) and `JsonArray` (a `[...]` list):

```csharp
["mines"] = new JsonArray(powers.Deposits.Select(d => (JsonNode?)new JsonObject
{
    ["x"] = d.X, ["y"] = d.Y, ["metal"] = N(d.Metal), ...
}).ToArray()),
```

`Select` turns each deposit into a `JsonObject`; `N` rounds a decimal to 6 places as the generator's export does. A
grid of decimals the history needs exactly (the site scores, for instance) is written as base64: its 8-byte numbers as
text (`WorldFile.Exact`).

## Rounding like Python

Python's `round(x, 6)` rounds the number's *exact* value (a `double` is a sum of powers of two, so 0.1 is really
0.1000000000000000055...). C#'s `Math.Round(x, 6)` multiplies by a million first, which can round the other way in rare
cases. `WorldFile.Round6` works with the exact value as a `BigInteger` (a whole number of any size), so the two always
agree.

## Year 0 in the game

`HistoryStart.Begin` does what the generator's history does before its first year, using the game's own history code:
`Rulers.NewRuler` crowns each faction's first ruler, `Threats.Rise` raises the threats there at the start, and so on.
The dice are the game's own (library Review 65 K3), so the rulers have other names and ages than the generator's.

## The tests

`tests/MakerStartTests.cs` compares the made world with the generator's own export of the same world with its history
stopped before year 1 (`tests/fixtures/make_port_start.py`). The generator's dice are given to the maker: the land as
its plates shaped it, the first factions and the deposits' sizes. Then every part that does not roll dice is compared:
the settlements, factions, routes, mines, coasts, places, races, the history's settings, the towns, the borders, the
migration grids, the marks; and after year 0, every faction's government, values, prejudices, belief, nature and learned
paths, and every town's food. The rulers and threats are checked by their rules. Last, the made world runs 30 years
in the game.

## Not yet

- A map finer than the history's grid gets its borders and farms block by block for now; 64b draws them as the
  generator does, bent by noise.
- The regions' names, the labels and the founding sites (with their site maps) come with 64d.
- `terrain.png` and the settlement pictures are not written: the game draws its own map (step 59c).

## Exercise

1. Open `content/world/leaders.json` and find `"starting_governments"`. The Hearthfall Commons start under
   `"balanced heritage"`. Change it to `"feudal bloodline"`.
2. In PowerShell, in `D:\Zethrel-Github-Projects\Wardens-Reckoning-game`, run `dotnet test --filter MakerStartTests`.
3. `Year_0_gives_every_faction_the_generators_government_values_prejudices_belief_and_nature` fails: their government
   is no longer the generator's. `The_continuation_is_the_generators(key: "settings")` fails too: the settings written
   into the world are no longer the generator's. Everything else passes: the government only matters once the
   history begins.
4. Put `"balanced heritage"` back.

What would a feudal bloodline change in the first ruler? (Look at `GOVERNMENTS` in the same file: "succession".)
