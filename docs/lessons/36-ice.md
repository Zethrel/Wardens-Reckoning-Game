# Lesson 36: winter drawn as ice

From library Review 51 (W1, adopted 3 December 2026) and art batch 5 (approved 3 December 2026): in a cold biome's
freezing months, the colony's fresh water is drawn as ice, and a cut ice hole is drawn in the ice beside its water
source, not on the bank. The rules of freezing don't change: only what you see.

## What is drawn as what: `src/Colony/Ice.cs`

```csharp
public const string Freezes = "fresh_water", Drawn = "ice";

public static string DrawnAs(string surface, bool freezing) => freezing && surface == Freezes ? Drawn : surface;
```

- `const` is a value fixed when the code is written, like a CONSTANT in Python. Two are declared on one line.
- `=>` after a method's brackets is a short way to write a method whose whole body is one value: the same as
  `{ return ...; }`.
- `a ? b : c` is C#'s *conditional*, Python's `b if a else c`.

So a fresh water tile is drawn as `"ice"` while freezing, and every other tile as its own surface. The sea
(`salt_water`) never freezes. In play the tile is still fresh water: nobody walks on it or builds on it.

**Where freezing comes from:** `Work.Freezing` in `src/Colony/Water.cs`, unchanged since the water sources were
built: the colony's biome is in `needs.json` `"cold_biomes"`, and this month is in `"freezing_months"`.

### The ice hole: `Ice.HoleTile`

```csharp
static readonly (int Dx, int Dy)[] Around = { (0, -1), (1, 0), (0, 1), (-1, 0), (1, -1), (1, 1), (-1, 1), (-1, -1) };
...
foreach (var (dx, dy) in Around)
    if (ground.Inside(x + dx, y + dy) && ground.SurfaceAt(x + dx, y + dy).Id == Freezes)
        return (x + dx, y + dy);
return (x, y);
```

A water source stands on the bank, where colonists stand to draw water. The hole is drawn on the first fresh water
tile beside it: north, east, south, west, then the four corners. `Around` is an *array of tuples*, like a Python
list of `(dx, dy)` pairs, and `foreach (var (dx, dy) in Around)` unpacks each, as `for dx, dy in around:` would. If
there is no fresh water beside it (a spring), the hole stays on the source's own tile.

Both are plain game logic, tested in `tests/IceTests.cs`.

## Painting it: `src/UI/GroundArt.cs`

The ice is four tiles in `assets/batch-5/`, loaded like a surface's:

```csharp
string DrawnAs(string surface) => Ice.DrawnAs(surface, freezing) is var drawn && Has(drawn) ? drawn : surface;
```

`is var drawn` gives the result a name inside the expression. If the ice pictures are missing, `Has` is false and
the water is drawn as open water (with a warning at the start), rather than as a hole in the ground.

The blocks of ground already painted (lesson 35) showed open water. So when the water freezes or thaws, they are
thrown away and painted again:

```csharp
public void NewFrame(Ground shown, bool freezingNow)
{
    if (freezingNow != freezing)
    {
        blocks.Clear();
        freezing = freezingNow;
    }
```

That happens twice a year, on the first morning of the freezing months and on the first morning after them.

## Far out and close: `src/UI/ColonyView.cs`

- The flat ground picture (the far zoom) paints each tile `ColourOf(Ice.DrawnAs(...))`. `"ice"` is pale blue-grey,
  `#A9C1C9`, art batch 5's own far-zoom colour. The picture is painted again when the water freezes or thaws,
  just as it is when a tree is felled.
- `SourcePicture`: with the ice cut, the bank keeps its frozen shore place, and the ice hole is drawn on
  `Ice.HoleTile`:

```csharp
return Batch2("shore_place_frozen", foot, pixels)
     & Batch2("ice_hole", new Vector2(hx + 0.5f, hy + 1), pixels);
```

`&` (one, not `&&`) works out both sides even when the first is false, so both pictures are always drawn. `&&` would
skip the second.

## Exercise

1. In `content/needs.json`, take `10` out of `"freezing_months"`, leaving 11 and 12. A colony started in winter
   (`-- --season 3`, month 10) at a cold site: is its water frozen on the first day? When does it freeze? Work it
   out first, then try it. Put it back.
2. In `Ice.cs`, change `Around` so the corners come first. Which test in `IceTests` fails, and why? Put it back.
3. In `ColonyView.cs`, give `"ice"` in `Colours` a colour of your own, for example `new Color(1, 0.5f, 0.5f)`.
   Zoom far out on a frozen river: what changed, and what didn't change when you zoom back in? Why? Put it back.

Run `dotnet test` after each change.
