// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
namespace WardensReckoning.Colony;

/// <summary>
/// Which music track fits the moment (step 56, library Review 64 H5 to H8): the approved soundtrack, and the rules
/// for choosing the next one. Playing them is the screen's work (src/UI/SessionMusic.cs); choosing is here, in plain
/// .NET, so the tests can check it without Godot.
///
/// **Music never touches the game** (H2): nothing here changes the colony, and the dice it is given are the music's
/// own, never the game's. A track is chosen by:
/// - the player's **focus**: the colony at home, or a party out on an expedition (H6);
/// - the **time of day**: day (the colony's daylight hours), evening, or late night;
/// - the **season**: each season's own track counts twice when it may play (H5);
/// - avoid the three latest ordinary tracks when the eligible pool allows it.
/// </summary>
public static class Soundtrack
{
    /// <summary>The tracks, by number. The file of each is `assets/music/` + its file name + `.ogg`.</summary>
    public static readonly (string Title, string File)[] Tracks =
    {
        ("A Bright Morning", "A Bright Morning"),
        ("The Yard at Work", "The Yard at Work"),
        ("From Hand to Hand", "From Hand to Hand"),
        ("Under the Eaves", "Under the Eaves"),
        ("The Last Lamp", "The Last Lamp"),
        ("Long Light", "Long Light"),
        ("Before the Frost", "Before the Frost"),
        ("The First Wool of Winter", "The First Wool of Winter"),
        ("Room by the Fire", "Room by the Fire"),
        ("The Road Out", "The Road Out"),
        ("The Road Was Here Before Us", "The Road Was Here Before Us"),
        ("Against the Odds", "Against the Odds"),
        ("A Place to Begin", "A Place to Begin"),
        ("A Seat at the Table", "A Seat at the Table"),
        ("One More Cup", "One More Cup"),
        ("A Basket of Small Things", "A Basket of Small Things"),
        ("A Bench in the Sun", "A Bench in the Sun"),
        ("A Gate Left Ajar", "A Gate Left Ajar"),
        ("A Little Further Home", "A Little Further Home"),
        ("A Path Through the Grass", "A Path Through the Grass"),
        ("A Thread of Blue", "A Thread of Blue"),
        ("A Well-Worn Step", "A Well-Worn Step"),
        ("A Window Left Open", "A Window Left Open"),
        ("Along the Low Wall", "Along the Low Wall"),
        ("Bread Cooling on the Sill", "Bread Cooling on the Sill"),
        ("Clouds Above the Ridge", "Clouds Above the Ridge"),
        ("Light on the Rafters", "Light on the Rafters"),
        ("Mending by the Window", "Mending by the Window"),
        ("Notes from the Orchard", "Notes from the Orchard"),
        ("Rows of Lavender", "Rows of Lavender"),
        ("Smoke Through the Chimney", "Smoke Through the Chimney"),
        ("The Hours We Have", "The Hours We Have"),
        ("The Leaves Turn Over", "The Leaves Turn Over"),
        ("The Long Way Round", "The Long Way Round"),
        ("The Millpond", "The Millpond"),
        ("The Quiet Between", "The Quiet Between"),
        ("The Shade of the Pear Tree", "The Shade of the Pear Tree"),
        ("Water Over Stone", "Water Over Stone"),
        ("When the Rain Lets Up", "When the Rain Lets Up"),
        ("Where the Evening Settles", "Where the Evening Settles"),
    };

    public const int Morning = 0, UnderTheEaves = 3, LastLamp = 4, Welcome = 8, RoadOut = 9, OldRoad = 10, Combat = 11, Title = 12, FirstGeneral = 15;

    /// <summary>The shortest and longest quiet gap after a track, in real seconds (H5: 3 to 5 minutes).</summary>
    public const double ShortestGap = 180, LongestGap = 300;

    /// <summary>Eligible tracks for this focus, time and season. Repeated entries give a track extra weight.</summary>
    public static int[] Eligible(bool expedition, bool nearOldRoad, int hour, int season, int dawn, int dusk)
    {
        if (expedition)
            return nearOldRoad ? new[] { RoadOut, OldRoad } : new[] { RoadOut };

        var pool = Enumerable.Range(FirstGeneral, Tracks.Length - FirstGeneral).ToList();
        bool daylight = hour >= dawn && hour < dusk;
        if (daylight)
            pool.AddRange(new[] { Morning, 1, 2 });
        else
        {
            pool.Add(UnderTheEaves);
            pool.Add(LastLamp);
        }

        // Morning is already in the daylight pool. The other seasonal cues get two entries when eligible.
        if (daylight && season == 0)
            pool.Add(Morning);
        else if (season == 2 || daylight && season is 1 or 3)
        {
            int seasonal = 4 + season;
            pool.Add(seasonal);
            pool.Add(seasonal);
        }
        return pool.ToArray();
    }

    /// <summary>Prefer tracks outside recent history, relaxing the oldest exclusions first if needed.</summary>
    public static int? Pick(int[] eligible, Func<int, bool> available, IReadOnlyList<int> recent, Random dice)
    {
        var present = eligible.Where(available).ToArray();
        if (present.Length == 0)
            return null;
        for (int keep = recent.Count; keep > 0; keep--)
        {
            var choices = present.Where(t => !recent.TakeLast(keep).Contains(t)).ToArray();
            if (choices.Length != 0)
                return choices[dice.Next(choices.Length)];
        }
        return present[dice.Next(present.Length)];
    }

    /// <summary>A quiet gap after a track, in real seconds, from ShortestGap to LongestGap.</summary>
    public static double Gap(Random dice) => ShortestGap + dice.NextDouble() * (LongestGap - ShortestGap);
}
