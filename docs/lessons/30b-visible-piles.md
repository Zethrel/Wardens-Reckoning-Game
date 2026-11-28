# Lesson 30b: visible piles

Goods on a stockpile tile are now drawn as the resource pictures. A tile shows
a small, medium, large or full pile by how full it is. This is the library's
Review 45, decisions D2 and D3.

The pictures are the resource test's final set, in
`assets/prototype-resources-final/`. They are trial art and not adopted; you
judge them in the game. Timber, lumber, wheat (drawn as the grain pile) and
flour have pictures. Travel rations don't yet, so they stay the old stand-in
box.

## How full: `Content.PileTier` in `src/Colony/Content.cs`

```csharp
public int PileTier(string good, int count)
{
    if (count <= 0)
        return 0;
    int holds = TileHolds(good);
    double share = holds == 0 ? 1 : (double)count / holds;
    for (int i = 0; i < PileTiers.Count; i++)
        if (share <= PileTiers[i] + 1e-9)
            return i + 1;
    return PileTiers.Count;
}
```

`PileTiers` comes from `construction.json`:
`"tiers": [0.25, 0.5, 0.75, 1.0]`. A tile of timber holds 66, so 16 logs
(16 / 66 = 0.24) are tier 1 (small), and 17 logs are tier 2 (medium).
`+ 1e-9` is a tiny allowance, so that exactly a quarter still counts as a
quarter despite rounding in decimals. This lives in `src/Colony`, without
Godot, so the tests can check it.

## The pictures: `src/UI/PileArt.cs`

```csharp
public static readonly IReadOnlyDictionary<string, string> Pictures = new Dictionary<string, string>
{
    ["timber"] = "timber",
    ["lumber"] = "lumber",
    ["wheat"] = "grain",
    ["flour"] = "flour",
};
```

This is like a Python dict from good to picture name. `PileArt` loads
`compact/timber_small.png` up to `fine/flour_full.png`. Any it can't find are
listed as missing, and those piles stay stand-ins.

Each picture comes in two sizes for the same place on the ground. `compact` is
32 pixels a tile and `fine` is 64, so the screen uses the fine ones from 48
screen pixels a tile. The size in tiles is the picture's pixels divided by 32
or 64, which makes the full pile of the widest good one tile across.

## Drawing: `DrawPile` in `src/UI/ColonyView.cs`

```csharp
var foot = new Vector2(middle.X, MathF.Floor(middle.Y) + 1);
DrawTextureRect(picture, new Rect2(foot - new Vector2(size.X / 2, size.Y), size), false);
```

A pile stands on the middle of its tile's bottom edge, like a tree's foot. The
same code draws loose piles and felled timber, by how full a tile of them
would be.

## After the review of 30a

- A save is refused if loads on their way to a tile would overfill it or bring
  a second good.
- A save from 30a before its fix has no `"loose"` on its stores. It loads,
  read as "not loose", because no loose pile existed then.

## Exercise

1. In `content/construction.json`, change `"tiers"` to `[0.5, 1.0]`. How many
   of the four pictures does a tile of timber now show? (Hint: read
   `PileArt.Of`, which fits any number of tiers to the four pictures.)
2. In `PileArt.Pictures`, map `"ration"` to `"crate"`. What do travel rations
   look like now? Is a crate right for them?

Run `dotnet test` after each change.
