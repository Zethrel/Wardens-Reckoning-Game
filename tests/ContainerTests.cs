// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using System.Text.Json.Nodes;
using WardensReckoning.Colony;
using ColonyState = WardensReckoning.Colony.Colony;

namespace WardensReckoning.Tests;

/// <summary>
/// Step 30c, library Review 48 (adopted 2 Dec 2026): crates and barrels. A crate holds wheat, flour and rations
/// mixed, up to 1,500 L by volume; the barrel holds water alone or that food mixed, up to 100 L, switching only when
/// empty; food keeps twice as long in a container; food goes to the store where it keeps longest, and stored food is
/// moved only to a strictly better one, keeping its life.
/// </summary>
public class ContainerTests
{
    static readonly Content Real = TestContent.Real;
    static readonly Moment Spring = new(Calendar.TickOf(1, 1, 1, 8, 0));

    static void Arrive(ColonyState colony, Inventory to, string good, int amount, int spent = 0) =>
        colony.Stocks.Arrive(colony.Ids.Next<OperationId>(), colony.Now.Tick, to.Id, good, amount, spent);

    // A colony with a crate set up on tile (14, 24), and a one-tile stockpile in the open at (10, 24).
    static (ColonyState Colony, Inventory Carts, Inventory Crate, Inventory Tile) Yard()
    {
        var (colony, carts) = Founding.Found(7, Spring, Real, 24, 24);
        var crate = colony.Work!.SetUp("crate", 14, 24)!;
        return (colony, carts, crate, colony.Work.AddStockpile("Yard", 10, 24, 1, 1).Tiles[0]);
    }

    [Fact]
    public void A_crate_holds_food_mixed_by_volume_and_nothing_else()
    {
        var (colony, _, crate, _) = Yard();
        var work = colony.Work!;
        Assert.Equal(("Crate", 1500), (crate.Name, crate.Capacity!.Value));
        Assert.Equal((1153, 937, 1875), (work.RoomIn(crate, "wheat"), work.RoomIn(crate, "flour"), work.RoomIn(crate, "ration")));
        Assert.False(crate.Takes("timber"));
        Assert.False(crate.Takes("lumber"));
        Assert.False(crate.Takes("water"));
        Assert.Equal(0, work.RoomIn(crate, "water"));                      // a liquid never goes in a crate
        // 1,000 wheat take 1,300 L: 200 L are left, 125 flour.
        Arrive(colony, crate, "wheat", 1000);
        Assert.Equal((125, 250, 153), (work.RoomIn(crate, "flour"), work.RoomIn(crate, "ration"), work.RoomIn(crate, "wheat")));
        Assert.Equal(1300, work.LitresIn(crate));
        Assert.Equal(3, work.ContainerTier(crate));                        // more than two thirds full
    }

    [Fact]
    public void A_barrel_holds_water_or_food_and_switches_only_when_empty()
    {
        var (colony, _, _, _) = Yard();
        var work = colony.Work!;
        var barrel = TestContent.FoundersWater(colony);
        Assert.True(work.Switches(barrel));
        Assert.False(work.ForFood(barrel));
        Assert.Equal(0, work.RoomIn(barrel, "wheat"));                     // it holds water
        work.UseFor(barrel.Id, food: true);
        Assert.True(barrel.Takes("wheat") && !barrel.Takes("water"));
        Assert.Equal(0, work.RoomIn(barrel, "water"));                     // for food now: no more water
        Assert.Equal(0, work.RoomIn(barrel, "wheat"));                     // still water in it: no food yet
        // Its water gone, it takes food: 100 L, 76 wheat, mixed with flour.
        foreach (var job in work.Jobs.Where(j => j.To == barrel.Id || j.From == barrel.Id).ToList())
            work.Cancel(job.Id);
        var water = colony.Stocks.Reserve(barrel.Id, "water", barrel.Count("water"), "test").Reservation!;
        colony.Stocks.Make(colony.Ids.Next<OperationId>(), colony.Now.Tick, new[] { water.Id }, barrel.Id, new Dictionary<string, int>());
        Assert.Equal(76, work.RoomIn(barrel, "wheat"));
        Arrive(colony, barrel, "wheat", 40);                               // 52 L
        Assert.Equal(30, work.RoomIn(barrel, "flour"));
        // Back to water: not while wheat is in it.
        work.UseFor(barrel.Id, food: false);
        Assert.Equal(0, work.RoomIn(barrel, "water"));
        // A wash basin and a crate cannot switch.
        Assert.Throws<InvalidOperationException>(() => work.UseFor(work.SetUp("crate", 16, 24)!.Id, food: false));
    }

