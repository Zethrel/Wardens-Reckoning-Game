// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using System.Text.Json.Nodes;
using WardensReckoning.Maker;

namespace WardensReckoning.Tests;

/// <summary>
/// Step 64b: a map finer than the history's grid (256 × 256 on a grid of 128 regions). The history's world is put back
/// on the map's cells as the generator's coarse.FineView puts it: each town on its region's best site, the mines and
/// named places, the routes, and who holds and farms each cell with its borders bent by noise
/// (tests/fixtures/make_port_start.py, given 256: port/start-256).
/// </summary>
public class MakerFineTests
{
    static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "fixtures", "port", "start-256");
    static readonly JsonObject Export = MakerStartTests.Load(Folder);
    static readonly JsonNode Given_ = JsonNode.Parse(File.ReadAllText(Path.Combine(Folder, "given.json")))!;
    static readonly WorldRules Rules = WorldRules.Read(Path.Combine(AppContext.BaseDirectory, "content", "world"));
    static readonly Lazy<MadeWorld> Made = new(() => WorldMaker.Make(19, 256, "small", Rules, new Given(
        Given_["starters"]!.AsArray().Select(s => new Starter((string)s![0]!, (int)s[1]!, (int)s[2]!, (int)s[3]!)).ToList(),
        Given_["deposit_sizes"]!.AsArray().Select(v => v!.GetValue<double>()).ToList(), MakerStartTests.GivenShape(Folder, Given_))));
    static readonly Lazy<JsonObject> Written = new(() => WorldFile.Data(Made.Value, 5));

    static string Cells(JsonNode? node) => node!.ToJsonString();

    [Fact]
    public void The_history_runs_on_regions_twice_as_wide_as_a_map_cell()
    {
        Assert.Equal(2, Made.Value.Land.Factor);
        Assert.Equal((int)Export["history_factor"]!, (int)Written.Value["history_factor"]!);
    }

    [Fact]
    public void Every_town_stands_on_the_generators_map_cell()
    {
        Assert.Equal(Export["settlements"]!.AsArray().Select(s => $"{s!["x"]},{s["y"]} {s["population"]} {s["culture"]}"),
                     Written.Value["settlements"]!.AsArray().Select(s => $"{s!["x"]},{s["y"]} {s["population"]} {s["culture"]}"));
    }

    [Fact]
    public void The_mines_places_and_routes_are_on_the_generators_cells()
    {
        Assert.Equal(Export["mines"]!.AsArray().Select(m => $"{m!["x"]},{m["y"]}"), Written.Value["mines"]!.AsArray().Select(m => $"{m!["x"]},{m["y"]}"));
        Assert.Equal(Export["places"]!.AsArray().Where(p => (string)p!["kind"]! is "river" or "lake" or "peak").Select(p => $"{p!["kind"]} {p["x"]},{p["y"]}"),
                     Written.Value["places"]!.AsArray().Select(p => $"{p!["kind"]} {p["x"]},{p["y"]}"));
        Assert.Equal(Export["routes"]!.AsArray().Select(r => $"{r!["a"]}-{r["b"]} {Cells(r["cells"])}"),
                     Written.Value["routes"]!.AsArray().Select(r => $"{r!["a"]}-{r["b"]} {Cells(r["cells"])}"));
    }

    [Theory]
    [InlineData("factions")]
    [InlineData("farms")]
    public void Who_holds_and_farms_each_cell_has_the_generators_bent_borders(string grid)
    {
        var bytes = MakerStartTests.Bytes(Folder, grid + ".u2.gz");
        var theirs = Enumerable.Range(0, bytes.Length / 2).Select(i => (int)BitConverter.ToUInt16(bytes, 2 * i)).ToArray();
        var mine = WorldFile.GridValues(Made.Value)[grid];
        Assert.Equal(theirs.Length, mine.Length);
        int differ = theirs.Zip(mine).Count(p => p.First != p.Second);
        Assert.True(differ == 0, differ + " cells differ");
    }
}

/// <summary>Step 64b: whole worlds, made and run through their history by the game (WorldMaker.MakeWithHistory).</summary>
public class MakerHistoryTests
{
    static readonly WorldRules Rules = WorldRules.Read(Path.Combine(AppContext.BaseDirectory, "content", "world"));
    static string Folder(string name) => Path.Combine(Path.GetTempPath(), "wr-" + name + "-" + Environment.ProcessId);

    [Fact]
    public void A_world_is_made_and_runs_its_years_telling_each_one()
    {
        var told = new List<int>();
        var game = WorldMaker.MakeWithHistory(3, 4, 128, "small", 25, Rules, Folder("history"), told.Add);
        Assert.Equal(Enumerable.Range(1, 25), told);
        Assert.Equal(25, game.Year);
        Assert.Equal(25, game.World.Years);
        Assert.Contains(game.Factions, f => f.People > 0);
    }

    [Fact]
    public void The_same_two_seeds_make_the_same_world_and_the_same_years()
    {
        var a = WorldMaker.MakeWithHistory(8, 9, 96, "small", 20, Rules, Folder("same-a"));
        var b = WorldMaker.MakeWithHistory(8, 9, 96, "small", 20, Rules, Folder("same-b"));
        Assert.Equal(a.Towns.Select(t => (t.X, t.Y, t.People, t.Holder, t.Ruined)), b.Towns.Select(t => (t.X, t.Y, t.People, t.Holder, t.Ruined)));
        Assert.Equal(a.Events.Select(e => e.Text), b.Events.Select(e => e.Text));
        Assert.Equal(File.ReadAllText(Path.Combine(Folder("same-a"), "world.json")), File.ReadAllText(Path.Combine(Folder("same-b"), "world.json")));
    }

    [Fact]
    public void Another_history_seed_gives_the_same_land_and_another_history()
    {
        var a = WorldMaker.MakeWithHistory(8, 9, 96, "small", 20, Rules, Folder("other-a"));
        var b = WorldMaker.MakeWithHistory(8, 10, 96, "small", 20, Rules, Folder("other-b"));
        Assert.Equal(File.ReadAllBytes(Path.Combine(Folder("other-a"), "height.png")), File.ReadAllBytes(Path.Combine(Folder("other-b"), "height.png")));
        Assert.NotEqual(a.Events.Select(e => e.Text), b.Events.Select(e => e.Text));
    }

    [Fact]
    public void A_world_256_cells_across_lands_near_the_generators_measures()
    {
        // The generator's reference worlds (its docs/port-reference.md): land about a third of the map, 50 to 120 towns
        // alive after 300 years and 4 to 16 factions, or none at all (some worlds die out: K12, step 64c). The game's
        // own measures for the seven reference seeds are in docs/port-measures.md.
        var game = WorldMaker.MakeWithHistory(11, 11, 256, "small", 300, Rules, Folder("measure"));
        var water = game.World.Grid("water");
        double land = water.Values.Count(v => v != 1) / (double)water.Values.Length;
        Assert.InRange(land, 0.28, 0.38);
        int alive = game.Towns.Count(t => !t.Ruined);
        Assert.InRange(alive, 40, 140);
        Assert.InRange(game.Factions.Count(f => f.People > 0), 3, 24);
    }
}
