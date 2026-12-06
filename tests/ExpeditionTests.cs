// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using WardensReckoning.Colony;

namespace WardensReckoning.Tests;

/// <summary>
/// Step 44b1, library Review 60 (adopted 6 Dec 2026): an expedition from planning to walking off the map. The supplies
/// are carried to the meeting place, the members gather there, share out the packs (35 kg each at most), walk to the
/// edge facing where they head, and leave the map; called back, they come in at that edge, put down what they carry,
/// and it goes back to the stores. Saved and loaded at every stage, a colony goes on exactly as before.
/// </summary>
public class ExpeditionTests
{
    static readonly Content Real = TestContent.Real;

    // A colony of three on the test ground, the founders' water in the carts, on the world's cell (50, 50) of 100;
    // a meeting place of 3 by 3 north of the carts.
    static (Colony.Colony Colony, MeetingPlace Place) Found()
    {
        var (colony, _) = TestContent.WaterInCarts(Founding.Found(7, new Moment(Calendar.TickOf(1, 1, 1, 9, 0)), Real, 24, 20));
        colony.Site = (50, 50);
        colony.WorldSize = 100;
        var (place, check) = colony.Work!.PlaceMeetingPlace(new Area(10, 3, 3, 3));
        Assert.True(check.Ok, check.Why);
        return (colony, place!);
    }

    static readonly Dictionary<string, int> Supplies = new() { ["ration"] = 4, ["water"] = 8 };

    static Expedition Plan(Colony.Colony colony, MeetingPlace place, int members = 2, (int, int)? to = null)
    {
        var ids = colony.Work!.Workers.Take(members).Select(w => w.Id).ToList();
        var (expedition, why) = colony.Work.PlanExpedition(ids, to ?? (60, 50), Supplies, 1, true, place.Id);
        Assert.True(expedition != null, why);
        return expedition!;
    }

    // Runs a minute at a time until the expedition reaches `stage` (at most `hours`).
    static void RunUntil(Colony.Colony colony, Expedition expedition, ExpeditionStage stage, int hours = 6)
    {
        for (int m = 0; m < hours * 60 && expedition.Stage != stage; m++)
            colony.Run(Calendar.TicksPerMinute);
        Assert.Equal(stage, expedition.Stage);
    }

    static void SavesAndLoadsTheSame(Colony.Colony colony)
    {
        string text = ColonySave.Text(colony);
        Assert.Equal(text, ColonySave.Text(ColonySave.Read(text, Real)));
    }

    [Fact]
    public void A_party_packs_gathers_and_leaves_by_the_edge_it_heads_for_carrying_its_supplies()
    {
        var (colony, place) = Found();
        int rations = colony.Stocks.Total("ration"), water = colony.Stocks.Total("water");
        var expedition = Plan(colony, place);
        Assert.Equal("east", expedition.Edge);
        Assert.Equal(colony.Ground!.Width - 1, expedition.EdgeTile.X);   // the east edge
        Assert.Equal(ExpeditionStage.Packing, expedition.Stage);
        SavesAndLoadsTheSame(colony);
        RunUntil(colony, expedition, ExpeditionStage.Gathering);
        SavesAndLoadsTheSame(colony);
        RunUntil(colony, expedition, ExpeditionStage.Leaving);
        SavesAndLoadsTheSame(colony);
        RunUntil(colony, expedition, ExpeditionStage.Away);
        SavesAndLoadsTheSame(colony);

        var work = colony.Work!;
        Assert.Equal(2, work.Away.Count);
        Assert.Single(work.Workers);
        Assert.All(work.Away, w => Assert.Equal(expedition.Id, w.Expedition));
        // They carry all of it between them, none more than 35 kg; the stores have that much less.
        Assert.Equal(4, work.Away.Sum(w => colony.Stocks[w.Arms].Count("ration")));
        Assert.Equal(8, work.Away.Sum(w => colony.Stocks[w.Arms].Count("water")));
        Assert.All(work.Away, w => Assert.True(work.Kilograms(colony.Stocks[w.Arms].Goods) <= Real.ExpeditionCarryKg));
        Assert.Equal(rations, colony.Stocks.Total("ration"));             // still the colony's, carried away
        Assert.Equal(water, colony.Stocks.Total("water"));
        Assert.Empty(colony.Stocks[expedition.Pack].Goods);
        // Nobody left behind waits for them: the one at home goes on with the colony's work.
        colony.Run(Calendar.TicksPerHour);
        SavesAndLoadsTheSame(colony);
    }

