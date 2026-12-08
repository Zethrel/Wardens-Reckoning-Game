# Lesson 50: kept sites

Until now a party that left its site left it for good: the next party to go there found the map made fresh, as if
nobody had ever been. Library Review 62 (F1) keeps it: **a site a party leaves is kept, paused, for 60 days**, if
anything of the party's is left there. A party coming back in that time finds it as it was left, less what spoiled and
what others took while nobody was there. And (F2) a party at its site now leaves by itself when it sees a threat
nearby.

## A kept site is a paused colony (`Colony.KeptSites`)

Since step 44c2b a party's site has been a `Colony` of its own (a visit), run by the colony at home a second at a
time. Keeping it is simple: when the party leaves (`Work.Leave` in `src/Colony/Visits.cs`), the visit is not thrown
away but put among the colony's kept sites, by its world cell:

```csharp
colony.RemoveVisit(expedition.Id);
if (Worth(site))
    colony.Keep(site);
```

A kept site is not run: `Colony.Run` runs the visits, and a kept site is not one of them any more. So its clock
(`site.Now`) stops at the moment the party left. That is how the game knows how long it has waited.

`Worth` says whether anything is left to keep: goods lying anywhere (the water a spring gives does not count), a
stockpile, or anything built. A site with nothing is not kept: making it afresh gives the same map anyway.

`KeptSites` is a `SortedDictionary` keyed by `(int X, int Y)`, a **tuple**: two numbers together as one key, as
Python's `dict` can be keyed by `(x, y)`.

## Coming back (`Work.Visit`)

When a party reaches a cell, the colony first looks for a site kept there (`colony.Unkeep(...)` takes it out of the
kept ones). If it was left no more than 60 days ago, `CatchUp` lives through the days it waited, morning by morning,
doing only two things:

1. **Spoiling**, the same `Spoil()` the colony runs every morning: food spends a day of its life.
2. **Taking**: each free thing lying there is gone with a chance `TakenShare` a day. That is 5 % beside a living
   settlement (`kept_site_taken_per_day`), falling off in a straight line to none 10 cells away
   (`kept_site_taken_reach_cells`). The dice are the site's own (`site.DiceFor("kept site")`), so the same save
   always loses the same things.

What is taken is written in the ledger as the new change **Taken** (`Stocks.Lose`), so the goods still add up. Then
the site's clock is set to the colony's, and the party moves in. If nothing is left after the catching up, the site
is made afresh.

Every morning at home, `ForgetOldSites` drops the kept sites older than 60 days.

## Threats near a site (`Work.ThreatNearSite`, `src/Colony/Travel.cs`)

Every minute a party is at its site, the colony checks the world's threats within sight of the site's cell
(`expedition_sight_cells` and one more, as on the road). If there is one, it is noted and the party leaves: "saw signs
of a wyrm nest near (60, 55) and left: a threat was seen nearby."

## On the world map

A kept site is drawn as a camping party's marker at half strength (`MapMarkers.Draw(..., faded: true)`), with its own
row in the legend. Picking a cell for an expedition, a kept camp's description says when it was left and how many
days it is kept for.

## The save (version 41)

A colony save gains `"kept_sites"`: each a whole colony save of its own, as the visits are. Its time is the moment the
party left; a save whose kept site is ahead of the colony's time, or has people on it, is refused.

## Exercise

1. In `content/colony.json`, change `"kept_site_taken_per_day": 0.05` to `0.5`.
2. Run the tests: `dotnet test`. They still pass: they check that taking adds up, not how much is taken.
3. Build and run the game, send an expedition near a settlement, and at its site have a tree felled (click a tree,
   Fell): its timber lies where the tree stood. Call the party back, and send it there again a few days later: the
   journal says how much was taken. Put it back to `0.05`.
