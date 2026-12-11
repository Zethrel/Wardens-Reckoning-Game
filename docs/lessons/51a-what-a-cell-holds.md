# Lesson 51a: what a cell holds, and roads

Library Review 62 gave the world map two things built in this step (the rest of its step 51, mud banks and what site
maps show, is step 51b):

- **F5:** picking a cell for an expedition now says what it holds: a canyon, a river, a beach, a road, a volcano, a
  settlement the colony knows. In the hidden world only once the colony has **seen** the cell. Ore is never told.
- **F9:** along a road the colony has seen, a party goes **1.25 times faster** (`expedition_road` in
  `content/colony.json`), and the way is found along roads.

## Cells seen (`WorldKnowledge.Seen`)

The world map is a grid of cells, `size` wide. A cell (x, y) can be kept as one number, `y * size + x`, the way a
grid is laid out row after row in memory; `% size` and `/ size` turn it back into x and y. The colony keeps the cells
seen in a `SortedSet<int>`: when a party reaches a cell (`Travel.Sight`), every cell within its sight is added.
`Work.Seen(x, y)` answers for one cell: always yes with the whole world shown, yes within sight of the colony itself,
and otherwise whether it is in the set. The save keeps the set (version 44).

## What a cell holds (`src/Colony/WorldCells.cs`)

The export has a picture for each kind of thing, one value per cell: `landforms` (1 canyon, 2 gorge, ...), `coasts`
(1 beach, 2 cliff, ...), `water` (2 lake, 3 river) and `lakes`. The words for each value are in a small array, so
`Landforms[1]` is "a canyon". `CellHolds` collects the words for the cell, then joins them:

```csharp
string said = things.Count == 1 ? things[0] : string.Join(", ", things.Take(things.Count - 1)) + " and " + things[^1];
```

`things[^1]` is the last item, like Python's `things[-1]`.

## Roads (`Travel.Slowness`)

The export's routes list the cells each road crosses; `Roads` marks them once per world. Going into a road cell the
colony has seen, the share of the pace is multiplied by 1.25.

The way-finding (A*, `FindWay`) guesses how long the rest of the way takes, to search the likely cells first. The
guess must never be longer than the real time, or it may miss the quickest way. With roads, the fastest pace is 1.25
times open land, so the guess now divides by that:

```csharp
/ (content.ExpeditionKmPerDay * content.ExpeditionRoad);
```

## Exercise

1. In `content/colony.json`, change `"expedition_road": 1.25` to `2`.
2. Run the tests: `dotnet test`. One fails: `Along_a_road_it_has_seen_a_party_goes_a_quarter_faster` checks the
   first value. Read its message.
3. Build and run the game, and pick a cell along a road for an expedition: the days there and back drop once the road
   has been seen. Put it back to `1.25`.
