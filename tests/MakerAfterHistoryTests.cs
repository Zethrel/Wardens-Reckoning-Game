// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using System.Text.Json.Nodes;
using WardensReckoning.Colony;
using WardensReckoning.Maker;
using WardensReckoning.Sim;
using WardensReckoning.World;

namespace WardensReckoning.Tests;

/// <summary>
/// Step 64d: a made world after its history (AfterHistory): its regions named, its founding sites with their maps,
/// and its history kept as a save beside the year-0 export (the maintainer's option B, 12 December 2026).
/// </summary>
public class MakerAfterHistoryTests
{
    static readonly WorldRules Rules = WorldRules.Read(Path.Combine(AppContext.BaseDirectory, "content", "world"));
    static readonly LocalRules Local = TestContent.Shipped.Local;
    static string Folder(string name) => Path.Combine(Scratch.Root, "after-" + name);

    // One world for most tests: 256 cells (two map cells a region), 60 years.
    static readonly Lazy<Game> Made = new(() =>
        WorldMaker.MakeWithHistory(11, 12, 256, "small", 60, Rules, Folder("world"), local: Local));

    static JsonObject WorldJson(string name) =>
        JsonNode.Parse(File.ReadAllText(Path.Combine(Folder(name), "world.json")))!.AsObject();

    [Fact]
    public void The_regions_are_named_after_the_history_with_names_no_one_has_had()
    {
        var game = Made.Value;
        var places = WorldJson("world")["places"]!.AsArray();
        var regions = places.Where(p => (string)p!["kind"]! is "land" or "island" or "sea" or "ocean" or "range").ToList();
        Assert.NotEmpty(regions);
        Assert.Contains(regions, p => (string)p!["kind"]! == "land");
        var names = places.Select(p => (string)p!["name"]!).ToList();
        Assert.Equal(names.Count, names.Distinct().Count());               // every place its own name
        var taken = game.World.Towns.Select(t => t.Name).Concat(game.Factions.Select(f => f.Name)).ToHashSet();
        Assert.DoesNotContain(regions, p => taken.Contains((string)p!["name"]!));
        Assert.All(regions, p =>
        {
            Assert.InRange((int)p!["x"]!, 0, 255);
            Assert.InRange((int)p["y"]!, 0, 255);
        });
        // The game's own copy of the world has them too.
        Assert.Equal(places.Count, game.World.Data["places"]!.AsArray().Count);
    }

    [Fact]
    public void The_founding_sites_are_free_land_far_apart_with_fresh_water_first()
    {
        var game = Made.Value;
        var rules = SiteRules.Read(Rules.Folder);
        var sites = game.World.FoundingSites;
        Assert.NotEmpty(sites);
        Assert.InRange(sites.Count, 1, rules.Sites);
        Assert.Equal(Enumerable.Range(1, sites.Count), sites.Select(s => s.Site));
        // Fresh water first, then the rest (each group best first).
        Assert.Equal(sites.OrderBy(s => s.FreshWater ? 0 : 1).Select(s => s.Site), sites.Select(s => s.Site));
        foreach (var group in sites.GroupBy(s => s.FreshWater))
            Assert.Equal(group.OrderByDescending(s => s.Score).Select(s => s.Score), group.Select(s => s.Score));

        // On the history's grid: free land, no town too close, and the sites as far apart as towns must be.
        var chosen = AfterHistory.FoundingSites(game, rules);
        Assert.Equal(sites.Count, chosen.Count);
        int spacing = Migration.DistanceCells(game, game.Settings.MinDistance);
        foreach (var (score, x, y) in chosen)
        {
            Assert.True(score >= game.Settings.MinSiteScore);
            Assert.True(game.Grid.Owner[y * game.Grid.Columns + x] < 0);
            Assert.All(game.Towns, t => Assert.True(Migration.Hypot(x - t.HX, y - t.HY) >= spacing));
            Assert.All(chosen.Where(c => (c.X, c.Y) != (x, y)), c => Assert.True(Migration.Hypot(x - c.X, y - c.Y) >= spacing));
        }
    }

    [Fact]
    public void Every_founding_site_has_its_map_on_disk_and_a_colony_can_be_founded_there()
    {
        var game = Made.Value;
        var world = ExportedWorld.Read(Folder("world"));               // read again from disk, as the game will
        Assert.Equal(game.World.FoundingSites, world.FoundingSites);
        var water = world.Grid("water");
        foreach (var site in world.FoundingSites)
        {
            var map = world.LocalMap(site.Site);
            Assert.Equal((site.X, site.Y), (map.X, map.Y));
            Assert.Equal(site.FreshWater, map.FreshWater);
            Assert.Equal(site.Biome, map.Biome);
            Assert.Equal(Local.Size, map.Size);
            if (site.Water == "river")
                Assert.Equal(3, water[site.X, site.Y]);
        }
        var first = world.FoundingSites[0];
        var (colony, _) = Founding.Found(5, Founding.Start(0), TestContent.Real, world.LocalMap(first.Site));
        Assert.NotNull(colony.Ground);
    }

