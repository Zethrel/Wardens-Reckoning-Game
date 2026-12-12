// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using System.IO.Compression;
using System.Text.Json.Nodes;
using WardensReckoning.Maker;

namespace WardensReckoning.Tests;

/// <summary>
/// Step 61, the world maker's erosion, fjords, water and climate: given the generator's heights, the same land, sea,
/// lakes, rain, warmth and rivers as the generator (tests/fixtures/make_port_water.py: seed 23, 96 × 96).
/// </summary>
public class MakerWaterTests
{
    static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "fixtures", "port", "water");
    static readonly JsonNode Meta = JsonNode.Parse(File.ReadAllText(Path.Combine(Folder, "meta.json")))!;
    static readonly long Seed = (long)Meta["seed"]!;
    static readonly double Cell = (double)Meta["cell"]!;
    static string Content(string file) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "content", "world", file));
    static readonly ClimateRules Climate_ = ClimateRules.Read(Content("climate.json"));
    static readonly LakeRules Lakes = LakeRules.Read(Content("lakes.json"));
    static readonly ErosionRules ErosionRules_ = ErosionRules.Read(Content("erosion.json"));
    static readonly FjordRules FjordRules_ = FjordRules.Read(Content("fjords.json"));

    // A grid the generator saved: little-endian doubles, row after row, gzipped.
    static double[,] Load(string name)
    {
        using var file = File.OpenRead(Path.Combine(Folder, name + ".f64.gz"));
        using var unzipped = new GZipStream(file, CompressionMode.Decompress);
        using var bytes = new MemoryStream();
        unzipped.CopyTo(bytes);
        var b = bytes.ToArray();
        int n = (int)Math.Sqrt(b.Length / 8);
        var grid = new double[n, n];
        for (int i = 0; i < n * n; i++)
            grid[i / n, i % n] = BitConverter.ToDouble(b, i * 8);
        return grid;
    }

    // Every cell within `tolerance` (a share of the value's size, at least `tolerance` itself).
    static void Same(double[,] expected, double[,] actual, double tolerance, string what)
    {
        for (int r = 0; r < expected.GetLength(0); r++)
            for (int c = 0; c < expected.GetLength(1); c++)
                Assert.True(Math.Abs(expected[r, c] - actual[r, c]) <= tolerance * Math.Max(1, Math.Abs(expected[r, c])),
                            $"{what} ({c}, {r}): {actual[r, c]} not {expected[r, c]}");
    }

    [Fact]
    public void Erosion_wears_the_land_as_the_generator_does()
    {
        var heights = Load("shape");
        var (_, rain) = Erosion.Erode(heights, 0.45, Cell, Climate_, Lakes, ErosionRules_, Seed);
        Same(Load("eroded"), heights, 1e-12, "height");
        // The rain guess is blended in another order of sums: alike to the last few digits.
        Same(Load("rainguess"), rain!, 1e-9, "rain guess");
    }

    [Fact]
    public void Fjords_are_cut_where_the_generator_cuts_them()
    {
        var heights = Load("dried");
        var fjords = Fjords.Carve(heights, 0.45, Cell, Climate_, FjordRules_, Seed);
        Same(Load("fjorded"), heights, 1e-12, "height");
        var expected = Meta["fjords"]!.AsArray();
        Assert.Equal(expected.Count, fjords.Count);
        Assert.True(fjords.Count > 0, "the test world has fjords");
        for (int i = 0; i < fjords.Count; i++)
        {
            Assert.Equal(((int)expected[i]![0]!, (int)expected[i]![1]!), (fjords[i].X, fjords[i].Y));
            Assert.Equal(expected[i]![2]!.AsArray().Select(c => ((int)c![0]!, (int)c[1]!)), fjords[i].Cells);
        }
    }

    [Fact]
    public void The_sea_lakes_rain_warmth_and_rivers_are_the_generators()
    {
        var heights = Load("fjorded");
        var water = Water.ShapeWater(heights, 0.45);
        Assert.Equal((int)Meta["silted"]!, Erosion.SiltLakes(heights, water, ErosionRules_.SiltedDepth));
        Same(Load("silted"), heights, 0, "height");
        Assert.Equal((int)Meta["ocean"]!, water.Ocean.Cast<bool>().Count(b => b));
        Assert.Equal(Meta["lakes"]!.AsArray().Select(l => l!.AsArray().Select(c => ((int)c![0]!, (int)c[1]!)).ToList()),
                     water.Lakes);
        var temperature = Climate.Temperature(heights, 0.45, Climate_);
        var rainfall = Climate.Rainfall(heights, water, 0.45, Climate_, Seed);
        Same(Load("temperature"), temperature, 0, "temperature");
        Same(Load("rainfall"), rainfall, 0, "rain");
        Water.AddFlow(water, rainfall, temperature, Lakes);
        Same(Load("flow"), water.Flow!, 1e-12, "flow");
    }

    [Fact]
    public void Water_runs_downhill_to_the_sea_and_every_hollow_is_filled()
    {
        // On a made-up valley: a bowl inside land is a lake filled to its rim, and every land cell's water leaves it.
        int n = 9;
        var heights = new double[n, n];
        for (int r = 0; r < n; r++)
            for (int c = 0; c < n; c++)
                heights[r, c] = r == 0 || c == 0 || r == n - 1 || c == n - 1 ? 0.3 : 0.6;
        heights[4, 4] = 0.5;                            // a hollow, its rim at 0.6
        var water = Water.ShapeWater(heights, 0.45);
        Assert.Single(water.Lakes);
        Assert.Equal(new[] { (4, 4) }, water.Lakes[0]);
        Assert.True(water.Surface[4, 4] >= 0.6);
        Assert.True(water.Ocean[0, 0] && !water.Ocean[4, 4]);
        Water.AddFlow(water);
        Assert.All(Enumerable.Range(0, n * n).Where(i => !water.Ocean[i / n, i % n]),
                   i => Assert.True(water.Steps[i / n, i % n] >= 0, "land cell " + i + " has a way down"));
    }

    [Fact]
    public void The_world_files_hold_the_generators_first_values()
    {
        Assert.Equal("west", Climate_.WindFrom);
        Assert.Equal(6000, Climate_.PeakHeightMetres);
        Assert.Equal(9, ErosionRules_.Rounds);
        Assert.Equal(11, FjordRules_.Cold);
        Assert.Throws<InvalidDataException>(() => ClimateRules.Read("{\"north_temperature\": 5}"));
    }
}
