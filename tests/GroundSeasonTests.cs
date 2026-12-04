// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using System.Text.Json.Nodes;
using WardensReckoning.Colony;

namespace WardensReckoning.Tests;

/// <summary>
/// Step 37, library Review 51 W3 to W5 and W7 (adopted 3 Dec 2026): the land shows the seasons, recoloured by the
/// tints of art batch 5 revision 2, changing tile by tile over the first days of a season, and snowed over in a cold
/// biome's freezing months.
/// </summary>
public class GroundSeasonTests
{
    static readonly Content Real = TestContent.Real;
    static readonly IReadOnlySet<int> Winter = new HashSet<int> { 10, 11, 12 };
    static readonly int[] Seasons = { 0, 1, 2, 3 };

    static Moment Day(int month, int day) => new(Calendar.TickOf(1, month, day, 12, 0));

    [Fact]
    public void The_tints_match_the_art_desks_test_vectors_to_the_byte()
    {
        // tests/fixtures/ground_tint_vectors.json: art batch 5 revision 2's 216 vectors (every palette colour of every
        // land surface in every season), worked out by the art desk's own script.
        var vectors = JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "ground_tint_vectors.json")))!.AsArray();
        Assert.Equal(216, vectors.Count);
        foreach (var v in vectors)
        {
            int season = Array.FindIndex(Calendar.SeasonNames, n => n.Equals((string)v!["season"]!, StringComparison.OrdinalIgnoreCase));
            var input = v!["input_rgb"]!.AsArray().Select(n => (byte)(int)n!).ToArray();
            var expected = v["expected_rgb"]!.AsArray().Select(n => (byte)(int)n!).ToArray();
            var tint = Real.GroundSeasons.TintOf((string)v["surface"]!, season);
            Assert.Equal((expected[0], expected[1], expected[2]), tint.Apply(input[0], input[1], input[2]));
        }
    }

    [Fact]
    public void Summer_and_snow_and_water_are_not_recoloured()
    {
        foreach (var surface in new[] { "grass", "rough", "sand", "mud", "road" })
            Assert.Equal(((byte)92, (byte)120, (byte)58), Real.GroundSeasons.TintOf(surface, 1).Apply(92, 120, 58));
        foreach (int season in Seasons)
        {
            Assert.Equal(((byte)200, (byte)210, (byte)220), Real.GroundSeasons.TintOf("snow", season).Apply(200, 210, 220));
            Assert.Same(GroundTint.None, Real.GroundSeasons.TintOf("fresh_water", season));
        }
        Assert.Equal(10, Real.GroundSeasons.ChangeDays);
    }

    [Fact]
    public void Every_tile_lags_by_up_to_change_days_less_one_and_all_lags_occur()
    {
        var lags = new HashSet<int>();
        for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                int lag = GroundLook.Lag(x, y, 10);
                Assert.InRange(lag, 0, 9);
                Assert.Equal(lag, GroundLook.Lag(x, y, 10));                    // the same tile, the same lag
                lags.Add(lag);
            }
        Assert.Equal(10, lags.Count);
        Assert.Equal(0, GroundLook.Lag(5, 7, 1));                                // one day: no lag
    }

    [Fact]
    public void A_new_season_spreads_over_the_land_in_change_days()
    {
        // Summer begins on month 4, day 1. On that day some tiles show summer, the rest spring; by day 10 all summer.
        var tiles = Enumerable.Range(0, 400).Select(i => (X: i % 20, Y: i / 20)).ToList();
        int Summer(Moment now) => tiles.Count(t => GroundLook.At(now, t.X, t.Y, 10, false, Winter).Season == 1);
        Assert.Equal(0, Summer(Day(3, 28)));
        int first = Summer(Day(4, 1)), fifth = Summer(Day(4, 5));
        Assert.InRange(first, 1, 120);                                            // about a tenth
        Assert.True(fifth > first);
        Assert.Equal(400, Summer(Day(4, 10)));
        // Each tile turns on the day of its lag.
        foreach (var (x, y) in tiles)
        {
            int lag = GroundLook.Lag(x, y, 10);
            Assert.Equal(1, GroundLook.At(Day(4, 1 + lag), x, y, 10, false, Winter).Season);
            if (lag > 0)
                Assert.Equal(0, GroundLook.At(Day(4, lag), x, y, 10, false, Winter).Season);
        }
    }

    [Fact]
    public void Snow_comes_and_goes_tile_by_tile_only_in_a_cold_biome()
    {
        var tiles = Enumerable.Range(0, 400).Select(i => (X: i % 20, Y: i / 20)).ToList();
        int Snowy(Moment now, bool cold) => tiles.Count(t => GroundLook.At(now, t.X, t.Y, 10, cold, Winter).Snow);
        Assert.Equal(0, Snowy(Day(9, 28), true));
        Assert.InRange(Snowy(Day(10, 1), true), 1, 120);
        Assert.Equal(400, Snowy(Day(10, 10), true));
        Assert.Equal(400, Snowy(Day(12, 28), true));
        var thaw = new Moment(Calendar.TickOf(2, 1, 1, 12, 0));                   // year 2, the first day after the freezing months
        Assert.InRange(Snowy(thaw, true), 280, 399);                              // most still under snow
        Assert.Equal(0, Snowy(new Moment(Calendar.TickOf(2, 1, 10, 12, 0)), true));
        Assert.Equal(0, Snowy(Day(11, 15), false));                               // a mild biome: never snow
    }

    [Fact]
    public void The_first_days_of_the_calendar_show_its_first_day()
    {
        // A colony founded on the first day of year 1: no tile shows a day before it.
        foreach (var (x, y) in new[] { (0, 0), (3, 9), (17, 2) })
            Assert.Equal(0, GroundLook.Shown(new Moment(0), x, y, 10).Tick);
    }

    [Fact]
    public void The_stamp_changes_only_while_the_land_is_changing()
    {
        string Stamp(Moment now) => GroundLook.Stamp(now, 10, true, Winter);
        Assert.Equal(Stamp(Day(5, 12)), Stamp(Day(5, 20)));                     // midsummer: nothing changes
        Assert.NotEqual(Stamp(Day(7, 1)), Stamp(Day(7, 2)));                    // the first days of autumn
        Assert.Equal(Stamp(Day(7, 12)), Stamp(Day(8, 1)));                      // autumn has spread
        Assert.NotEqual(Stamp(Day(10, 3)), Stamp(Day(10, 4)));                  // snow coming
    }
}
