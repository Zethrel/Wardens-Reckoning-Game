// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using System.Text.Json.Nodes;
using WardensReckoning.Colony;
using ColonyState = WardensReckoning.Colony.Colony;

namespace WardensReckoning.Tests;

/// <summary>
/// Step 30a, library Review 45 (adopted 28 Nov 2026): stockpiles that count. Each stockpile tile is a store of its
/// own, holding one good at a time and as many units as fit in 1,000 L; deliveries count against the room; water is
/// never kept on a stockpile; the founders' water comes in a barrel.
/// </summary>
public class StockpileTests
{
    static readonly Content Real = TestContent.Real;
    static readonly Moment Arrival = new(Calendar.TickOf(1, 1, 1, 8, 0));

    static void Arrive(ColonyState colony, Inventory to, string good, int amount) =>
        colony.Stocks.Arrive(colony.Ids.Next<OperationId>(), colony.Now.Tick, to.Id, good, amount);

    [Fact]
    public void A_stockpile_is_a_store_on_every_tile_each_holding_one_good_up_to_its_litres()
    {
        var (colony, _) = Founding.Found(7, Arrival, Real, 24, 24);
        var work = colony.Work!;
        var pile = work.AddStockpile("Yard", 10, 10, 3, 2);
        Assert.Equal(6, pile.Tiles.Count);
        Assert.Equal(new[] { (10, 10), (11, 10), (12, 10), (10, 11), (11, 11), (12, 11) },
                     pile.Tiles.Select(t => (t.Area!.X, t.Area.Y)));
        Assert.All(pile.Tiles, t => Assert.Equal((t.Area!.X + 0.5, t.Area.Y + 0.5), (t.X, t.Y)));
        // 1,000 L a tile: 66 timber (15 L), 250 lumber (4 L), 769 wheat (1.3 L), 625 flour, 1,250 rations.
        Assert.Equal((66, 250, 769, 625, 1250), (work.TileHolds("timber"), work.TileHolds("lumber"), work.TileHolds("wheat"),
                                                 work.TileHolds("flour"), work.TileHolds("ration")));
        var tile = pile.Tiles[0];
        Assert.Equal(66, work.RoomIn(tile, "timber"));
        Arrive(colony, tile, "timber", 60);
        Assert.Equal(6, work.RoomIn(tile, "timber"));
        Assert.Equal(0, work.RoomIn(tile, "lumber"));                    // one good a tile
        Assert.Equal(250, work.RoomIn(pile.Tiles[1], "lumber"));          // the next tile is its own
        Assert.Equal(0, work.RoomIn(pile.Tiles[1], "water"));             // never water
        Assert.Equal(0, work.RoomIn(pile.Tiles[1], "foul_water"));
        Assert.Equal(60, pile.Count("timber"));
        Assert.Contains("(60 of 66 timber)", Inspect.Tile(colony, 10, 10).Lines.Single(l => l.Label == "Store").Text);
        Assert.Contains("(one good, up to 1000 L; no water)", Inspect.Tile(colony, 11, 10).Lines.Single(l => l.Label == "Store").Text);
    }

    [Fact]
    public void The_founders_water_arrives_in_their_barrel_not_in_the_carts()
    {
        var (colony, carts) = Founding.Found(7, Arrival, Real, 24, 24);
        Assert.Equal(0, carts.Count("water"));
        var barrel = Assert.Single(colony.Stocks.Inventories, i => i.Capacity != null);
        Assert.Equal(("The founders' water barrel", 100, 60), (barrel.Name, barrel.Capacity!.Value, barrel.Count("water")));
        var (bx, by) = Ground.TileOf(barrel.X, barrel.Y);
        Assert.Equal("water_barrel", colony.Ground!.PieceAt(bx, by));
        Assert.Equal(60, colony.Stocks.Ledger.Where(e => e.Change == Change.Arrived && e.To == barrel.Id).Sum(e => e.Amount));
    }

