// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using System.Text.Json.Nodes;
using WardensReckoning.Maker;
using WardensReckoning.Sim;
using WardensReckoning.World;

namespace WardensReckoning.Tests;

/// <summary>
/// Step 64c, library Review 65 K12: a world keeps at least some people alive. Newcomers come to an emptying world
/// (EmptyWorld.Newcomers), and a floor stops the last people's losses (EmptyWorld.Spared and EmptyWorld.Floor).
/// </summary>
public class EmptyWorldTests
{
    static readonly string Content = Path.Combine(AppContext.BaseDirectory, "content", "world");

    /// <summary>A small world the game made, at year 0, with empty_world.json changed by `change` (in a copy of the
    /// rules).</summary>
    static Game Made(string name, Action<JsonObject>? change = null)
    {
        string rules = Path.Combine(Scratch.Root, "empty-rules-" + name);
        Directory.CreateDirectory(rules);
        foreach (var file in Directory.GetFiles(Content))
            File.Copy(file, Path.Combine(rules, Path.GetFileName(file)), true);
        string path = Path.Combine(rules, "empty_world.json");
        var o = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        change?.Invoke(o);
        File.WriteAllText(path, o.ToJsonString());
        return WorldMaker.MakeWithHistory(3, 4, 128, "small", 0, WorldRules.Read(rules), Path.Combine(Scratch.Root, "empty-" + name));
    }

    /// <summary>Every town but the largest falls into ruin; the largest keeps `left` people.</summary>
    static void Empty(Game game, int left)
    {
        int largest = Enumerable.Range(0, game.Towns.Count).OrderByDescending(i => game.Towns[i].People).First();
        for (int i = 0; i < game.Towns.Count; i++)
        {
            if (i == largest)
                game.Towns[i].People = left;
            else
            {
                game.Towns[i].Ruined = true;
                game.Towns[i].People = 0;
            }
        }
    }

    [Fact]
    public void A_world_the_generator_made_has_neither_newcomers_nor_a_floor()
    {
        var game = new Game(ExportedWorld.Read(Path.Combine(AppContext.BaseDirectory, "fixtures", "world-7")), 1);
        Assert.Null(game.Settings.EmptyWorld);
        Empty(game, 10);
        Assert.Null(EmptyWorld.Newcomers(game, game.Year + 1));
        Assert.False(EmptyWorld.Spared(game, 0));
        Assert.Empty(EmptyWorld.Floor(game, game.Towns.Select(_ => 5000).ToArray(), game.Year + 1));
    }

    [Fact]
    public void The_rules_are_read_from_the_worlds_settings()
    {
        var rules = Made("read").Settings.EmptyWorld!;
        var file = JsonNode.Parse(File.ReadAllText(Path.Combine(Content, "empty_world.json")))!;
        Assert.Equal((double)file["empty_share"]!, rules.EmptyShare);
        Assert.Equal((double)file["most_chance"]!, rules.MostChance);
        Assert.Equal((int)file["most_towns"]!, rules.MostTowns);
        Assert.Equal((int)file["people"]!, rules.People);
        Assert.Equal((double)file["reach"]!, rules.Reach);
        Assert.Equal((int)file["quiet_years"]!, rules.QuietYears);
        Assert.Equal((int)file["floor"]!, rules.Floor);
    }

    [Fact]
    public void A_full_world_is_not_empty_and_gets_no_newcomers()
    {
        var game = Made("full", o => o["most_chance"] = 1.0);
        Assert.Equal(EmptyWorld.StartPeople(game), EmptyWorld.Alive(game));
        Assert.Equal(0.0, EmptyWorld.Emptiness(game, game.Settings.EmptyWorld!));
        Assert.Null(EmptyWorld.Newcomers(game, 1));
    }

    [Fact]
    public void Newcomers_settle_the_best_ruin_and_the_nearest_ones_as_a_new_faction()
    {
        var game = Made("come", o => { o["most_chance"] = 1.0; o["reach"] = 1000; });
        var rules = game.Settings.EmptyWorld!;
        Empty(game, 0);
        int factions = game.Factions.Count;
        double empty = EmptyWorld.Emptiness(game, rules);
        Assert.Equal(1.0, empty);
        var ruins = Enumerable.Range(0, game.Towns.Count).Where(i => game.Towns[i].Ruined).ToList();
        int best = ruins.OrderByDescending(i => game.Moving.TownScores[i]).ThenBy(i => i).First();

        var made = EmptyWorld.Newcomers(game, 1);
        Assert.Equal(factions, made);
        var settled = Enumerable.Range(0, game.Towns.Count).Where(i => game.Towns[i].Holder == made && !game.Towns[i].Ruined).ToList();
        Assert.Equal(1 + rules.MostTowns, settled.Count);                // emptiness 1: 1 + 3 ruins
        Assert.Contains(best, settled);
        Assert.All(settled, i => Assert.Equal(rules.People, game.Towns[i].Population));
        Assert.Equal(best, game.Factions[made!.Value].Capital);
        Assert.Equal(settled.Count * rules.People, game.Factions[made.Value].People);
        Assert.NotNull(game.Factions[made.Value].Ruler);

        // Told: by sea to a ruin near the coast, else over the border.
        var told = Assert.Single(game.Events, e => e.What == "newcomers_came");
        Assert.Equal(game.Towns[best].Near.Contains("coast") ? "by sea" : "over the border", told.Facts["how"]);
        Assert.Equal(game.World.Towns[best].Name, told.Facts["place"]);
        foreach (var template in game.Settings.Templates["newcomers_came"])
            Assert.DoesNotContain("{", Chronicle.Fill(template, told));
    }

