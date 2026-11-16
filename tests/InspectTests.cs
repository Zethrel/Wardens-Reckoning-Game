// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using WardensReckoning.Colony;
using WardensReckoning.World;

namespace WardensReckoning.Tests;

/// <summary>
/// Step 18a: what the colony screen's inspector shows for a tile or a colonist (library Review 38; Shared Systems
/// §19.2). The screen only draws these lines, so they are checked here.
/// </summary>
public class InspectTests
{
    static readonly Content Real = TestContent.Real;
    static readonly Moment Arrival = new(Calendar.TickOf(1, 1, 1, 8, 0));

    static (Colony.Colony Colony, Inventory Carts) Founded() => Founding.Found(7, Arrival, Real, 24, 20);

    static string Text(Inspection inspection, string label) => inspection.Lines.Single(l => l.Label == label).Text;

    [Fact]
    public void A_colonist_shows_what_they_do_where_their_needs_and_what_they_carry()
    {
        var (colony, _) = Founded();
        var ada = colony.Work!.Workers.First();
        ada.Interests.Clear();                                   // (broad interests add a line: FreeTimeTests)
        var shown = Inspect.Worker(colony, ada.Id);
        Assert.Equal(ada.Name, shown.Title);
        Assert.Equal(new[] { "Doing", "Where", "Fatigue", "Hunger", "Hygiene", "Thirst", "Recreation", "Social", "Schedule", "Carpentry", "Construction", "Food preparation", "Forestry", "Carrying" },
                     shown.Lines.Select(l => l.Label));
        Assert.Equal(colony.Work.Doing(ada.Id), Text(shown, "Doing"));
        var (x, y) = Ground.TileOf(ada.X, ada.Y);
        Assert.Equal("(" + x + ", " + y + "), on grass", Text(shown, "Where"));
        Assert.Equal("0 of 100, fine", Text(shown, "Hunger"));
        Assert.Equal("nothing", Text(shown, "Carrying"));
        Assert.StartsWith("standard_day, now ", Text(shown, "Schedule"));
        ada.Needs["thirst"].Level = 70;
        Assert.Equal("70 of 100, urgent", Text(Inspect.Worker(colony, ada.Id), "Thirst"));
    }

    [Theory]
    [InlineData(0, "fine")]
    [InlineData(15, "peckish")]
    [InlineData(35, "wants")]
    [InlineData(64.9, "wants")]
    [InlineData(65, "urgent")]
    [InlineData(90, "critical")]
    public void A_needs_level_has_the_word_of_its_threshold(double level, string word) =>
        Assert.Equal(word, Inspect.Word(Real.Thirst, level));

    [Fact]
    public void A_tile_shows_its_ground_the_stores_bedrolls_and_who_stands_there()
    {
        var (colony, carts) = Founded();
        var (cx, cy) = Ground.TileOf(carts.X, carts.Y);
        var shown = Inspect.Tile(colony, cx, cy);
        Assert.Equal("Tile (24, 20)", shown.Title);
        Assert.Equal("Grass, walked at 80%", Text(shown, "Ground"));
        Assert.Equal(carts.Name + ": 20 Lumber, 30 Travel ration, 50 Timber, 60 Water, 50 Wheat", Text(shown, "Store"));   // by the goods' ids
        Assert.Equal("outdoors", Text(shown, "Shelter"));
        var ada = colony.Work!.Workers.First();
        var (ax, ay) = Ground.TileOf(ada.X, ada.Y);
        Assert.Contains(ada.Name, Text(Inspect.Tile(colony, ax, ay), "Here"));
        var bed = colony.Work.Bedrolls.First();
        var (bx, by) = Ground.TileOf(bed.X, bed.Y);
        Assert.EndsWith("'s", Text(Inspect.Tile(colony, bx, by), "Bedroll"));
        // The stream the founders drink from.
        var spring = colony.Stocks[colony.Work.Springs.First()];
        var (sx, sy) = Ground.TileOf(spring.X, spring.Y);
        Assert.StartsWith("The stream: ", Text(Inspect.Tile(colony, sx, sy), "Water"));
        Assert.Throws<ArgumentOutOfRangeException>(() => Inspect.Tile(colony, -1, 0));
    }

    [Fact]
    public void A_tile_shows_a_rock_a_wall_and_a_building_that_waits_with_why()
    {
        var (colony, _) = Founded();
        var ground = colony.Ground!;
        var rock = Enumerable.Range(0, 48).SelectMany(y => Enumerable.Range(0, 48).Select(x => (x, y))).First(t => ground.ObstacleAt(t.x, t.y) == "rock");
        Assert.Equal("Rock", Text(Inspect.Tile(colony, rock.x, rock.y), "In the way"));
        Assert.DoesNotContain(Inspect.Tile(colony, rock.x, rock.y).Lines, l => l.Label == "Here");
        ground.AddPiece("wall", true, 2, 2);
        Assert.Equal("Timber wall", Text(Inspect.Tile(colony, 2, 2), "Built"));
        // A wall planned while everyone is asleep... or simply paused: the tile says so, and why it waits.
        var (project, placement) = colony.Work!.Plan("wall", 30, 30);
        Assert.True(placement.Ok, placement.Why);
        colony.Work.Pause(project!.Id, true);
        var shown = Inspect.Tile(colony, 30, 30);
        Assert.Equal("Building: Timber wall (paused)", Text(shown, "Project"));
        Assert.Equal(colony.Work.WhyBuild(project.Id)!.Player, Text(shown, "Waiting"));
        // Only on its own tile: not beside it, above it, or below it.
        foreach (var (nx, ny) in new[] { (29, 30), (31, 30), (30, 29), (30, 31) })
            Assert.DoesNotContain(Inspect.Tile(colony, nx, ny).Lines, l => l.Label == "Project");
    }

