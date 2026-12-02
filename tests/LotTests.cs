// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using System.Text.Json.Nodes;
using WardensReckoning.Colony;
using ColonyState = WardensReckoning.Colony.Colony;

namespace WardensReckoning.Tests;

/// <summary>
/// Step 31a, library Review 47 (adopted 29 Nov 2026): food batches. Goods are kept as lots, each with its own share
/// of life spent; moving keeps it; the first to spoil leave first; saves keep every lot.
/// </summary>
public class LotTests
{
    static readonly Content Real = TestContent.Real;
    static readonly Moment Arrival = new(Calendar.TickOf(1, 1, 1, 8, 0));

    static void Arrive(ColonyState colony, Inventory to, string good, int amount, int spent = 0) =>
        colony.Stocks.Arrive(colony.Ids.Next<OperationId>(), colony.Now.Tick, to.Id, good, amount, spent);

    [Fact]
    public void Lots_of_the_same_life_are_one_and_the_first_to_spoil_are_listed_first()
    {
        var (colony, carts) = Founding.Found(7, Arrival, Real, 24, 24);
        Assert.Equal(new[] { (0, 30) }, carts.Lots("ration"));                   // the founders' rations: one fresh lot
        Arrive(colony, carts, "ration", 5, spent: 6000);
        Arrive(colony, carts, "ration", 5, spent: 6000);
        Arrive(colony, carts, "ration", 2, spent: 2500);
        Assert.Equal(new[] { (6000, 10), (2500, 2), (0, 30) }, carts.Lots("ration"));
        Assert.Equal(42, carts.Count("ration"));
    }

    [Fact]
    public void A_move_takes_the_first_to_spoil_and_they_keep_their_life()
    {
        var (colony, carts) = Founding.Found(7, Arrival, Real, 24, 24);
        var shed = colony.Work!.AddStockpile("Shed", 10, 24, 1, 1).Tiles[0];
        Arrive(colony, carts, "ration", 10, spent: 6000);
        var claim = colony.Stocks.Reserve(carts.Id, "ration", 15, "test").Reservation!;
        colony.Stocks.Move(colony.Ids.Next<OperationId>(), colony.Now.Tick, claim.Id, shed.Id);
        Assert.Equal(new[] { (6000, 10), (0, 5) }, shed.Lots("ration"));
        Assert.Equal(new[] { (0, 25) }, carts.Lots("ration"));
        Assert.Equal(colony.Stocks.Accounted("ration"), colony.Stocks.Total("ration"));
    }

    [Fact]
    public void Using_goods_up_takes_the_first_to_spoil()
    {
        var (colony, carts) = Founding.Found(7, Arrival, Real, 24, 24);
        Arrive(colony, carts, "wheat", 3, spent: 9000);
        var claim = colony.Stocks.Reserve(carts.Id, "wheat", 5, "test").Reservation!;
        colony.Stocks.Make(colony.Ids.Next<OperationId>(), colony.Now.Tick, new[] { claim.Id }, carts.Id, new Dictionary<string, int>());
        Assert.Equal(new[] { (0, 48) }, carts.Lots("wheat"));                    // the 3 old ones and 2 fresh ones went
    }

    [Fact]
    public void A_colonist_eats_the_rations_that_spoil_first()
    {
        var (colony, carts) = Founding.Found(7, Arrival, Real, 24, 24);
        Arrive(colony, carts, "ration", 3, spent: 5000);
        colony.RunMinutes(24 * 60);
        int eaten = 33 - carts.Count("ration");
        Assert.True(eaten >= 3, "nobody ate in a day");
        Assert.DoesNotContain(carts.Lots("ration"), l => l.Spent == 5000);       // the old ones went first
    }

    [Fact]
    public void A_save_keeps_every_lot_and_refuses_lots_that_do_not_add_up()
    {
        var (colony, carts) = Founding.Found(7, Arrival, Real, 24, 24);
        Arrive(colony, carts, "flour", 4, spent: 7000);
        Arrive(colony, carts, "flour", 6, spent: 100);
        string text = ColonySave.Text(colony);
        var loaded = ColonySave.Read(text, Real);
        Assert.Equal(text, ColonySave.Text(loaded));
        Assert.Equal(new[] { (7000, 4), (100, 6) }, loaded.Stocks[carts.Id].Lots("flour"));
        Assert.Equal(new[] { (0, 30) }, loaded.Stocks[carts.Id].Lots("ration"));
        string Refused(JsonArray lots)
        {
            var save = JsonNode.Parse(text)!.AsObject();
            save["inventories"]!.AsArray().First(i => i!["id"]!.GetValue<long>() == carts.Id.Value)!["lots"]!["flour"] = lots;
            return Assert.Throws<ColonySaveException>(() => ColonySave.Opening(save.ToJsonString(), Real, acceptChanged: true)).Message;
        }
        Assert.Contains("does not add up to its 10 units", Refused(new JsonArray(new JsonArray(7000, 4), new JsonArray(100, 5))));
        Assert.Contains("does not add up", Refused(new JsonArray(new JsonArray(100, 4), new JsonArray(100, 6))));
        Assert.Contains("with 1000001 of 1000000 spent", Refused(new JsonArray(new JsonArray(Inventory.LifeSpan + 1, 4), new JsonArray(100, 6))));
    }

    [Fact]
    public void More_than_a_whole_number_holds_is_refused_and_nothing_changes()
    {
        var (colony, carts) = Founding.Found(7, Arrival, Real, 24, 24);
        Arrive(colony, carts, "wheat", int.MaxValue - 50, spent: 10);
        Assert.Throws<InvalidOperationException>(() => Arrive(colony, carts, "wheat", 1));
        Assert.Equal(int.MaxValue, carts.Count("wheat"));
        Assert.Equal(carts.Count("wheat"), carts.Lots("wheat").Sum(l => (long)l.Count));
    }

    [Fact]
    public void A_move_that_would_overflow_its_store_is_refused_and_nothing_moves()
    {
        // The 31 fix review: Move checks the room before it takes anything out.
        var (colony, carts) = Founding.Found(7, Arrival, Real, 24, 24);
        var other = colony.Stocks.Open("Other", Holder.Store, 30.5, 30.5);
        Arrive(colony, carts, "wheat", int.MaxValue - carts.Count("wheat"), spent: 10);
        Arrive(colony, other, "wheat", 5);
        var claim = colony.Stocks.Reserve(other.Id, "wheat", 5, "test").Reservation!;
        Assert.False(colony.Stocks.Move(colony.Ids.Next<OperationId>(), colony.Now.Tick, claim.Id, carts.Id).Done);
        Assert.Equal((5, int.MaxValue), (other.Count("wheat"), carts.Count("wheat")));
        Assert.Contains(colony.Stocks.Reservations, r => r.Id == claim.Id);
    }
}
