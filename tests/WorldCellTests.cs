// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using System.Text.Json.Nodes;
using WardensReckoning.Colony;
using WardensReckoning.Sim;
using WardensReckoning.World;

namespace WardensReckoning.Tests;

/// <summary>Step 51a, library Review 62 F5 and F9: the cells the colony has seen, what a cell holds, and roads.</summary>
public class WorldCellTests
{
    static readonly Content Real = TestContent.Real;
    static string Fixture => Path.Combine(AppContext.BaseDirectory, "fixtures", "world-7");

    static (Colony.Colony Colony, Game Game) Colony()
    {
        var game = new Game(ExportedWorld.Read(Fixture), 1);
        var (colony, _) = TestContent.WaterInCarts(Founding.Found(7, new Moment(Calendar.TickOf(1, 1, 1, 9, 0)), Real, 24, 20));
        colony.Join(game, game.Year);
        var water = game.World.Grid("water");
        colony.Site = Enumerable.Range(44, 6).Select(x => (x, 55)).First(c => water[c.Item1, c.Item2] == 0);
        colony.WorldSize = game.World.Size;
        return (colony, game);
    }

    static IEnumerable<(int X, int Y)> Cells(ExportedWorld world) =>
        Enumerable.Range(0, world.Size).SelectMany(y => Enumerable.Range(0, world.Size).Select(x => (x, y)));

    static HashSet<(int, int)> RoadCells(ExportedWorld world) =>
        world.Data["routes"]!.AsArray().SelectMany(r => r!["cells"]!.AsArray()).Select(c => ((int)c![0]!, (int)c[1]!)).ToHashSet();

    [Fact]
    public void The_colony_sees_round_itself_and_where_its_parties_pass_and_keeps_it()
    {
        var (colony, game) = Colony();
        var work = colony.Work!;
        var (sx, sy) = colony.Site!.Value;
        Assert.True(work.Seen(sx + Real.ExpeditionSight, sy - Real.ExpeditionSight));
        Assert.False(work.Seen(sx + Real.ExpeditionSight + 1, sy));
        var far = (X: sx + 10, Y: sy);
        Assert.Equal("Not seen yet.", work.CellHolds(far));
        colony.Knowledge.Seen.Add(far.Y * game.World.Size + far.X);         // as a party passing would
        Assert.True(work.Seen(far.X, far.Y));
        Assert.NotEqual("Not seen yet.", work.CellHolds(far));
        string text = ColonySave.Text(colony);
        Assert.Contains(far.Y * game.World.Size + far.X, ColonySave.Read(text, Real).Knowledge.Seen);
        // With the whole world shown, every cell is seen.
        colony.Knowledge.Whole = true;
        Assert.True(work.Seen(0, 0));
    }

    [Fact]
    public void A_cell_tells_its_river_lake_landform_coast_road_and_volcano_but_never_ore()
    {
        var (colony, game) = Colony();
        var world = game.World;
        var work = colony.Work!;
        colony.Knowledge.Whole = true;
        int Value(string grid, (int X, int Y) c) => world.Grid(grid).Values[c.Y * world.Size + c.X];
        var river = Cells(world).First(c => Value("water", c) == 3);
        Assert.Contains("river", work.CellHolds(river));
        var canyon = Cells(world).First(c => Value("landforms", c) == 1);
        Assert.Contains("canyon", work.CellHolds(canyon));
        var beach = Cells(world).First(c => Value("coasts", c) == 1);
        Assert.Contains("beach", work.CellHolds(beach));
        var road = RoadCells(world).First();
        Assert.Contains("a road", work.CellHolds(road));
        var volcano = world.Data["volcanoes"]!.AsArray().Select(v => ((int)v!["x"]!, (int)v["y"]!)).First(c => Value("water", c) == 0);
        Assert.Contains("volcano", work.CellHolds(volcano) ?? "");
        // Ore, mines and metal: never told.
        foreach (var cell in Cells(world))
            if (work.CellHolds(cell) is string said)
                Assert.DoesNotMatch("(?i)\\b(ore|mine|metal)\\b", said);
    }

    [Fact]
    public void Along_a_road_it_has_seen_a_party_goes_a_quarter_faster()
    {
        var (colony, game) = Colony();
        var world = game.World;
        var work = colony.Work!;
        var roads = RoadCells(world);
        var water = world.Grid("water");
        // Two neighbouring road cells on dry land, far from the colony (so not seen yet).
        var (sx, sy) = colony.Site!.Value;
        var pair = roads.SelectMany(a => roads.Where(b => Math.Max(Math.Abs(a.Item1 - b.Item1), Math.Abs(a.Item2 - b.Item2)) == 1)
                                              .Select(b => (a, b)))
                        .First(p => water[p.a.Item1, p.a.Item2] == 0 && water[p.b.Item1, p.b.Item2] == 0
                                    && Math.Abs(p.b.Item1 - sx) > Real.ExpeditionSight + 1);
        double unseen = work.WayDays(new[] { pair.a, pair.b })!.Value;
        colony.Knowledge.Seen.Add(pair.b.Item2 * world.Size + pair.b.Item1);
        double seen = work.WayDays(new[] { pair.a, pair.b })!.Value;
        Assert.Equal(unseen / Real.ExpeditionRoad, seen, 9);
        Assert.Equal(1.25, Real.ExpeditionRoad);
    }
}
