// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using WardensReckoning.Colony;
using WardensReckoning.Sim;
using WardensReckoning.World;

namespace WardensReckoning.Tests;

/// <summary>
/// Step 44c2b, library Review 60 E5 and E11: a party reaching where it headed moves onto the site's own map, a colony
/// of its own running in step with home; called back (or its days used up) it leaves with what it carries and walks
/// home. Saved and loaded at the site, both maps go on exactly as before.
/// </summary>
public class VisitTests
{
    static readonly Content Real = TestContent.Real;
    static string Fixture => Path.Combine(AppContext.BaseDirectory, "fixtures", "world-7");

    // As TravelTests: a colony of three on the test world, west of Omyze, with a meeting place; and an expedition of
    // two to the cell two east of the colony's, with `margin` days to spare.
    static (Colony.Colony Colony, Expedition Expedition) Out(int margin)
    {
        var game = new Game(ExportedWorld.Read(Fixture), 1);
        var (colony, _) = TestContent.WaterInCarts(Founding.Found(7, new Moment(Calendar.TickOf(1, 1, 1, 9, 0)), Real, 24, 20));
        colony.Join(game, game.Year);
        var water = game.World.Grid("water");
        colony.Site = Enumerable.Range(44, 6).Select(x => (x, 55)).First(c => water[c.Item1, c.Item2] == 0);
        colony.WorldSize = game.World.Size;
        var (place, _) = colony.Work!.PlaceMeetingPlace(new Area(10, 3, 3, 3));
        var ids = colony.Work.Workers.Take(2).Select(w => w.Id).ToList();
        // Two cells east: a day or so away, so the food lasts a while there.
        var (expedition, why) = colony.Work.PlanExpedition(ids, (colony.Site.Value.Item1 + 2, 55), new Dictionary<string, int> { ["ration"] = 20, ["water"] = 40 },
                                                           margin, true, place!.Id);
        Assert.True(expedition != null, why);
        return (colony, expedition!);
    }

    static void RunUntil(Colony.Colony colony, Func<bool> done, int hours)
    {
        for (int m = 0; m < hours * 60 && !done(); m++)
            colony.Run(Calendar.TicksPerMinute);
        Assert.True(done());
    }

    static void GoodsAddUp(Colony.Colony colony)
    {
        foreach (var c in new[] { colony }.Concat(colony.Visits.Values))
            foreach (string good in c.Stocks.Ledger.Select(e => e.Good).Distinct())
                Assert.Equal(c.Stocks.Accounted(good), c.Stocks.Total(good));
    }

    [Fact]
    public void Where_it_headed_the_party_moves_onto_the_sites_own_map_and_lives_there_in_step_with_home()
    {
        var (colony, e) = Out(margin: 2);
        var members = e.Members.ToList();
        RunUntil(colony, () => e.Stage == ExpeditionStage.There, 6 * 24);
        var site = colony.VisitOf(e.Id);
        Assert.NotNull(site);
        Assert.Equal(Real.Local.Size, site!.Ground!.Width);
        Assert.Equal(e.Destination, site.Site);
        Assert.Same(colony.Ids, site.Ids);
        Assert.Empty(colony.Work!.Away);
        Assert.Equal(members, site.Work!.Workers.Select(w => w.Id).OrderBy(i => i.Value).ToList());
        Assert.All(site.Work.Workers, w => Assert.Null(w.Expedition));
        Assert.Contains(colony.Work.Journal, j => j.Text == "reached (" + e.Destination.X + ", 55) and waits at the west edge of the site.");
        // They arrive at the edge they came from (step 54, library Review 63 G1: from the west), and wait there under
        // command.
        Assert.All(site.Work.Workers, w => Assert.InRange(w.X, 0, Work.SpreadTiles + 2));
        Assert.All(site.Work.Workers, w => Assert.NotNull(w.CommandSince));
        int rations = site.Work.Workers.Sum(w => site.Stocks[w.Arms].Count("ration"));
        GoodsAddUp(colony);
        colony.Run(12 * Calendar.TicksPerHour);
        Assert.True(colony.Now == site.Now, colony.Now.Tick + " vs " + site.Now.Tick + " " + e.Stage + " " + string.Join("|", colony.Work!.Journal.Select(j => j.Text)));
        Assert.Same(site, colony.VisitOf(e.Id));
        Assert.True(site.Work.Workers.Sum(w => site.Stocks[w.Arms].Count("ration")) < rations, "they ate from their packs");
        GoodsAddUp(colony);
    }

    [Fact]
    public void Saved_and_loaded_at_the_site_both_maps_go_on_exactly_as_before()
    {
        var (colony, e) = Out(margin: 2);
        RunUntil(colony, () => e.Stage == ExpeditionStage.There, 6 * 24);
        colony.Run(3 * Calendar.TicksPerHour);
        string text = ColonySave.Text(colony);
        var loaded = ColonySave.Read(text, Real);
        Assert.Equal(text, ColonySave.Text(loaded));
        Assert.Same(loaded.Ids, loaded.VisitOf(e.Id)!.Ids);
        colony.Run(6 * Calendar.TicksPerHour);
        loaded.Run(6 * Calendar.TicksPerHour);
        Assert.Equal(ColonySave.Text(colony), ColonySave.Text(loaded));
    }

    [Fact]
    public void A_save_whose_visit_is_of_no_expedition_under_way_is_refused()
    {
        var (colony, e) = Out(margin: 2);
        RunUntil(colony, () => e.Stage == ExpeditionStage.There, 6 * 24);
        var save = ColonySave.Write(colony);
        save["visits"]![0]!["expedition"] = 99;
        Assert.Throws<ColonySaveException>(() => ColonySave.Read(save.ToJsonString(), Real, acceptChanged: true));
    }

    [Fact]
    public void Called_back_from_the_site_the_party_leaves_with_what_it_carries_and_comes_home()
    {
        var (colony, e) = Out(margin: 2);
        RunUntil(colony, () => e.Stage == ExpeditionStage.There, 6 * 24);
        colony.Run(Calendar.TicksPerHour);
        var site = colony.VisitOf(e.Id)!;
        int rations = site.Work!.Workers.Sum(w => site.Stocks[w.Arms].Count("ration"));
        Assert.Null(colony.Work!.CallBack(e.Id));
        Assert.Equal(ExpeditionStage.Homeward, e.Stage);
        WalkingOff.Off(colony, e);
        Assert.Equal(2, colony.Work.Away.Count);
        Assert.All(colony.Work.Away, w => Assert.Equal(e.Id, w.Expedition));
        Assert.True(colony.Work.Away.Sum(w => colony.Stocks[w.Arms].Count("ration")) <= rations);   // (they may eat on the way out)
        GoodsAddUp(colony);
        Assert.Equal(ColonySave.Text(colony), ColonySave.Text(ColonySave.Read(ColonySave.Text(colony), Real)));
        RunUntil(colony, () => colony.Work.Expeditions.Count == 0, 7 * 24);
        Assert.Equal(3, colony.Work.Workers.Count);
        GoodsAddUp(colony);
    }

    [Fact]
    public void With_its_days_used_up_the_party_leaves_the_site_by_itself()
    {
        var (colony, e) = Out(margin: 1);
        RunUntil(colony, () => e.Stage == ExpeditionStage.There, 6 * 24);
        RunUntil(colony, () => e.Stage == ExpeditionStage.Homeward, 3 * 24);
        WalkingOff.Off(colony, e);
        Assert.Contains(colony.Work!.Journal, j => j.Text.StartsWith("turned home: "));
    }
}
