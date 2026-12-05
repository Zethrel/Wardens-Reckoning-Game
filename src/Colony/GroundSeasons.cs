// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
namespace WardensReckoning.Colony;

/// <summary>
/// How one surface's pictures are recoloured for one season (step 37, library Review 51 W3; the values from art batch
/// 5 revision 2, approved 3 Dec 2026; construction.json "ground_seasons"). A colour channel is first multiplied
/// (`R`, `G`, `B`), then pulled towards or away from its grey (`Saturation`: 1 keeps it, under 1 greyer), then made
/// lighter or darker (`Brightness`). Summer is no change at all.
/// </summary>
public sealed record GroundTint(double R, double G, double B, double Brightness, double Saturation)
{
    /// <summary>No change: what a surface or season without a tint gets.</summary>
    public static readonly GroundTint None = new(1, 1, 1, 1, 1);

    /// <summary>
    /// One pixel's colour, recoloured, exactly as art batch 5 says (so the game matches its test vectors to the byte):
    /// each channel as a share of 255, multiplied; its lightness L = 0.2126 r + 0.7152 g + 0.0722 b; each channel
    /// brightness × (L + saturation × (channel − L)); kept between 0 and 1; back to 0 to 255, rounded half up.
    /// </summary>
    public (byte R, byte G, byte B) Apply(byte r, byte g, byte b)
    {
        double mr = r / 255.0 * R, mg = g / 255.0 * G, mb = b / 255.0 * B;
        double light = 0.2126 * mr + 0.7152 * mg + 0.0722 * mb;
        return (Byte(mr), Byte(mg), Byte(mb));

        byte Byte(double m)
        {
            double t = Math.Clamp(Brightness * (light + Saturation * (m - light)), 0, 1);
            return (byte)Math.Floor(255 * t + 0.5);
        }
    }
}

/// <summary>
/// The seasons on the land (construction.json "ground_seasons"): how many days a new season takes to spread over the
/// land (`ChangeDays`, library Review 51 W7: 10), and each surface's tint for each season (0 spring to 3 winter).
/// </summary>
public sealed record GroundSeasons(int ChangeDays, IReadOnlyDictionary<(string Surface, int Season), GroundTint> Tints,
                                   IReadOnlyDictionary<(string Kind, int Season), GroundTint>? TreeTints = null)
{
    /// <summary>None: the land looks the same all year (a content without "ground_seasons").</summary>
    public static readonly GroundSeasons None = new(1, new Dictionary<(string, int), GroundTint>());

    /// <summary>A kind of tree's tint in a season (step 40: spring, library Review 54 T1), or no change. Only the
    /// summer picture is tinted; the other seasons have pictures of their own.</summary>
    public GroundTint TreeTintOf(string kind, int season) =>
        TreeTints != null && TreeTints.TryGetValue((kind, season), out var tint) ? tint : GroundTint.None;

    /// <summary>A surface's tint in a season, or no change.</summary>
    public GroundTint TintOf(string surface, int season) => Tints.TryGetValue((surface, season), out var tint) ? tint : GroundTint.None;
}

/// <summary>
/// What season a tile of land shows, and whether it lies under snow (step 37, library Review 51 W3 to W5, W7).
///
/// The land changes gradually: each tile lags the calendar by its own number of days, 0 to `ChangeDays` − 1, chosen
/// by a hash of the tile (the same tile always the same). So when a season begins, a tenth of the land turns on the
/// first day, another tenth on the second, and after ten days all of it, in patches rather than a fade. Snow comes
/// the same way: in a cold biome, a tile is snowed over while the day it shows is in a freezing month, so snow arrives
/// tile by tile at the start of the freezing months and melts tile by tile after them. (The water itself freezes all
/// at once, W1: until weather exists, the snow lags it by up to ten days.)
///
/// Only the look: in play, a tile is its surface whatever it shows.
/// </summary>
public static class GroundLook
{
    /// <summary>How many days tile (x, y) lags the calendar: 0 to `changeDays` − 1, by a hash of the tile.</summary>
    public static int Lag(int x, int y, int changeDays)
    {
        if (changeDays <= 1)
            return 0;
        // A hash: the tile's numbers multiplied by large primes and mixed, so neighbouring tiles get unrelated lags.
        uint h = unchecked((uint)(x * 73856093) ^ (uint)(y * 19349663) ^ 11u * 83492791u);
        h ^= h >> 13;
        h = unchecked(h * 0x5bd1e995);
        h ^= h >> 15;
        return (int)(h % (uint)changeDays);
    }

    /// <summary>The day tile (x, y) shows: `now` less its lag, never before the calendar's start.</summary>
    public static Moment Shown(Moment now, int x, int y, int changeDays) =>
        new(Math.Max(0, now.Tick - (long)Lag(x, y, changeDays) * Calendar.TicksPerDay));

    /// <summary>The season (0 spring to 3 winter) tile (x, y) shows now, and whether it is snowed over: in a cold
    /// biome (`cold`), while the day it shows is in one of `freezingMonths`.</summary>
    public static (int Season, bool Snow) At(Moment now, int x, int y, int changeDays, bool cold, IReadOnlySet<int> freezingMonths)
    {
        var shown = Shown(now, x, y, changeDays);
        return (shown.Season, cold && freezingMonths.Contains(shown.Month));
    }

    /// <summary>
    /// What the whole land shows today, as text: one (season, snow) for each lag. It only changes in the first days of
    /// a season or a freezing spell, so the screen paints the ground again only when it changes.
    /// </summary>
    public static string Stamp(Moment now, int changeDays, bool cold, IReadOnlySet<int> freezingMonths)
    {
        var parts = new List<string>();
        for (int lag = 0; lag < Math.Max(1, changeDays); lag++)
        {
            var shown = new Moment(Math.Max(0, now.Tick - (long)lag * Calendar.TicksPerDay));
            parts.Add(shown.Season + (cold && freezingMonths.Contains(shown.Month) ? "s" : ""));
        }
        return string.Join(",", parts);
    }
}