    [Fact]
    public void The_carts_are_emptied_onto_tiles_one_good_each_and_never_beyond_their_room()
    {
        var (colony, carts) = Founding.Found(7, Arrival, Real, 24, 24);
        var work = colony.Work!;
        // 25 more timber: 75 in all, more than one tile holds.
        Arrive(colony, carts, "timber", 25);
        var pile = work.AddStockpile("Yard", 10, 24, 3, 2);
        carts.Emptying = true;
        var goods = new[] { "timber", "lumber", "ration", "wheat" };
        colony.RunMinutes(16 * 60, _ =>
        {
            foreach (var tile in pile.Tiles)
            {
                Assert.True(tile.Goods.Count <= 1, "two goods on one tile");
                foreach (var (good, n) in tile.Goods)
                    Assert.True(n <= work.TileHolds(good), n + " " + good + " on one tile");
                Assert.Equal(0, tile.Count("water"));
            }
            foreach (string good in goods)
                Assert.Equal(colony.Stocks.Accounted(good), colony.Stocks.Total(good));
        });
        Assert.Empty(carts.Goods);
        // The timber fills one tile before the next is begun: 66 and 9.
        Assert.Equal(new[] { 9, 66 }, pile.Tiles.Select(t => t.Count("timber")).Where(n => n > 0).OrderBy(n => n));
        Assert.Equal(20, pile.Count("lumber"));
    }

    [Fact]
    public void A_full_stockpile_takes_nothing_more_and_the_goods_stay_where_they_are()
    {
        var (colony, carts) = Founding.Found(7, Arrival, Real, 24, 24);
        var work = colony.Work!;
        var pile = work.AddStockpile("Yard", 10, 24, 1, 1);
        carts.Emptying = true;
        colony.RunMinutes(16 * 60);
        // One tile: the first good to come fills it as far as there is; the rest stays in the carts.
        var tile = pile.Tiles.Single();
        Assert.Single(tile.Goods);
        Assert.NotEmpty(carts.Goods);
        foreach (string good in new[] { "timber", "lumber", "ration", "wheat" })
            Assert.Equal(colony.Stocks.Accounted(good), colony.Stocks.Total(good));
    }

    [Fact]
    public void A_save_keeps_each_tile_and_refuses_one_that_is_not_its_stockpiles()
    {
        var (colony, carts) = Founding.Found(7, Arrival, Real, 24, 24);
        var pile = colony.Work!.AddStockpile("Yard", 10, 24, 2, 2);
        pile.Accepts.Add("timber");
        carts.Emptying = true;
        colony.RunMinutes(60);
        string text = ColonySave.Text(colony);
        var loaded = ColonySave.Read(text, Real);
        Assert.Equal(text, ColonySave.Text(loaded));
        var again = loaded.Stocks.Pile(pile.Number)!;
        Assert.Equal(pile.Tiles.Select(t => (t.Id, t.Count("timber"))), again.Tiles.Select(t => (t.Id, t.Count("timber"))));
        Assert.Equal(new[] { "timber" }, again.Accepts);
        Assert.Same(again, loaded.Stocks[again.Tiles[0].Id].Pile);
        // A tile of a stockpile that is not there, or outside its block, is refused.
        var save = JsonNode.Parse(text)!.AsObject();
        var first = save["inventories"]!.AsArray().First(i => i!["pile"] != null)!;
        first["area"] = new JsonArray(40, 40, 1, 1);
        var refused = Assert.Throws<ColonySaveException>(() => ColonySave.Opening(save.ToJsonString(), Real, acceptChanged: true));
        Assert.Contains("is not a tile of Yard", refused.Message);
    }

    // ---- The review desk's findings (step 30a fix) --------------------------------------------------------------

    static bool Until(ColonyState colony, Func<bool> done, int minutes)
    {
        for (int i = 0; i < minutes; i++)
        {
            if (done())
                return true;
            colony.RunMinutes(1);
        }
        return done();
    }

