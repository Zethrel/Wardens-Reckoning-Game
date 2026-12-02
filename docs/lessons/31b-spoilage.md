# Lesson 31b: spoilage

Food now goes off. Every morning, each lot of rations, wheat or flour uses up
a share of its life (step 31a gave every lot one). When a lot's life is used
up, it rots away. This is Review 47, with your middle-ground values.

## The values: `content/goods.json`

```json
"season_keeps": { "Spring": 1, "Summer": 0.6667, "Autumn": 1, "Winter": 2 },
...
"id": "flour", ..., "keeps": { "open": 14, "carts": 28, "indoors": 84 }
```

`keeps` gives the days a food keeps in spring and autumn in each place.
`season_keeps` stretches or shrinks that: winter doubles it, summer makes it
two thirds. Timber has `"keeps": null`, so it never spoils.

## Where food lies: `ShelterOf` in `src/Colony/Spoilage.cs`

```csharp
if (inventory.Covered)
    return Shelter.Carts;
...
if (ground.Indoors(x, y))
    return Shelter.Indoors;
return Shelter.Open;
```

The founders' carts are marked `Covered` when the colony is founded. A store
on a tile inside a room is indoors. Everything else (stockpiles, loose piles,
what someone carries) is in the open. `Shelter` is an `enum`: a fixed list of
named choices, a little like a Python `Enum`.

## A day's share: `DailySpend`

```csharp
double days = ... keeps.Open ... * content.SeasonKeeps[colony.Now.Season];
return (int)Math.Ceiling(Inventory.LifeSpan / days - 1e-9);
```

A lot's life is 1,000,000. Flour in the open in spring keeps 14 days, so it
spends 1,000,000 / 14 = 71,428.6 a day, rounded **up** to 71,429. After 14
mornings it has spent 1,000,006, more than its whole life, so it rots on the
14th morning. Rounding up means food never keeps longer than the values say,
and with a life this finely divided it never keeps more than a day less
either: rations indoors in winter (672 days) rot on the 672nd morning.

## Rotting: `Spoil`

Every morning `Spoil` spends a day for every lot in every store. Lots at the
end of their life are removed with `Stocks.Spoil`, which writes a ledger line
`Spoiled`, so `Accounted` (what the ledger says there should be) still matches
`Total` (what there is). Then the colony is told: "10 flour spoiled at Yard."

Spoiled food rots that morning even if someone has claimed it, so nothing
spoiled is ever eaten or carried. Whoever had claimed it lets go and thinks
again (`GiveUp`): a colonist on the way to eat goes for other food, and a haul
waiting for it is dropped and asked for again with what's left. Food that
rots in someone's arms ends their haul.

## What you see

- **The inspector**, on a store: "Flour: the freshest has about 14 days left,
  outdoors in spring; 12 spoil within 3 days".
- **An alert** the day before food rots: "10 flour will spoil by tomorrow at
  Yard".
- **The notice** when it rots.

## Exercise

1. In `content/goods.json`, make flour keep 7 days in the open instead of 14.
   What is `DailySpend` for flour in the open in spring now? Work it out
   first, then fix the test in `SpoilageTests.A_day_spends_a_share_of_life_by_place_and_season`.
2. Set `"Winter"` in `season_keeps` to 1. What changes in winter? Which test
   fails?

Run `dotnet test` after each change.
