// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using System.Text.Json.Nodes;

namespace WardensReckoning.World;

/// <summary>
/// One entry of the book: something that happened, in its year. `Factions` are the factions it concerns, by
/// number; `Told` is the chronicle's sentence for it, or null when the chronicle does not tell it (then the
/// plain `Text` is shown).
/// </summary>
public sealed record BookEntry(int Year, string What, string Text, string? Told, IReadOnlyList<int> Factions)
{
    /// <summary>What the book shows: the chronicle's sentence without the year it opens with (the book shows the
    /// year in front of it), or else the plain text; either with a capital first letter, as the chronicle writes
    /// every sentence.</summary>
    public string Shown => Capital(Told == null ? Text : WithoutYear(Told, Year));

    static string Capital(string text) => text.Length > 0 ? char.ToUpperInvariant(text[0]) + text[1..] : text;

    /// <summary>
    /// A chronicle sentence without the year it opens with: "In 262, the Whisperward took..." becomes "the
    /// Whisperward took...", "By 262, no one..." "no one...", "From 262, no salt came..." "from then on, no salt
    /// came...", "After a long battle in 30, ..." "after a long battle, ...". A year anywhere else is kept.
    /// </summary>
    public static string WithoutYear(string told, int year)
    {
        string y = year.ToString(System.Globalization.CultureInfo.InvariantCulture);
        foreach (var (opening, instead) in new[] { ("In " + y + ", ", ""), ("By " + y + ", ", ""),
                                                   ("From " + y + ", ", "from then on, ") })
            if (told.StartsWith(opening, StringComparison.Ordinal))
                return instead + told[opening.Length..];
        var after = System.Text.RegularExpressions.Regex.Match(told, "^(After [^,]*?) in " + y + ", ");
        if (after.Success)
            return after.Groups[1].Value + ", " + told[after.Length..];
        return told;
    }
}

/// <summary>What a faction's card shows about it in one year.</summary>
public sealed record FactionCard(
    int Index, string Name, byte Red, byte Green, byte Blue,
    string? Path, string? Ruler, string? Belief, string? Government, string? Capital,
    int From, string? Parent, int People, int Peak, int PeakYear, IReadOnlyList<int> PeopleByYear);

/// <summary>
/// The book of everything that happened: the export's events, then the game's own, read either whole or as one
/// faction's history (the maintainer's choice, 31 October 2026: one book, two ways to read it).
/// </summary>
public static class Book
{
    /// <summary>The export's events as book entries, in the order they happened. An older export without
    /// "factions" on its events gives entries that concern no faction.</summary>
    public static List<BookEntry> FromExport(ExportedWorld world) =>
        world.Data["events"]?.AsArray().Select(node =>
        {
            var e = node!.AsObject();
            return new BookEntry((int)e["year"]!, (string?)e["what"] ?? "", (string?)e["text"] ?? "", (string?)e["told"],
                                 e["factions"] is JsonArray f ? f.Select(i => (int)i!).ToList() : new List<int>());
        }).ToList() ?? new List<BookEntry>();

    /// <summary>What a search in the book asks for: entries of the years From to To (either may be null: no
    /// limit), or holding Text (any case).</summary>
    public sealed record Search(int? From, int? To, string? Text)
    {
        /// <summary>
        /// What was typed in the book's search box: a whole number is a year ("315"), two joined by a dash a span of
        /// years ("310-320"; "310-" from 310 on, "-320" up to 320), and anything else text to find in the entries.
        /// Empty, or only spaces, is no search (null).
        /// </summary>
        public static Search? Parse(string? typed)
        {
            string query = (typed ?? "").Trim();
            if (query.Length == 0)
                return null;
            // Digits only: years are never below 0, so "-320" is "up to 320", not a number.
            if (int.TryParse(query, System.Globalization.NumberStyles.None, null, out int year))
                return new Search(year, year, null);
            int dash = query.IndexOf('-');
            if (dash >= 0)
            {
                string first = query[..dash].Trim(), last = query[(dash + 1)..].Trim();
                bool fromOk = first.Length == 0 || int.TryParse(first, System.Globalization.NumberStyles.None, null, out _);
                bool toOk = last.Length == 0 || int.TryParse(last, System.Globalization.NumberStyles.None, null, out _);
                if (fromOk && toOk && (first.Length > 0 || last.Length > 0))
                {
                    int? from = first.Length > 0 ? int.Parse(first) : null;
                    int? to = last.Length > 0 ? int.Parse(last) : null;
                    return from > to ? new Search(to, from, null) : new Search(from, to, null);
                }
            }
            return new Search(null, null, query);
        }