    [Fact]
    public void A_cancelled_load_goes_only_where_all_of_it_fits_else_it_is_put_down_loose_and_carried_on_later()
    {
        var (colony, carts) = Founding.Found(7, Arrival, Real, 24, 24);
        var work = colony.Work!;
        var far = work.AddStockpile("Far", 40, 40, 1, 1);
        var near = work.AddStockpile("Near", 20, 26, 1, 1);
        near.Accepts.Add("lumber");                                     // at first only Far takes timber
        foreach (var good in carts.Goods.Keys.Where(g => g != "timber").ToList())
        {
            var claim = colony.Stocks.Reserve(carts.Id, good, carts.Count(good), "test").Reservation!;
            colony.Stocks.Make(colony.Ids.Next<OperationId>(), colony.Now.Tick, new[] { claim.Id }, carts.Id, new Dictionary<string, int>());
        }
        carts.Emptying = true;
        Job? Carried() => work.Jobs.FirstOrDefault(j => j.Kind == JobKind.Haul && j.Step == Step.Carrying && far.Has(j.To));
        Assert.True(Until(colony, () => Carried() != null, 6 * 60), "nobody ever carried timber to Far");
        var job = Carried()!;
        Assert.Equal(2, job.Amount);                                    // two logs: 20 kg of the 25 carried
        // Near now takes timber, but has room for one log only.
        near.Accepts.Clear();
        Arrive(colony, near.Tiles[0], "timber", work.TileHolds("timber") - 1);
        Assert.Equal(1, work.RoomIn(near.Tiles[0], "timber"));
        work.Cancel(job.Id);
        var loose = colony.Stocks[job.To];
        Assert.True(loose.Loose && loose.Emptying);
        Assert.Equal("Loose timber", loose.Name);
        Assert.Equal(work.TileHolds("timber") - 1, near.Tiles[0].Count("timber"));
        // Put down, then carried on to Far when there is room there, and the loose pile is gone.
        Assert.True(Until(colony, () => colony.Stocks.Inventories.All(i => i.Id != loose.Id), 12 * 60), "the loose pile was never carried on");
        Assert.Contains(loose.Id, colony.Stocks.Closed);
        Assert.True(near.Tiles[0].Count("timber") <= work.TileHolds("timber"));
        Assert.Equal(colony.Stocks.Accounted("timber"), colony.Stocks.Total("timber"));
    }

    [Fact]
    public void Water_goes_only_to_barrels_and_basins_never_to_the_carts()
    {
        var (colony, carts) = Founding.Found(7, Arrival, Real, 24, 24);
        var work = colony.Work!;
        Assert.Equal(0, work.RoomIn(carts, "water"));
        Assert.Equal(0, work.RoomIn(carts, "foul_water"));
        Assert.Equal(int.MaxValue, work.RoomIn(carts, "timber"));
        var barrel = TestContent.FoundersWater(colony);
        Assert.Equal(40 - work.OnTheWay(barrel.Id).GetValueOrDefault("water"), work.RoomIn(barrel, "water"));   // 100 L, 60 in it
    }

    [Fact]
    public void A_removed_stockpile_says_why_its_goods_stay()
    {
        var (colony, carts) = Founding.Found(7, Arrival, Real, 24, 24);
        var work = colony.Work!;
        carts.Emptying = true;                                          // the carts take nothing either
        var pile = work.AddStockpile("Yard", 10, 24, 1, 1);
        Arrive(colony, pile.Tiles[0], "timber", 10);
        work.RemoveStockpile(pile.Number);
        colony.RunMinutes(1);
        Assert.Contains("(being emptied: no store with room for timber: lay a stockpile, or make room in one)",
                        Inspect.Tile(colony, 10, 24).Lines.Single(l => l.Label == "Store").Text);
        // Another stockpile, with room for the carts' goods too: carried there, and the first is gone.
        var shed = work.AddStockpile("Shed", 14, 24, 3, 3);
        Assert.True(Until(colony, () => colony.Stocks.Pile(pile.Number) == null, 24 * 60), "the removed stockpile stayed");
        Assert.Equal(60, shed.Count("timber"));                         // its 10, and the carts' 50
    }

    [Fact]
    public void A_save_refuses_a_tile_holding_two_goods_water_or_more_than_fits()
    {
        var (colony, _) = Founding.Found(7, Arrival, Real, 24, 24);
        colony.Work!.AddStockpile("Yard", 10, 24, 1, 1);
        string text = ColonySave.Text(colony);
        string Refused(JsonObject goods)
        {
            var save = JsonNode.Parse(text)!.AsObject();
            save["inventories"]!.AsArray().First(i => i!["pile"] != null)!["goods"] = goods;
            return Assert.Throws<ColonySaveException>(() => ColonySave.Opening(save.ToJsonString(), Real, acceptChanged: true)).Message;
        }
        Assert.Contains("holds 2 goods; a stockpile tile holds one", Refused(new JsonObject { ["timber"] = 1, ["wheat"] = 1 }));
        Assert.Contains("holds water; a stockpile tile never holds a liquid", Refused(new JsonObject { ["water"] = 5 }));
        Assert.Contains("holds 67 timber; a stockpile tile holds at most 66", Refused(new JsonObject { ["timber"] = 67 }));
    }

