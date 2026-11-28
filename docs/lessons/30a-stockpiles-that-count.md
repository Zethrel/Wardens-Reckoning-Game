# Lesson 30a: stockpiles that count

Until now a stockpile was a single store. All its goods were one count, kept
at its middle, and it had no limit. Review 45 (adopted 28 November 2026)
changes that. Your decisions:

- Each tile of a stockpile is a store of its own (option A).
- A tile holds **1,000 L**: a pile a metre high on a one-metre tile.
- A tile holds **one good** at a time.
- Grain, flour and rations may lie on open ground for now. Water never does:
  the founders bring a water barrel holding their 60 L.

## The engine: `Stockpile` in `src/Colony/Stock.cs`

```csharp
public sealed class Stockpile(int number, string name, Area area)
{
    public SortedSet<string> Accepts { get; } = new(StringComparer.Ordinal);
    public bool Emptying { get; set; }
    internal readonly List<Inventory> tiles = new();
    public IReadOnlyList<Inventory> Tiles => tiles;
}
```

A stockpile now holds nothing itself. It is the shared name, the shared list of
goods it takes (`Accepts`) and whether it is being emptied. The goods are in
`Tiles`: one `Inventory` per tile, row by row from the top left. Each tile
knows its stockpile through `Inventory.Pile`, much like a Python object
holding a reference to its parent.

`Stocks.OpenPile` makes the tiles:

```csharp
foreach (var (x, y) in area.Tiles)
{
    var tile = Open(name, Holder.Store, x + 0.5, y + 0.5);
    tile.Area = new Area(x, y, 1, 1);
    tile.Pile = pile;
    pile.tiles.Add(tile);
}
```

Every tile stands at its own middle (`x + 0.5`), so a hauler walks to the
tile itself.

## How much room: `RoomIn` in `src/Colony/Water.cs`

```csharp
public int RoomIn(Inventory inventory, string good)
{
    var coming = Coming(inventory.Id).ToList();
    if (inventory.Capacity is int capacity)
        return Math.Max(0, capacity - inventory.Goods.Values.Sum() - coming.Sum(j => j.Amount));
    if (inventory.Pile == null)
        return int.MaxValue;
    if (content.Goods[good].Liquid || inventory.Goods.Keys.Any(g => g != good) || coming.Any(j => j.Good != good))
        return 0;
    return Math.Max(0, TileHolds(good) - inventory.Count(good) - coming.Sum(j => j.Amount));
}
```

Read it from the top:

1. A water barrel or basin counts its litres, as before.
2. A store that isn't a stockpile tile (the carts) has no limit.
3. A tile takes no liquid, and nothing while it holds or expects another good.
4. Otherwise it takes as many units as fit, minus those already there and
   **those on their way** (`coming`).

Point 4 is what stops two colonists from overfilling one tile. The second
haul is only asked for if there is room left after the first one is counted.

`TileHolds` divides the litres by the good's volume and rounds down:
1,000 / 15 = 66.6, so 66 timber.

## Choosing a tile: `StockpileTile` in `src/Colony/Work.cs`

`NearestStore` used to measure the walk to every store. With one store per
tile, a 10 × 10 stockpile would mean 100 walks measured for each load. It now
picks one tile per stockpile first, and measures the walk only to that tile:

- a tile that already holds the good, or has it on the way, if one has room
  (so a pile is filled before the next is begun);
- otherwise an empty tile;
- of those, the one nearest in a straight line. A stockpile's tiles are all
  open ground side by side, so a straight line is good enough.

## The founders' water barrel

`founding.json` has a new list, `"pieces": [ "water_barrel" ]`. The founders
set it up two tiles west of the carts (`Work.SetUp`, in `Build.cs`). Every
good marked `"liquid": true` in `goods.json` arrives in it instead of the
carts. If the liquids wouldn't fit, the content check says so before
anything runs.

## The save

Version 28. `"stockpiles"` lists each stockpile with its number, name, block,
`accepts` and `emptying`. Each tile is an inventory with `"pile"`: its
stockpile's number. A tile outside its block, or a stockpile missing tiles
(only one being emptied may lose them), is refused. Older saves are refused,
as always before release 1.0.

## After the review

The review desk found three ways the rules could still break. You chose the
fixes on 28 November 2026:

- **A cancelled load in someone's arms** used to go to the nearest store with
  *any* room. Now it goes only where *all* of it fits (`NearestStore(...,
  need: job.Amount)`). If nowhere fits, the colonist puts it down where they
  stand (`PutDown`). That makes a store with `Loose` and `Emptying` set, drawn
  as a small pile, which is carried on as soon as there is room somewhere and
  closed once it is empty.
- **Water** now goes only to barrels and basins. `RoomIn` returns 0 for a
  liquid in any store without a `Capacity`, so the carts refuse it too.
- **A save** is refused if a tile holds two goods, a liquid, or more than
  fits (`Content.TileHolds`).

The inspector also says why a removed stockpile still holds goods: "no store
with room for timber", or "carried away when nobody has other work waiting".

The profiler has a new scenario, `stockpiles`: a 10 × 10 stockpile with the
carts emptied into it for two game days.

## Exercise

1. In `content/construction.json`, change `"tile_litres"` from 1000 to 500.
   How much timber does one tile hold now? Run the game, lay a 2 × 2
   stockpile and watch the carts empty. Which test fails, and why?
2. In `content/founding.json`, change the water in `"supplies"` from 60 to
   120. What does the game say when it starts? Then add a second
   `"water_barrel"` to `"pieces"`. Does it start now?
3. In `Work.Cancel`, change `need: job.Amount` to `need: 1`. Which test fails,
   and what would happen in the game?

Run `dotnet test` after each change.
