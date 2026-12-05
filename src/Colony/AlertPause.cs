// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
namespace WardensReckoning.Colony;

/// <summary>
/// Pausing on alerts (step 41, library Review 55, adopted 5 Dec 2026): which alerts should pause the game.
///
/// There is no "skip until something happens" control (Review 55 P1). Instead the game pauses by itself when an alert
/// of the serious level (3) or the middle level (2) appears, at any speed (P2, P3); the low level (1, work waiting)
/// never pauses. Only a *new* alert counts: one already showing does not pause again, and one that clears and comes
/// back later is new again. An alert put away with × on the screen is still showing, so it cannot be new until it has
/// cleared and come back. All the alerts that appear at the same moment give one pause.
///
/// This class only remembers which alerts it saw last time and says which are new; the screen does the pausing. It
/// never touches the colony: pausing changes nothing the ticks do, and none of this is saved with the colony.
/// </summary>
public sealed class AlertPause
{
    /// <summary>The least serious level that pauses: 2, the middle level (Review 55 P3).</summary>
    public const int LeastSeverity = 2;

    // The keys of the alerts seen last time; null before the first look.
    HashSet<string>? seen;

    /// <summary>
    /// Looks at the alerts showing now and returns those that should pause the game: new since the last look, and
    /// serious or middle. The most serious first, as `Inspect.Alerts` orders them.
    ///
    /// The first look only takes note: alerts already there when a colony is opened don't pause it (they are in the
    /// alert column for the player to see).
    /// </summary>
    public IReadOnlyList<Alert> Look(IReadOnlyList<Alert> alerts)
    {
        var keys = alerts.Select(a => a.Key).ToHashSet();
        var before = seen;
        seen = keys;
        if (before == null)
            return Array.Empty<Alert>();
        return alerts.Where(a => a.Severity >= LeastSeverity && !before.Contains(a.Key)).ToList();
    }

    /// <summary>What the bar says when the game paused itself: "Paused: Cael has collapsed (thirst)", and "(and 2
    /// more)" when more than one alert came at once.</summary>
    public static string Words(IReadOnlyList<Alert> paused) =>
        "Paused: " + paused[0].Text + (paused.Count > 1 ? " (and " + (paused.Count - 1) + " more)" : "");
}