    [Fact]
    public void Called_back_they_come_in_at_that_edge_and_what_they_carry_goes_back_to_the_stores()
    {
        var (colony, place) = Found();
        var expedition = Plan(colony, place);
        RunUntil(colony, expedition, ExpeditionStage.Away);
        var work = colony.Work!;
        Assert.Null(work.CallBack(expedition.Id));
        Assert.Equal(3, work.Workers.Count);
        Assert.Empty(work.Away);
        Assert.All(work.Workers.Where(w => w.Expedition != null), w => Assert.Equal(expedition.EdgeTile, Ground.TileOf(w.X, w.Y)));
        SavesAndLoadsTheSame(colony);
        for (int m = 0; m < 6 * 60 && work.Expeditions.Count > 0; m++)
            colony.Run(Calendar.TicksPerMinute);
        Assert.Empty(work.Expeditions);
        // The water had no store with room (no barrel on this ground): it was put down as a loose pile.
        Assert.Equal(8, colony.Stocks.Inventories.Where(i => i.Loose).Sum(i => i.Count("water")));
        Assert.All(work.Workers, w => Assert.Null(w.Expedition));
        Assert.All(work.Workers, w => Assert.Equal(0, colony.Stocks[w.Arms].Count("ration")));
        Assert.Equal(0, colony.Stocks.Inventories.Count(i => i.Holder == Holder.Expedition));
        SavesAndLoadsTheSame(colony);
    }

    [Fact]
    public void Called_off_while_packing_the_members_are_free_at_once_and_the_packs_go_back()
    {
        var (colony, place) = Found();
        var expedition = Plan(colony, place);
        Assert.Equal(ExpeditionStage.Packing, expedition.Stage);
        var work = colony.Work!;
        Assert.Null(work.CallBack(expedition.Id));
        Assert.All(work.Workers, w => Assert.Null(w.Expedition));
        for (int m = 0; m < 3 * 60 && work.Expeditions.Count > 0; m++)
            colony.Run(Calendar.TicksPerMinute);
        Assert.Empty(work.Expeditions);
        SavesAndLoadsTheSame(colony);
    }

    [Fact]
    public void A_plan_that_cannot_be_is_refused_in_words()
    {
        var (colony, place) = Found();
        var work = colony.Work!;
        var one = new List<ColonistId> { work.Workers.First().Id };
        Assert.Equal("Nobody is going.", work.PlanExpedition(new List<ColonistId>(), (60, 50), Supplies, 0, false, place.Id).Why);
        Assert.Equal("That is where the colony is.", work.PlanExpedition(one, (50, 50), Supplies, 0, false, place.Id).Why);
        Assert.Equal("That is off the world.", work.PlanExpedition(one, (100, 50), Supplies, 0, false, place.Id).Why);
        Assert.Equal("That is 40 kg; 1 person carries 35 kg at most.",
                     work.PlanExpedition(one, (60, 50), new Dictionary<string, int> { ["water"] = 40 }, 0, false, place.Id).Why);
        Assert.Equal("north", work.EdgeFor((52, 10)));
        Assert.Equal("west", work.EdgeFor((10, 52)));
        // A day's food and water from the needs: 2 rations and 4 litres; a world of 100 cells is 10 km a cell, so 10
        // cells there and back at 25 km a day is 8 days, plus the margin.
        Assert.Equal(2, work.RationsPerDay);
        Assert.Equal(4, work.WaterPerDay);
        Assert.Equal(9, work.DaysFor((60, 50), 1));
    }

    [Fact]
    public void A_colony_saved_and_loaded_on_the_way_goes_on_as_one_that_was_not()
    {
        var (straight, sp) = Found();
        var (reloaded, rp) = Found();
        var a = Plan(straight, sp);
        Plan(reloaded, rp);
        for (int hour = 0; hour < 4; hour++)
        {
            straight.Run(Calendar.TicksPerHour);
            reloaded.Run(Calendar.TicksPerHour);
            reloaded = ColonySave.Read(ColonySave.Text(reloaded), Real);
        }
        Assert.Equal(ExpeditionStage.Away, a.Stage);
        Assert.Equal(ColonySave.Text(straight), ColonySave.Text(reloaded));
    }
}
