// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using System.Text.Json.Nodes;
using WardensReckoning.Colony;
using WardensReckoning.Sim;
using WardensReckoning.World;

namespace WardensReckoning.Tests;

/// <summary>
/// Step 38, library Review 52 (adopted 3 Dec 2026): the world hidden until discovered; what the colony knows is saved
/// with it; "Show the whole world" is saved with a game. (The rumours themselves are the founders' since step 44a:
/// FoundersTests.)
/// </summary>
public class HiddenWorldTests
{
    static readonly Content Real = TestContent.Real;
    static string Fixtures => Path.Combine(AppContext.BaseDirectory, "fixtures");
    static ExportedWorld World() => ExportedWorld.Read(Path.Combine(Fixtures, "world-7"));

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
    public void The_whole_world_can_be_turned_on_and_off_and_what_was_discovered_stays_known()
    {
        // Step 48, library Review 59 W2: on and off as the player likes; saved with the colony either way.
        var (colony, _) = Founding.Found(7, new Moment(Calendar.TickOf(1, 1, 1, 8, 0)), Real, 24, 20);
        colony.Knowledge.Factions.Add(2);                                            // as a later discovery would
        colony.Knowledge.Whole = true;
        Assert.True(colony.Knowledge.Knows(3));
        var loaded = ColonySave.Read(ColonySave.Text(colony), Real);
        Assert.True(loaded.Knowledge.Whole);
        loaded.Knowledge.Whole = false;
        var again = ColonySave.Read(ColonySave.Text(loaded), Real);
        Assert.False(again.Knowledge.Whole);
        Assert.False(again.Knowledge.Knows(3));
        Assert.True(again.Knowledge.Knows(2));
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
