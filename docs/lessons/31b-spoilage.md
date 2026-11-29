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

A lot's life is 10,000. Flour in the open in spring keeps 14 days, so it
spends 10,000 / 14 = 714.3 a day, rounded **up** to 715. After 14 mornings it
has spent 10,010, more than its whole life, so it rots on the 14th morning.
Rounding up means food never keeps longer than the values say. Sometimes it
keeps a day less: rations in the carts (168 days) spend 60 a day, so they rot
on the 167th morning.

## Rotting: `Spoil`

Every morning `Spoil` spends a day for every lot in every store. Lots at the
end of their life are removed with `Stocks.Spoil`, which writes a ledger line
`Spoiled`, so `Accounted` (what the ledger says there should be) still matches
`Total` (what there is). Then the colony is told: "10 flour spoiled at Yard."

Food someone has claimed, for example a colonist on the way to eat it, doesn't
rot that morning. It rots the next morning if it's still there.

## What you see

- **The inspector**, on a store: "Flour: about 14 more days at the freshest,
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
