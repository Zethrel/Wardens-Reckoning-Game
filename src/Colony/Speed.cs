// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
namespace WardensReckoning.Colony;

/// <summary>
/// The speeds the player can choose (library Review 41; ×10 and ×20 Review 53, 4 Dec 2026): paused, or 1, 2, 3, 5,
/// 10 or 20 times the normal speed. The number of each is what it multiplies: at ×1 a real second runs 24 ticks
/// (`Calendar.TicksPerRealSecond`), at ×5 120, at ×20 480.
/// </summary>
public enum Speed
{
    Paused = 0,
    X1 = 1,
    X2 = 2,
    X3 = 3,
    X5 = 5,
    X10 = 10,
    X20 = 20,
}

/// <summary>
/// Turns real time into ticks. A tick is a game second, and at ×1 a real second runs 24 of them (library Review 41,
/// the hybrid clock): a day takes an hour at ×1, and 12 minutes at ×5.
///
/// This is the only place real time touches the colony, and it only says how many ticks to run. The simulation
/// itself never sees real seconds or frames, so the same ticks always give the same colony, however fast or slow
/// the screen draws (FP-01: "advancement cannot depend on UI rendering timing"). The part of a tick not yet due is
/// carried over to the next frame and is not part of the colony's state; the screen uses it to draw walkers
/// between two ticks (`Due`).
/// </summary>
public sealed class Pacer
{
    /// <summary>The speeds in order, for the screen's buttons and keys 1 to 6.</summary>
    public static readonly Speed[] Speeds = { Speed.X1, Speed.X2, Speed.X3, Speed.X5, Speed.X10, Speed.X20 };

    /// <summary>The most ticks one frame may ask for: a real second at the fastest speed, ×20 (Review 41: catch-up
    /// is bounded; Review 53: a real second of ×20). If the computer stalls, or cannot keep up, the game slows down
    /// instead of trying to catch up all at once: no tick is skipped, there are only fewer of them.</summary>
    public const int MostTicksAFrame = 480;

    double owed;
    // What ran in the real time measured so far (Reached).
    double measuredSeconds;
    long measuredTicks;

    /// <summary>
    /// How fast the game really ran over the last real second, as a speed: 20 when ×20 kept up, 14 when only 14 times
    /// the normal speed was reached (Review 53: the speed bar shows the speed reached). 0 until a real second has
    /// been measured at the current speed, and while paused.
    /// </summary>
    public double Reached { get; private set; }

    /// <summary>Whether the game runs clearly slower than asked: under nine tenths of the chosen speed.</summary>
    public bool Behind => Speed != Speed.Paused && Reached > 0 && Reached < (int)Speed * 0.9;
    public Speed Speed
    {
        get => speed;
        set
        {
            if (value != speed)
            {
                measuredSeconds = 0;          // a new speed is measured afresh
                measuredTicks = 0;
                Reached = 0;
            }
            speed = value;
        }
    }
    Speed speed = Speed.X1;

    /// <summary>How far the next tick is due, from 0 (just run) to just under 1 (about to run).</summary>
    public double Due => Speed == Speed.Paused ? 0 : Math.Clamp(owed, 0, 1);

    /// <summary>How many ticks to run after `seconds` of real time at the current speed.</summary>
    public int TicksFor(double seconds)
    {
        if (Speed == Speed.Paused)
        {
            measuredSeconds = 0;              // a pause is not part of how fast it ran
            measuredTicks = 0;
            Reached = 0;
            return 0;
        }
        if (seconds <= 0)
            return 0;
        owed += seconds * Calendar.TicksPerRealSecond * (int)Speed;
        // Frame times add up with tiny rounding errors (144 frames of 1/144 second come to 0.99999...), so a tick
        // within a billionth of being due counts as due.
        int whole = (int)Math.Min(Math.Floor(owed + 1e-9), MostTicksAFrame);
        owed -= whole;
        if (owed >= 1)
            owed = 0;      // what could not be run after a stall is dropped, not saved up
        // How fast it really ran: the ticks run against the real time, worked out once a real second has passed.
        measuredSeconds += seconds;
        measuredTicks += whole;
        if (measuredSeconds >= 1)
        {
            Reached = measuredTicks / (measuredSeconds * Calendar.TicksPerRealSecond);
            measuredSeconds = 0;
            measuredTicks = 0;
        }
        return whole;
    }
}
