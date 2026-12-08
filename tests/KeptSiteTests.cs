// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using WardensReckoning.Colony;
using WardensReckoning.Sim;
using WardensReckoning.World;

namespace WardensReckoning.Tests;

/// <summary>
/// Step 50, library Review 62 F1 and F2: a site a party leaves is kept, paused, when anything is left there; a party
/// coming back within the days kept finds it as it was left, once the days away are caught up (food spoils, others
/// take some of what lies there); it is gone after those days. A threat seen near a party at its site makes it leave.
/// </summary>
public class KeptSiteTests
{
    static readonly Content Real = TestContent.Real;
    static string Fixture => Path.Combine(AppContext.BaseDirectory, "fixtures", "world-7");

    // As VisitTests: a colony of three on the test world, and a party of two at the cell two east of the colony's.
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
            new Dictionary<string, int> { ["ration"] = 20, ["water"] = 40 }, 2, true, place!.Id);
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

    // Leaves a cache at the site: a stockpile of two tiles near the middle, with flour (which keeps 14 days in the
    // open in spring) and timber (which keeps).
    static void Cache(Colony.Colony site)
    {
        var ground = site.Ground!;
        int x = ground.Width / 2, y = ground.Height / 2;
        var tiles = new List<(int, int)>();
        for (int r = 3; tiles.Count < 1; r++)
            for (int dx = -r; dx <= r && tiles.Count < 1; dx++)
                if (ground.Open(x + dx, y + r) && ground.Open(x + dx + 1, y + r))
                    tiles.Add((x + dx, y + r));
        var (tx, ty) = tiles[0];
        var pile = site.Work!.AddStockpile("Cache", tx, ty, 2, 1);
        site.Stocks.Arrive(site.Ids.Next<OperationId>(), site.Now.Tick, pile.TileAt(tx, ty)!.Id, "flour", 10);
        site.Stocks.Arrive(site.Ids.Next<OperationId>(), site.Now.Tick, pile.TileAt(tx + 1, ty)!.Id, "timber", 4);
    }

    static void GoodsAddUp(Colony.Colony colony)
    {
        foreach (var c in new[] { colony }.Concat(colony.Visits.Values).Concat(colony.KeptSites.Values))
            foreach (string good in c.Stocks.Ledger.Select(e => e.Good).Distinct())
                Assert.Equal(c.Stocks.Accounted(good), c.Stocks.Total(good));
    }

    [Fact]
    public void A_site_with_nothing_left_on_it_is_not_kept()
    {
        var (colony, e) = There();
        Assert.Null(colony.Work!.CallBack(e.Id));
        WalkingOff.Off(colony, e);
        Assert.Empty(colony.KeptSites);
    }

    [Fact]
    public void A_site_left_with_a_cache_is_kept_paused_and_found_again_as_it_was_left()
    {
        var (colony, e) = There();
        var site = colony.VisitOf(e.Id)!;
        Cache(site);
        Assert.Null(colony.Work!.CallBack(e.Id));
        WalkingOff.Off(colony, e);
        Assert.Same(site, colony.KeptSites[e.Destination]);
        Assert.Contains(colony.Work.Journal, j => j.Text.StartsWith("left its camp at (" + e.Destination.X + ", 55)"));
        long left = site.Now.Tick;
        RunUntil(colony, () => colony.Work.Expeditions.Count == 0, 7 * 24);
        Assert.Equal(left, site.Now.Tick);                          // paused: nothing ran there
        GoodsAddUp(colony);

        // Back to the same cell: the same site, caught up to the colony's time.
        var place = colony.Work.MeetingPlaces.First();
        var ids = colony.Work.Workers.Take(2).Select(w => w.Id).ToList();
        var (again, why) = colony.Work.PlanExpedition(ids, e.Destination, new Dictionary<string, int> { ["ration"] = 20, ["water"] = 40 }, 2, true, place.Id);
        Assert.True(again != null, why);
        RunUntil(colony, () => again!.Stage == ExpeditionStage.There, 6 * 24);
        Assert.Same(site, colony.VisitOf(again!.Id));
        Assert.Empty(colony.KeptSites);
        Assert.Equal(colony.Now, site.Now);
        Assert.Contains(colony.Work.Journal, j => j.Text.StartsWith("found its camp as it was left "));
        Assert.Equal(4, site.Stocks.Piles.Single().Count("timber") + site.Stocks.Ledger.Where(l => l.Change == Change.Taken && l.Good == "timber").Sum(l => l.Amount));
        GoodsAddUp(colony);
        // Leaving again keeps it again; and it is saved and loaded with the colony, exactly.
        Assert.Null(colony.Work.CallBack(again.Id));
        WalkingOff.Off(colony, again);
        Assert.Same(site, colony.KeptSites[e.Destination]);
        string text = ColonySave.Text(colony);
        var loaded = ColonySave.Read(text, Real);
        Assert.Equal(text, ColonySave.Text(loaded));
        Assert.Equal(site.Now, loaded.KeptSites[e.Destination].Now);
    }

    [Fact]
    public void A_tree_felled_at_the_site_leaves_its_timber_and_the_site_is_kept()
    {
        var (colony, e) = There();
        var site = colony.VisitOf(e.Id)!;
        var ground = site.Ground!;
        // The nearest tree to the middle that can be felled.
        var tree = Enumerable.Range(0, ground.Height).SelectMany(y => Enumerable.Range(0, ground.Width).Select(x => (x, y)))
            .Where(c => site.Work!.CheckFell(c.x, c.y).Ok)
            .OrderBy(c => Math.Abs(c.x - ground.Width / 2) + Math.Abs(c.y - ground.Height / 2)).First();
        site.Work!.ReleaseAll();                                    // (they arrive waiting under command: step 54)
        Assert.NotNull(site.Work.Fell(tree.x, tree.y).Project);
        RunUntil(colony, () => site.Stocks.Total("timber") > 0, 30);      // (it may arrive at night: a day and more)
        Assert.Null(colony.Work!.CallBack(e.Id));
        WalkingOff.Off(colony, e);
        Assert.Same(site, colony.KeptSites[e.Destination]);
        var lying = site.Stocks.Inventories.Single(i => i.Count("timber") > 0);
        // Home, and back again (with more food at home: the test colony's own would run out before the second trip).
        var carts = colony.Stocks.Inventories.First(i => i.Covered);
        colony.Stocks.Arrive(colony.Ids.Next<OperationId>(), colony.Now.Tick, carts.Id, "ration", 60);
        RunUntil(colony, () => colony.Work.Expeditions.Count == 0, 7 * 24);
        var place = colony.Work.MeetingPlaces.First();
        var ids = colony.Work.Workers.Take(2).Select(w => w.Id).ToList();
        var (again, why) = colony.Work.PlanExpedition(ids, e.Destination, new Dictionary<string, int> { ["ration"] = 20, ["water"] = 40 }, 2, true, place.Id);
        Assert.True(again != null, why);
        RunUntil(colony, () => again!.Stage == ExpeditionStage.There, 6 * 24);
        // The same site: the tree still felled, its timber where it fell.
        Assert.Same(site, colony.VisitOf(again!.Id));
        Assert.Null(site.Ground!.ObstacleAt(tree.x, tree.y));
        Assert.Same(lying, site.Stocks.Inventories.Single(i => i.Count("timber") > 0 || i == lying));
        Assert.Equal(tree, Ground.TileOf(lying.X, lying.Y));
    }

    [Fact]
    public void A_kept_site_past_its_days_is_gone_the_next_morning()
    {
        var (colony, e) = There();
        Cache(colony.VisitOf(e.Id)!);
        colony.Work!.CallBack(e.Id);
        WalkingOff.Off(colony, e);
        var site = colony.KeptSites[e.Destination];
        // As if it had been left the kept days and a minute ago (its clock set back; nothing else needs to run).
        site.SetNow(new Moment(colony.Now.Tick - Real.KeptSiteDays * (long)Calendar.TicksPerDay - Calendar.TicksPerMinute));
        RunUntil(colony, () => colony.KeptSites.Count == 0, 25);
    }

    [Fact]
    public void Caught_up_its_food_spoils_and_others_take_more_the_nearer_a_living_settlement()
    {
        var (colony, e) = There();
        var world = colony.World!.World;
        // Beside a living settlement, the full share a day; ten cells or more from every one, none.
        int town = Enumerable.Range(0, world.Towns.Count).First(i => world.Town(i, colony.World.Year) is { Ruined: false });
        var at = (world.Towns[town].X, world.Towns[town].Y);
        Assert.Equal(Real.KeptSiteTakenPerDay, colony.Work!.TakenShare(world, at), 12);
        var far = Enumerable.Range(0, world.Size).SelectMany(y => Enumerable.Range(0, world.Size).Select(x => (x, y)))
            .First(c => Enumerable.Range(0, world.Towns.Count).All(i => world.Town(i, colony.World.Year) is not { Ruined: false }
                        || Math.Max(Math.Abs(world.Towns[i].X - c.x), Math.Abs(world.Towns[i].Y - c.y)) > Real.KeptSiteTakenReach));
        Assert.Equal(0, colony.Work.TakenShare(world, far));

        // A site set beside the settlement, left 30 days ago: its flour is gone by then (spoiled, or taken before it
        // spoiled), and some timber is taken.
        var site = colony.VisitOf(e.Id)!;
        Cache(site);
        colony.Work.CallBack(e.Id);
        WalkingOff.Off(colony, e);
        site.Site = at;
        site.SetNow(new Moment(colony.Now.Tick - 30L * Calendar.TicksPerDay));
        var (spoiled, taken) = colony.Work.CatchUp(site, world);
        Assert.Equal(colony.Now, site.Now);
        int Taken(string good) => site.Stocks.Ledger.Where(l => l.Change == Change.Taken && l.Good == good).Sum(l => l.Amount);
        Assert.Equal(0, site.Stocks.Total("flour"));                 // spoiled, or taken before it spoiled
        Assert.Equal(10, spoiled + Taken("flour"));
        Assert.True(spoiled > 0 && Taken("timber") > 0, spoiled + " spoiled, " + Taken("timber") + " timber taken");
        Assert.Equal(taken, Taken("flour") + Taken("timber"));
        Assert.Equal(4 - Taken("timber"), site.Stocks.Total("timber"));
        foreach (string good in new[] { "flour", "timber" })
            Assert.Equal(site.Stocks.Accounted(good), site.Stocks.Total(good));
    }

    [Fact]
    public void A_threat_seen_near_its_site_makes_the_party_leave()
    {
        var (colony, e) = There();
        var game = colony.World!;
        game.Threats.Add(new Threat { Name = "Test", Kind = "wyrm_nest", X = e.Destination.X + 2, Y = 55, Risen = game.Year });
        colony.Run(Calendar.TicksPerMinute);
        Assert.Equal(ExpeditionStage.Homeward, e.Stage);
        WalkingOff.Off(colony, e);
        Assert.Contains(colony.Work!.Journal, j => j.Text.EndsWith("and left: a threat was seen nearby."));
        Assert.Contains(game.Threats.Count - 1, e.ThreatsSeen);
    }

    [Fact]
    public void A_save_whose_kept_site_is_ahead_of_the_colony_is_refused()
    {
        var (colony, e) = There();
        Cache(colony.VisitOf(e.Id)!);
        colony.Work!.CallBack(e.Id);
        WalkingOff.Off(colony, e);
        var save = ColonySave.Write(colony);
        save["kept_sites"]![0]!["now"] = colony.Now.Tick + 60;
        Assert.Throws<ColonySaveException>(() => ColonySave.Read(save.ToJsonString(), Real, acceptChanged: true));
    }
}
