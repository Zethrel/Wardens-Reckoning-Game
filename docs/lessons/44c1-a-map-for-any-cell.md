# Lesson 44c1: a map for any cell

An expedition can head for any cell of the world (library Review 60 E10), but the world export only has local maps
for its 24 founding sites. Step 44c1 lets the game make the ground itself, for any cell, the way the generator makes
its founding sites. Nothing in the game uses it yet: step 44c2 puts a party on that map when it arrives. For now you
can found a colony on one to look at it (see the checks at the end).

## Where the pieces are

| File | What it holds |
|---|---|
| `content/local_maps.json` | The values: the map's size, the clearing, the river, the beach, and each biome's ground. |
| `src/Colony/LocalMaker.cs` | `LocalMaker.Make(world, x, y, rules)`: makes the map. |
| `src/Sim/Noise.cs` | `Noise.FractalAxes`: smooth noise over a whole grid at once (new), next to `Value` (step 42). |
| `src/World/LocalMap.cs` | `LocalMap.Made(...)`: a local map from tiles the game made, not read from a file. |
| `src/Colony/Content.cs` | Reads and checks `local_maps.json` into `content.Local`. |

## Port, not invent

`LocalMaker` is a port of the generator's `north/local.py`: the same steps, the same numbers. That matters because
the world must look the same whether the generator or the game drew a piece of it. The noise in `Sim.Noise` is the
generator's number for number, so the rough ground and the water come out *identical*: for the 17 founding sites of
the test world (world 7, history 7) without a brook, the map the game makes has every one of its 65 536 tiles the
same surface as the exported one.

What differs:

- **The dice.** The generator uses NumPy's random numbers, the game its own `Dice` (xoshiro256**). So trees, rocks,
  and a river's width and side are drawn differently. They are still drawn from the world's seed and the cell, so
  the same cell always gives the same map.
- **Brooks.** The generator draws a brook where enough water flows, but the export has no flow grid, so the game
  can't know where they are. A world river (water 3 on the world map) does cross the map. The 7 test sites with a
  brook differ by their brook (about 400 to 700 tiles of fresh water).

## The four steps (`LocalMaker.Make`)

1. **Where each tile is.** The map is 256 tiles of a metre each, centred on the cell's middle. `xs` and `ys` hold
   each column's and row's position in world metres, and `columns` and `rows` the world cell it falls in.
   (With `side` and `gap`, the map moves towards one side of the cell, as the generator moves a site to the
   water beside it.)
2. **Surfaces.** Each tile takes its biome's own surface (`biome_ground`). Then rough ground goes where a smooth noise
   is highest. To cover exactly the biome's share, the tiles are put in order of the noise, and each tile's place in
   that order, as a share, is its *rank*:

   ```csharp
   var order = Enumerable.Range(0, n * n).OrderBy(i => bumps[i / n, i % n]).ThenBy(i => i).ToArray();
   ```

   `Enumerable.Range(0, n * n)` is Python's `range(n * n)`; `OrderBy` sorts by what the arrow (`i => ...`, a small
   function, like a `lambda`) gives. A tile whose rank is in the top `rough` share becomes rough: with 0.3, the top
   30 %.
3. **Water.** Salt in the sea and salt lakes, fresh in fresh lakes, a river across a river cell, and `beach` tiles
   of sand along salt water (`Near` grows the salt water a tile at a time).
4. **Trees and rocks.** Each tile rolls the dice twice. A tree stands where the roll is under the biome's `trees`
   times twice a second noise (so they stand in clumps); else a rock where the other roll is under `rocks`. Never on
   water, never within `clearing` tiles of the middle, where a party arrives.

The dice are rolled for every tile, even on water or in the clearing, so that a change to one tile never shifts the
numbers every later tile gets.

## C# you met

- `is (int dx, int dy)`: a *pattern*. `side is (int dx, int dy)` asks "does `side` hold a pair?" and, if so, names
  its two numbers. `side` is `(int Dx, int Dy)?`: a pair, or `null` (Python's `None`).
- `double[,]`: a two-dimensional array, read as `bumps[row, column]`. Python would use a list of lists.
- Optional parameters: `int octaves = 6` gives a default, as in Python; `octaves: 4` names it at the call.

## Exercise

1. In `content/local_maps.json`, change `"clearing": 14` to `30`.
2. In PowerShell, in `D:\Zethrel-Github-Projects\Wardens-Reckoning-game`, build the game (Godot started from
   PowerShell runs the last build; it doesn't compile the C# itself), then run it on a cell:

   ```powershell
   dotnet build
   $G = "D:\Zethrel-Github-Projects\_Needed stuff\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe"
   $W = "D:\Zethrel-Github-Projects\Wardens-Reckoning\output\world-7\h7\export"
   & $G --path . -- --world $W --found-cell 60,140
   ```

   (Changing only `content/local_maps.json` needs no build: the game reads it when it starts.)

3. The open ground round where the founders stand is now twice as wide. Put it back to 14 afterwards.

Try also making a biome rockier: `"rocks": 0.2` for the biome the cell is in (the inspector shows the tile's
surface; the biome is the world map's).