    [Fact]
    public void Fewer_ruins_are_settled_when_the_world_is_less_empty()
    {
        var game = Made("less", o => { o["most_chance"] = 1.0; o["reach"] = 1000; o["empty_share"] = 1.0; });
        var rules = game.Settings.EmptyWorld!;
        int start = EmptyWorld.StartPeople(game);
        Empty(game, (int)(start * 0.6));                                // emptiness 0.4: 1 + floor(0.4 x 3) = 2 ruins
        double empty = EmptyWorld.Emptiness(game, rules);
        Assert.InRange(empty, 0.39, 0.41);
        var made = EmptyWorld.Newcomers(game, 1);
        Assert.Equal(1 + (int)Math.Floor(empty * rules.MostTowns), game.Towns.Count(t => t.Holder == made && !t.Ruined));
    }

    [Fact]
    public void No_band_comes_within_the_quiet_years_of_the_last()
    {
        var game = Made("quiet", o => { o["most_chance"] = 1.0; o["quiet_years"] = 10; });
        Empty(game, 0);
        Assert.NotNull(EmptyWorld.Newcomers(game, 1));
        foreach (var t in game.Towns)
        {
            t.Ruined = true;
            t.People = 0;
        }
        Assert.Null(EmptyWorld.Newcomers(game, 10));
        Assert.NotNull(EmptyWorld.Newcomers(game, 11));
    }

    [Fact]
    public void The_chance_grows_as_the_world_empties()
    {
        // With most_chance 0.5, an empty world gets a band in about half its years (each year on its own: quiet 0).
        var game = Made("chance", o => { o["quiet_years"] = 0; });
        int came = 0;
        for (int year = 1; year <= 200; year++)
        {
            foreach (var t in game.Towns)
            {
                t.Ruined = true;
                t.People = 0;
            }
            if (EmptyWorld.Newcomers(game, year) != null)
                came++;
        }
        Assert.InRange(came, 70, 130);
    }

    [Fact]
    public void Below_the_floor_the_last_towns_are_spared_and_get_their_losses_back()
    {
        var game = Made("floor", o => o["floor"] = 1000);
        var atStart = EmptyWorld.Remember(game);
        Empty(game, 300);
        int largest = Enumerable.Range(0, game.Towns.Count).First(i => !game.Towns[i].Ruined);
        // The last town standing: ruining it would leave no one.
        Assert.True(EmptyWorld.Spared(game, largest));
        // A town with 300 people elsewhere would not be spared by a floor of 200.
        var low = Made("floor-low", o => o["floor"] = 200);
        Empty(low, 300);
        int other = Enumerable.Range(0, low.Towns.Count).First(i => low.Towns[i].Ruined);
        low.Towns[other].Ruined = false;
        Assert.False(EmptyWorld.Spared(low, other));

        // The year's end: the town that stood all year gets its people back up to the floor.
        var held = EmptyWorld.Floor(game, atStart, 1);
        Assert.Equal(new[] { largest }, held);
        Assert.Equal(1000, EmptyWorld.Alive(game));
        Assert.Equal(1000, game.Factions[game.Towns[largest].Holder!.Value].People);
        var told = Assert.Single(game.Events, e => e.What == "held_on");
        foreach (var template in game.Settings.Templates["held_on"])
            Assert.DoesNotContain("{", Chronicle.Fill(template, told));
    }

    [Fact]
    public void The_floor_gives_back_no_more_than_was_lost()
    {
        var game = Made("floor-lost", o => o["floor"] = 1_000_000);
        var atStart = EmptyWorld.Remember(game);
        int before = EmptyWorld.Alive(game);
        Assert.Empty(EmptyWorld.Floor(game, atStart, 1));            // nothing lost: nothing to give back
        game.Towns[0].People -= 100;
        EmptyWorld.Floor(game, atStart, 1);
        Assert.Equal(before, EmptyWorld.Alive(game));
    }

    [Fact]
    public void The_reference_world_that_died_out_lives_on()
    {
        // Seed 7 at 256 cells emptied between years 150 and 200 before step 64c (docs/port-measures.md). Now someone
        // lives in it every year of the 300, and newcomers have come.
        var game = WorldMaker.MakeWithHistory(7, 7, 256, "small", 0,
                                              WorldRules.Read(Content), Path.Combine(Scratch.Root, "empty-seed-7"));
        for (int year = 1; year <= 300; year++)
        {
            YearCore.RunYear(game);
            Assert.True(EmptyWorld.Alive(game) > 0, "no one alive in year " + year);
        }
        Assert.Contains(game.Events, e => e.What == "newcomers_came");
    }
}
