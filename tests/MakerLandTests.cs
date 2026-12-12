// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using WardensReckoning.Maker;

namespace WardensReckoning.Tests;

/// <summary>
/// Step 62, the rest of the land: dry lands, lake kinds, deltas, biomes, landforms, coasts and geology. Given the
/// generator's inputs at each stage, the C# port gives the generator's outputs (two small worlds the generator saved,
/// tests/fixtures/make_port_land.py; the checking is in MakerLandCheck.cs).
/// </summary>
public class MakerLandTests
{
    static string Fixture(string name) => Path.Combine(AppContext.BaseDirectory, "fixtures", "port", name);

    [Theory]
    [InlineData("land")]
    [InlineData("land-lakes")]
    public void Every_stage_gives_what_the_generator_gives(string world)
    {
        var check = new LandCheck(Fixture(world));
        check.Run();
        Assert.True(check.Problems.Count == 0, string.Join("\n", check.Problems));
    }

    [Fact]
    public void The_test_worlds_hold_every_kind_of_thing_they_check()
    {
        // A check that finds nothing to compare proves nothing: the two worlds between them have each kind.
        var land = new LandCheck(Fixture("land")).Meta;
        var lakes = new LandCheck(Fixture("land-lakes")).Meta;
        Assert.NotEmpty(land["mesas"]!.AsArray());
        Assert.NotEmpty(land["canyons"]!.AsArray());
        Assert.NotEmpty(land["deltas"]!.AsArray());
        Assert.NotEmpty(land["atolls"]!.AsArray());
        Assert.NotEmpty(land["harbours"]!.AsArray());
        var kinds = lakes["balanced"]!["kinds"]!.AsArray().Select(k => (string)k!).ToList();
        Assert.Contains("salt", kinds);
        Assert.Contains("mineral", kinds);
        Assert.NotEmpty(lakes["balanced"]!["salt_flats"]!.AsArray());
    }

    [Fact]
    public void A_lake_the_rain_cannot_keep_full_shrinks_and_turns_salt()
    {
        // A walled bowl in a hot land: its rain cannot make up what the sun takes, so it sinks, leaves a dry bed, and is salt.
        int n = 21;
        var heights = new double[n, n];
        for (int r = 0; r < n; r++)
            for (int c = 0; c < n; c++)
            {
                bool edge = r == 0 || c == 0 || r == n - 1 || c == n - 1;
                double fromMiddle = Math.Max(Math.Abs(r - 10), Math.Abs(c - 10));
                heights[r, c] = edge ? 0.3 : 0.5 + 0.002 * fromMiddle;
            }
        for (int r = 6; r <= 14; r++)                      // the rim, holding a lake inside it
            for (int c = 6; c <= 14; c++)
                if (Math.Max(Math.Abs(r - 10), Math.Abs(c - 10)) == 4)
                    heights[r, c] = 0.6;
        var water = Water.ShapeWater(heights, 0.45);
        var rain = new double[n, n];
        var hot = new double[n, n];
        for (int r = 0; r < n; r++)
            for (int c = 0; c < n; c++)
            {
                rain[r, c] = 1000;              // but hot: most of it dries before it runs off
                hot[r, c] = 30;
            }
        Water.AddFlow(water, rain, hot, LandCheck.Lakes);
        int before = water.Lakes.Sum(l => l.Count);
        Water.BalanceLakes(water, heights, hot, LandCheck.Lakes);
        Assert.NotEmpty(water.Kinds!);
        Assert.All(water.Kinds!, kind => Assert.Equal("salt", kind));       // what is left may lie in more than one pool
        Assert.True(water.Lakes.Sum(l => l.Count) < before, "the lake shrank");
        Assert.True(water.Dried!.Cast<bool>().Any(d => d), "it left a dry bed");
        Assert.True(water.SaltFlats!.Cast<bool>().Any(d => d), "with a salt flat in it");
    }

    [Fact]
    public void Sums_are_added_as_the_generator_adds_them()
    {
        // 0.1 added ten times: one after another gives 0.9999999999999999; Python's sum() and NumPy's sum() give 1.
        var tenths = Enumerable.Repeat(0.1, 10).ToList();
        Assert.Equal(1.0, Grid.PythonSum(tenths));
        Assert.Equal(1.0, Grid.PairwiseSum(tenths));
        Assert.NotEqual(1.0, tenths.Aggregate(0.0, (a, b) => a + b));
    }

    [Fact]
    public void Shelter_is_the_share_of_land_in_the_square_round_a_cell()
    {
        var land = new bool[5, 5];
        land[2, 2] = true;
        var share = Coasts.Shelter(land, 1);
        Assert.Equal(1.0 / 9, share[2, 2], 12);
        Assert.Equal(1.0 / 9, share[1, 1], 12);
        Assert.Equal(0.0, share[0, 0], 12);
    }

    [Fact]
    public void The_world_files_hold_the_generators_first_values()
    {
        Assert.Equal(0.015, LandCheck.LandformRules_.MesaStep);
        Assert.Equal(400, LandCheck.CoastRules_.DeltaFlow);
        Assert.Equal(22, LandCheck.BiomeRules_.Biomes.Count);
        Assert.Equal("glacier", LandCheck.BiomeRules_.Biomes[0].Name);
        Assert.Equal((1500.0, 100000.0), LandCheck.BiomeRules_.Biomes[0].Height);
        Assert.True(LandCheck.BiomeRules_.Biomes.Single(b => b.Name == "bog").Wet);
        Assert.Equal(14, LandCheck.GeologyRules_.Resources.Count);
        Assert.Equal(new[] { "hills", "faults" }, LandCheck.GeologyRules_.Resources[0].Where);
        Assert.Throws<InvalidDataException>(() => GeologyRules.Read(
            "{\"resources\": [{\"name\": \"iron\", \"where\": [\"moon\"], \"count\": 1, \"spacing\": 1}]}"));
    }
}
