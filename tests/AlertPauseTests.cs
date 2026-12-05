// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using WardensReckoning.Colony;

namespace WardensReckoning.Tests;

/// <summary>
/// Step 41, library Review 55 (adopted 5 Dec 2026): the game pauses by itself on a new serious or middle alert, never
/// on work waiting; an alert already showing does not pause again, one that clears and comes back does; alerts that
/// come together give one pause; and looking for them changes nothing in the colony.
/// </summary>
public class AlertPauseTests
{
    static Alert Serious(string key) => new(key, 3, "serious " + key);
    static Alert Middle(string key) => new(key, 2, "middle " + key);
    static Alert Low(string key) => new(key, 1, "low " + key);

    [Fact]
    public void The_first_look_only_takes_note()
    {
        var watch = new AlertPause();
        Assert.Empty(watch.Look(new[] { Serious("a"), Middle("b") }));
        Assert.Empty(watch.Look(new[] { Serious("a"), Middle("b") }));
    }

    [Fact]
    public void A_new_serious_or_middle_alert_pauses_and_work_waiting_does_not()
    {
        var watch = new AlertPause();
        watch.Look(Array.Empty<Alert>());
        Assert.Empty(watch.Look(new[] { Low("waits:x") }));
        Assert.Equal(new[] { "b" }, watch.Look(new[] { Middle("b"), Low("waits:x") }).Select(a => a.Key));
        Assert.Equal(new[] { "a" }, watch.Look(new[] { Serious("a"), Middle("b"), Low("waits:x") }).Select(a => a.Key));
    }

    [Fact]
    public void An_alert_still_showing_does_not_pause_again_and_one_that_comes_back_does()
    {
        // An alert put away with × is still showing (its condition holds), so the same rule covers it.
        var watch = new AlertPause();
        watch.Look(Array.Empty<Alert>());
        Assert.Single(watch.Look(new[] { Middle("b") }));
        Assert.Empty(watch.Look(new[] { Middle("b") }));
        Assert.Empty(watch.Look(Array.Empty<Alert>()));              // cleared
        Assert.Single(watch.Look(new[] { Middle("b") }));            // back: new again
    }

    [Fact]
    public void Alerts_that_come_together_give_one_pause_naming_the_most_serious()
    {
        var watch = new AlertPause();
        watch.Look(Array.Empty<Alert>());
        var paused = watch.Look(new[] { Serious("a"), Middle("b"), Middle("c") });
        Assert.Equal(3, paused.Count);
        Assert.Equal("Paused: serious a (and 2 more)", AlertPause.Words(paused));
        Assert.Equal("Paused: middle b", AlertPause.Words(new[] { Middle("b") }));
    }

    [Fact]
    public void A_colony_watched_for_alerts_runs_exactly_as_one_that_is_not()
    {
        // Two colonies from the same founding, each with 10 flour in the open that has already spent twelve of its
        // fourteen days (lesson 31b). One is run in frames of 480 ticks (×20) with the watcher looking after each;
        // the other straight through. On the next morning the flour will spoil by tomorrow: the watcher catches that
        // alert, and both colonies end the same, to the byte of their saves.
        var spring = new Moment(Calendar.TickOf(1, 1, 1, 8, 0));
        var (watched, wCarts, wTile) = SpoilageTests.Yard(spring);
        var (straight, sCarts, sTile) = SpoilageTests.Yard(spring);
        foreach (var (colony, carts, tile) in new[] { (watched, wCarts, wTile), (straight, sCarts, sTile) })
        {
            carts.Emptying = true;                  // the flour stays in the open
            SpoilageTests.Arrive(colony, tile, "flour", 10, spent: 12 * colony.Work!.DailySpend(tile, "flour"));
        }
        var watch = new AlertPause();
        Assert.Empty(watch.Look(Inspect.Alerts(watched)));
        var caught = new List<Alert>();
        int frames = 2 * Calendar.TicksPerDay / Pacer.MostTicksAFrame;
        for (int frame = 0; frame < frames; frame++)
        {
            watched.Run(Pacer.MostTicksAFrame);
            caught.AddRange(watch.Look(Inspect.Alerts(watched)));
        }
        straight.Run(frames * Pacer.MostTicksAFrame);
        Assert.Contains(caught, a => a.Key.StartsWith("spoils:") && a.Severity == 2);
        Assert.Equal(ColonySave.Text(straight), ColonySave.Text(watched));
    }
}
