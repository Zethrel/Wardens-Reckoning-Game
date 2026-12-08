// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using WardensReckoning.Colony;
using WardensReckoning.Sim;
using WardensReckoning.World;

namespace WardensReckoning.Tests;

/// <summary>
/// Step 54, library Review 63 G1 and G4: a party arrives at the edge of the site's map it came from and waits there;
/// it leaves by walking to the edge toward its next step on the world map; "Go here" sends it to wait on the world
/// map, and "Make camp here" takes it onto the site's map.
/// </summary>
public class ArrivalTests
{
    static readonly Content Real = TestContent.Real;
    static string Fixture => Path.Combine(AppContext.BaseDirectory, "fixtures", "world-7");

    // As SendOnTests: a colony of three on the test world; two set out two cells east, and get there.
    static (Colony.Colony Colony, Expedition Expedition) There()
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
        RunUntil(colony, () => expedition!.Stage == ExpeditionStage.There, 6 * 24);
        return (colony, expedition!);
    }

    static void RunUntil(Colony.Colony colony, Func<bool> done, int hours)
    {
        for (int m = 0; m < hours * 60 && !done(); m++)
            colony.Run(Calendar.TicksPerMinute);
        Assert.True(done());
    }

    [Fact]
    public void Arriving_from_the_west_the_party_waits_at_the_west_edge_under_command()
    {
        var (colony, e) = There();
        var site = colony.VisitOf(e.Id)!;
        Assert.All(site.Work!.Workers, w => Assert.InRange(w.X, 0, Work.SpreadTiles + 2));
        Assert.All(site.Work.Workers, w => Assert.NotNull(w.CommandSince));
        // An hour later they still stand there (nothing urgent).
        var before = site.Work.Workers.Select(w => (w.X, w.Y)).ToList();
        colony.Run(Calendar.TicksPerHour);
        Assert.Equal(before, site.Work.Workers.Select(w => (w.X, w.Y)).ToList());
    }

    [Fact]
    public void Leaving_the_party_walks_to_the_edge_toward_home_first()
    {
        var (colony, e) = There();
        var site = colony.VisitOf(e.Id)!;
        site.Work!.ReleaseAll();
        colony.Run(3 * Calendar.TicksPerHour);                       // they wander off the edge, to camp and work
        Assert.Null(colony.Work!.CallBack(e.Id));
        Assert.NotNull(e.WalkingOut);
        Assert.Same(site, colony.VisitOf(e.Id));
        // Saved and loaded while walking off, it goes on the same.
        string text = ColonySave.Text(colony);
        var loaded = ColonySave.Read(text, Real);
        Assert.Equal(text, ColonySave.Text(loaded));
        long started = colony.Now.Tick;
        RunUntil(colony, () => colony.VisitOf(e.Id) == null, 4);
        Assert.InRange(colony.Now.Tick - started, Calendar.TicksPerMinute, Work.WalkOutTicks);
        Assert.Null(e.WalkingOut);
        Assert.Equal(2, colony.Work.Away.Count);
        Assert.All(site.Work.Workers, w => Assert.Fail("nobody is left on the site"));
        for (int m = 0; m < 4 * 60 && loaded.VisitOf(e.Id) != null; m++)
            loaded.Run(Calendar.TicksPerMinute);
        Assert.Equal(ColonySave.Text(colony), ColonySave.Text(loaded));
    }

    [Fact]
    public void Go_here_waits_on_the_world_map_and_make_camp_here_takes_it_onto_the_site()
    {
        var (colony, e) = There();
        var work = colony.Work!;
        (int X, int Y) to = (e.Destination.X, e.Destination.Y + 2);
        if (work.FindWay(e.Destination, to) is not { Count: > 1 })
            to = (e.Destination.X, e.Destination.Y - 2);
        Assert.Null(work.SendOn(e.Id, to, camp: false));
        Assert.Contains(work.Journal, j => j.Text == "was sent on to (" + to.X + ", " + to.Y + "), to wait there.");
        RunUntil(colony, () => e.Stage == ExpeditionStage.There && e.Destination == to && e.Cell == to, 6 * 24);
        Assert.Null(colony.VisitOf(e.Id));
        Assert.Equal(2, work.Away.Count);
        Assert.Contains(work.Journal, j => j.Text == "reached (" + to.X + ", " + to.Y + ") and waits there.");
        string text = ColonySave.Text(colony);
        Assert.Equal(text, ColonySave.Text(ColonySave.Read(text, Real)));
        colony.Run(Calendar.TicksPerHour);
        Assert.Null(colony.VisitOf(e.Id));                            // still waiting on the world map
        // Make camp here: onto the site's map, at the edge it came from.
        Assert.Null(work.MakeCamp(e.Id));
        Assert.NotNull(colony.VisitOf(e.Id));
        Assert.Empty(work.Away);
        Assert.NotNull(work.MakeCamp(e.Id));                          // there already
        Assert.Contains(work.Journal, j => j.Text.StartsWith("reached (" + to.X + ", " + to.Y + ") and waits at the "));
    }

    [Fact]
    public void A_save_walking_off_a_site_it_is_not_on_is_refused()
    {
        var (colony, e) = There();
        colony.Work!.CallBack(e.Id);
        WalkingOff.Off(colony, e);
        var save = ColonySave.Write(colony);
        var exp = save["work"]!["expeditions"]!.AsArray().First(x => (long)x!["id"]! == e.Id.Value)!;
        exp["walking_out"] = colony.Now.Tick;
        Assert.Throws<ColonySaveException>(() => ColonySave.Read(save.ToJsonString(), Real, acceptChanged: true));
    }
}
