// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using System.IO.Compression;
using System.Text.Json.Nodes;
using WardensReckoning.Maker;

namespace WardensReckoning.Tests;

/// <summary>
/// Step 64a: the world maker from the plates to the routes in one go (WorldMaker.Make), and the world it writes at
/// year 0, compared with the generator's own export of the same world with its history stopped before year 1
/// (tests/fixtures/make_port_start.py: seed 19, history 5, 128 × 128). The generator's dice (the first factions, the
/// deposits' sizes) are given to the port; the export rounds decimals to 6 places, so the port's are rounded the same.
/// </summary>
public class MakerStartTests
{
    static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "fixtures", "port", "start");
    static readonly JsonObject Export = Load();
    static readonly JsonNode Given_ = JsonNode.Parse(File.ReadAllText(Path.Combine(Folder, "given.json")))!;
    static readonly WorldRules Rules = WorldRules.Read(Path.Combine(AppContext.BaseDirectory, "content", "world"));
    static readonly Lazy<MadeWorld> Made = new(() => WorldMaker.Make(19, 128, "small", Rules, new Given(
        Given_["starters"]!.AsArray().Select(s => new Starter((string)s![0]!, (int)s[1]!, (int)s[2]!, (int)s[3]!)).ToList(),
        Given_["deposit_sizes"]!.AsArray().Select(v => v!.GetValue<double>()).ToList(), GivenShape())));

    static byte[] Bytes(string name) => Bytes(Folder, name);

    internal static byte[] Bytes(string folder, string name)
    {
        using var file = File.OpenRead(Path.Combine(folder, name));
        using var unzipped = new GZipStream(file, CompressionMode.Decompress);
        using var bytes = new MemoryStream();
        unzipped.CopyTo(bytes);
        return bytes.ToArray();
    }

    static Shape GivenShape() => GivenShape(Folder, Given_);

    /// <summary>The generator's land, as its plates shaped it (the plates are its dice).</summary>
    internal static Shape GivenShape(string folder, JsonNode given)
    {
        var b = Bytes(folder, "heights.f64.gz");
        var faults = Bytes(folder, "faults.u1.gz");
        int n = (int)Math.Sqrt(faults.Length);
        var heights = new double[n, n];
        var faultGrid = new bool[n, n];
        for (int i = 0; i < n * n; i++)
        {
            heights[i / n, i % n] = BitConverter.ToDouble(b, i * 8);
            faultGrid[i / n, i % n] = faults[i] != 0;
        }
        var empty = new int[0, 0];
        var none = new double[0, 0];
        return new Shape
        {
            Heights = heights, Faults = faultGrid, Cell = (double)given["cell"]!,
            Volcanoes = given["volcanoes"]!.AsArray().Select(v => new Volcano((int)v![0]!, (int)v[1]!, (string)v[2]!, (string)v[3]!, (bool)v[4]!)).ToList(),
            Plate = empty, Other = empty, Gap = none, Push = none, Slide = none, Crust = none, Plates = new List<Plate>(),
        };
    }

    static JsonObject Load() => Load(Folder);

    internal static JsonObject Load(string folder)
    {
        using var file = File.OpenRead(Path.Combine(folder, "world.json.gz"));
        using var unzipped = new GZipStream(file, CompressionMode.Decompress);
        return JsonNode.Parse(unzipped)!.AsObject();
    }

    /// <summary>A number as the export writes it: rounded to 6 places.</summary>
    internal static string R(double v) => Math.Round(v, 6, MidpointRounding.ToEven).ToString("R", System.Globalization.CultureInfo.InvariantCulture);
    internal static string R(JsonNode? v) => v == null ? "null" : R(v.GetValue<double>());

    [Fact]
    public void The_settlements_are_the_generators()
    {
        var places = Made.Value.Settled.Settlements;
        Assert.Equal(Export["settlements"]!.AsArray().Select(s => $"{s!["x"]} {s["y"]} {R(s["score"])} {s["land"]} {R(s["food"])} {s["capacity"]} {s["population"]} {s["culture"]?.ToString() ?? "null"}"),
                     places.Select(s => $"{s.X} {s.Y} {R(s.Score)} {s.Land} {R(s.Food)} {s.Capacity} {s.Population} {s.Culture?.ToString() ?? "null"}"));
    }

    [Fact]
    public void The_factions_mines_and_routes_are_the_generators()
    {
        var made = Made.Value;
        string Sorted(JsonNode? o) => string.Join(" ", o!.AsObject().OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key + "=" + R(p.Value)));
        string Mine<TK>(IEnumerable<KeyValuePair<TK, double>> d) => string.Join(" ", d.Select(p => (p.Key!.ToString()!, p.Value))
            .OrderBy(p => p.Item1, StringComparer.Ordinal).Select(p => p.Item1 + "=" + R(p.Value)));
        Assert.Equal(Export["factions"]!.AsArray().Select(f => string.Join(" | ", (string)f!["name"]!, (string)f["path"]!, Sorted(f["values"]),
                         Sorted(f["land_shares"]), f["capital"]!.ToJsonString(), f["land"], f["population"], R(f["metal_supply"]),
                         R(f["metal_need"]), Sorted(f["border"]), Sorted(f["opinions"]), f["people"])),
                     made.Powers.Factions.Select(f => string.Join(" | ", f.Name, f.Path, Mine(f.Traits), Mine(f.LandShares), f.Capital,
                         f.Land, f.Population, R(f.MetalSupply), R(f.MetalNeed),
                         Mine(f.Border.Select(b => new KeyValuePair<int, double>(b.Key, b.Value))), Mine(f.Opinions), f.People)));
        Assert.Equal(Export["mines"]!.AsArray().Select(m => $"{m!["x"]},{m["y"]} {R(m["metal"])} {m["owner"]?.ToString() ?? "null"}"),
                     made.Powers.Deposits.Select(d => $"{d.X},{d.Y} {R(d.Metal)} {(d.Owner < 0 ? "null" : d.Owner.ToString())}"));
        Assert.Equal(Export["routes"]!.AsArray().Select(r => $"{r!["a"]}-{r["b"]} {R(r["cost"])} {r["cells"]!.ToJsonString()}"),
                     made.Routes.Select(r => $"{r.A}-{r.B} {R(r.Cost)} [{string.Join(",", r.Cells.Select(c => $"[{c.X},{c.Y}]"))}]"));
    }

    static readonly Lazy<JsonObject> Written = new(() => WorldFile.Data(Made.Value, 5));

    /// <summary>`node` as JSON text with every object's keys sorted and every decimal rounded to 6 places, so the
    /// generator's file and the port's compare whatever order the keys were written in. Names (the dice's) are left out
    /// where `names` says.</summary>
    static string Canon(JsonNode? node, bool names = true)
    {
        switch (node)
        {
            case null: return "null";
            case JsonObject o:
                return "{" + string.Join(",", o.Where(p => names || p.Key != "name").OrderBy(p => p.Key, StringComparer.Ordinal)
                                                .Select(p => p.Key + ":" + Canon(p.Value, names))) + "}";
            case JsonArray a: return "[" + string.Join(",", a.Select(v => Canon(v, names))) + "]";
            default:
                var v = node.AsValue();
                if (v.TryGetValue(out double d) && v.GetValueKind() == System.Text.Json.JsonValueKind.Number)
                    return R(d);
                return v.ToJsonString();
        }
    }

    [Theory]
    [InlineData("biomes", true)]
    [InlineData("peoples", true)]
    [InlineData("settlements", false)]
    [InlineData("routes", true)]
    [InlineData("mines", false)]
    [InlineData("volcanoes", true)]
    [InlineData("coasts", true)]
    [InlineData("landforms", true)]
    [InlineData("paths", true)]
    [InlineData("population", true)]
    [InlineData("geology", true)]
    [InlineData("races", true)]
    [InlineData("faction_races", true)]
    [InlineData("history_factor", true)]
    [InlineData("metres_per_cell", true)]
    [InlineData("pictures", true)]
    [InlineData("sea_level", true)]
    [InlineData("peak_metres", true)]
    [InlineData("grids", true)]
    public void World_json_is_the_generators(string key, bool names) =>
        Assert.Equal(Canon(Export[key], names), Canon(Written.Value[key], names));

    [Theory]
    [InlineData("memory")]
    [InlineData("words")]
    [InlineData("history_columns")]
    [InlineData("mines")]
    [InlineData("grid")]
    [InlineData("land")]
    [InlineData("marks")]
    [InlineData("waiting")]
    [InlineData("chokepoints")]
    [InlineData("suspicion")]
    [InlineData("happenings")]
    [InlineData("underworld")]
    [InlineData("newcomers")]
    [InlineData("drift_targets")]
    public void The_continuation_is_the_generators(string key) =>
        Assert.Equal(Canon(Export["continue"]![key]), Canon(Written.Value["continue"]![key]));

    [Fact]
    public void The_settings_are_the_generators_and_the_games_own_empty_world()
    {
        // Step 64c: the game adds what the generator has not got (Review 65 K12): the module for newcomers and the
        // floor, and the chronicle's two kinds of entry for them.
        var mine = Written.Value["continue"]!["settings"]!.DeepClone().AsObject();
        Assert.True(mine.Remove("empty_world"));
        foreach (string part in new[] { "NOTABLE", "TEMPLATES" })
            foreach (string kind in new[] { "newcomers_came", "held_on" })
                Assert.True(mine["chronicle"]![part]!.AsObject().Remove(kind), part + " " + kind);
        Assert.Equal(Canon(Export["continue"]!["settings"]), Canon(mine));
    }

    [Fact]
    public void The_towns_carry_the_generators_people_sizes_and_what_they_are_near()
    {
        string Town(JsonNode? t) => $"{R(t!["people"])} {t["size"]} {t["low_years"]} {t["hungry"]} {Canon(t["near"])}";
        Assert.Equal(Export["continue"]!["towns"]!.AsArray().Select(Town), Written.Value["continue"]!["towns"]!.AsArray().Select(Town));
    }

    [Fact]
    public void The_places_are_the_generators_rivers_lakes_and_peak()
    {
        // The generator's places also hold the regions it names after its history (step 64d).
        var mine = Written.Value["places"]!.AsArray();
        var theirs = Export["places"]!.AsArray().Where(p => (string)p!["kind"]! is "river" or "lake" or "peak").ToList();
        Assert.Equal(theirs.Select(p => Canon(p, names: false)), mine.Select(p => Canon(p, names: false)));
    }

    /// <summary>The decimals of an exact grid (base64 of 8-byte numbers).</summary>
    static double[] Decimals(JsonNode? b64)
    {
        var bytes = Convert.FromBase64String((string)b64!);
        return Enumerable.Range(0, bytes.Length / 8).Select(i => BitConverter.ToDouble(bytes, i * 8)).ToArray();
    }

    static void Close(JsonNode? expected, JsonNode? actual, string what)
    {
        var e = Decimals(expected);
        var a = Decimals(actual);
        Assert.Equal(e.Length, a.Length);
        for (int i = 0; i < e.Length; i++)
            Assert.True(Math.Abs(e[i] - a[i]) <= 1e-12 * Math.Max(1, Math.Abs(e[i])), $"{what} {i}: {a[i]} not {e[i]}");
    }

    [Fact]
    public void Migration_holds_the_generators_scores_heights_and_costs()
    {
        // Written exactly; NumPy's own e^x (the runoff, lesson 63b) can leave a last digit apart, so compared to 12 digits.
        var theirs = Export["continue"]!["migration"]!;
        var mine = Written.Value["continue"]!["migration"]!;
        foreach (var key in new[] { "scores", "heights", "costs", "town_scores" })
            Close(theirs[key], mine[key], key);
        foreach (var part in Settlements.Parts)
            Close(theirs["parts"]![part], mine["parts"]![part], part);
        var tastes = theirs["tastes"]!.AsArray();
        Assert.Equal(tastes.Count, mine["tastes"]!.AsArray().Count);
        for (int i = 0; i < tastes.Count; i++)
        {
            Assert.Equal(Canon(tastes[i]![0]) + Canon(tastes[i]![1]), Canon(mine["tastes"]![i]![0]) + Canon(mine["tastes"]![i]![1]));
            Close(tastes[i]![2], mine["tastes"]![i]![2], "tastes " + i);
        }
        foreach (var key in new[] { "near", "sites", "own_sites", "rifts", "sea_level" })
            Assert.Equal(Canon(theirs[key]), Canon(mine[key]));
    }

    /// <summary>The made world written to a folder, read back as the game reads an export, and its year 0 set up.</summary>
    static readonly Lazy<(World.ExportedWorld World, Sim.Game Game)> Started = new(() =>
    {
        string folder = Path.Combine(Path.GetTempPath(), "wr-start-" + Environment.ProcessId);
        WorldFile.Write(Made.Value, 5, folder);
        var world = World.ExportedWorld.Read(folder);
        var game = new Sim.Game(world, 5);
        Sim.HistoryStart.Begin(game);
        return (world, game);
    });

    [Fact]
    public void The_written_world_reads_back_as_an_export_with_its_grids()
    {
        var (world, _) = Started.Value;
        Assert.Equal(0, world.Years);
        Assert.Equal(Made.Value.Settled.Settlements.Count, world.Towns.Count);
        var biomes = world.Grid("biomes");
        Assert.Equal(128, biomes.Width);
        for (int y = 0; y < 128; y += 7)
            for (int x = 0; x < 128; x += 5)
                Assert.Equal(Made.Value.Biomes[y, x] + 1, biomes[x, y]);
        Assert.Equal((int)Math.Round(Math.Clamp(Made.Value.Heights[60, 61], 0, 1) * 65535), world.Grid("height")[61, 60]);
    }

    [Fact]
    public void Year_0_gives_every_faction_the_generators_government_values_prejudices_belief_and_nature()
    {
        var game = Started.Value.Game;
        string Sorted(JsonNode? o) => string.Join(" ", o!.AsObject().OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key + "=" + R(p.Value)));
        string Mine(IReadOnlyDictionary<string, double> d) => string.Join(" ", d.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key + "=" + R(p.Value)));
        Assert.Equal(Export["factions"]!.AsArray().Select(f => string.Join(" | ", (string)f!["government"]!, Sorted(f["values"]),
                         Sorted(f["prejudice"]), (string)f["belief"]!, Sorted(f["nature"]), R(f["grievance"]), f["rulers"])),
                     game.Factions.Select(f => string.Join(" | ", f.Government, Mine(f.Values), Mine(f.Prejudice), f.Belief,
                         Mine(f.Nature), R(f.Grievance), f.RulerCount)));
        Assert.Equal(Export["continue"]!["factions"]!.AsArray().Select(f => Canon(f!["held"]) + " " + Sorted(f["skills"])),
                     game.Factions.Select(f => "[" + string.Join(",", (f.Held ?? new HashSet<string>()).OrderBy(p => p, StringComparer.Ordinal).Select(p => "\"" + p + "\"")) + "] "
                                               + Mine(f.Skills)));
    }

    [Fact]
    public void Year_0_feeds_every_town_by_its_holders_tastes_as_the_generator_does()
    {
        var game = Started.Value.Game;
        Assert.Equal(Export["continue"]!["towns"]!.AsArray().Select(t => Canon(t!["fed_as"]) + " " + Canon(t["yields"])),
                     game.Towns.Select(t => (t.FedAs is var (people, path) ? $"[{people},\"{path}\"]" : "null") + " {"
                         + string.Join(",", t.Yields.OrderBy(y => y.Key, StringComparer.Ordinal).Select(y => y.Key + ":" + R(y.Value))) + "}"));
        Assert.Equal(Export["settlements"]!.AsArray().Select(s => R(s!["food"]) + " " + s["capacity"]),
                     game.Towns.Select(t => R(t.Food) + " " + t.Capacity));
    }

    [Fact]
    public void Year_0_crowns_a_ruler_for_every_faction_with_people_and_raises_the_first_threats()
    {
        var game = Started.Value.Game;
        var settings = Started.Value.World.Data["continue"]!["settings"]!;
        foreach (var faction in game.Factions)
        {
            Assert.Equal(faction.People > 0, faction.Ruler != null);
            if (faction.Ruler is not { } ruler)
                continue;
            Assert.False(string.IsNullOrEmpty(ruler.Name));
            Assert.Equal(0, ruler.Since);
            Assert.All(ruler.Traits.Values, v => Assert.InRange(v, 0.0, 1.0));
        }
        Assert.Equal(game.Factions.Count(f => f.Ruler != null), game.Events.Count(e => e.What == "first_ruler"));
        int atStart = (int)settings["threats"]!["THREATS_AT_START"]!;
        Assert.InRange(game.Threats.Count, 1, atStart);
        Assert.All(game.Threats, t => Assert.Equal(0, t.Risen));
    }

    [Fact]
    public void A_made_world_runs_its_years_in_the_game()
    {
        string folder = Path.Combine(Path.GetTempPath(), "wr-years-" + Environment.ProcessId);
        WorldFile.Write(Made.Value, 5, folder);
        var game = new Sim.Game(World.ExportedWorld.Read(folder), 5);
        Sim.HistoryStart.Begin(game);
        for (int year = 0; year < 30; year++)
            Sim.YearCore.RunYear(game);
        Assert.Equal(30, game.Year);
        Assert.Contains(game.Towns, t => !t.Ruined && t.People > 0);
    }
}
