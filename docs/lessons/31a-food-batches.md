# Lesson 31a: food batches

Food is going to spoil (Review 47, adopted 29 November 2026). Before it can,
the game has to know *how old* each piece of food is. Until now a store only
knew "30 rations". Now it knows its **lots**, for example "10 rations half
spent, 20 fresh".

Nothing spoils yet; that is step 31b. This step only makes the lots and keeps
them right through everything that moves goods.

## Life spent, in millionths

```csharp
public const int LifeSpan = 1_000_000;
```

A lot's age is the share of its life it has used up: 0 is fresh and
1,000,000 is the end. (It started in ten thousandths; the review found that
rounding then cut up to five days off the longest keeping times, so it is
now a hundred times finer.) Whole numbers are used instead of decimals because they add up
exactly, the same on every machine. That's the same reason the generator
avoids floating-point surprises with the same seeds.

## The lots: `src/Colony/Stock.cs`

```csharp
readonly Dictionary<string, SortedDictionary<int, int>> lots = new(StringComparer.Ordinal);
```

For each good, a sorted dictionary from "life spent" to "units". In Python it
would be `{"ration": {0: 20, 6000: 10}}`, kept sorted by key. Two lots with the
same life spent are simply one entry, so they merge by themselves.

Every change to a store's goods goes through two methods:

- `Take(good, amount)` removes units, **the most spent first**, and returns the
  lots it took. This is first-expiring, first-out (the library's FEFO).
- `Put(good, lots)` adds lots, each joining the lot with the same life spent.

`Move` does both at once:

```csharp
this[to].Put(claim.Good, this[claim.Inventory].Take(claim.Good, claim.Amount));
```

So carried food keeps the age it had. Eating and grinding go through `Take`
too, so colonists always eat the ration that spoils first, without any new
code in eating.

`Count(good)` is still the number of units: `Recount` adds up the lots after
every change, so the two can never disagree.

## The save

Version 29. Each store has `"lots"`, listing only the goods that are more than
one fresh lot:

```json
"lots": { "flour": [[7000, 4], [100, 6]] }
```

The save is refused if the lots don't add up to the good's count, if a life
is listed twice, or if a life is outside 0 to 1,000,000. Since the review,
`Put` also refuses, before changing anything, to hold more units than a whole
number (`int`) can count, so the lots and the count can never disagree.

## Exercise

1. In `tests/LotTests.cs`, `A_move_takes_the_first_to_spoil_and_they_keep_their_life`
   moves 15 rations. Change it to 8. What lots should the shed and the carts
   hold now? Change the expected values and run `dotnet test`.
2. Why does `Lots` list the most spent first? (Hint: what does `Take` do with
   `mine.Last()`?)
