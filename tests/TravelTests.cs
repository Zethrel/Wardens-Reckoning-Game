// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using WardensReckoning.Colony;
using WardensReckoning.Sim;
using WardensReckoning.World;

namespace WardensReckoning.Tests;

/// <summary>
/// Step 44b2, library Review 60 (E2, E3, E6, E7): a party on the world map. Its way is by land; it walks by daylight
/// only, camping at night; it eats and drinks from its packs; it discovers the settlements it sees; it waits where it
/// heads; called back, it walks home the way it came and comes in at the edge it left by. Saved and loaded on the
/// way, a colony goes on exactly as before.
/// </summary>
public class TravelTests
{
    static readonly Content Real = TestContent.Real;
    static string Fixture => Path.Combine(AppContext.BaseDirectory, "fixtures", "world-7");

    // A colony of three joined to the test world, on a land cell four cells west of the settlement Omyze (52, 55),
    // with a meeting place.
    static (Colony.Colony Colony, MeetingPlace Place, ExportedWorld World) Found()
    {
        var game = new Game(ExportedWorld.Read(Fixture), 1);
        var (colony, _) = TestContent.WaterInCarts(Founding.Found(7, new Moment(Calendar.TickOf(1, 1, 1, 9, 0)), Real, 24, 20));
        colony.Join(game, game.Year);
        var water = game.World.Grid("water");
        var site = Enumerable.Range(44, 6).Select(x => (x, 55)).First(c => water[c.Item1, c.Item2] == 0);
        colony.Site = site;
        colony.WorldSize = game.World.Size;
        var (place, _) = colony.Work!.PlaceMeetingPlace(new Area(10, 3, 3, 3));
        return (colony, place!, game.World);
    }

    static int Omyze(ExportedWorld world) => world.Towns.Select((t, i) => (t, i)).First(p => p.t.Name == "Omyze").i;

    static Expedition Plan(Colony.Colony colony, MeetingPlace place, (int, int) to, bool daylight = true)
    {
        var ids = colony.Work!.Workers.Take(2).Select(w => w.Id).ToList();
        var (expedition, why) = colony.Work.PlanExpedition(ids, to, new Dictionary<string, int> { ["ration"] = 26, ["water"] = 44 }, 0, daylight, place.Id);
        Assert.True(expedition != null, why);
        return expedition!;
    }

    static void RunUntil(Colony.Colony colony, Func<bool> done, int hours)
    {
        for (int m = 0; m < hours * 60 && !done(); m++)
            colony.Run(Calendar.TicksPerMinute);
        Assert.True(done());
    }

    static void SavesAndLoadsTheSame(Colony.Colony colony)
    {
        string text = ColonySave.Text(colony);
        Assert.Equal(text, ColonySave.Text(ColonySave.Read(text, Real)));
    }

    [Fact]
    public void A_party_walks_by_land_to_where_it_heads_eating_on_the_way_and_finds_the_settlement_there()
    {
        var (colony, place, world) = Found();
        var e = Plan(colony, place, (50, 55));                   // two cells short of Omyze: within sight
        Assert.Equal(colony.Site, e.Way[0]);
        Assert.Equal((50, 55), e.Way[^1]);
        Assert.All(e.Way.Skip(1).Zip(e.Way), p => Assert.True(Math.Abs(p.First.X - p.Second.X) <= 1 && Math.Abs(p.First.Y - p.Second.Y) <= 1));
        Assert.All(e.Way, c => Assert.True(world.Grid("water")[c.X, c.Y] is 0 or 3));
        RunUntil(colony, () => e.Stage == ExpeditionStage.Away, 6);
        int carried = colony.Work!.Away.Sum(w => colony.Stocks[w.Arms].Count("ration"));
        SavesAndLoadsTheSame(colony);
        // There (step 44c2b) it moves onto the site's map; called back at once, it walks home.
        RunUntil(colony, () => e.Stage == ExpeditionStage.There, 6 * 24);
        Assert.Null(colony.Work!.CallBack(e.Id));
        Assert.Equal(ExpeditionStage.Homeward, e.Stage);
        SavesAndLoadsTheSame(colony);                            // (walking off the site: step 54)
        WalkingOff.Off(colony, e);
        SavesAndLoadsTheSame(colony);
        Assert.Contains(colony.Work.Journal, j => j.Text == "reached (50, 55) and waits at the west edge of the site.");
        Assert.Contains(Omyze(world), colony.Knowledge.Towns);
        Assert.True(colony.Work.Away.Sum(w => colony.Stocks[w.Arms].Count("ration")) < carried, "they ate on the way");
        Assert.Contains(colony.Work.Told, n => n.Text.Contains("found Omyze"));
        Assert.Contains(colony.Work.Journal, j => j.Expedition == e.Name && j.Text.StartsWith("found Omyze"));
        Assert.Contains(colony.Work.Journal, j => j.Text.StartsWith("set out by the east edge for (50, 55)"));
        RunUntil(colony, () => colony.Work.Expeditions.Count == 0, 7 * 24);
        Assert.Contains(colony.Work.Journal, j => j.Text == "is back.");
    }

