// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using WardensReckoning.Colony;
using WardensReckoning.Sim;
using WardensReckoning.World;

namespace WardensReckoning.Tests;

/// <summary>Step 55, library Review 63 G2 and G3: the book in a game is the colony's own record: the journal in full,
/// and the places found and peoples met, with when and by which expedition.</summary>
public class ColonyBookTests
{
    static readonly Content Real = TestContent.Real;
    static string Fixture => Path.Combine(AppContext.BaseDirectory, "fixtures", "world-7");

    // As SendOnTests: a colony of three on the test world; two set out two cells east, and get there.
    static (Colony.Colony Colony, Expedition Expedition, Game Game) There()
    {
        var game = new Game(ExportedWorld.Read(Fixture), 1);
        var (colony, _) = TestContent.WaterInCarts(Founding.Found(7, new Moment(Calendar.TickOf(1, 1, 1, 9, 0)), Real, 24, 20));
        colony.Join(game, game.Year);
        var water = game.World.Grid("water");
        colony.Site = Enumerable.Range(44, 6).Select(x => (x, 55)).First(c => water[c.Item1, c.Item2] == 0);
        colony.WorldSize = game.World.Size;
        var (place, _) = colony.Work!.PlaceMeetingPlace(new Area(10, 3, 3, 3));
        var ids = colony.Work.Workers.Take(2).Select(w => w.Id).ToList();
        var (expedition, why) = colony.Work.PlanExpedition(ids, (colony.Site.Value.Item1 + 2, 55),
            new Dictionary<string, int> { ["ration"] = 20, ["water"] = 40 }, 3, true, place!.Id);
        Assert.True(expedition != null, why);
        for (int m = 0; m < 6 * 24 * 60 && expedition!.Stage != ExpeditionStage.There; m++)
            colony.Run(Calendar.TicksPerMinute);
        return (colony, expedition!, game);
    }

    [Fact]
    public void The_journal_newest_first_with_dates_and_a_filter_by_expedition()
    {
        var (colony, e, _) = There();
        var lines = ColonyBook.Journal(colony);
        Assert.Equal(colony.Work!.Journal.Count, lines.Count);
        Assert.Equal(colony.Work.Journal[^1].Text, lines[0].Text);            // the newest first
        Assert.Equal(colony.Shown(new Moment(colony.Work.Journal[^1].Tick)), lines[0].When);
        Assert.All(lines, l => Assert.Equal(e.Id, l.Of));
        Assert.Equal(new[] { (e.Id, e.Name) }, ColonyBook.Expeditions(colony));
        Assert.Equal(lines.Count, ColonyBook.Journal(colony, e.Id).Count);
        Assert.Empty(ColonyBook.Journal(colony, new CaravanId(e.Id.Value + 1000)));
        // Renamed, the filter and every line use the new name.
        Assert.Null(colony.Work.Rename(e.Id, "The Wanderers"));
        Assert.Equal("The Wanderers", ColonyBook.Expeditions(colony).Single().Name);
        Assert.All(ColonyBook.Journal(colony), l => Assert.Equal("The Wanderers", l.Expedition));
    }

    [Fact]
    public void Places_found_and_peoples_met_say_when_and_by_whom_and_are_saved()
    {
        var (colony, e, game) = There();
        var world = game.World;
        // A living settlement found by the expedition now, with its people.
        int town = Enumerable.Range(0, world.Towns.Count).First(i => world.Town(i, game.Year) is { Ruined: false, Holder: int });
        int holder = world.Town(town, game.Year)!.Holder!.Value;
        Assert.True(colony.Knowledge.FindTown(town, colony.Now.Tick, e.Id));
        Assert.False(colony.Knowledge.FindTown(town, colony.Now.Tick, e.Id));     // known already
        Assert.Empty(ColonyBook.Peoples(colony, world));
        var place = ColonyBook.Places(colony, world, game.Year).Single();
        Assert.StartsWith(world.Towns[town].Name + ": ", place);
        Assert.DoesNotContain(world.Factions[holder].Name, place);               // whose it is: not known yet
        Assert.Contains("found " + colony.Shown(colony.Now) + ", by " + e.Name, place);
        Assert.True(colony.Knowledge.Meet(holder, colony.Now.Tick, e.Id));
        Assert.Contains(", of the " + world.Factions[holder].Name, ColonyBook.Places(colony, world, game.Year).Single());
        Assert.StartsWith("The " + world.Factions[holder].Name, ColonyBook.Peoples(colony, world).Single());
        // Saved and loaded the same.
        string text = ColonySave.Text(colony);
        var loaded = ColonySave.Read(text, Real);
        Assert.Equal(text, ColonySave.Text(loaded));
        Assert.Equal(colony.Knowledge.Found[town], loaded.Knowledge.Found[town]);
        Assert.Equal(colony.Knowledge.Met[holder], loaded.Knowledge.Met[holder]);
        // A save that says a town was found that the colony does not know is refused.
        var save = ColonySave.Write(colony);
        save["knowledge"]!["found"]!.AsArray().Add(new System.Text.Json.Nodes.JsonArray(town + 1, 0, null));
        Assert.Throws<ColonySaveException>(() => ColonySave.Read(save.ToJsonString(), Real, acceptChanged: true));
    }
}
