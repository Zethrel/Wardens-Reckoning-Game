// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using System.Globalization;
using System.Text.Json.Nodes;
using WardensReckoning.Maker;

namespace WardensReckoning.Tests;

/// <summary>
/// Step 60, the world maker's plates and heights (library Review 65 K3: the generator's behaviour, checked by
/// measures, not its numbers): the same sums as the generator's north/plates.py, and worlds like the generator's.
/// </summary>
public class PlatesTests
{
    static readonly PlateRules Rules =
        PlateRules.Read(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "content", "world", "plates.json")));

    [Fact]
    public void Given_the_generators_plates_the_heights_are_the_generators()
    {
        // tests/fixtures/make_port_plates.py: the generator shaped seed 7 (64 x 64, no hotspots). The dice differ, so
        // the same seed makes other plates here; given the generator's plates, every height must be the generator's.
        var data = JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "port", "plates.json")))!;
        var plates = data["plates"]!.AsArray().Select(p =>
        {
            var v = p!.AsArray().Select(n => n!.GetValue<double>()).ToArray();
            return new Plate(v[0], v[1], v[2], v[3], v[4], v[5]);
        }).ToList();
        var shape = Plates.ShapeWorld(64, 64, 7, "small", Rules with { Hotspots = 0 }, givenPlates: plates);
        var rows = data["heights"]!.AsArray();
        for (int r = 0; r < 64; r++)
            for (int c = 0; c < 64; c++)
            {
                double expected = double.Parse((string)rows[r]![c]!, CultureInfo.InvariantCulture);
                Assert.True(Math.Abs(expected - shape.Heights[r, c]) < 1e-12, $"({c}, {r}): {shape.Heights[r, c]} not {expected}");
            }
        var volcanoes = data["volcanoes"]!.AsArray().Select(v => ((int)v![0]!, (int)v[1]!, (string)v[2]!, (string)v[3]!, (bool)v[4]!));
        Assert.Equal(volcanoes, shape.Volcanoes.Select(v => (v.X, v.Y, v.Kind, v.Origin, v.Active)));
    }

    [Theory]
    [InlineData(7)]
    [InlineData(11)]
    [InlineData(23)]
    [InlineData(42)]
    [InlineData(5)]
    [InlineData(99)]
    [InlineData(123)]
    public void Worlds_measure_like_the_generators(long seed)
    {
        // The generator's shaped worlds on the same seeds (before erosion): land 0.31 to 0.35 of the map, mountains
        // 1 to 12 % of the land, 16 to 34 volcanoes, 7 plates. The port's worlds are other worlds, so the ranges are a
        // little wider.
        var shape = Plates.ShapeWorld(256, 256, seed, "small", Rules);
        var heights = shape.Heights.Cast<double>().ToArray();
        Assert.All(heights, h => Assert.InRange(h, 0, 1));
        Assert.Equal(0, heights.Min());
        Assert.Equal(1, heights.Max());
        var land = heights.Where(h => h > 0.45).ToArray();
        Assert.InRange(land.Length / (double)heights.Length, 0.29, 0.37);
        Assert.InRange(land.Count(h => (h - 0.45) / 0.55 >= 0.3) / (double)land.Length, 0.005, 0.2);
        Assert.InRange(shape.Volcanoes.Count, 10, 50);
        Assert.Equal(7, shape.Plates.Count);
        // The map's very edge is always sea.
        for (int i = 0; i < 256; i++)
            Assert.True(shape.Heights[0, i] < 0.45 && shape.Heights[255, i] < 0.45 && shape.Heights[i, 0] < 0.45 && shape.Heights[i, 255] < 0.45);
    }

    [Fact]
    public void The_same_seed_always_gives_the_same_world_and_another_seed_another()
    {
        var first = Plates.ShapeWorld(96, 96, 42, "small", Rules);
        var again = Plates.ShapeWorld(96, 96, 42, "small", Rules);
        var other = Plates.ShapeWorld(96, 96, 43, "small", Rules);
        Assert.Equal(first.Heights.Cast<double>(), again.Heights.Cast<double>());
        Assert.NotEqual(first.Heights.Cast<double>(), other.Heights.Cast<double>());
    }

    [Fact]
    public void A_bigger_map_draws_the_same_world_finer()
    {
        // Everything is worked out in world units: at twice the size, a cell of the small map covers four of the big
        // one, and they are land or sea alike (nearly everywhere: the coast's own cells may fall either way).
        var small = Plates.ShapeWorld(128, 128, 11, "small", Rules);
        var big = Plates.ShapeWorld(256, 256, 11, "small", Rules);
        int same = 0;
        for (int r = 0; r < 128; r++)
            for (int c = 0; c < 128; c++)
                if (small.Heights[r, c] > 0.45 == big.Heights[2 * r, 2 * c] > 0.45)
                    same++;
        Assert.True(same / (128.0 * 128) > 0.95, same + " of 16384 cells alike");
    }

    [Fact]
    public void Plates_json_holds_the_generators_first_values()
    {
        Assert.Equal(0.32, Rules.LandShare);
        Assert.Equal((1.0, 7), Rules.Worlds["small"]);
        Assert.Equal((3, 7), Rules.ChainLength);
        Assert.Throws<InvalidDataException>(() => PlateRules.Read("{\"worlds\": {}}"));
    }
}
