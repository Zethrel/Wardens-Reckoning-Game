// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using System.Text.Json.Nodes;
using WardensReckoning.Colony;
using WardensReckoning.Sim;
using WardensReckoning.World;

namespace WardensReckoning.Tests;

/// <summary>
/// Step 38, library Review 52 (adopted 3 Dec 2026): the world hidden until discovered. The founders hear two to four
/// rumours, the same for every run of a world, with a people, a direction and a word of size, never a distance, a
/// border or a settlement's name; what the colony knows is saved with it; "Show the whole world" is saved with a game.
/// </summary>
public class HiddenWorldTests
{
    static readonly Content Real = TestContent.Real;
    static string Fixtures => Path.Combine(AppContext.BaseDirectory, "fixtures");
    static ExportedWorld World() => ExportedWorld.Read(Path.Combine(Fixtures, "world-7"));

    [Fact]
    public void A_world_gives_two_to_four_rumours_the_same_every_time_with_a_people_first()
    {
        var once = Rumours.Of(World());
        var again = Rumours.Of(World());
        Assert.InRange(once.Count, Rumours.Fewest, Rumours.Most);
        Assert.Equal(once, again);
        Assert.Equal("faction", once[0].Kind);
        Assert.Equal(once.Count, once.Distinct().Count());
    }

    [Fact]
    public void A_rumour_names_no_settlement_no_faction_and_no_distance()
    {
        var world = World();
        foreach (var rumour in Rumours.Of(world))
        {
            foreach (var town in world.Towns)
                Assert.DoesNotContain(town.Name, rumour.Text);
            foreach (var faction in world.Factions)
                Assert.DoesNotContain(faction.Name, rumour.Text);
            Assert.DoesNotMatch(@"\d", rumour.Text);                                  // no numbers: no distances, no years
            Assert.Matches(@"in the (heart of the land|north|south|east|west|north-east|north-west|south-east|south-west)\.$", rumour.Text);
        }
    }

    [Fact]
    public void Every_kind_of_rumour_is_true_to_the_world()
    {
        // All the candidates, not only the few told: each points at something that is there in the last year.
        var world = World();
        foreach (var rumour in Rumours.Of(world))
            switch (rumour.Kind)
            {
                case "faction":
                    Assert.True(world.PeopleOf(rumour.Index, world.Years) > 0);
                    break;
                case "ruin":
                    Assert.True(ExportedWorld.RuinedAt(world.Towns[rumour.Index], world.Years));
                    break;
                case "threat":
                    Assert.Null(world.Data["threats"]![rumour.Index]!["ended"]);
                    break;
                default:
                    Assert.Fail("unknown kind " + rumour.Kind);
                    break;
            }
    }

    [Theory]
    [InlineData(100, 50, "in the east")]
    [InlineData(100, 0, "in the north-east")]
    [InlineData(64, 0, "in the north")]
    [InlineData(0, 0, "in the north-west")]
    [InlineData(0, 64, "in the west")]
    [InlineData(10, 120, "in the south-west")]
    [InlineData(64, 127, "in the south")]
    [InlineData(127, 127, "in the south-east")]
    [InlineData(64, 64, "in the heart of the land")]
    public void Directions_are_seen_from_the_middle_of_the_world(int x, int y, string expected) =>
        Assert.Equal(expected, Rumours.Where(128, x, y));

    [Theory]
    [InlineData("dwarf", "dwarves")]
    [InlineData("elf_wood", "wood elves")]
    [InlineData("gnome", "gnomes")]
    [InlineData("merfolk", "merfolk")]
    [InlineData(null, "strangers")]
    public void Peoples_are_said_in_the_plural(string? race, string expected) => Assert.Equal(expected, Rumours.Peoples(race));

    [Fact]
    public void A_colony_knows_nothing_of_the_world_unless_it_shows_the_whole_world_and_keeps_that_when_saved()
    {
        var (colony, _) = Founding.Found(7, new Moment(Calendar.TickOf(1, 1, 1, 8, 0)), Real, 24, 20);
        Assert.False(colony.Knowledge.Whole);
        Assert.False(colony.Knowledge.Knows(0));
        colony.Knowledge = new WorldKnowledge(whole: true);
        colony.Knowledge.Towns.Add(5);                                               // as a later discovery would
        var loaded = ColonySave.Read(ColonySave.Text(colony), Real);
        Assert.True(loaded.Knowledge.Whole);
        Assert.True(loaded.Knowledge.Knows(3));
        Assert.Equal(new[] { 5 }, loaded.Knowledge.Towns);

        var hidden = new WorldKnowledge();
        hidden.Factions.Add(2);
        Assert.True(hidden.Knows(2));
        Assert.False(hidden.Knows(3));
    }

    [Fact]
    public void A_colony_save_with_a_town_known_twice_is_refused()
    {
        var (colony, _) = Founding.Found(7, new Moment(Calendar.TickOf(1, 1, 1, 8, 0)), Real, 24, 20);
        var save = ColonySave.Write(colony);
        save["knowledge"]!["towns"] = new JsonArray(4, 4);
        Assert.Contains("knowledge.towns", Assert.Throws<ColonySaveException>(() => ColonySave.Read(save.ToJsonString(), Real)).Message);
    }

    [Fact]
    public void A_game_keeps_whether_it_shows_the_whole_world_and_an_older_save_shows_it()
    {
        foreach (bool whole in new[] { false, true })
        {
            var game = new Game(World(), 1) { WholeWorld = whole };
            string path = Path.Combine(Path.GetTempPath(), "hidden-world-" + Guid.NewGuid() + ".json");
            try
            {
                SaveFile.Write(path, game);
                Assert.Equal(whole, SaveFile.Read(path).WholeWorld);
                // A save from before step 38 has no "whole_world": it was played with everything shown.
                var old = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
                old.Remove("whole_world");
                File.WriteAllText(path, old.ToJsonString());
                Assert.True(SaveFile.Read(path).WholeWorld);
            }
            finally
            {
                File.Delete(path);
            }
        }
    }
}