        /// <summary>Whether `entry` is one this search finds: in its years, and holding its text as shown, as written
        /// plainly, or in what kind of entry it is ("colony founded", "famine", "split division"...).</summary>
        public bool Finds(BookEntry entry) =>
            (From == null || entry.Year >= From) && (To == null || entry.Year <= To)
            && (Text == null || entry.Shown.Contains(Text, StringComparison.OrdinalIgnoreCase)
                             || entry.Text.Contains(Text, StringComparison.OrdinalIgnoreCase)
                             || entry.What.Replace('_', ' ').Contains(Text, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// The entries to show, the newest first: up to `year`, only those concerning `faction` (all if null), only
    /// those the chronicle tells when `chronicleOnly`, and only those `search` finds (all if null). `entries` are in
    /// the order they happened.
    /// </summary>
    public static List<BookEntry> Read(IReadOnlyList<BookEntry> entries, int year, int? faction, bool chronicleOnly,
                                       Search? search = null)
    {
        var shown = new List<BookEntry>();
        for (int i = entries.Count - 1; i >= 0; i--)
        {
            var entry = entries[i];
            if (entry.Year > year)
                continue;
            if (faction is int f && !entry.Factions.Contains(f))
                continue;
            if (chronicleOnly && entry.Told == null)
                continue;
            if (search != null && !search.Finds(entry))
                continue;
            shown.Add(entry);
        }
        return shown;
    }

    /// <summary>
    /// The book's entries with repeated lines merged (step 55b, library Review 63a): entries of the same kind in the
    /// same year that say the same thing of different peoples ("the Rimomen are angered that the Hearthfall Commons
    /// dig where the dead lie", "the Moka are angered that ...") become one line, "the Rimomen, the Moka and 10 others
    /// are angered that ...", where the first of them was, and concerning all their factions. An entry is merged only
    /// when its text begins with "the " and the name of one of its factions (its subject); the chronicle's sentences
    /// (`Told`) are never merged. `shown` is as Read gives it; the world's own events are not changed.
    /// </summary>
    public static List<BookEntry> Merge(IReadOnlyList<BookEntry> shown, ExportedWorld world)
    {
        // The faction an entry is about (the longest name its text begins with), and what it says of it; null when it
        // cannot be merged.
        (string Name, string Said)? Rest(BookEntry e)
        {
            if (e.Told != null)
                return null;
            string? name = e.Factions.Where(f => f >= 0 && f < world.Factions.Count)
                .Select(f => world.Factions[f].Name)
                .Where(n => e.Text.StartsWith("the " + n + " ", StringComparison.Ordinal))
                .OrderByDescending(n => n.Length).FirstOrDefault();
            return name == null ? null : (name, e.Text[("the " + name + " ").Length..]);
        }
        var groups = new Dictionary<(int, string, string), List<BookEntry>>();
        var order = new List<object>();                 // each entry, or a group's key where its first entry was
        foreach (var entry in shown)
        {
            if (Rest(entry) is not var (_, rest))
            {
                order.Add(entry);
                continue;
            }
            var key = (entry.Year, entry.What, rest);
            if (!groups.TryGetValue(key, out var group))
            {
                groups[key] = group = new List<BookEntry>();
                order.Add(key);
            }
            group.Add(entry);
        }
        var merged = new List<BookEntry>();
        foreach (var item in order)
        {
            if (item is BookEntry single)
            {
                merged.Add(single);
                continue;
            }
            var key = ((int Year, string What, string Said))item;
            var group = groups[key];
            if (group.Count == 1)
            {
                merged.Add(group[0]);
                continue;
            }
            var names = group.Select(e => "the " + Rest(e)!.Value.Name).Distinct().ToList();
            string who = names.Count <= 3
                ? string.Join(", ", names.Take(names.Count - 1)) + " and " + names[^1]
                : names[0] + ", " + names[1] + " and " + (names.Count - 2) + " others";
            var factions = group.SelectMany(e => e.Factions).Distinct().ToList();
            merged.Add(new BookEntry(key.Year, key.What, who + " " + key.Said, null, factions));
        }
        return merged;
    }

    /// <summary>Faction `index`'s card in `year`: its path, ruler, belief, government and capital as last changed
    /// by then, when it came to be and from whom, and its people every year up to then.</summary>
    public static FactionCard Card(ExportedWorld world, int index, int year)
    {
        var info = world.Factions[index];
        var state = world.Faction(index, Math.Min(year, world.Years)) ?? new JsonObject();
        int from = world.FromOf(index);
        string? parent = info.Parent is int parentIndex && parentIndex < world.Factions.Count
                         ? world.Factions[parentIndex].Name : null;
        string? capital = state["capital"] is JsonValue c && c.TryGetValue(out int town) && town < world.Towns.Count
                          ? world.Towns[town].Name : null;
        var people = Enumerable.Range(0, Math.Max(0, year + 1)).Select(y => world.PeopleOf(index, y)).ToList();
        int peak = 0, peakYear = from;
        for (int y = 0; y < people.Count; y++)
            if (people[y] > peak)
                (peak, peakYear) = (people[y], y);
        return new FactionCard(index, info.Name, info.Red, info.Green, info.Blue,
                               Text(state["path"]), Text(state["ruler"]), Text(state["belief"]), Text(state["government"]),
                               capital, from, parent, world.PeopleOf(index, year), peak, peakYear, people);
    }

    // A value of the record as text: a ruler may be kept as a name, or as an object with one.
    static string? Text(JsonNode? value) => value switch
    {
        null => null,
        JsonObject o => (string?)o["name"],
        JsonValue v when v.TryGetValue(out string? s) => s,
        _ => value.ToJsonString(),
    };
}