    [Fact]
    public void Food_keeps_twice_as_long_in_a_container_as_where_it_stands()
    {
        var (colony, carts, crate, tile) = Yard();
        var work = colony.Work!;
        // Flour in spring: open ground 14 days, a crate outdoors 28 (as the carts).
        Assert.Equal((71429, 35715, 35715), (work.DailySpend(tile, "flour"), work.DailySpend(crate, "flour"), work.DailySpend(carts, "flour")));
        Arrive(colony, crate, "flour", 10);
        colony.RunMinutes(27 * 24 * 60);
        Assert.Equal(10, crate.Count("flour"));
        colony.RunMinutes(24 * 60);
        Assert.Equal(0, crate.Count("flour"));
        Assert.Contains(colony.Work!.Told, n => n.Text == "10 flour spoiled at the crate at (14, 24).");
    }

    [Fact]
    public void A_load_of_food_goes_where_it_keeps_longest_then_the_nearest()
    {
        var (colony, carts, crate, tile) = Yard();
        var work = colony.Work!;
        carts.Emptying = true;
        colony.RunMinutes(12 * 60);
        // The carts' wheat and rations went to the crate, not the nearer open stockpile; lumber to the stockpile.
        Assert.Equal(0, tile.Count("flour") + tile.Count("wheat") + tile.Count("ration"));
        Assert.True(crate.Count("ration") > 0 && crate.Count("wheat") > 0);
        Assert.True(tile.Count("lumber") > 0);
        Assert.Equal(colony.Stocks.Accounted("flour"), colony.Stocks.Total("flour"));
    }

    [Fact]
    public void Stored_food_is_moved_up_to_a_better_place_keeping_its_life_and_never_back()
    {
        var (colony, _, crate, tile) = Yard();
        var work = colony.Work!;
        Arrive(colony, tile, "flour", 30, spent: 400_000);
        colony.RunMinutes(6 * 60);
        Assert.Equal(0, tile.Count("flour"));
        // Moved, it is no fresher: the 30 flour keep the life they had spent (and the hours since, none a morning).
        Assert.Equal(new[] { (400_000, 30) }, crate.Lots("flour").Select(l => (l.Spent, l.Count)).ToArray());
        // A second crate is no better than the first: nothing moves between them.
        var other = work.SetUp("crate", 12, 24)!;
        colony.RunMinutes(6 * 60, _ => Assert.DoesNotContain(work.Jobs, j => j.From == crate.Id && j.To == other.Id));
        Assert.Equal(30, crate.Count("flour"));
    }

    [Fact]
    public void Nothing_better_with_room_leaves_food_where_it_is()
    {
        var (colony, carts, crate, tile) = Yard();
        var work = colony.Work!;
        carts.Emptying = true;                                              // the carts (as good as a crate) take nothing
        Arrive(colony, crate, "wheat", 1153);                               // the crate is full
        Arrive(colony, tile, "flour", 10);
        colony.RunMinutes(6 * 60);
        Assert.Equal(10, tile.Count("flour"));
        Assert.Equal(0, work.RoomIn(crate, "flour"));
    }

    [Fact]
    public void A_container_stands_on_a_tile_of_its_own()
    {
        var (colony, _, _, _) = Yard();
        var work = colony.Work!;
        Assert.False(work.Check("crate", 10, 24).Ok);                      // the stockpile's tile
        Assert.False(work.Check("water_barrel", 10, 24).Ok);
        Assert.True(work.Check("crate", 18, 26).Ok);
        Assert.NotNull(work.Plan("crate", 18, 26).Project);
        Assert.False(work.CheckStockpile(new Area(17, 26, 2, 1)).Ok);       // over the planned crate
        Assert.False(work.CheckStockpile(new Area(14, 24, 1, 1)).Ok);       // over the crate set up
    }

    [Fact]
    public void A_crate_is_built_with_four_lumber_and_then_takes_food()
    {
        var (colony, carts, _, _) = Yard();
        var work = colony.Work!;
        Assert.Equal((4, 20), (Real.Pieces["crate"].Materials["lumber"], Real.Pieces["crate"].WorkMinutes));
        var project = work.Plan("crate", 18, 26).Project!;
        colony.RunMinutes(4 * 60);
        Assert.DoesNotContain(work.Projects, p => p.Id == project.Id);
        Assert.Equal("crate", colony.Ground!.PieceAt(18, 26));
        var built = colony.Stocks.Inventories.Single(i => i.Capacity == 1500 && Ground.TileOf(i.X, i.Y) == (18, 26));
        Assert.True(built.Takes("flour"));
    }

