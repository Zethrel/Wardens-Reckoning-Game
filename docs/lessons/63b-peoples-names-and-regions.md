# Lesson 63b: peoples, names and regions

The second part of step 63 gives the world's peoples their land and their names:

| New in src/Maker | The generator's | What it gives |
|---|---|---|
| `Peoples.Build` | `peoples.build_peoples` | each first faction's home, the land it holds, the named rivers, lakes and peak |
| `Namer` (in `Peoples.cs`) | `peoples.Namer` | names in each people's style, never the same twice |
| `Regions.Find`, `Regions.Name` | `regions.py` | lands, islands, seas, the ocean, mountain ranges and regions of one biome, and who names them |
| `Grid.CheapestFrom` (in `Walks.cs`) | `grids.cheapest_from` | Dijkstra's algorithm, keeping which start reached each cell |

The values are in two new world files: `cultures.json` (each people's syllables, endings and the homeland it
prefers) and `regions.json` (which areas get names, and how large they must be).

## Where the dice differ

Library Review 65 decided the port keeps the generator's *behaviour*, not its numbers: the game rolls its own dice
(lesson 60). Two things in this part roll dice: which factions start the history, and the names. So the tests do two
different things:

- **What does not roll dice** is compared with the generator exactly. The test gives the port the generator's own
  first factions (kept in the fixture's `meta.json` as `"starters"`), and the port must then put each one in the same
  home, give every cell of land to the same faction, name the same rivers, lakes and peak, and find the same regions,
  each named by the same people. It does, on eight worlds.
- **What rolls dice** is checked by its rules: a name is made of the people's syllables, never the same syllable twice
  in a row, gets an ending only for kinds of place that have them, is never given twice, and the same seed always gives
  the same names.

## How a name is made

`Namer.MakeName` rolls how many syllables (between the culture's `length` values), picks each one, perhaps adds an
ending, and tidies it:

```csharp
var options = culture.Syllables.Where(s => chosen.Count == 0 || s != chosen[^1]).ToList();
chosen.Add(dice.Choice(options.Count > 0 ? options : culture.Syllables.ToList()));
```

`Where` keeps the syllables that pass the test: every one if nothing is chosen yet, otherwise every one that is not
the last chosen (`chosen[^1]` is "the first from the end"). `Namer.Name` keeps every name given in a `HashSet`, a
collection that can answer "is this in it?" at once, and tries up to 50 times for a new one before numbering it
("Kato 2").

## Who names a region

A region is named by the people whose land covers most of it. An island nobody lives on, a sea or the ocean is named by
the people whose land is nearest: `Regions.NearestPeople` grows every people's land out over land and sea, a step at a
time, all together, and each cell goes to whoever reaches it first. Sailors name what they see.

## A last digit that cannot match

On one test world the size of a named river (its flow) differed from the generator's in the 17th digit. The flow comes
from the rain that runs off, `rain × e^(-evaporation / rain)`, and NumPy works out e^x with its own fast routine,
which can differ from C#'s `Math.Exp` (and from NumPy on another kind of processor) in the last digit. So the test
compares those sizes to 12 digits. Everything decided by comparing numbers (which river is largest, which cell is
whose) still matches exactly.

## Exercise

1. Open `content/world/cultures.json`. The first culture is the humans': `"ending_chance": 0.4`. Change it to `1.0`,
   so every human name that can have an ending gets one.
2. In PowerShell, in `D:\Zethrel-Github-Projects\Wardens-Reckoning-game`, run
   `dotnet test --filter "MakerPeopleTests|MakerLandTests"`.
3. They all pass: names are not compared with the generator, and nothing else depends on how a name is spelled.
   (`The_cultures_and_regions_files_hold_the_generators_first_values` does not look at the ending chance.)
4. Put `0.4` back.

Which test would notice if you gave the humans only one syllable (`"syllables": ["ka"]`)? Try it, then put the
syllables back.