    [Fact]
    public void A_save_refuses_deliveries_that_would_overfill_or_mix_a_tile_and_reads_one_without_loose()
    {
        var (colony, carts) = Founding.Found(7, Arrival, Real, 24, 24);
        var pile = colony.Work!.AddStockpile("Yard", 10, 24, 1, 1);
        carts.Emptying = true;
        Assert.True(Until(colony, () => colony.Work.Jobs.Any(j => pile.Has(j.To)), 6 * 60), "nothing was ever brought to Yard");
        var job = colony.Work.Jobs.First(j => pile.Has(j.To));
        string Refused(ColonyState c) =>
            Assert.Throws<ColonySaveException>(() => ColonySave.Opening(ColonySave.Text(c), Real, acceptChanged: true)).Message;
        string text = ColonySave.Text(colony);
        // The tile already as full as it may be, with a load still coming (only a broken save can say so): too much.
        var full = ColonySave.Read(text, Real);
        Arrive(full, full.Stocks[job.To], job.Good, Real.TileHolds(job.Good) - full.Stocks[job.To].Count(job.Good));
        Assert.Contains("more than it holds, or another good", Refused(full));
        // Another good on the tile than the one coming.
        var mixed = ColonySave.Read(text, Real);
        Arrive(mixed, mixed.Stocks[job.To], job.Good == "timber" ? "wheat" : "timber", 1);
        Assert.Contains("more than it holds, or another good", Refused(mixed));
        // A save without "loose" (step 30a before its fix) reads as not loose.
        var old = JsonNode.Parse(text)!.AsObject();
        foreach (var i in old["inventories"]!.AsArray())
            i!.AsObject().Remove("loose");
        var opened = ColonySave.Opening(old.ToJsonString(), Real, acceptChanged: true).Colony;
        Assert.All(opened.Stocks.Inventories, i => Assert.False(i.Loose));
    }

    [Fact]
    public void A_piles_picture_goes_by_how_full_a_tile_of_it_would_be()
    {
        // 66 timber to a tile; tiers at a quarter, a half, three quarters and full (step 30b).
        Assert.Equal(new[] { 0.25, 0.5, 0.75, 1.0 }, Real.PileTiers);
        Assert.Equal(new[] { 0, 1, 1, 2, 2, 3, 3, 4, 4, 4 },
                     new[] { 0, 1, 16, 17, 33, 34, 49, 50, 66, 70 }.Select(n => Real.PileTier("timber", n)));
        // Lumber holds 250 to a tile: 60 is still small.
        Assert.Equal(1, Real.PileTier("lumber", 60));
    }

    [Fact]
    public void A_full_tile_shows_the_full_pile_whatever_the_tiers_and_a_save_refuses_loose_null()
    {
        // Tiers just under 1 before the last (allowed by the content check): a full tile is still the full picture.
        var files = TestContent.Files();
        var construction = JsonNode.Parse(files["construction.json"]!)!;
        construction["stockpiles"]!["tiers"] = new JsonArray(0.5, 0.75, 0.9999999995, 1.0);
        files["construction.json"] = construction.ToJsonString();
        var odd = Content.Read(files);
        Assert.Equal(4, odd.PileTier("timber", 66));
        Assert.Equal(4, odd.PileTier("timber", 80));
        Assert.Equal(3, odd.PileTier("timber", 65));
        // "loose": null is not "no loose": refused.
        var (colony, _) = Founding.Found(7, Arrival, Real, 24, 24);
        var save = JsonNode.Parse(ColonySave.Text(colony))!.AsObject();
        save["inventories"]!.AsArray()[0]!["loose"] = null;
        Assert.Contains(".loose is not true or false",
                        Assert.Throws<ColonySaveException>(() => ColonySave.Opening(save.ToJsonString(), Real, acceptChanged: true)).Message);
    }
}