    [Fact]
    public void A_container_is_emptied_before_it_is_taken_down()
    {
        var (colony, carts, crate, _) = Yard();
        var work = colony.Work!;
        Arrive(colony, crate, "flour", 20, spent: 100_000);
        // The inspector (and so the build panel's Take down tool) offers it.
        var down = Inspect.Commands(colony, 14, 24).Single(c => c.Label == "Take down");
        Assert.Contains("emptied first", down.Tooltip);
        down.Run!();
        var project = work.Projects.Single(p => p.Removing && p.X == 14 && p.Y == 24);
        Assert.True(crate.Emptying);
        Assert.False(crate.Takes("flour"));
        Assert.Contains("emptied first", work.WhyBuild(project.Id)!.Player);
        colony.RunMinutes(8 * 60);
        // Its flour went where it keeps longest (the covered carts, as good as the crate), keeping its life; then the
        // crate came down and its store went with it.
        Assert.Equal(20, carts.Count("flour"));
        Assert.Equal(100_000, carts.Lots("flour").Max(l => l.Spent));
        Assert.Null(colony.Ground!.PieceAt(14, 24));
        Assert.DoesNotContain(colony.Stocks.Inventories, i => i.Id == crate.Id);
    }

    [Fact]
    public void Cancelling_a_taking_down_lets_the_container_take_goods_again()
    {
        var (colony, _, crate, _) = Yard();
        var work = colony.Work!;
        Arrive(colony, crate, "flour", 20);
        var project = work.TakeDown(14, 24).Project!;
        work.CancelBuild(project.Id);
        Assert.False(crate.Emptying);
        Assert.True(crate.Takes("flour"));
    }

    [Fact]
    public void The_inspector_says_how_full_a_container_is_and_how_long_its_food_keeps()
    {
        var (colony, _, crate, _) = Yard();
        Arrive(colony, crate, "flour", 10);
        var lines = Inspect.Tile(colony, 14, 24).Lines.Select(l => l.Label + ": " + l.Text).ToList();
        Assert.Contains("Store: Crate: 10 Flour (16 of 1,500 L)", lines);
        Assert.Contains(lines, l => l.StartsWith("Keeps: Flour: the freshest has about 28 days left, in a crate outdoors in spring"));
        var barrel = TestContent.FoundersWater(colony);
        var (bx, by) = Ground.TileOf(barrel.X, barrel.Y);
        Assert.Contains(Inspect.Tile(colony, bx, by).Lines, l => l.Text.Contains("of 100 L, for water)"));
        Assert.Contains(Inspect.Commands(colony, bx, by), c => c.Key == 'T');
    }

    [Fact]
    public void A_save_keeps_containers_and_refuses_one_overfilled_or_mixed()
    {
        var (colony, _, crate, _) = Yard();
        var work = colony.Work!;
        Arrive(colony, crate, "flour", 10, spent: 250_000);
        work.UseFor(TestContent.FoundersWater(colony).Id, food: true);
        string text = ColonySave.Text(colony);
        var loaded = ColonySave.Read(text, Real);
        Assert.Equal(text, ColonySave.Text(loaded));
        Assert.True(loaded.Work!.ForFood(TestContent.FoundersWater(loaded)));
        // Too much flour for the crate, or water with it: refused.
        foreach (var (good, count) in new[] { ("flour", 1000), ("water", 1) })
        {
            var save = JsonNode.Parse(text)!.AsObject();
            var entry = save["inventories"]!.AsArray().Single(i => i!["name"]!.GetValue<string>() == "Crate")!.AsObject();
            entry["goods"]![good] = count;
            entry["lots"] = new JsonObject();
            Assert.Throws<ColonySaveException>(() => ColonySave.Opening(save.ToJsonString(), Real, acceptChanged: true));
        }
    }

