# Lesson 30c: crates and barrels

Food now has better places to go than open ground. A crate holds wheat, flour
and travel rations, mixed. The barrel holds either water or that food. Food
in either keeps twice as long, and colonists carry food to wherever it keeps
longest. This is Review 48, adopted on 2 December 2026.

## The values: `content/construction.json`

```json
"containers": { "food": ["wheat", "flour", "ration"], "keeps": 2 },
...
{ "id": "crate", "name": "Crate", "materials": { "lumber": 4 }, "work_minutes": 20,
  ... "holds_litres": 1500, "holds_water": false, "holds_food": true, ... },
{ "id": "water_barrel", "name": "Barrel", ... "holds_litres": 100, "holds_water": true, "holds_food": true, ... }
```

- `containers.food`: the goods a container of food takes.
- `containers.keeps`: how many times longer food keeps in a container than
  where the container stands.
- Every piece now says `holds_water` and `holds_food`. A piece with
  `holds_litres` above 0 must hold one or both. The wash basin holds water
  only, the crate food only, and the barrel either.

The barrel keeps its id `water_barrel`, so older saves and the founders'
`"pieces"` still name it. Only its name changed, to "Barrel".

## Litres, not units: `RoomIn` in `src/Colony/Water.cs`

Before, a barrel's `Capacity` counted units. Water is 1 L a unit, so that
worked. Wheat is 1.3 L a unit, so a crate counts litres instead:

```csharp
long left = capacity * 1000L - inventory.Goods.Sum(g => g.Value * Millilitres(g.Key))
            - coming.Sum(j => j.Amount * Millilitres(j.Good!));
return left <= 0 ? 0 : (int)Math.Min(int.MaxValue, left / Millilitres(good));
```

Everything is counted in whole **millilitres** (1.3 L is 1,300 mL). With whole
numbers, 1.3 + 1.3 + 1.3 is never 3.9000000001. `long` is a bigger whole
number than `int`, so the sums can't overflow. `left / Millilitres(good)` is
whole-number division: it rounds down, like `//` in Python. A crate with 200 L
left takes 200,000 / 1,600 = 125 flour.

Two checks come first:

```csharp
if (inventory.Accepts.Count > 0 && !inventory.Accepts.Any(g => content.Goods[g].Liquid == liquid))
    return 0;
if (inventory.Goods.Keys.Concat(coming.Select(j => j.Good!)).Any(g => content.Goods[g].Liquid != liquid))
    return 0;
```

The first: a store set up for food takes no liquid, and one set up for water
takes no food. The second: as long as anything of the other kind is in it, or
on its way, nothing of this kind goes in. That second check is how a barrel
"switches only when empty".

## Water or food: `UseFor`

```csharp
container.Accepts.Clear();
container.Accepts.UnionWith(food ? content.ContainerFood : content.Drinkable);
```

A barrel's `Accepts` list says what it is for. It starts as water. With a
barrel picked, the inspector offers **Store food (T)** or **Store water (Y)**.
Water still in it is drunk as usual. Anything it no longer takes is carried
out by `Tidy` when there is a store for it. Once it is empty, it takes the
new kind.

## Twice as long: `DailySpend` in `src/Colony/Spoilage.cs`

```csharp
} * content.SeasonKeeps[colony.Now.Season] * (inventory.Capacity != null ? content.ContainerKeeps : 1);
```

A store with a `Capacity` is a container, so the days are doubled. A crate in
the open keeps flour 28 days, the same as the covered carts. A crate indoors
keeps it 168.

## Where food goes: `NearestStore` in `src/Colony/Work.cs`

```csharp
return places.Select(i => (Place: i, Spend: DailySpend(i, good)))
             .Where(p => slower == null || p.Spend < slower)
             ...
             .OrderBy(p => p.Spend).ThenBy(p => p.Far).ThenBy(p => p.Place.Id.Value)
```

For a food, the stores are sorted by how much life a day it would spend
there, smallest first, so the best-keeping store comes first. Among equally
good stores, the nearest wins. Goods that don't spoil (timber, water) still go
to the nearest store.

A stockpile is chosen tile by tile (`StockpileTile`): for a food, only its
tiles where the food keeps longest count, so a stockpile that lies partly
indoors fills its indoor tiles first.

`slower` is for moving food that is already stored. Only a store where it
spends **strictly less** a day qualifies, so food never goes back and forth
between two equally good places.

## Moving up: `Tidy`

When nobody has other work waiting, `Tidy` makes one haul at a time:

1. It empties stores marked `Emptying`, as before.
2. It carries out what a container no longer takes.
3. It moves food up to a better store with room.

For step 3, the best any store offers is worked out once per food. Most
minutes nothing is better, and then no walks are measured at all. If a search
for a food finds no store it can reach, that food waits until the next
minute, and each minute the look starts at a different store, so one tile
cut off from the rest doesn't block the others.

Moving never makes food fresher. `Stocks.Move` takes the lots that spoil
first, and they keep the life they've spent (step 31a).

## Taking a container down

`TakeDown` marks the container's store `Emptying`. The taking-down waits
("it is being emptied first") until it is empty with nothing on its way. When
the work is done, the store is closed along with the piece. Cancelling the
taking-down lets the container take goods again.

## Saves

The save version is now 32. A container whose goods take more litres than it
holds is refused, and so is one holding a liquid with anything else. Goods on
their way to it count too.

## What you see

- **The inspector**: "Crate: 10 Flour (16 of 1,500 L)". A barrel adds ", for
  food" or ", for water". The Keeps line says "in a crate outdoors in spring".
- **The pictures**: the barrel is empty, then fuller and fuller with grain.
  A barrel of water is the empty barrel with water drawn in. The crate is
  always the empty crate picture, with stand-in sacks for its food, because
  the crate pictures we have show logs.
- **The notice**: "10 flour spoiled at the crate at (14, 24)."

## Exercise

1. In `content/construction.json`, set `"keeps"` under `"containers"` to 3.
   How many days does flour keep in a crate in the open in spring now? Work
   it out first. Then fix the number in
   `ContainerTests.Food_keeps_twice_as_long_in_a_container_as_where_it_stands`.
2. Make the crate hold 1,000 L instead of 1,500. How much wheat fits in an
   empty crate? Find the test that checks it (1153 today) and fix it.
3. Add `"water"` to `containers.food` and run `dotnet test`. The content
   check refuses it: what does it say, and where in `Content.cs` is that
   checked? Put it back afterwards.

Run `dotnet test` after each change.