    [Fact]
    public void Water_says_it_cannot_be_walked_on_and_inspecting_changes_nothing()
    {
        var map = LocalMap.Parse(new System.Text.Json.Nodes.JsonObject
        {
            ["format"] = "the-north-local", ["version"] = 1, ["size"] = 4,
            ["surfaces"] = new System.Text.Json.Nodes.JsonObject { ["g"] = "grass", ["w"] = "fresh_water" },
            ["things"] = new System.Text.Json.Nodes.JsonObject(),
            ["ground"] = new System.Text.Json.Nodes.JsonArray("gggw", "gggw", "gggw", "gggw"),
            ["on_ground"] = new System.Text.Json.Nodes.JsonArray("....", "....", "....", "...."),
            ["water"] = "stream",
        }, "map");
        var (colony, _) = Founding.Found(7, Arrival, Real, map);
        string before = ColonySave.Text(colony);
        var shown = Inspect.Tile(colony, 3, 0);
        Assert.Equal("Fresh water, cannot be walked on", Text(shown, "Ground"));
        Assert.DoesNotContain(shown.Lines, l => l.Label == "Shelter");
        foreach (var w in colony.Work!.Workers)
            Inspect.Worker(colony, w.Id);
        for (int y = 0; y < 4; y++)
            for (int x = 0; x < 4; x++)
                Inspect.Tile(colony, x, y);
        Assert.Equal(before, ColonySave.Text(colony));
    }

    [Fact]
    public void The_colonist_under_a_click_is_the_nearest_within_reach()
    {
        var (colony, _) = Founded();
        var ada = colony.Work!.Workers.First();
        Assert.Equal(ada.Id, Inspect.WorkerAt(colony, ada.X + 0.3, ada.Y)!.Id);
        Assert.Null(Inspect.WorkerAt(colony, ada.X + 5, ada.Y + 5));
        Assert.Equal("nothing", Inspect.Goods(colony, new Dictionary<string, int> { ["timber"] = 0 }));
        Assert.Equal("2 Timber, 1 Wheat", Inspect.Goods(colony, new Dictionary<string, int> { ["wheat"] = 1, ["timber"] = 2 }));
    }

    [Fact]
    public void A_click_on_a_figure_picks_the_frontmost_figure_covering_it()
    {
        var (colony, _) = Founded();
        var ada = colony.Work!.Workers.First();
        // 1.3 tiles above her feet: out of WorkerAt's reach of her feet, inside a figure 1 × 1.5 tiles standing there.
        var under = Inspect.WorkerUnder(colony, ada.X, ada.Y - 1.3)!;
        Assert.True(Math.Abs(ada.X - under.X) <= 0.5 && ada.Y - 1.3 <= under.Y && ada.Y - 1.3 >= under.Y - 1.5);
        // Of all figures covering that point, it is the one standing lowest (drawn in front).
        Assert.DoesNotContain(colony.Work.Workers, w => Math.Abs(ada.X - w.X) <= 0.5 && ada.Y - 1.3 <= w.Y && w.Y > under.Y);
        // Far from everyone, nobody.
        Assert.Null(Inspect.WorkerUnder(colony, ada.X + 5, ada.Y + 5));
    }

    [Fact]
    public void A_lying_figure_is_picked_where_it_lies_not_where_it_would_stand()
    {
        // Standing at (10, 10): 9.5..10.5 across, 8.5..10 up. Lying: 9.25..10.75 across, 9.25..10.25 up.
        Assert.Equal(new Box(9.5, 8.5, 1, 1.5), Inspect.FigureBox(10, 10, false));
        Assert.Equal(new Box(9.25, 9.25, 1.5, 1), Inspect.FigureBox(10, 10, true));
    }

    [Fact]
    public void Picking_uses_where_figures_are_drawn_and_the_one_drawn_last_wins()
    {
        var (colony, _) = Founded();
        var workers = colony.Work!.Workers.ToList();
        var (a, b) = (workers[0], workers[1]);
        // Both drawn on the same spot far from where the simulation has them: the one drawn last (b) is picked.
        (double, double) Spot(Worker w) => w == a || w == b ? (50.0, 50.0) : (w.X, w.Y);
        Assert.Equal(b.Id, Inspect.WorkerUnder(colony, 50, 49, Spot, new[] { a, b })!.Id);
        Assert.Equal(a.Id, Inspect.WorkerUnder(colony, 50, 49, Spot, new[] { b, a })!.Id);
        // The simulation's own position no longer counts once the figure is drawn elsewhere.
        if (Math.Abs(a.X - 50) > 2 || Math.Abs(a.Y - 50) > 2)
            Assert.NotEqual(a.Id, Inspect.WorkerUnder(colony, a.X, a.Y - 1, Spot, new[] { a, b })?.Id);
    }

    [Fact]
    public void A_collapsed_colonist_is_picked_by_their_head_on_the_ground_not_in_the_air()
    {
        var (colony, _) = Founded();
        var a = colony.Work!.Workers.First();
        (double, double) Far(Worker w) => w == a ? (40.0, 40.0) : (w.X + 100, w.Y + 100);
        var order = new[] { a };
        a.Collapsed = "hunger";
        Assert.Equal(a.Id, Inspect.WorkerUnder(colony, 39.3, 39.8, Far, order)!.Id);     // the head, lying to the left
        Assert.Null(Inspect.WorkerUnder(colony, 40, 38.7, Far, order));                 // where a standing head would be
    }
}
