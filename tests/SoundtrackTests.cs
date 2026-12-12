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
        Assert.Equal(2, day.Count(t => t == own));
        Assert.Contains(1, day);
        Assert.Contains(2, day);
        Assert.All(Enumerable.Range(Soundtrack.FirstGeneral, 25), t => Assert.Contains(t, day));
        // Summer's, autumn's and winter's own play only in their season.
        foreach (int other in new[] { 5, 6, 7 }.Where(t => t != own))
            Assert.DoesNotContain(other, day);
    }

    [Fact]
    public void Night_keeps_general_tracks_and_night_cues_with_an_autumn_bonus()
    {
        var night = Soundtrack.Eligible(false, false, 22, 2, 6, 20);
        Assert.Contains(Soundtrack.UnderTheEaves, night);
        Assert.Contains(Soundtrack.LastLamp, night);
        Assert.DoesNotContain(Soundtrack.Morning, night);
        Assert.Equal(2, night.Count(t => t == 6));
        Assert.All(Enumerable.Range(Soundtrack.FirstGeneral, 25), t => Assert.Contains(t, night));
        // The welcome waits for caravans (H13), and combat is never an ordinary track.
        for (int hour = 0; hour < 24; hour++)
            for (int season = 0; season < 4; season++)
                foreach (bool party in new[] { false, true })
                {
                    var eligible = Soundtrack.Eligible(party, party, hour, season, 6, 20);
                    Assert.DoesNotContain(Soundtrack.Welcome, eligible);
                    Assert.DoesNotContain(Soundtrack.Combat, eligible);
                    Assert.DoesNotContain(Soundtrack.Title, eligible);
                }
    }

    [Fact]
    public void The_last_track_does_not_play_again_when_another_may_and_a_missing_file_is_skipped()
    {
        var dice = new Random(1);
        var day = Soundtrack.Eligible(false, false, 10, 1, 6, 20);
        for (int i = 0; i < 200; i++)
            Assert.NotEqual(5, Soundtrack.Pick(day, _ => true, new[] { 5 }, dice));
        var recent = new[] { 0, 1, 2 };
        for (int i = 0; i < 100; i++)
            Assert.DoesNotContain(Soundtrack.Pick(day, _ => true, recent, dice)!.Value, recent);
        Assert.Equal(0, Soundtrack.Pick(new[] { 0, 2 }, _ => true, recent, dice));
        // Only one there: it plays again.
        Assert.Equal(Soundtrack.RoadOut, Soundtrack.Pick(new[] { Soundtrack.RoadOut }, _ => true, new[] { Soundtrack.RoadOut }, dice));
        // Missing files are not chosen; none at all: nothing.
        for (int i = 0; i < 50; i++)
            Assert.Equal(2, Soundtrack.Pick(day, t => t == 2, Array.Empty<int>(), dice));
        Assert.Null(Soundtrack.Pick(day, _ => false, Array.Empty<int>(), dice));
        // Every eligible track is chosen sometimes, the season's own most often.
        var counts = new int[Soundtrack.Tracks.Length];
        for (int i = 0; i < 4000; i++)
            counts[Soundtrack.Pick(day, _ => true, Array.Empty<int>(), dice)!.Value]++;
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
