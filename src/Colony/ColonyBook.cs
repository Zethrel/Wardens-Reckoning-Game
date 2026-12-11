// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using WardensReckoning.World;

namespace WardensReckoning.Colony;

/// <summary>
/// What the book holds in a game (step 55, library Review 63 G2 and G3): the colony's own record, not the world's
/// history. The screen (src/UI/BookPanel.cs) shows it in tabs; the lines are made here, in plain .NET, so the tests
/// can read them without Godot:
/// - **Journal**: every journal entry, the newest first, with its date and its expedition (G3);
/// - **Places and peoples**: the settlements and ruins the colony has found and the peoples it has met, with when and
///   by which expedition.
/// The Rumours tab shows what the founders heard, as before; the World history tab (only with "Show the whole world")
/// the world's own book.
/// </summary>
public static class ColonyBook
{
    /// <summary>One journal entry as the book shows it: when (as the colony's calendar says it), which expedition,
    /// and what happened.</summary>
    public sealed record JournalLine(string When, string Expedition, string Text, CaravanId? Of);

    /// <summary>The journal, the newest first; only expedition `only`'s entries if it is given.</summary>
    public static List<JournalLine> Journal(Colony colony, CaravanId? only = null) =>
        (colony.Work?.Journal ?? (IReadOnlyList<JournalEntry>)Array.Empty<JournalEntry>())
            .Where(e => only == null || e.Of == only)
            .Reverse()
            .Select(e => new JournalLine(colony.Shown(new Moment(e.Tick)), e.Expedition, e.Text, e.Of))
            .ToList();

    /// <summary>The expeditions the journal tells of, the first told of first, each with its name now (its newest
    /// entry's name: a renamed expedition's entries are renamed with it).</summary>
    public static List<(CaravanId Id, string Name)> Expeditions(Colony colony)
    {
        var told = new List<(CaravanId, string)>();
        foreach (var entry in colony.Work?.Journal ?? (IReadOnlyList<JournalEntry>)Array.Empty<JournalEntry>())
            if (entry.Of is CaravanId id && !told.Any(t => t.Item1 == id))
                told.Add((id, entry.Expedition));
        return told.Select(t => (t.Item1, NameOf(colony, t.Item1) ?? t.Item2)).ToList();
    }

    // The name an expedition goes by now, from its newest journal entry; null if the journal does not tell of it.
    static string? NameOf(Colony colony, CaravanId id) =>
        colony.Work?.Journal.LastOrDefault(e => e.Of == id)?.Expedition;

    // "Spring 3, year 301, by Expedition 1", or without the expedition when none found it.
    static string When(Colony colony, (long Tick, CaravanId? By) at) =>
        colony.Shown(new Moment(at.Tick)) + (at.By is CaravanId by ? ", by " + (NameOf(colony, by) ?? "an expedition") : "");

    /// <summary>
    /// The settlements and ruins the colony has found, the newest found first: its name, what it is in `year` (its
    /// size, or a ruin), whose it is if the colony knows that people, where it is, and when and by whom it was found.
    /// </summary>
    public static List<string> Places(Colony colony, ExportedWorld world, int year) =>
        colony.Knowledge.Towns
            .Where(t => t < world.Towns.Count)
            .OrderByDescending(t => colony.Knowledge.Found.TryGetValue(t, out var f) ? f.Tick : long.MinValue)
            .ThenBy(t => t)
            .Select(t =>
            {
                var town = world.Towns[t];
                var state = world.Town(t, year);
                string what = state == null ? "gone" : state.Ruined ? "ruins" : WorldFacts.SizeWord(world.SizeOf(state.People));
                string whose = state?.Holder is int h && h < world.Factions.Count && colony.Knowledge.Factions.Contains(h)
                    ? ", of the " + world.Factions[h].Name : "";
                string found = colony.Knowledge.Found.TryGetValue(t, out var at) ? "; found " + When(colony, at) : "";
                return town.Name + ": " + what + whose + ", at (" + town.X + ", " + town.Y + ")" + found + ".";
            })
            .ToList();

    /// <summary>The peoples the colony has met, the newest met first: their name, their race if the world says, and
    /// when and by whom they were met.</summary>
    public static List<string> Peoples(Colony colony, ExportedWorld world) =>
        colony.Knowledge.Factions
            .Where(f => f < world.Factions.Count)
            .OrderByDescending(f => colony.Knowledge.Met.TryGetValue(f, out var m) ? m.Tick : long.MinValue)
            .ThenBy(f => f)
            .Select(f =>
            {
                var faction = world.Factions[f];
                string race = string.IsNullOrEmpty(faction.Race) ? "" : " (" + faction.Race.Replace('_', ' ') + ")";
                string met = colony.Knowledge.Met.TryGetValue(f, out var at) ? "; met " + When(colony, at) : "";
                return "The " + faction.Name + race + met + ".";
            })
            .ToList();
}