    [Fact]
    public void The_history_is_kept_as_a_save_beside_the_world()
    {
        var game = Made.Value;
        var back = SaveFile.Read(Path.Combine(Folder("world"), AfterHistory.HistoryFile));
        Assert.Equal(60, back.Year);
        Assert.Equal(game.Towns.Select(t => (t.HX, t.HY, t.Population, t.Holder, t.Ruined)),
                     back.Towns.Select(t => (t.HX, t.HY, t.Population, t.Holder, t.Ruined)));
        Assert.Equal(game.Factions.Select(f => f.Name), back.Factions.Select(f => f.Name));
        // It plays on from there as the game it was saved from does.
        YearCore.RunYear(game);
        YearCore.RunYear(back);
        Assert.Equal(game.Towns.Select(t => t.Population), back.Towns.Select(t => t.Population));
    }

    [Fact]
    public void The_same_seeds_name_the_same_regions_and_choose_the_same_sites()
    {
        var a = WorldMaker.MakeWithHistory(8, 9, 128, "small", 15, Rules, Folder("same-a"), local: Local);
        var b = WorldMaker.MakeWithHistory(8, 9, 128, "small", 15, Rules, Folder("same-b"), local: Local);
        Assert.Equal(WorldJson("same-a")["places"]!.ToJsonString(), WorldJson("same-b")["places"]!.ToJsonString());
        Assert.Equal(a.World.FoundingSites, b.World.FoundingSites);
        Assert.Equal(File.ReadAllText(Path.Combine(Folder("same-a"), "local", "site-01.json")),
                     File.ReadAllText(Path.Combine(Folder("same-b"), "local", "site-01.json")));
    }

    [Fact]
    public void Without_the_local_rules_there_are_no_founding_sites_but_the_rest_is_done()
    {
        var game = WorldMaker.MakeWithHistory(8, 9, 128, "small", 5, Rules, Folder("no-local"));
        Assert.Empty(game.World.FoundingSites);
        Assert.True(File.Exists(Path.Combine(Folder("no-local"), AfterHistory.HistoryFile)));
        Assert.Contains(WorldJson("no-local")["places"]!.AsArray(), p => (string)p!["kind"]! == "land");
    }

    [Fact]
    public void A_site_goes_to_running_water_first_then_beside_a_lake_or_the_sea()
    {
        var rules = new SiteRules(24, 5, 70, 90);
        int[,] Water() => new int[5, 5];
        // A river two cells away is not found; one beside is.
        var water = Water();
        water[2, 3] = 3;
        Assert.Equal(((3, 2), ((int, int)?)null, 0.0, "river"), AfterHistory.ToWater(water, new int[5, 5], null, 5, (2, 2), Rules()));
        // A stream (flow at least 5 on land) in the cell itself.
        var flow = new double[5, 5];
        flow[2, 2] = 6;
        Assert.Equal(((2, 2), ((int, int)?)null, 0.0, "stream"), AfterHistory.ToWater(Water(), new int[5, 5], flow, 5, (2, 2), Rules()));
        // A river beats a stream nearer.
        Assert.Equal("river", AfterHistory.ToWater(water, new int[5, 5], flow, 5, (2, 2), Rules()).Water);
        // A fresh lake above: the map moves up, 70 m from the edge; a salt lake does not count.
        var lake = Water();
        lake[1, 2] = 2;
        var lakes = new int[5, 5];
        lakes[1, 2] = 1;
        Assert.Equal(((2, 2), ((int, int)?)(0, -1), 70.0, "lake"), AfterHistory.ToWater(lake, lakes, null, 5, (2, 2), Rules()));
        lakes[1, 2] = 2;
        Assert.Null(AfterHistory.ToWater(lake, lakes, null, 5, (2, 2), Rules()).Water);
        // The sea to the left: 90 m.
        var sea = Water();
        sea[2, 1] = 1;
        Assert.Equal(((2, 2), ((int, int)?)(-1, 0), 90.0, "sea"), AfterHistory.ToWater(sea, new int[5, 5], null, 5, (2, 2), Rules()));
        SiteRules Rules() => rules;
    }

    [Fact]
    public void The_founding_file_holds_the_generators_first_values()
    {
        var rules = SiteRules.Read(Rules.Folder);
        Assert.Equal(new SiteRules(24, 5, 70, 90), rules);
    }

    [Fact]
    public void A_local_map_written_reads_back_the_same()
    {
        var game = Made.Value;
        var site = game.World.FoundingSites[0];
        var map = game.World.LocalMap(site.Site);
        var again = LocalMap.Parse(map.ToJson(site.Site, site.Score), "test");
        Assert.Equal(map.Size, again.Size);
        Assert.Equal((map.X, map.Y, map.Biome, map.FreshWater, map.Water), (again.X, again.Y, again.Biome, again.FreshWater, again.Water));
        for (int y = 0; y < map.Size; y += 7)
            for (int x = 0; x < map.Size; x += 7)
                Assert.Equal((map.SurfaceAt(x, y), map.ThingAt(x, y)), (again.SurfaceAt(x, y), again.ThingAt(x, y)));
    }
}
