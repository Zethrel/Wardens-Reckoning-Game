# Lesson 64d: after the history

The last part of step 64 finishes a world the game made once its years have run. You chose how it is kept
(12 December 2026, option B): the world at year 0, as before, plus its history as a game save, plus what only the end
of the history can decide.

| New | What it does |
|---|---|
| `src/Maker/AfterHistory.cs` | names the regions, chooses the founding sites and makes their maps, saves the history |
| `content/world/founding.json` | how many founding sites, and how a site's map finds water (the generator's `local_settings.py`) |
| `LocalMap.ToJson` | writes a site map in the generator's file format, so the game reads it as it reads an export's |
| `LocalMaker` streams | a stream across a site map, 1.5 to 3 m wide (`stream_width` in `content/local_maps.json`) |

After `WorldMaker.MakeWithHistory`, a world's folder holds:

```
world.json                 the world at year 0, with the regions and the founding sites added
height.png, water.png ...  the grids, at year 0
history.save.json          the history: the state after the last year, and every year since year 0
local/site-01.json ...     each founding site's map
```

## Regions: found before, named after

`Make` finds the regions (lands, islands, seas, the ocean, mountain ranges, regions of one biome) on the map before the
history, from the peoples living there then: so a land is named by the people who held it at the start. After the
history, `NameRegions` names them with a namer of their own (dice `"region names"`). The namer starts with every name
the world has used (settlements, factions, places), so no region takes a name the history gave something else.

## Founding sites: from the end of the history

A colony is founded after the history, so the sites are chosen from the world as the history left it.
`FoundingSites` asks the history's own migration which land is free (`Migration.FreeSites`: good enough, farmed by no
one, far enough from every settlement and ruin) and keeps the best, each as far from the others as settlements must be,
up to `sites` (24).

Each site is then taken to its map cell and moved to water (`ToWater`), as the generator does:

1. a river or a stream in the cell or one of the 8 around it: that cell;
2. else a fresh lake or the sea a straight step away: the map moves towards it, until its middle is `lake_gap` (70 m)
   or `sea_gap` (90 m) from the edge;
3. else the cell itself.

A cell has a **stream** when its flow (its rain and all its catchment's) reaches `stream_flow` (5). The flow is only
known while the world is being made, so `AfterHistory` marks the stream cells then and passes them to `LocalMaker`.
Sites with fresh water come first.

## Optional parameters with names

`MakeWithHistory` gained a parameter at the end, `Colony.LocalRules? local = null`. A test can skip all the others
it does not need by naming it:

```csharp
WorldMaker.MakeWithHistory(11, 12, 256, "small", 60, Rules, folder, local: Local);
```

`local:` says which parameter the value is for. Without it, C# fills the parameters in order, and `progress` and
`given` come first. Without the local rules, the regions are named and the history is saved, but no sites are made.

## The tests

`MakerAfterHistoryTests` makes a world of 256 cells with 60 years and checks: the regions have names nothing else in
the world has; the sites are free, far enough apart, with fresh water first; each site's map is on disk and a colony
can be founded on it; the saved history plays on exactly as the game it came from; the same seeds give the same names
and sites. `ToWater` is checked on small hand-made grids. `LocalMakerTests` checks a stream.

## Exercise

1. In `content/world/founding.json`, change `"sites": 24` to `5`.
2. In PowerShell, in `D:\Zethrel-Github-Projects\Wardens-Reckoning-game`, run
   `dotnet test --filter MakerAfterHistoryTests`.
3. `The_founding_file_holds_the_generators_first_values` fails (it checks the 24), and the rest pass: the world now
   has at most 5 sites.
4. Put `24` back.
