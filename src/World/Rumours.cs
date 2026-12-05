// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using System.Text.Json.Nodes;

namespace WardensReckoning.World;

/// <summary>One rumour: what it is about (to know when it is discovered later) and its sentence.</summary>
/// <param name="Kind">"faction", "ruin" or "threat".</param>
/// <param name="Index">The faction's number, the town's or the threat's place in world.json.</param>
public sealed record Rumour(string Kind, int Index, string Text);

/// <summary>
/// What the founders heard before setting out (step 38, library Review 52 K2, adopted 3 Dec 2026): two to four rumours
/// about the world's peoples, its old ruins and its threats. Each names a people (or a kind of threat), a rough
/// direction on the world as a whole (one of eight) and at most one word of size. Never a distance, a border, a
/// settlement's name or a founding site: rumours tell that someone is out there, not where to settle.
///
/// They come from the world as it stands in its last year, chosen by a hash of the history seed: the same world always
/// gives the same rumours, and reading them changes nothing. A rumour may be out of date once the years run on, but
/// it is never invented.
/// </summary>
public static class Rumours
{
    /// <summary>A faction with at least this many people is "a great realm", with at least `Realm` "a realm", else
    /// "scattered villages".</summary>
    public const int GreatRealm = 20_000, Realm = 2_000;

    /// <summary>The fewest and most rumours a world gives.</summary>
    public const int Fewest = 2, Most = 4;

    /// <summary>The rumours of `world`, in the order told.</summary>
    public static List<Rumour> Of(ExportedWorld world)
    {
        int year = world.Years;
        var told = new List<(uint Order, Rumour Rumour)>();
        uint seed = unchecked((uint)(world.HistorySeed ?? world.Seed));

        // The peoples: every faction alive, by its race, where its capital stands.
        for (int f = 0; f < world.Factions.Count; f++)
        {
            int people = world.PeopleOf(f, year);
            if (people <= 0 || world.CapitalOf(f, year) is not int capital || capital >= world.Towns.Count)
                continue;
            var town = world.Towns[capital];
            string size = people >= GreatRealm ? "a great realm" : people >= Realm ? "a realm" : "scattered villages";
            string text = "Travellers speak of " + size + " of " + Peoples(world.Factions[f].Race) + " " + Where(world, town.X, town.Y) + ".";
            told.Add((Hash(seed, 1, f), new Rumour("faction", f, text)));
        }

        // Old ruins: towns that lie in ruins with no one holding them, by the race of those who built them.
        for (int t = 0; t < world.Towns.Count; t++)
        {
            var town = world.Towns[t];
            if (!ExportedWorld.RuinedAt(town, year) || town.Owners.Count == 0 || town.Owners[0].Faction is not int builder
                || builder >= world.Factions.Count)
                continue;
            string text = "Old ruins of " + Peoples(world.Factions[builder].Race) + " are said to lie " + Where(world, town.X, town.Y) + ".";
            told.Add((Hash(seed, 2, t), new Rumour("ruin", t, text)));
        }

        // Threats risen and not yet ended.
        if (world.Data["threats"] is JsonArray threats)
            for (int i = 0; i < threats.Count; i++)
            {
                if (threats[i] is not JsonObject threat || threat["ended"] is not null
                    || (int?)threat["risen"] is not int risen || risen > year
                    || (int?)threat["x"] is not int x || (int?)threat["y"] is not int y)
                    continue;
                string kind = ((string?)threat["kind"] ?? "something").Replace('_', ' ');
                string text = "Tales tell of " + Article(kind) + " " + kind + " " + Where(world, x, y) + ".";
                told.Add((Hash(seed, 3, i), new Rumour("threat", i, text)));
            }

        // How many, and which: by the hash, with a people first if there is one, so the founders know someone is
        // out there.
        int count = Fewest + (int)(Hash(seed, 0, 0) % (Most - Fewest + 1));
        var ordered = told.OrderBy(t => t.Order).Select(t => t.Rumour).ToList();
        var chosen = new List<Rumour>();
        if (ordered.FirstOrDefault(r => r.Kind == "faction") is Rumour first)
            chosen.Add(first);
        chosen.AddRange(ordered.Where(r => !chosen.Contains(r)).Take(count - chosen.Count));
        return chosen;
    }

    /// <summary>Where (x, y) lies on the world as a whole, seen from its middle: "in the north-east", or "in the
    /// heart of the land" near the middle.</summary>
    public static string Where(ExportedWorld world, int x, int y) => Where(world.Size, x, y);

    /// <summary>The same for a world `size` cells wide.</summary>
    public static string Where(int size, int x, int y)
    {
        double dx = x + 0.5 - size / 2.0, dy = y + 0.5 - size / 2.0;     // y grows southwards
        if (Math.Sqrt(dx * dx + dy * dy) < size / 8.0)
            return "in the heart of the land";
        // The angle from east, counted towards the north, in eighths of a turn.
        double angle = Math.Atan2(-dy, dx);
        int eighth = (int)Math.Round(angle / (Math.PI / 4));
        string[] names = { "east", "north-east", "north", "north-west", "west", "south-west", "south", "south-east" };
        return "in the " + names[((eighth % 8) + 8) % 8];
    }

    /// <summary>A race's people, said in the plural: "dwarves", "wood elves"; "strangers" if unknown.</summary>
    public static string Peoples(string? race) => race switch
    {
        null or "" => "strangers",
        "elf" => "elves",
        "dwarf" => "dwarves",
        "elf_wood" => "wood elves",
        "dwarf_deep" => "deep dwarves",
        "dwarf_pirate" => "dwarf pirates",
        "human_nomad" => "human nomads",
        "human_bandit" => "human bandits",
        "orc_raider" => "orc raiders",
        "merfolk" or "lizardfolk" => race,
        "harpy" => "harpies",
        _ => race.Replace('_', ' ') + "s",
    };

    // "an" before a vowel, else "a".
    static string Article(string word) => word.Length > 0 && "aeiou".Contains(char.ToLowerInvariant(word[0])) ? "an" : "a";

    // A number from the history seed, a kind and an index: the same three always give the same number, and
    // different ones are mixed, so the order looks scattered but never changes for a world.
    static uint Hash(uint seed, uint kind, int index)
    {
        uint h = unchecked(seed * 2654435761u ^ kind * 40503u ^ (uint)index * 83492791u);
        h ^= h >> 16;
        h = unchecked(h * 0x7feb352d);
        h ^= h >> 15;
        h = unchecked(h * 0x846ca68b);
        h ^= h >> 16;
        return h;
    }
}
