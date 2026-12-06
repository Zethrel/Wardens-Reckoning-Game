# Lesson 44b2: on the world map

Step 44b2 takes a party from the edge of the colony's map across the world map (library Review 60, E2, E3, E6, E7).
The code is in `src/Colony/Travel.cs`.

## Finding the way: A*

When an expedition is planned, `FindWay` works out its way over the world map's cells. It's the **A\*** search, the
same idea as the colonists' paths on the colony map but over cells:

- Each cell has a **cost**: the days it takes to get there from the start, the best found so far.
- A **priority queue** hands out the cell to look at next: the one with the smallest cost *plus a guess* of the days
  still to go (`Guess`: the straight line, as if it were all open land). Looking at the most promising cell first is
  what makes A\* quick.
- From each cell it tries the eight around it. A step's days (`StepDays`) are its kilometres over the day's pace,
  slowed by the land it goes into (`Slowness`: the biome, a river, climbing).
- When the cell it heads for comes out of the queue, `came` (where each cell was reached from) is followed back to
  the start, and that's the way.

The sea and lakes can't be crossed (`Land`), and cells next to a threat awake this year are left out (`NearThreat`),
so the way goes round them.

```csharp
todo.Enqueue(n, (through + Guess(x + dx, y + dy), n));
```

The queue's priority is a pair: the estimate, then the cell's number. When two cells tie, the lower number comes
first, so the same world always gives the same way.

## A minute on the road: `Travel`

On every whole minute (from `Minute` in `Work.cs`), each party on the world map:

1. **Camps or walks.** By daylight only, it camps outside the hours in `expedition_daylight`. Otherwise it walks until
   the most tired is urgently tired, and camps until everyone is rested.
2. **Lives.** Each member's needs grow as at home (`Grow`), and whoever wants food or water takes a unit from a pack
   (`Fed`, `Take`): their own first, then the others'. A river or fresh lake on their cell saves their water.
3. **Goes on.** `Along` grows by the pace for one minute, times `Slowness`. When it reaches the step's length, the
   party moves to the next cell, and `Sight` looks around.

## What they see

`Sight` checks the settlements and threats within `expedition_sight_cells`. A settlement standing this year is added
to `colony.Knowledge.Towns`, and whoever holds it to `Knowledge.Factions`: that's how a hidden world starts to show
on the map. Each find is news on the bar ("Expedition 1 found Omyze.").

## Turning home

Called back on the world map, `TurnHome` takes the cells already walked, reverses them, and makes that the new way.
At the colony's cell, `ComeIn` puts them back on the colony's map at the edge they left by, and they walk to the
meeting place as before.

## Picking a cell you can see (step 44b2b)

One world cell is only two or three pixels at the default zoom, so picking a destination was guesswork. Now, while
picking, the map tells you about the cell under the mouse:

- `MapView` raises `CellHovered` whenever the mouse moves onto **another** cell (not on every tiny move), and draws
  `Hover` (a brass outline, as big as the colony's marks when zoomed out) and `Preview` (the way, faint).
- `ColonyScreen.DescribeCell` works out what the cell means: "(66, 141): to the east, about 7 days there and back",
  your colony, or "no way by land", and the way itself.

Working out a way across a big island takes a few dozen milliseconds, but asking for a cell on another island would
search all the land the party *can* reach before giving up: about a third of a second, a stutter on every move. So
`Islands` marks once, for the whole world, which stretch of land each cell belongs to (a flood fill, like the colony's
areas in lesson 22). Two cells on different stretches have no way, and `FindWay` says so at once.

## Exercise

1. In `content/colony.json`, set every forest in `expedition_slower` to `0.3`. Plan an expedition through a forest:
   how many days does the panel say now, and does the way on the world map go round the forest? Put it back.
   (Changing `expedition_daylight` would not change the days: the pace is 25 km a *day*, spread over the daylight
   hours, so a shorter day walks faster.)
2. In `FindWay`, remove `&& ((x, y) == to || !NearThreat(x, y))`. Find a threat on the world map near your colony and
   plan a way past it. What changes?