    [Fact]
    public void Food_finds_the_best_tile_of_a_stockpile_partly_indoors()
    {
        // The 30c review: a stockpile is chosen tile by tile for food. Tiles (12..14, 31); walls round (12, 31) with
        // a door on (13, 31): (12, 31) is indoors, the others outdoors.
        var (colony, carts) = Founding.Found(7, Spring, Real, 24, 24);
        var work = colony.Work!;
        var pile = work.AddStockpile("Mixed", 12, 31, 3, 1);
        pile.Accepts.Add("flour");
        var ground = colony.Ground!;
        foreach (var (x, y) in new[] { (11, 30), (12, 30), (13, 30), (11, 31), (11, 32), (12, 32), (13, 32) })
            ground.AddPiece("wall", true, x, y);
        ground.AddPiece("door", false, 13, 31, closes: true);
        Assert.True(ground.Indoors(12, 31) && !ground.Indoors(14, 31));
        var outside = pile.Tiles.Single(t => Ground.TileOf(t.X, t.Y) == (14, 31));
        var inside = pile.Tiles.Single(t => Ground.TileOf(t.X, t.Y) == (12, 31));
        Arrive(colony, outside, "flour", 20, spent: 300_000);
        colony.RunMinutes(6 * 60);
        // Moved up from the open tile to the indoor one (84 days, not 14), keeping its life.
        Assert.Equal(20, inside.Count("flour"));
        Assert.Equal(300_000, inside.Lots("flour").Max(l => l.Spent));
    }

    [Fact]
    public void A_save_with_a_switched_barrel_and_food_on_its_way_reloads_the_same()
    {
        var (colony, carts) = Founding.Found(7, Spring, Real, 24, 24);
        var work = colony.Work!;
        var barrel = TestContent.FoundersWater(colony);
        work.UseFor(barrel.Id, food: true);
        foreach (var job in work.Jobs.Where(j => j.To == barrel.Id || j.From == barrel.Id).ToList())
            work.Cancel(job.Id);
        var water = colony.Stocks.Reserve(barrel.Id, "water", barrel.Count("water"), "test").Reservation!;
        colony.Stocks.Make(colony.Ids.Next<OperationId>(), colony.Now.Tick, new[] { water.Id }, barrel.Id, new Dictionary<string, int>());
        carts.Emptying = true;                                  // its food goes to the barrel, the only store for it
        Job? Coming() => work.Jobs.FirstOrDefault(j => j.To == barrel.Id && j.Step == Step.Carrying);
        for (int i = 0; i < 6 * 3600 && Coming() == null; i++)
            colony.Run(1);
        Assert.NotNull(Coming());
        string text = ColonySave.Text(colony);
        var loaded = ColonySave.Read(text, Real);
        Assert.Equal(text, ColonySave.Text(loaded));
        var again = TestContent.FoundersWater(loaded);
        Assert.True(loaded.Work!.ForFood(again));
        Assert.Equal(work.RoomIn(barrel, "wheat"), loaded.Work.RoomIn(again, "wheat"));
        Assert.Equal(0, loaded.Work.RoomIn(again, "water"));
    }

    [Fact]
    public void A_container_with_goods_on_their_way_to_it_is_taken_down_only_once_they_are_carried_on()
    {
        var (colony, carts) = Founding.Found(7, Spring, Real, 24, 24);
        var work = colony.Work!;
        var crate = work.SetUp("crate", 14, 24)!;
        carts.Emptying = true;
        Job? Coming() => work.Jobs.FirstOrDefault(j => j.To == crate.Id && j.Step == Step.Carrying);
        for (int i = 0; i < 6 * 3600 && Coming() == null; i++)
            colony.Run(1);
        Assert.NotNull(Coming());
        var project = work.TakeDown(14, 24).Project!;
        Assert.Contains("emptied first", work.WhyBuild(project.Id)!.Player);
        carts.Emptying = false;                                 // somewhere for its food to go
        colony.RunMinutes(12 * 60, _ =>
        {
            // Never taken down while anything is in it or on its way to or from it.
            if (colony.Ground!.PieceAt(14, 24) == null)
                Assert.DoesNotContain(work.Jobs, j => j.To == crate.Id || j.From == crate.Id);
        });
        Assert.Null(colony.Ground!.PieceAt(14, 24));
        Assert.DoesNotContain(colony.Stocks.Inventories, i => i.Id == crate.Id);
        Assert.DoesNotContain(work.Projects, p => p.Id == project.Id);
        foreach (var good in new[] { "wheat", "ration" })
            Assert.Equal(colony.Stocks.Accounted(good), colony.Stocks.Total(good));
    }
}
