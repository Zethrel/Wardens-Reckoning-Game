# Lesson 61: water and erosion

Step 60 gave the world its heights. This step ports the next part of the generator: the rain wears the land down
(`north/erosion.py`), cold coasts get fjords (`north/coast.py`), and the water finds its way to the sea
(`north/water.py`, `north/climate.py`). The files are new in `src/Maker`: `Rules.cs`, `Water.cs`, `Climate.cs`,
`Erosion.cs` and `Fjords.cs`. Dry lands, lake kinds, deltas, biomes, landforms and coasts follow in step 62.

## Four more world files

The settings are again content: `content/world/climate.json`, `lakes.json`, `erosion.json` and `fjords.json`, with
the generator's first values. Each has its own `record` in `Rules.cs` (`ClimateRules`, `LakeRules`, `ErosionRules`,
`FjordRules`), read the same way as `PlateRules` in lesson 60. The small helper `JsonValues` holds the reading so
it is written once instead of four times.

## How water finds the sea

`Water.ShapeWater(heights, seaLevel)` answers three questions for every cell.

1. **Is it sea?** `FindOcean` starts from the map's edge and spreads through cells below sea level. A hollow below
   sea level that does not touch the sea is not ocean: it becomes a lake.
2. **How high does the water stand?** `Fill` is a *priority-flood*. Picture the sea rising around the land: it
   always spills over the lowest rim it can reach first. The code keeps a `PriorityQueue`, a list that always hands
   back its lowest entry, and floods from there. A hollow fills up to its rim; that filled level is the cell's
   `Surface`. Where the surface stands above the land, there is a lake (`FindLakes`).
3. **Which way does it run?** `DrainageSteps` points each cell at its steepest neighbour downhill. To make a flat lake
   still drain somewhere, the flood raises each filled cell by a hair (`Tilt`, one millionth) above the one it came
   from.

`AddFlow` then lets the rain run: it visits the land from the highest surface to the lowest, and each cell passes its
water on to the cell it points at. A river is just a cell that many cells' water has passed through.

## Ties and order

In C#, as in Python, two cells can be equally high. The generator then takes them in *reading order* (row by row,
left to right). If the port took them in another order, a river could leave a lake on another side and the whole
valley below would differ. So the port keeps that order everywhere: `OrderBy` in C# is *stable* (equal items keep
the order they had), like NumPy's stable sort, and the flood's queue sorts on `(level, order)`, a tuple where the
second number breaks ties.

## Climate

`Climate.Temperature` is warm in the south, cold in the north, and 6.5 degrees colder for each 1000 metres up.
`Climate.Rainfall` follows the wind (from the west by default) along each row: air picks up wetness over the sea and
drops it as rain when it climbs, so the far side of a mountain lies in a rain shadow. A little noise
(`Noise.FractalAxes`) keeps it from looking ruled.

## Erosion

`Erosion.Erode` runs nine rounds on a smaller copy of the map (192 cells across, so a big world takes no longer than a
small one). Each round finds the rivers, cuts them into the land (`CutRivers`: more water cuts deeper, by the square
root of the flow) and lets slopes creep (`Creep`: each cell moves a little towards the average of its four
neighbours). The change is then blended back onto the full map. After the fjords, `SiltLakes` fills lakes shallower
than `silted_depth`: real shallow lakes fill with mud.

## Fjords

`Fjords.Carve` looks for coasts colder than `fjord_cold` degrees where a valley climbs steeply inland
(`fjord_mountain` metres within `fjord_length`). It cuts a winding channel up the valley (`Wander`), smooths its
line (Chaikin's corner cutting: each corner is replaced by two points a quarter of the way along), and keeps fjords at
least `fjord_spacing` apart.

## The tests

`tests/MakerWaterTests.cs` reads small grids the generator saved for one world (seed 23, 96 × 96, made by
`tests/fixtures/make_port_water.py` into `tests/fixtures/port/water/`). They are compressed lists of `double`s; the
test unpacks them with `GZipStream` and `BitConverter.ToDouble`. Given the generator's heights before each stage,
the C# port must give the generator's heights after it: erosion, fjords (same mouths, same cells), silting, the sea,
the lakes, the temperature, the rain and the flow. All match to the last digit or two of a `double`.

## Exercise

1. Open `content/world/fjords.json` and change `"fjord_cold": 11` to `"fjord_cold": 20`, so warmer coasts get
   fjords too.
2. In PowerShell, in `D:\Zethrel-Github-Projects\Wardens-Reckoning-game`, run
   `dotnet test --filter MakerWaterTests`.
3. Two tests fail: `Fjords_are_cut_where_the_generator_cuts_them` (the test world now gets other fjords than the
   generator's, which still uses 11) and `The_world_files_hold_the_generators_first_values` (it checks that the file
   holds the generator's 11). The other three pass: they start from heights the generator saved after its fjords.
4. Put 11 back and run the tests again: all pass.

Try the same with `"rounds": 9` in `erosion.json`: which test notices?
