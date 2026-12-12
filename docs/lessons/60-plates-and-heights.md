# Lesson 60: the world maker begins (plates and heights)

Library Review 65 moves world-making into the game. This step ports the first part of the generator: the plates and
continents, which give the world its heights (`north/plates.py` becomes `src/Maker/Plates.cs`). Erosion follows with
the water in step 61, because it needs the rivers' and rain's first guesses.

## A new project: src/Maker

The game's code is split into projects, each a folder with a `.csproj` file: `src/World` reads an export, `src/Sim`
runs the years, `src/Colony` the colony, `src/UI` the screens. `src/Maker` is new: it makes worlds. Like the others
except UI it is plain .NET, so its tests run without Godot. `Maker.csproj` says which projects it may use (World and
Sim: it uses Sim's `Noise` and `Dice`).

## The settings are content

The generator's `plate_settings.py` became `content/world/plates.json`, and `PlateRules.Read` turns it into a C#
`record`: a class that only holds values. Every property is `required`, so a rules object cannot be made without
all of them, and a missing value in the file stops with its name:

```csharp
double D(string key) => root[key]?.GetValue<double>() ?? throw new InvalidDataException("plates.json: " + key + " missing");
```

`?.` gives null instead of failing when `root[key]` is missing, and `??` then throws the readable error.

## The same sums, other dice

The library decided the port keeps the generator's *behaviour*, not its numbers (Review 65 K3): the game rolls its own
dice (`Sim.Dice`), so seed 7 gives other plates here than in Python, and so another world. Everything after the plates
is the same sums, and the noise is the generator's own number for number. That makes a strong test possible:

`Given_the_generators_plates_the_heights_are_the_generators` reads the generator's plates for one small world
(`tests/fixtures/port/plates.json`, made by `tests/fixtures/make_port_plates.py`) and hands them to the C# port with
`givenPlates:`. Every one of the 4,096 heights must match the generator's within 0.000000000001, and every volcano.
They do: the largest difference is the last digit of a `double`.

The other tests measure worlds made the game's own way on the seven seeds of the generator's `docs/port-reference.md`:
land about a third of the map, a few per cent mountains, some tens of volcanoes, the map's edge always sea.

## Grids in C#

Python's NumPy works on whole grids at once (`crust - coast`); C# has no such thing built in, so the port walks the
cells with loops. A grid is a `double[,]`, a two-dimensional array: `heights[row, column]`. `Each` is a small helper
that calls a function for every cell:

```csharp
Each(crust, (r, c) => crust[r, c] -= coast);
```

`(r, c) => ...` is a *lambda*, a function written in place, like Python's `lambda r, c: ...` but it may hold any
statement.

## The coast at the land share

`LandShare` (0.32) of the world should be land. The coast is put at the crust's level with that much above it: the
*quantile*. `Quantile` sorts the values and blends between the two nearest to the wanted place, as NumPy's
`np.quantile` does:

```csharp
double at = share * (values.Length - 1);
int low = (int)Math.Floor(at), high = Math.Min(low + 1, values.Length - 1);
return values[low] + (values[high] - values[low]) * (at - low);
```

## Exercise

1. In `content/world/plates.json`, change `"land_share": 0.32` to `0.45`.
2. Run `dotnet test --filter PlatesTests`. Two tests fail: `Worlds_measure_like_the_generators`, as nearly half of
   every map is now land, and `Given_the_generators_plates_the_heights_are_the_generators`, as the coast has moved,
   so the heights are no longer the generator's (it used 0.32). The settings are part of what the port must match.
3. Put it back to `0.32`.
