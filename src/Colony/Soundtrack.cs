// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
namespace WardensReckoning.Colony;

/// <summary>
/// Which music track fits the moment (step 56, library Review 64 H5 to H8): the game's twelve tracks, and the rules
/// for choosing the next one. Playing them is the screen's work (src/UI/SessionMusic.cs); choosing is here, in plain
/// .NET, so the tests can check it without Godot.
///
/// **Music never touches the game** (H2): nothing here changes the colony, and the dice it is given are the music's
/// own, never the game's. A track is chosen by:
/// - the player's **focus**: the colony at home, or a party out on an expedition (H6);
/// - the **time of day**: day (the colony's daylight hours), evening, or late night;
/// - the **season**: each season's own track counts twice when it may play (H5);
/// - never the same ordinary track twice in a row, when another may play.
/// </summary>
public static class Soundtrack
{
    /// <summary>The tracks, by number. The file of each is `assets/music/` + its file name + `.ogg`.</summary>
    public static readonly (string Title, string File)[] Tracks =
    {
        ("A Bright Morning", "A Bright Morning - extended flute and strings"),   // 0: day, and spring's own
        ("The Yard at Work", "The Yard at Work"),                               // 1: day
        ("From Hand to Hand", "From Hand to Hand"),                             // 2: day
        ("Under the Eaves", "Under the Eaves"),                                 // 3: evening and night
        ("The Last Lamp", "The Last Lamp"),                                     // 4: night, late
        ("Long Light", "Long Light"),                                           // 5: summer's own (day)
        ("Before the Frost", "Before the Frost"),                               // 6: autumn's own (day)
        ("The First Wool of Winter", "The First Wool of Winter"),               // 7: winter's own (day)
        ("Room by the Fire", "Room by the Fire"),                               // 8: welcome (H13: waits for caravans)
        ("The Road Out", "The Road Out"),                                       // 9: a party out
        ("The Road Was Here Before Us", "The Road Was Here Before Us"),         // 10: a party near a known old road or ruin
        ("Stand the Line", "Stand the Line"),                                   // 11: combat, looped
    };

    public const int Morning = 0, UnderTheEaves = 3, LastLamp = 4, Welcome = 8, RoadOut = 9, OldRoad = 10, Combat = 11;

    /// <summary>The shortest and longest quiet gap after a track, in real seconds (H5: 3 to 5 minutes).</summary>
    public const double ShortestGap = 180, LongestGap = 300;

    /// <summary>
    /// The tracks that may play next, a track listed twice counting twice: for a party out (`expedition`), The Road
    /// Out, and The Road Was Here Before Us too when it is near an old road or ruin the colony knows (`nearOldRoad`,
    /// H7); at home by day (from `dawn` to before `dusk`, in whole hours), the three day tracks and the season's own
    /// (twice); at night, Under the Eaves and The Last Lamp, the one that fits the hour twice (Under the Eaves from dusk
    /// to before 01:00, The Last Lamp after). `season` is 0 spring, 1 summer, 2 autumn, 3 winter.
    /// </summary>
    public static int[] Eligible(bool expedition, bool nearOldRoad, int hour, int season, int dawn, int dusk)
    {
        if (expedition)
            return nearOldRoad ? new[] { RoadOut, OldRoad } : new[] { RoadOut };
        if (hour >= dawn && hour < dusk)
        {
            int own = season == 0 ? Morning : 4 + season;   // summer 5, autumn 6, winter 7
            return new[] { Morning, 1, 2, own, own };
        }
        int fits = hour >= dusk || hour < 1 ? UnderTheEaves : LastLamp;
        return new[] { UnderTheEaves, LastLamp, fits };
    }

    /// <summary>
    /// Picks the next track among `eligible` that `available` says has its file, not `last` if another may play;
    /// null if none is available. `dice` are the music's own.
    /// </summary>
    public static int? Pick(int[] eligible, Func<int, bool> available, int last, Random dice)
    {
        var there = eligible.Where(available).ToArray();
        if (there.Length == 0)
            return null;
        var others = there.Where(t => t != last).ToArray();
        var from = others.Length > 0 ? others : there;
        return from[dice.Next(from.Length)];
    }

    /// <summary>A quiet gap after a track, in real seconds, from ShortestGap to LongestGap.</summary>
    public static double Gap(Random dice) => ShortestGap + dice.NextDouble() * (LongestGap - ShortestGap);
}
