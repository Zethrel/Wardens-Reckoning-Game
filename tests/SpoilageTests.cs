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

    internal static void Arrive(ColonyState colony, Inventory to, string good, int amount, int spent = 0) =>
        colony.Stocks.Arrive(colony.Ids.Next<OperationId>(), colony.Now.Tick, to.Id, good, amount, spent);

    // A colony with a one-tile stockpile in the open: food on it lies outdoors.
    internal static (ColonyState Colony, Inventory Carts, Inventory Tile) Yard(Moment at)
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
        Assert.Equal((71429, 35715, 11905), (work.DailySpend(tile, "flour"), work.DailySpend(carts, "flour"), work.DailySpend(tile, "ration")));
        Assert.Equal(0, work.DailySpend(tile, "timber"));                         // timber does not spoil
        // Winter: twice as long; summer: two thirds.
        var (winter, _, wtile) = Yard(new Moment(Calendar.TickOf(1, 10, 1, 8, 0)));
        var (summer, _, stile) = Yard(new Moment(Calendar.TickOf(1, 4, 1, 8, 0)));
        Assert.Equal(35715, winter.Work!.DailySpend(wtile, "flour"));
        Assert.Equal(107138, summer.Work!.DailySpend(stile, "flour"));
    }

    [Fact]
    public void Flour_in_the_open_rots_on_the_fourteenth_morning_recorded_and_told()
    {
        var (colony, carts, tile) = Yard(Spring);
        carts.Emptying = true;                     // not moved up into the covered carts (step 30c: they keep longer)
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
    public void Spoiled_food_rots_in_the_morning_even_if_claimed_and_the_claim_is_let_go()
    {
        var (colony, _, tile) = Yard(Spring);
        Arrive(colony, tile, "flour", 10, spent: Inventory.LifeSpan - 100);
        var claim = colony.Stocks.Reserve(tile.Id, "flour", 4, "test").Reservation!;
        colony.RunMinutes(24 * 60);
        Assert.Equal(0, tile.Count("flour"));                                     // all 10 rotted, the claimed 4 too
        Assert.DoesNotContain(colony.Stocks.Reservations, r => r.Id == claim.Id);  // and the claim is gone
        Assert.Equal(colony.Stocks.Accounted("flour"), colony.Stocks.Total("flour"));
    }

    [Fact]
    public void A_colonist_never_eats_a_spoiled_ration()
    {
        // Every ration in the carts on its last morning: by the next, all have rotted, eaten or not, and nobody holds
        // a claim on a spoiled one.
        var (colony, carts, _) = Yard(Spring);
        foreach (var (spent, n) in carts.Lots("ration").ToList())
        {
            var c = colony.Stocks.Reserve(carts.Id, "ration", n, "test").Reservation!;
            colony.Stocks.Make(colony.Ids.Next<OperationId>(), colony.Now.Tick, new[] { c.Id }, carts.Id, new Dictionary<string, int>());
        }
        Arrive(colony, carts, "ration", 30, spent: Inventory.LifeSpan - 1);
        colony.RunMinutes(2 * 24 * 60);
        Assert.Equal(0, carts.Count("ration"));
        Assert.DoesNotContain(colony.Stocks.Ledger, e => e.Change == Change.Used && e.Good == "ration" && e.Tick > Calendar.TickOf(1, 1, 2, 6, 0));
        Assert.Equal(colony.Stocks.Accounted("ration"), colony.Stocks.Total("ration"));
    }

    [Fact]
    public void The_inspector_says_how_long_food_keeps_there()
    {
        var (colony, carts, tile) = Yard(Spring);
        Arrive(colony, tile, "flour", 12, spent: Inventory.LifeSpan * 4 / 5);
        Arrive(colony, tile, "flour", 5);
        var keeps = Inspect.Tile(colony, 10, 24).Lines.Where(l => l.Label == "Keeps").Select(l => l.Text).ToList();
        Assert.Equal(new[] { "Flour: the freshest has about 14 days left, outdoors in spring; 12 spoil within 3 days" }, keeps);
        var (cx, cy) = Ground.TileOf(carts.X, carts.Y);
        // 168 days: a share of 5,953 millionths a day (rounded up), so it still rots on the 168th morning.
        Assert.Contains("Travel ration: the freshest has about 168 days left, in the carts in spring",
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

    [Fact]
    public void Food_rotting_in_someones_arms_ends_their_haul()
    {
        var (colony, carts, yard) = Yard(Spring);
        var work = colony.Work!;
        yard.Pile!.Accepts.Add("timber");                                           // so the rations go far
        colony.Work.AddStockpile("Far", 40, 40, 1, 1);
        foreach (var good in carts.Goods.Keys.Where(g => g != "ration").ToList())
        {
            var c = colony.Stocks.Reserve(carts.Id, good, carts.Count(good), "test").Reservation!;
            colony.Stocks.Make(colony.Ids.Next<OperationId>(), colony.Now.Tick, new[] { c.Id }, carts.Id, new Dictionary<string, int>());
        }
        carts.Emptying = true;
        Job? Carried() => work.Jobs.FirstOrDefault(j => j.Kind == JobKind.Haul && j.Step == Step.Carrying && j.Good == "ration");
        for (int i = 0; i < 6 * 60 && Carried() == null; i++)
            colony.RunMinutes(1);
        var job = Carried()!;
        var carrier = work.Workers.Single(w => w.Job == job.Id);
        // The rations in their arms are at the end of their life: the next morning they rot there, and the haul ends.
        colony.Stocks[carrier.Arms].Spend("ration", Inventory.LifeSpan);
        carrier.Stopped = true;                                                    // they stand still until then
        colony.RunMinutes(24 * 60);
        Assert.Equal(0, colony.Stocks[carrier.Arms].Count("ration"));
        Assert.DoesNotContain(work.Jobs, j => j.Id == job.Id);
        Assert.Null(carrier.Job);
        Assert.Equal(colony.Stocks.Accounted("ration"), colony.Stocks.Total("ration"));
    }

    [Fact]
    public void A_grinding_whose_wheat_rots_while_it_is_worked_is_dropped_and_asked_for_again()
    {
        // The 31 fix review: a grinding under way holds its wheat claimed at the quern; if that wheat rots, the
        // grinding is dropped (its work lost with the wheat), the worker freed, and the order stays to be done.
        var (colony, carts, _) = Yard(Spring);
        var work = colony.Work!;
        var site = work.AddSite("quern", 20.5, 30.5);
        work.Order(site.Id, "grind_wheat", 1);
        Job? Grinding() => work.Jobs.FirstOrDefault(j => j.Kind == JobKind.Craft && j.Site == site.Id && j.Step == Step.Working);
        for (int i = 0; i < 6 * 60 && Grinding() == null; i++)
            colony.RunMinutes(1);
        var job = Grinding()!;
        var grinder = work.Workers.Single(w => w.Job == job.Id);
        grinder.Stopped = true;                                                    // the grinding waits for the morning
        colony.Stocks[site.Input].Spend("wheat", Inventory.LifeSpan);
        carts.Emptying = true;                                                     // no fresh wheat is brought at once
        colony.RunMinutes(24 * 60);
        Assert.DoesNotContain(work.Jobs, j => j.Id == job.Id);
        Assert.NotEqual(job.Id, grinder.Job);
        Assert.Equal(0, colony.Stocks[site.Input].Lots("wheat").Where(l => l.Spent >= Inventory.LifeSpan).Sum(l => l.Count));
        Assert.Contains(colony.Stocks.Ledger, e => e.Change == Change.Spoiled && e.Good == "wheat" && e.From == site.Input);
        Assert.Equal(1, site.Batches);                                             // still to be done
        Assert.Equal(colony.Stocks.Accounted("wheat"), colony.Stocks.Total("wheat"));
    }

    [Fact]
    public void A_load_that_partly_rots_in_someones_arms_is_delivered_with_what_is_left()
    {
        var (colony, carts, yard) = Yard(Spring);
        var work = colony.Work!;
        yard.Pile!.Accepts.Add("timber");                                           // so the rations go far
        var far = colony.Work.AddStockpile("Far", 40, 40, 1, 1).Tiles[0];
        foreach (var good in carts.Goods.Keys.Where(g => g != "ration").ToList())
        {
            var c = colony.Stocks.Reserve(carts.Id, good, carts.Count(good), "test").Reservation!;
            colony.Stocks.Make(colony.Ids.Next<OperationId>(), colony.Now.Tick, new[] { c.Id }, carts.Id, new Dictionary<string, int>());
        }
        // 5 rations at the end of their life, picked up first (they spoil first), with the 30 fresh ones.
        Arrive(colony, carts, "ration", 5, spent: Inventory.LifeSpan - 1);
        carts.Emptying = true;
        Job? Carried() => work.Jobs.FirstOrDefault(j => j.Kind == JobKind.Haul && j.Step == Step.Carrying && j.Good == "ration");
        for (int i = 0; i < 6 * 60 && Carried() == null; i++)
            colony.RunMinutes(1);
        var job = Carried()!;
        var carrier = work.Workers.Single(w => w.Job == job.Id);
        int carried = job.Amount;
        Assert.True(carried > 5);
        carrier.Stopped = true;                                                    // they stand still until the morning
        colony.RunMinutes(24 * 60);
        // The rotten ones are gone (a ration or two may have been eaten from their arms first: the ones that spoil
        // first are eaten first), and the haul goes on with what is left.
        int spoiled = colony.Stocks.Ledger.Where(e => e.Change == Change.Spoiled && e.Good == "ration" && e.From == carrier.Arms).Sum(e => e.Amount);
        Assert.InRange(spoiled, 1, 5);
        int left = colony.Stocks[carrier.Arms].Count("ration");
        Assert.True(left > 0);
        Assert.Equal(left, job.Amount);
        Assert.Equal(job.Id, carrier.Job);
        carrier.Stopped = false;
        colony.RunMinutes(6 * 60);
        Assert.Contains(colony.Stocks.Ledger, e => e.Change == Change.Moved && e.Good == "ration" && e.From == carrier.Arms && e.To == far.Id
                                                   && e.Amount > 0 && e.Amount <= left);
        Assert.Equal(colony.Stocks.Accounted("ration"), colony.Stocks.Total("ration"));
    }

    [Fact]
    public void Food_that_rots_while_it_is_unloaded_ends_the_haul_and_nothing_is_lost()
    {
        // The 30c review: the partly-rotten haul was checked while Carrying; this one rots during Unloading.
        var (colony, carts, _) = Yard(Spring);
        var work = colony.Work!;
        var far = work.AddStockpile("Far", 40, 40, 1, 1).Tiles[0];
        far.Pile!.Accepts.Add("ration");
        carts.Emptying = true;
        Job? Unloading() => work.Jobs.FirstOrDefault(j => j.Kind == JobKind.Haul && j.Step == Step.Unloading && j.Good == "ration");
        for (int i = 0; i < 12 * 3600 && Unloading() == null; i++)
            colony.Run(1);
        var job = Unloading()!;
        var carrier = work.Workers.Single(w => w.Job == job.Id);
        carrier.Stopped = true;                                                    // held in the middle of unloading
        colony.Stocks[carrier.Arms].Spend("ration", Inventory.LifeSpan);
        colony.RunMinutes(24 * 60);
        Assert.DoesNotContain(work.Jobs, j => j.Id == job.Id);
        Assert.Equal(0, colony.Stocks[carrier.Arms].Count("ration"));
        Assert.Contains(colony.Stocks.Ledger, e => e.Change == Change.Spoiled && e.Good == "ration" && e.From == carrier.Arms);
        carrier.Stopped = false;
        colony.RunMinutes(60);
        Assert.Equal(colony.Stocks.Accounted("ration"), colony.Stocks.Total("ration"));
    }
}