    [Fact]
    public void By_daylight_only_the_party_camps_at_night_and_goes_no_further()
    {
        var (colony, place, _) = Found();
        var e = Plan(colony, place, (52, 55));
        RunUntil(colony, () => e.Stage == ExpeditionStage.Away, 6);
        RunUntil(colony, () => colony.Now.Hour == 21, 24);
        int at = e.At;
        double along = e.Along;
        colony.Run(6 * Calendar.TicksPerHour);                  // 21:00 to 03:00
        Assert.True(e.Camping);
        Assert.Equal((at, along), (e.At, e.Along));
    }

    [Fact]
    public void Called_back_it_walks_home_the_way_it_came_and_comes_in_at_the_edge()
    {
        var (colony, place, _) = Found();
        var e = Plan(colony, place, (52, 55));
        RunUntil(colony, () => e.Stage == ExpeditionStage.Away, 6);
        RunUntil(colony, () => e.At >= 2, 3 * 24);                 // a day or so out
        Assert.Null(colony.Work!.CallBack(e.Id));
        Assert.Equal(ExpeditionStage.Homeward, e.Stage);
        Assert.Equal(colony.Site, e.Way[^1]);
        SavesAndLoadsTheSame(colony);
        RunUntil(colony, () => e.Stage == ExpeditionStage.Back, 3 * 24);
        Assert.Empty(colony.Work.Away);
        RunUntil(colony, () => colony.Work.Expeditions.Count == 0, 24);   // (an urgent need, such as sleep, comes first)
        Assert.Contains(colony.Work.Told, n => n.Text.Contains(e.Name + " is back"));
    }

    [Fact]
    public void There_is_no_way_by_land_into_the_sea()
    {
        var (colony, place, world) = Found();
        var water = world.Grid("water");
        var sea = Enumerable.Range(0, world.Size).SelectMany(y => Enumerable.Range(0, world.Size).Select(x => (x, y))).First(c => water[c.x, c.y] == 1);
        var ids = colony.Work!.Workers.Take(1).Select(w => w.Id).ToList();
        Assert.StartsWith("There is no way by land", colony.Work.PlanExpedition(ids, sea, new Dictionary<string, int>(), 0, true, place.Id).Why);
    }

    [Fact]
    public void A_cell_on_another_stretch_of_land_has_no_way_and_one_on_the_same_has()
    {
        // Step 44b2b: picking shows the way under the mouse; land the party can't walk to is answered at once.
        var (colony, _, world) = Found();
        var work = colony.Work!;
        var site = colony.Site!.Value;
        var water = world.Grid("water");
        var cells = Enumerable.Range(0, world.Size).SelectMany(y => Enumerable.Range(0, world.Size).Select(x => (x, y)))
                              .Where(c => water[c.x, c.y] == 0 && c != site).ToList();
        var reachable = cells.Where(c => work.FindWay(site, c) != null).ToList();
        Assert.NotEmpty(reachable);
        Assert.Contains(cells, c => work.FindWay(site, c) == null);          // the test world has more than one island
        Assert.All(reachable.Take(20), c => Assert.Equal(c, work.FindWay(site, c)![^1]));
    }

    [Fact]
    public void A_party_short_of_food_turns_home_before_it_runs_out_and_says_why()
    {
        // Step 44b3, Review 60 E7: two rations for two people heading four cells away: a day of food, less than the
        // way there and back. It turns home while it still has the way home's food, and nobody collapses.
        var (colony, place, _) = Found();
        var ids = colony.Work!.Workers.Take(2).Select(w => w.Id).ToList();
        var (e, why) = colony.Work.PlanExpedition(ids, (52, 55), new Dictionary<string, int> { ["ration"] = 4, ["water"] = 40 }, 0, true, place.Id);
        Assert.True(e != null, why);
        RunUntil(colony, () => e!.Stage == ExpeditionStage.Away, 6);
        RunUntil(colony, () => e!.Stage != ExpeditionStage.Away, 4 * 24);
        Assert.Equal(ExpeditionStage.Homeward, e!.Stage);
        Assert.Contains(colony.Work.Journal, j => j.Text == "turned home: its food was down to the way home.");
        Assert.DoesNotContain(colony.Work.Journal, j => j.Text.StartsWith("reached"));
        SavesAndLoadsTheSame(colony);
        RunUntil(colony, () => colony.Work.Expeditions.Count == 0, 4 * 24);
        Assert.All(colony.Work.Workers, w => Assert.Null(w.Collapsed));
    }
}
