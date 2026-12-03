// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using WardensReckoning.Colony;

namespace WardensReckoning.Tests;

/// <summary>
/// Step 33, library Review 50 S1 (adopted 3 Dec 2026): the player picks the season the colony starts in. It begins at
/// 08:00 on the first day of the season's first month, and everything that follows the calendar follows it.
/// </summary>
public class StartingSeasonTests
{
    static readonly Content Real = TestContent.Real;

    [Theory]
    [InlineData(0, 1, "Spring")]
    [InlineData(1, 4, "Summer")]
    [InlineData(2, 7, "Autumn")]
    [InlineData(3, 10, "Winter")]
    public void A_colony_begins_on_the_first_morning_of_its_season(int season, int month, string name)
    {
        var start = Founding.Start(season);
        Assert.Equal((1, month, 1, 8, 0), (start.Year, start.Month, start.DayOfMonth, start.Hour, start.Minute));
        Assert.Equal(season, start.Season);
        Assert.Equal(name, Calendar.SeasonNames[start.Season]);
        var (colony, _) = Founding.Found(7, start, Real, 24, 24);
        Assert.Equal(start.Tick, colony.Now.Tick);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(4)]
    public void There_are_only_four_seasons(int season) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Founding.Start(season));

    [Fact]
    public void A_winter_start_in_a_cold_land_freezes_its_water_from_the_first_day()
    {
        var (colony, _) = Founding.Found(7, Founding.Start(3), Real, 24, 24);
        var work = colony.Work!;
        work.Cold = true;                                      // as a colony founded in a cold biome is
        Assert.True(work.Freezing);
        var (spring, _) = Founding.Found(7, Founding.Start(0), Real, 24, 24);
        spring.Work!.Cold = true;
        Assert.False(spring.Work.Freezing);
    }

    [Fact]
    public void Food_keeps_by_the_season_it_starts_in()
    {
        // Flour in the open: 14 days in spring, twice as long in winter (Review 47).
        var (winter, _) = Founding.Found(7, Founding.Start(3), Real, 24, 24);
        var tile = winter.Work!.AddStockpile("Yard", 10, 24, 1, 1).Tiles[0];
        var (spring, _) = Founding.Found(7, Founding.Start(0), Real, 24, 24);
        var springTile = spring.Work!.AddStockpile("Yard", 10, 24, 1, 1).Tiles[0];
        Assert.InRange(spring.Work.DailySpend(springTile, "flour") - 2 * winter.Work.DailySpend(tile, "flour"), -1, 1);   // (each rounded up)
    }

    [Fact]
    public void A_winter_colony_is_saved_and_read_back_in_winter()
    {
        var (colony, _) = Founding.Found(7, Founding.Start(3), Real, 24, 24);
        colony.RunMinutes(60);
        var loaded = ColonySave.Read(ColonySave.Text(colony), Real);
        Assert.Equal(colony.Now.Tick, loaded.Now.Tick);
        Assert.Equal(3, loaded.Now.Season);
    }
}
