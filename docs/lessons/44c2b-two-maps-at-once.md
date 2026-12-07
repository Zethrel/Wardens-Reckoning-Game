# Lesson 44c2b: two maps at once

Until now a party that reached where it headed looked about and turned home. From this step it moves onto the
site's own map (the one step 44c1 taught the game to make) and lives there, while the colony goes on at home: two
maps at once (library Review 60, E5 and E11). The maps button on the bar switches between them.

## A visit is a colony of its own (`src/Colony/Visits.cs`)

The simplest way to have a second map that works like the first is to make a second `Colony`. Everything a colony
does (needs, eating, sleeping, walking round trees, commands) then works on the site with no new code. When a party
arrives, `Work.Visit` makes one:

```csharp
var site = new Colony(unchecked(colony.Seed * 1_000_003L + expedition.Id.Value), colony.Now, content, colony.Ids);
```

- its own seed, so its own dice (`unchecked` lets the multiplication wrap round instead of stopping the game if it
  is too big for a `long`, as Python's numbers never do);
- the same time, `colony.Now`;
- the same content;
- and **the same identifier counters**, `colony.Ids`. That is the important one: a colonist, their arms and every
  operation keep one number wherever they are, and no number is ever given out twice, on either map.

The colony at home keeps its visits by expedition number (`Colony.Visits`) and runs them with itself, one second at a
time (`Colony.Run`):

```csharp
foreach (var visit in visits.Values.ToList())
    visit.Run(1);
Work?.Tick();
```

The visits run their second *before* home's work. A party arriving makes its visit during home's work; had the visits
run after, the new one would run a second ahead of home at once.

## Moving, not copying

A colonist is not copied onto the site: the very same `Worker` object leaves home's list of colonists away and joins
the site's work (`Work.Join`), and leaves it again (`Work.Detach`). Their arms go with them: `Stocks.Hand` takes the
inventory out of one colony's stocks and `Stocks.Take` puts it into the other's. Each colony's ledger writes it down,
the new change **Left** on the one side and **Arrived** on the other, so in each colony the goods still add up
(`Accounted` equals `Total`; a save is refused if they don't).

## Leaving

`WhyHome` now also asks at the site: once the days are used up, or the food or water is down to the way home, the
party leaves by itself (`TurnHome` calls `Leave` first). Called back, it leaves at once. What it put down on the site
stays behind; the visit is gone, and the same site is made again, the same, the next time.

## One save holding two

A colony save now has `"visits"`: each a whole colony save of its own, inside (`ColonySave.Write` calls itself for
each visit). Reading, `Build` reads each visit with home's counters (`shared`), and the checks know that a party at
its site is neither at home nor away. Save version 39: older saves are refused, as always before release 1.0.

## The world map

- From the colony, it opens close over the colony, 11 screen pixels a cell (`MapCamera.Start`). The wheel zooms out.
- **Hide panel** (or L) folds away the panel on the right for more map; it stays folded until shown again.
- Picking a cell, the cell under the mouse is outlined on its own edges, as well as the brackets.

## Exercise

1. In `src/UI/MapScreen.cs`, find `11f` in the line with `Start =` and change it to `20f`.
2. Build and run (`dotnet build`, then the game), found a colony and press M: the map opens closer still.
3. Put it back to `11f`.
