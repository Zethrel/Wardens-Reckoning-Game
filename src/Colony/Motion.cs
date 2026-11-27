// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
namespace WardensReckoning.Colony;

/// <summary>
/// How a figure moves on screen (step A5, the maintainer, 20-11-2026: motion in code, no new art). Only looks:
/// nothing in the simulation reads it, and it is worked out from what the screen already knows, so it can't change
/// how a colony plays out.
///
/// - **Walking** (the simulation has them heading somewhere), a figure bobs: lifted one art pixel on every other
///   quarter of each step, two steps a tile. Steps are counted by the distance the figure has moved on screen, so the
///   bob keeps time with the feet.
/// - **Facing**: the art faces the viewer; a figure heading left is drawn mirrored, and keeps the way it last went
///   when it stops or walks straight up or down.
/// - **Facing away** (step A6): heading more north than to a side, a figure shows its back, if it has one.
/// - **Working** (a job's work, or eating, drinking, washing), a figure rocks: one art pixel to one side, then the
///   other, a little faster than once a second.
///
/// Whole art pixels only (a pixel is 1/32 of a tile on Style I's 32 × 48 figures): a half pixel would blur or
/// shimmer.
/// </summary>
public static class Motion
{
    /// <summary>One art pixel, in tiles.</summary>
    public const double Pixel = 1.0 / 32;
    /// <summary>Steps a figure takes to walk one tile.</summary>
    public const double StepsPerTile = 2;
    /// <summary>Rocks a second while working (left and back to the right is one).</summary>
    public const double RocksPerSecond = 1.25;
    /// <summary>A target closer than this across (tiles) turns nobody round: walking straight up or down, a figure
    /// keeps the way it faced.</summary>
    public const double Still = 0.05;
    /// <summary>A move longer than this between two frames (tiles) is a jump, not a walk: a figure seen again after a
    /// while, or a colony loaded. It adds nothing to the bob.</summary>
    public const double Jump = 1;

    /// <summary>How far a figure that has walked `travelled` tiles is lifted (tiles): 0 or one art pixel.</summary>
    public static double Bob(double travelled)
    {
        // The step's quarter: 0 to 3; lifted in quarters 1 and 3 (between the feet touching down).
        int quarter = (int)Math.Floor(travelled * StepsPerTile * 4) % 4;
        return quarter % 2 == 1 ? Pixel : 0;
    }

    /// <summary>Whether a figure heading `dx` tiles across (its target's x less its own) faces left: heading left, it
    /// does; heading right, it doesn't; (almost) straight up or down, it keeps `wasLeft`.</summary>
    public static bool FacesLeft(double dx, bool wasLeft) =>
        dx < -Still ? true : dx > Still ? false : wasLeft;

    /// <summary>
    /// Whether a figure heading `dx` across and `dy` down (tiles, its target less its own place; up the screen is
    /// north, a negative dy) shows its back (step A6): heading more north than to either side, it does; heading more
    /// south, or more to a side, it doesn't (the side shows the front, mirrored); hardly moving, it keeps `wasAway`.
    /// </summary>
    public static bool FacesAway(double dx, double dy, bool wasAway)
    {
        if (Math.Abs(dx) < Still && Math.Abs(dy) < Still)
            return wasAway;
        return -dy > Math.Abs(dx);
    }

    /// <summary>How far to the side a working figure is drawn (tiles) at `seconds` of real time: one art pixel left
    /// for half of each rock, one right for the other half.</summary>
    public static double Rock(double seconds)
    {
        double phase = seconds * RocksPerSecond % 1;
        if (phase < 0)
            phase += 1;
        return phase < 0.5 ? -Pixel : Pixel;
    }
}
