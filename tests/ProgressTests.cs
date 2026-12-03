// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using WardensReckoning.Colony;
using ColonyState = WardensReckoning.Colony.Colony;

namespace WardensReckoning.Tests;

/// <summary>
/// Step 32, library Review 49 (adopted 3 Dec 2026): the founders bring a hand quern (Q1 A), and how far along a
/// building, a taking down, a felling or a workplace's batch is shows in the inspector always and on the map while it
/// is worked (P1 C). The build panel's sections (M1) are UI only.
/// </summary>
public class ProgressTests
{
    static readonly Content Real = TestContent.Real;
    static readonly Moment Spring = new(Calendar.TickOf(1, 1, 1, 8, 0));

    static ColonyState Found() => Founding.Found(7, Spring, Real, 24, 24).Colony;

    // Runs a second at a time (at most `seconds`) until `until` holds; whether it did.
    static bool RunUntil(ColonyState colony, Func<bool> until, int seconds)
    {
        for (int i = 0; i < seconds && !until(); i++)
            colony.Run(1);
        return until();
    }

    [Fact]
    public void The_founders_bring_a_hand_quern_beside_the_sawhorse_and_it_grinds()
    {
        var colony = Found();
        var work = colony.Work!;
        Assert.Equal(new[] { "quern", "sawhorse" }, work.Sites.Select(s => s.Workshop).OrderBy(w => w, StringComparer.Ordinal));
        var quern = work.Sites.Single(s => s.Workshop == "quern");
        var sawhorse = work.Sites.Single(s => s.Workshop == "sawhorse");
        Assert.NotEqual(Ground.TileOf(quern.X, quern.Y), Ground.TileOf(sawhorse.X, sawhorse.Y));
        work.Order(quern.Id, "grind_wheat", 1);
        colony.RunMinutes(8 * 60);
        Assert.True(colony.Stocks.Ledger.Any(e => e.Good == "flour" && e.Amount > 0), "no flour was ground");
    }

    [Fact]
    public void A_building_shows_how_far_along_it_is_and_keeps_it_when_paused()
    {
        var colony = Found();
        var work = colony.Work!;
        var project = work.Plan("crate", 30, 26).Project!;
        Assert.Equal((0.0, false), work.Progress(project.Id));
        Assert.Contains(Inspect.Tile(colony, 30, 26).Lines, l => l.Label == "Progress" && l.Text == "0% done");
        Assert.True(RunUntil(colony, () => work.Progress(project.Id).Worked, 4 * 3600));
        colony.RunMinutes(5);
        var (share, worked) = work.Progress(project.Id);
        Assert.True(worked);
        Assert.InRange(share, 0.01, 0.99);
        // Paused: nobody works it, and it keeps what was done.
        work.Pause(project.Id, true);
        var paused = work.Progress(project.Id);
        Assert.False(paused.Worked);
        Assert.Equal(share, paused.Share, 6);
        Assert.Contains(Inspect.Tile(colony, 30, 26).Lines, l => l.Label == "Progress" && l.Text == Inspect.Percent(share) + " done");
        // Resumed and finished: the project is gone.
        work.Pause(project.Id, false);
        colony.RunMinutes(3 * 60);
        Assert.DoesNotContain(work.Projects, p => p.Id == project.Id);
    }

    [Fact]
    public void A_workplaces_batch_shows_its_progress_while_it_is_worked()
    {
        var colony = Found();
        var work = colony.Work!;
        var quern = work.Sites.Single(s => s.Workshop == "quern");
        Assert.Null(work.Progress(quern));
        work.Order(quern.Id, "grind_wheat", 1);
        Assert.True(RunUntil(colony, () => work.Progress(quern) is (_, true), 6 * 3600));
        colony.RunMinutes(2);
        var (share, worked) = work.Progress(quern)!.Value;
        Assert.True(worked);
        Assert.InRange(share, 0.001, 0.999);
        var (x, y) = Ground.TileOf(quern.X, quern.Y);
        Assert.Contains(Inspect.Tile(colony, x, y).Lines, l => l.Label == "Progress" && l.Text == Inspect.Percent(share) + " of the batch done");
    }

    [Theory]
    [InlineData(0.0, "0%")]
    [InlineData(0.405, "40%")]
    [InlineData(0.999, "99%")]
    [InlineData(1.0, "100%")]
    public void A_share_is_shown_as_a_whole_percent_rounded_down(double share, string shown) =>
        Assert.Equal(shown, Inspect.Percent(share));
}
