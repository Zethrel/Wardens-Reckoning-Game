// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using WardensReckoning.Colony;

namespace WardensReckoning.Tests;

/// <summary>Step 56, library Review 64 H5 to H8: which music track may play next.</summary>
public class SoundtrackTests
{
    static string Folder => Path.Combine(AppContext.BaseDirectory, "assets", "music");

    [Fact]
    public void A_party_out_hears_the_road_and_near_a_known_old_road_the_old_road_too()
    {
        Assert.Equal(new[] { Soundtrack.RoadOut }, Soundtrack.Eligible(true, false, 12, 0, 6, 20));
        Assert.Equal(new[] { Soundtrack.RoadOut, Soundtrack.OldRoad }, Soundtrack.Eligible(true, true, 23, 3, 6, 20));
    }

    [Theory]
    [InlineData(0, 0)]   // spring: A Bright Morning is its own
    [InlineData(1, 5)]   // summer: Long Light
    [InlineData(2, 6)]   // autumn: Before the Frost
    [InlineData(3, 7)]   // winter: The First Wool of Winter
    public void By_day_the_three_day_tracks_and_the_season_s_own_twice(int season, int own)
    {
        var day = Soundtrack.Eligible(false, false, 10, season, 6, 20);
        Assert.Equal(new[] { 0, 1, 2, own, own }, day);
        // Summer's, autumn's and winter's own play only in their season.
        foreach (int other in new[] { 5, 6, 7 }.Where(t => t != own))
            Assert.DoesNotContain(other, day);
    }

    [Fact]
    public void At_night_under_the_eaves_in_the_evening_and_the_last_lamp_late()
    {
        Assert.Equal(new[] { 3, 4, 3 }, Soundtrack.Eligible(false, false, 20, 1, 6, 20));
        Assert.Equal(new[] { 3, 4, 3 }, Soundtrack.Eligible(false, false, 0, 1, 6, 20));
        Assert.Equal(new[] { 3, 4, 4 }, Soundtrack.Eligible(false, false, 3, 1, 6, 20));
        Assert.Equal(new[] { 3, 4, 4 }, Soundtrack.Eligible(false, false, 5, 1, 6, 20));
        // The welcome waits for caravans (H13), and combat is never an ordinary track.
        for (int hour = 0; hour < 24; hour++)
            for (int season = 0; season < 4; season++)
                foreach (bool party in new[] { false, true })
                {
                    var eligible = Soundtrack.Eligible(party, party, hour, season, 6, 20);
                    Assert.DoesNotContain(Soundtrack.Welcome, eligible);
                    Assert.DoesNotContain(Soundtrack.Combat, eligible);
                }
    }

    [Fact]
    public void The_last_track_does_not_play_again_when_another_may_and_a_missing_file_is_skipped()
    {
        var dice = new Random(1);
        var day = Soundtrack.Eligible(false, false, 10, 1, 6, 20);
        for (int i = 0; i < 200; i++)
            Assert.NotEqual(5, Soundtrack.Pick(day, _ => true, 5, dice));
        // Only one there: it plays again.
        Assert.Equal(Soundtrack.RoadOut, Soundtrack.Pick(new[] { Soundtrack.RoadOut }, _ => true, Soundtrack.RoadOut, dice));
        // Missing files are not chosen; none at all: nothing.
        for (int i = 0; i < 50; i++)
            Assert.Equal(2, Soundtrack.Pick(day, t => t == 2, -1, dice));
        Assert.Null(Soundtrack.Pick(day, _ => false, -1, dice));
        // Every eligible track is chosen sometimes, the season's own most often.
        var counts = new int[Soundtrack.Tracks.Length];
        for (int i = 0; i < 4000; i++)
            counts[Soundtrack.Pick(day, _ => true, -1, dice)!.Value]++;
        Assert.All(new[] { 0, 1, 2, 5 }, t => Assert.True(counts[t] > 0));
        Assert.True(counts[5] > counts[1]);
    }

    [Fact]
    public void Gaps_are_three_to_five_minutes()
    {
        var dice = new Random(2);
        for (int i = 0; i < 1000; i++)
            Assert.InRange(Soundtrack.Gap(dice), 180, 300);
    }

    [Fact]
    public void Every_track_s_file_is_there()
    {
        foreach (var (title, file) in Soundtrack.Tracks)
            Assert.True(File.Exists(Path.Combine(Folder, file + ".ogg")), title);
    }
}
