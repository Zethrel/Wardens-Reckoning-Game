// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using System.IO.Compression;
using System.Text.Json.Nodes;
using WardensReckoning.Maker;

namespace WardensReckoning.Tests;

/// <summary>
/// Step 63, the peoples (part a): the races' homelands and the settlements are checked on the land worlds
/// (MakerLandTests); here the history's world, worked out region by region from a map twice as fine, and the
/// settlements on it (tests/fixtures/make_port_history.py: seed 19, 256 × 256, 128 regions).
/// </summary>
public class MakerPeopleTests
{
    static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "fixtures", "port", "history");
    static readonly JsonNode Meta = JsonNode.Parse(File.ReadAllText(Path.Combine(Folder, "meta.json")))!;
    static string Content(string file) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "content", "world", file));

    static byte[] Bytes(string name)
    {
        using var file = File.OpenRead(Path.Combine(Folder, name + ".gz"));
        using var unzipped = new GZipStream(file, CompressionMode.Decompress);
        using var bytes = new MemoryStream();
        unzipped.CopyTo(bytes);
        return bytes.ToArray();
    }

    static double[,] Doubles(string name)
    {
        var b = Bytes(name);
        int n = (int)Math.Sqrt(b.Length / 8);
        var grid = new double[n, n];
        for (int i = 0; i < n * n; i++)
            grid[i / n, i % n] = BitConverter.ToDouble(b, i * 8);
        return grid;
    }

    /// <summary>Grids of true and false, one per place, stacked in the order meta.json lists the places.</summary>
    static Dictionary<string, bool[,]> Layers(string name)
    {
        var b = Bytes(name);
        var kinds = Meta["places"]!.AsArray().Select(k => (string)k!).ToList();
        int n = (int)Math.Sqrt(b.Length / kinds.Count);
        var layers = new Dictionary<string, bool[,]>();
        for (int k = 0; k < kinds.Count; k++)
        {
            var grid = new bool[n, n];
            for (int i = 0; i < n * n; i++)
                grid[i / n, i % n] = b[k * n * n + i] != 0;
            layers[kinds[k]] = grid;
        }
        return layers;
    }

    static void Same(double[,] expected, double[,] actual, string what)
    {
        Assert.Equal(expected.GetLength(0), actual.GetLength(0));
        for (int r = 0; r < expected.GetLength(0); r++)
            for (int c = 0; c < expected.GetLength(1); c++)
                Assert.True(Math.Abs(expected[r, c] - actual[r, c]) <= 1e-12 * Math.Max(1, Math.Abs(expected[r, c])),
                            $"{what} ({c}, {r}): {actual[r, c]} not {expected[r, c]}");
    }

    static double[,] AsDoubles<T>(T[,] g, Func<T, double> f)
    {
        var d = new double[g.GetLength(0), g.GetLength(1)];
        for (int r = 0; r < g.GetLength(0); r++)
            for (int c = 0; c < g.GetLength(1); c++)
                d[r, c] = f(g[r, c]);
        return d;
    }

    static List<Homeland> Homes(string key) =>
        Meta[key]!.AsArray().Select(h => new Homeland((int)h![0]!, (int)h[1]!, (string)h[2]!)).ToList();

    static HistoryLand Shrunk()
    {
        var faults = Bytes("faults");
        int n = (int)Math.Sqrt(faults.Length);
        var faultGrid = new bool[n, n];
        for (int i = 0; i < n * n; i++)
            faultGrid[i / n, i % n] = faults[i] != 0;
        var volcanoes = Meta["volcanoes"]!.AsArray()
            .Select(v => new Volcano((int)v![0]!, (int)v[1]!, (string)v[2]!, (string)v[3]!, (bool)v[4]!)).ToList();
        var history = HistoryRules.Read(Content("history.json"));
        int f = HistoryWorld.Factor((int)Meta["size"]!, 1.0, history.HistoryGrid);
        Assert.Equal((int)Meta["factor"]!, f);
        return HistoryWorld.Shrink(f, Doubles("heights"), (double)Meta["cell"]!, faultGrid, volcanoes, Homes("homelands"),
                                   Layers("places"), 0.45, LandCheck.Climate_, LandCheck.Lakes, LandCheck.ErosionRules_,
                                   LandCheck.BiomeRules_, (long)Meta["seed"]!);
    }

    [Fact]
    public void The_history_world_is_the_map_region_by_region_as_the_generator_makes_it()
    {
        var land = Shrunk();
        Assert.Equal(2, land.Factor);
        Same(Doubles("small_heights"), land.Heights, "height");
        Same(Doubles("small_temperature"), land.Temperature, "temperature");
        Same(Doubles("small_rainfall"), land.Rainfall, "rain");
        Same(Doubles("small_flow"), land.Water.Flow!, "flow");
        Same(Doubles("small_biomes"), AsDoubles(land.Biomes, b => b), "biome");
        Assert.Equal(Meta["small_lakes"]!.AsArray().Select(l => l!.AsArray().Select(c => ((int)c![0]!, (int)c[1]!)).ToList()),
                     land.Water.Lakes);
        Assert.Equal(Meta["small_kinds"]!.AsArray().Select(k => (string)k!), land.Water.Kinds!);
        Assert.Equal((double)Meta["small_mineral_reach"]!, land.MineralReach);
        Assert.Equal(Homes("small_homelands"), land.Homelands);
        foreach (var (kind, grid) in Layers("small_places"))
            Same(AsDoubles(grid, b => b ? 1 : 0), AsDoubles(land.Places[kind], b => b ? 1 : 0), kind);
    }

    [Fact]
    public void The_settlements_on_the_history_world_are_the_generators()
    {
        var land = Shrunk();
        var rules = LandCheck.SettlementRules_;
        var settled = Settlements.Build(land.Heights, land.Water, land.Temperature, land.Biomes, LandCheck.BiomeRules_, 0.45,
                                        LandCheck.Climate_.PeakHeightMetres, rules, (long)Meta["seed"]!, 1.0, LandCheck.Lakes.RiverFlow);
        Same(Doubles("small_scores"), settled.Scores, "site score");
        Same(Doubles("small_owner"), AsDoubles(settled.Owner, o => o), "holder");
        var expected = Meta["settlements"]!.AsArray().Select(t => t!.AsArray().Select(v => v!.GetValue<double>()).ToArray()).ToList();
        Assert.Equal(expected.Count, settled.Settlements.Count);
        for (int i = 0; i < expected.Count; i++)
        {
            var t = settled.Settlements[i];
            Assert.Equal(expected[i], new double[] { t.X, t.Y, t.Score, t.Land, t.Food, t.Capacity, t.Population });
        }
        int reach = Math.Max(1, Settlements.DistanceCells(rules.MinDistance, land.Heights.GetLength(1), land.Heights.GetLength(0)) / 2);
        var near = HistoryWorld.NearPlaces(land.Places, reach);
        foreach (var (kind, grid) in Layers("small_near"))
            Same(AsDoubles(grid, b => b ? 1 : 0), AsDoubles(near[kind], b => b ? 1 : 0), "near " + kind);
    }

    [Fact]
    public void A_map_no_finer_than_the_regions_is_its_own_history_world()
    {
        Assert.Equal(1, HistoryWorld.Factor(128, 1.0, 128));
        Assert.Equal(1, HistoryWorld.Factor(100, 1.0, 128));
        Assert.Equal(2, HistoryWorld.Factor(256, 1.0, 128));
        Assert.Equal(2, HistoryWorld.Factor(768, 3.0, 128));
        Assert.Equal(16, HistoryWorld.Factor(2048, 1.0, 128));
    }

    [Fact]
    public void Each_settlement_holds_land_and_people_and_none_is_too_close_to_another()
    {
        var land = Shrunk();
        var rules = LandCheck.SettlementRules_;
        var settled = Settlements.Build(land.Heights, land.Water, land.Temperature, land.Biomes, LandCheck.BiomeRules_, 0.45,
                                        LandCheck.Climate_.PeakHeightMetres, rules, 19, 1.0, LandCheck.Lakes.RiverFlow);
        int apart = Settlements.DistanceCells(rules.MinDistance, 128, 128);
        Assert.Equal(30, settled.Settlements.Count);
        foreach (var t in settled.Settlements)
        {
            Assert.True(t.Land > 0 && t.Population > 0 && t.Population <= t.Capacity, $"{t.X},{t.Y}");
            Assert.Equal(settled.Settlements.IndexOf(t), settled.Owner[t.Y, t.X]);
            Assert.All(settled.Settlements.Where(o => o != t),
                       o => Assert.True(Math.Sqrt((t.X - o.X) * (t.X - o.X) + (t.Y - o.Y) * (t.Y - o.Y)) >= apart));
        }
    }

    [Fact]
    public void The_world_files_hold_the_generators_first_values()
    {
        var races = LandCheck.RaceRules_;
        Assert.Equal(33, races.Races.Count);
        Assert.Equal("human", races.Races[0].Name);
        Assert.Equal("human", races.Races.Single(r => r.Name == "human_bandit").Of);
        Assert.Null(races.Races.Single(r => r.Name == "lich").Lifespan);
        Assert.Equal(new[] { "sea" }, races.Races.Single(r => r.Name == "merfolk").Places);
        Assert.Equal(30, LandCheck.SettlementRules_.MaxSettlements);
        Assert.Equal(3, LandCheck.SettlementRules_.SiteWeights["food"]);
        Assert.Equal(128, HistoryRules.Read(Content("history.json")).HistoryGrid);
        Assert.Equal(200, LandCheck.Lakes.RiverFlow);
        Assert.Throws<InvalidDataException>(() => RaceRules.Read(
            "{\"sea_reach\": 0.03, \"races\": [{\"name\": \"x\", \"group\": \"people\", \"of\": \"nobody\"}]}"));
    }
}
