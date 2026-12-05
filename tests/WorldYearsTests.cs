// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using System.Text.Json.Nodes;
using WardensReckoning.Colony;
using WardensReckoning.Sim;
using WardensReckoning.World;

namespace WardensReckoning.Tests;

/// <summary>
/// Step 42, library Review 56 (adopted 5 Dec 2026): the colony joins the world's years. Its calendar shows the
/// world's year; the world runs the year just lived at the colony's new year, once; the world is saved inside the
/// colony's save; the same save gives the same colony and world.
/// </summary>
public class WorldYearsTests
{
    static readonly Content Real = TestContent.Real;
    static string Fixture => Path.Combine(AppContext.BaseDirectory, "fixtures", "world-7");
    static Game NewGame(string folder) => new(ExportedWorld.Read(folder), 1);

    // A colony with no work (so running a whole year takes a moment), founded `at`, joined to a fresh game.
    static (Colony.Colony Colony, Game Game) Bare(Moment at)
    {
        var game = NewGame(Fixture);
        var colony = new Colony.Colony(5, at);
        colony.Join(game, game.Year);
        return (colony, game);
    }

    [Fact]
    public void A_date_shows_the_worlds_year_and_the_tick_stays_the_same()
    {
        var m = new Moment(Calendar.TickOf(1, 1, 1, 8, 0, 5));
        Assert.Equal("1st of Aven, Year 301, 08:00", m.Shown(300));
        Assert.Equal("1st of Aven, Year 301, 08:00:05", m.ShownWithSeconds(300));
        Assert.Equal("1st of Aven, Year 1, 08:00", m.ToString());                 // counted from the founding
        Assert.Equal(m.ToString(), m.Shown(0));
    }

    [Fact]
    public void A_colony_founded_in_a_world_lives_in_the_year_after_the_worlds_last()
    {
        var game = NewGame(Fixture);
        int last = game.Year;
        var (colony, _) = Founding.Found(7, Founding.Start(0), Real, 24, 20);
        colony.Join(game, last);
        Assert.Equal(last, colony.YearsBefore);
        Assert.Equal(last + 1, colony.YearOf(colony.Now));
        Assert.Equal("1st of Aven, Year " + (last + 1) + ", 08:00", colony.Shown(colony.Now));
        Assert.Same(game, colony.World);
    }

    [Fact]
    public void The_world_runs_the_year_just_lived_at_midnight_on_new_years_day_and_not_before()
    {
        var (colony, game) = Bare(new Moment(Calendar.TickOf(1, 12, 28, 23, 59, 0)));
        int last = game.Year;
        colony.Run(59);
        Assert.Equal(last, game.Year);                                              // 23:59:59 on the last day
        colony.Run(1);
        Assert.Equal(new Moment(Calendar.TickOf(2, 1, 1)), colony.Now);
        Assert.Equal(last + 1, game.Year);                                          // the colony's first year, run
        Assert.Equal(colony.YearOf(colony.Now) - 1, game.Year);
        colony.Run(Calendar.TicksPerYear - 1);
        Assert.Equal(last + 1, game.Year);                                          // once a year only
        colony.Run(1);
        Assert.Equal(last + 2, game.Year);
    }

    [Fact]
    public void The_world_is_saved_with_the_colony_and_the_same_save_plays_out_the_same()
    {
        // Two colonies from the same seeds, run across a new year: the same saves. One of them saved and loaded,
        // then both run across the next: still the same.
        var near = new Moment(Calendar.TickOf(1, 12, 28, 23, 0));
        var (a, _) = Bare(near);
        var (b, _) = Bare(near);
        a.Run(2 * Calendar.TicksPerHour);
        b.Run(2 * Calendar.TicksPerHour);
        string saved = ColonySave.Text(a);
        Assert.Equal(saved, ColonySave.Text(b));
        var loaded = ColonySave.Read(saved, Real);
        Assert.Equal(a.World!.Year, loaded.World!.Year);
        Assert.Equal(a.YearsBefore, loaded.YearsBefore);
        Assert.Equal(saved, ColonySave.Text(loaded));
        a.Run(Calendar.TicksPerYear);
        loaded.Run(Calendar.TicksPerYear);
        Assert.Equal(ColonySave.Text(a), ColonySave.Text(loaded));
        Assert.Equal(a.YearOf(a.Now) - 1, loaded.World.Year);
    }

    [Fact]
    public void A_save_whose_world_and_colony_disagree_on_the_year_is_refused()
    {
        var (colony, _) = Bare(new Moment(Calendar.TickOf(1, 3, 1)));
        var save = ColonySave.Write(colony);
        save["world"]!["years_before"] = colony.YearsBefore + 1;
        Assert.Contains("its world is in year", Assert.Throws<ColonySaveException>(() => ColonySave.Read(save.ToJsonString(), Real)).Message);
    }

    [Fact]
    public void A_colony_whose_world_export_is_gone_is_refused_with_the_reason()
    {
        string copy = Path.Combine(Scratch.Root, "world-gone-" + Guid.NewGuid());
        Directory.CreateDirectory(copy);
        foreach (string file in Directory.GetFiles(Fixture))
            File.Copy(file, Path.Combine(copy, Path.GetFileName(file)));
        var game = NewGame(copy);
        var colony = new Colony.Colony(5, new Moment(Calendar.TickOf(1, 3, 1)));
        colony.Join(game, game.Year);
        string saved = ColonySave.Text(colony);
        Directory.Delete(copy, true);
        var refused = Assert.Throws<ColonySaveException>(() => ColonySave.Read(saved, Real));
        Assert.Contains("its world could not be read", refused.Message);
        Assert.Contains("no longer at", refused.Message);
    }

    [Fact]
    public void A_world_that_cannot_run_on_shows_its_year_and_stands_still()
    {
        var colony = new Colony.Colony(5, new Moment(Calendar.TickOf(1, 12, 28, 23, 0)));
        colony.Join(null, 300);
        colony.Run(2 * Calendar.TicksPerHour);
        Assert.Equal(302, colony.YearOf(colony.Now));
        Assert.Null(colony.World);
        var loaded = ColonySave.Read(ColonySave.Text(colony), Real);
        Assert.Equal(300, loaded.YearsBefore);
        Assert.Null(loaded.World);
    }

    [Fact]
    public void A_colony_save_without_its_world_part_is_refused()
    {
        var (colony, _) = Bare(new Moment(Calendar.TickOf(1, 3, 1)));
        var save = ColonySave.Write(colony);
        save.Remove("world");
        Assert.Throws<ColonySaveException>(() => ColonySave.Read(save.ToJsonString(), Real));
    }
}
