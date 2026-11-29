// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using System.Text.Json.Nodes;
using WardensReckoning.Colony;
using ColonyState = WardensReckoning.Colony.Colony;

namespace WardensReckoning.Tests;

/// <summary>
/// Step 31b, library Review 47 (adopted 29 Nov 2026): food that spoils. Once a day each lot of rations, wheat or flour
/// spends a share of its life by where it lies and the season; at the end it rots away, recorded, with a notice; the
/// inspector says how long it keeps, and an alert warns a day ahead.
/// </summary>
public class SpoilageTests
{
    static readonly Content Real = TestContent.Real;
    static readonly Moment Spring = new(Calendar.TickOf(1, 1, 1, 8, 0));

    static void Arrive(ColonyState colony, Inventory to, string good, int amount, int spent = 0) =>
        colony.Stocks.Arrive(colony.Ids.Next<OperationId>(), colony.Now.Tick, to.Id, good, amount, spent);

    // A colony with a one-tile stockpile in the open: food on it lies outdoors.
    static (ColonyState Colony, Inventory Carts, Inventory Tile) Yard(Moment at)
    {
        var (colony, carts) = Founding.Found(7, at, Real, 24, 24);
        return (colony, carts, colony.Work!.AddStockpile("Yard", 10, 24, 1, 1).Tiles[0]);
    }

    [Fact]
    public void A_day_spends_a_share_of_life_by_place_and_season()
    {
        var (colony, carts, tile) = Yard(Spring);
        var work = colony.Work!;
        // Flour keeps 14 days in the open, 28 in the carts, 84 indoors (spring); rations 84 in the open.
        Assert.Equal((Work.Shelter.Open, Work.Shelter.Carts), (work.ShelterOf(tile), work.ShelterOf(carts)));
        Assert.Equal((715, 358, 120), (work.DailySpend(tile, "flour"), work.DailySpend(carts, "flour"), work.DailySpend(tile, "ration")));
        Assert.Equal(0, work.DailySpend(tile, "timber"));                         // timber does not spoil
        // Winter: twice as long; summer: two thirds.
        var (winter, _, wtile) = Yard(new Moment(Calendar.TickOf(1, 10, 1, 8, 0)));
        var (summer, _, stile) = Yard(new Moment(Calendar.TickOf(1, 4, 1, 8, 0)));
        Assert.Equal(358, winter.Work!.DailySpend(wtile, "flour"));
        Assert.Equal(1072, summer.Work!.DailySpend(stile, "flour"));
    }

    [Fact]
    public void Flour_in_the_open_rots_on_the_fourteenth_morning_recorded_and_told()
    {
        var (colony, _, tile) = Yard(Spring);
        Arrive(colony, tile, "flour", 10);
        colony.RunMinutes(13 * 24 * 60);
        Assert.Equal(10, tile.Count("flour"));
        Assert.Contains("10 Flour will spoil by tomorrow at Yard".ToLowerInvariant(),
                        Inspect.Alerts(colony).Select(a => a.Text.ToLowerInvariant()));
        colony.RunMinutes(24 * 60);
        Assert.Equal(0, tile.Count("flour"));
        Assert.Contains(colony.Stocks.Ledger, e => e.Change == Change.Spoiled && e.Good == "flour" && e.Amount == 10 && e.From == tile.Id);
        Assert.Contains(colony.Work!.Told, n => n.Text == "10 flour spoiled at Yard.");
        Assert.Equal(colony.Stocks.Accounted("flour"), colony.Stocks.Total("flour"));
    }

    [Fact]
    public void The_same_flour_keeps_twice_as_long_in_the_carts()
    {
        var (colony, carts, _) = Yard(Spring);
        Arrive(colony, carts, "flour", 10);
        colony.RunMinutes(27 * 24 * 60);
        Assert.Equal(10, carts.Count("flour"));
        colony.RunMinutes(24 * 60);
        Assert.Equal(0, carts.Count("flour"));
    }

    [Fact]
    public void Claimed_food_does_not_rot_that_morning_but_the_next()
    {
        var (colony, _, tile) = Yard(Spring);
        Arrive(colony, tile, "flour", 10, spent: Inventory.LifeSpan - 100);
        var claim = colony.Stocks.Reserve(tile.Id, "flour", 4, "test").Reservation!;
        colony.RunMinutes(24 * 60);
        Assert.Equal(4, tile.Count("flour"));                                     // 6 rotted, the 4 claimed did not
        Assert.Equal(new[] { (Inventory.LifeSpan, 4) }, tile.Lots("flour"));
        colony.Stocks.Release(claim.Id);
        colony.RunMinutes(24 * 60);
        Assert.Equal(0, tile.Count("flour"));
        Assert.Equal(colony.Stocks.Accounted("flour"), colony.Stocks.Total("flour"));
    }

    [Fact]
    public void The_inspector_says_how_long_food_keeps_there()
    {
        var (colony, carts, tile) = Yard(Spring);
        Arrive(colony, tile, "flour", 12, spent: 8000);
        Arrive(colony, tile, "flour", 5);
        var keeps = Inspect.Tile(colony, 10, 24).Lines.Where(l => l.Label == "Keeps").Select(l => l.Text).ToList();
        Assert.Equal(new[] { "Flour: about 14 more days at the freshest, outdoors in spring; 12 spoil within 3 days" }, keeps);
        var (cx, cy) = Ground.TileOf(carts.X, carts.Y);
        // 168 days: a share of 60 a day (rounded up), so it rots on the 167th morning.
        Assert.Contains("Travel ration: about 167 more days at the freshest, in the carts in spring",
                        Inspect.Tile(colony, cx, cy).Lines.Where(l => l.Label == "Keeps").Select(l => l.Text));
    }

    [Fact]
    public void A_save_keeps_the_carts_covered_and_the_spoiled_lines()
    {
        var (colony, carts, tile) = Yard(Spring);
        Arrive(colony, tile, "flour", 3, spent: Inventory.LifeSpan - 1);
        colony.RunMinutes(24 * 60);
        string text = ColonySave.Text(colony);
        var loaded = ColonySave.Read(text, Real);
        Assert.Equal(text, ColonySave.Text(loaded));
        Assert.True(loaded.Stocks[carts.Id].Covered);
        Assert.Contains(loaded.Stocks.Ledger, e => e.Change == Change.Spoiled && e.Amount == 3);
    }
}
