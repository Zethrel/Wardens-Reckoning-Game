// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using System.Text.Json.Nodes;
using WardensReckoning.Sim;
using WardensReckoning.World;

namespace WardensReckoning.Colony;

/// <summary>
/// One thing in the world a rumour can be about, as it stood in one year (step 44a, library Review 58 §4.1 to §4.3):
/// its kind (a key of rumours.json's "templates"), what it is in the world's records (`About` and `Subject`, e.g.
/// "town" 12), where it is (world cells), the year it happened or was true (`Year`), the faction it belongs to (for
/// "their own realm"), the town it is in (for a founder's home), and its details in words.
/// </summary>
public sealed record Lead(string Key, string Kind, string About, int? Subject, int X, int Y, int Year, int? Faction, int? Town,
                          string? Size, string? People, string? Other, string? Amount);

/// <summary>
/// What the world holds, read for rumours (step 44a): the export, and the game's later years when there is one. All
/// read only: drawing rumours never changes the world.
/// </summary>
public sealed class WorldFacts(ExportedWorld world, Game? game)
{
    public int Size => world.Size;

    /// <summary>The town numbers by name (a later town of the same name wins), for the events, which name places.</summary>
    readonly Dictionary<string, int> towns = Enumerable.Range(0, world.Towns.Count).GroupBy(t => world.Towns[t].Name)
        .ToDictionary(g => g.Key, g => g.Last());

    /// <summary>The race of faction `faction` ("dwarf", "elf_wood"), or null.</summary>
    public string? RaceOf(int? faction) => faction is int f && f < world.Factions.Count ? world.Factions[f].Race : null;

    /// <summary>Who held town `town` in `year`, or null.</summary>
    public int? HolderOf(int town, int year) => town >= 0 && town < world.Towns.Count ? world.Town(town, year)?.Holder : null;

    /// <summary>The names faction `faction`'s people give their own (the world's "person" names of its folk).</summary>
    public IReadOnlyList<string> PersonNames(int? faction)
    {
        if (faction is not int f)
            return Array.Empty<string>();
        int folk = game != null && f < game.Factions.Count ? game.Factions[f].Folk
                 : (int?)world.Data["factions"]?[f]?["people"] ?? 0;
        if (world.Data["continue"]?["names"]?["person"] is JsonArray lists && folk < lists.Count && lists[folk] is JsonArray names)
            return names.Select(n => (string)n!).ToList();
        return Array.Empty<string>();
    }

    /// <summary>Every people living in the world now, in words ("dwarves"), each once: what a garbled people turns into.</summary>
    public IReadOnlyList<string> AllPeoples => allPeoples ??= Enumerable.Range(0, world.Factions.Count)
        .Where(f => world.PeopleOf(f, world.Years) > 0).Select(f => Rumours.Peoples(world.Factions[f].Race))
        .Distinct().OrderBy(p => p, StringComparer.Ordinal).ToList();
    List<string>? allPeoples;

    /// <summary>Every kind of threat the world has known ("dragon"), each once.</summary>
    public IReadOnlyList<string> ThreatKinds => Threats().Select(t => t.Kind.Replace('_', ' ')).Distinct().OrderBy(k => k, StringComparer.Ordinal).ToList();

    /// <summary>A place on the land for a tall tale: near a settlement chosen at random, a little way off.</summary>
    public (int X, int Y) RandomLand(Dice dice)
    {
        if (world.Towns.Count == 0)
            return (dice.Int(0, Size - 1), dice.Int(0, Size - 1));
        var town = world.Towns[dice.Int(0, world.Towns.Count - 1)];
        int reach = Math.Max(2, Size / 16);
        return (Math.Clamp(town.X + dice.Int(-reach, reach), 0, Size - 1), Math.Clamp(town.Y + dice.Int(-reach, reach), 0, Size - 1));
    }

    /// <summary>
    /// Everything a rumour could be about in `year`, as it stood then (a founder learned it then and left in `left`):
    /// peoples and settlements (Review 58 §4.1), ruins (§4.2), threats (§4.3). Events count for 20 years.
    /// </summary>
    public List<Lead> LeadsAt(int year, int left)
    {
        var leads = new List<Lead>();
        Settlements(year, leads);
        Realms(year, leads);
        Events(year, leads);
        Ruins(year, leads);
        ThreatLeads(year, leads);
        return leads;
    }

    // ---- Peoples and settlements (§4.1) -----------------------------------------------------------------------------

    void Settlements(int year, List<Lead> leads)
    {
        var harbours = Points(world.Data["coasts"]?["harbours"]);
        var mines = Mines();
        for (int t = 0; t < world.Towns.Count; t++)
        {
            var state = world.Town(t, year);
            if (state is not { Ruined: false, People: > 0 })
                continue;
            var town = world.Towns[t];
            string tier = world.SizeOf(state.People);
            string people = Rumours.Peoples(RaceOf(state.Holder));
            leads.Add(new Lead("town:" + t, tier, "town", t, town.X, town.Y, year, state.Holder, t, SizeWord(tier), people, null, null));
            if (harbours.Any(h => Near(h, town.X, town.Y, 3)))
                leads.Add(new Lead("harbour:" + t, "harbour_town", "town", t, town.X, town.Y, year, state.Holder, t, SizeWord(tier), people, null, null));
            if (mines.Any(m => m.Owner == state.Holder && m.Metal > 0 && Near((m.X, m.Y), town.X, town.Y, 4)))
                leads.Add(new Lead("mining:" + t, "mining_town", "town", t, town.X, town.Y, year, state.Holder, t, SizeWord(tier), people, null, null));
        }
    }

    void Realms(int year, List<Lead> leads)
    {
        for (int f = 0; f < world.Factions.Count; f++)
        {
            int people = world.PeopleOf(f, year);
            if (people <= 0 || world.CapitalOf(f, year) is not int capital || capital >= world.Towns.Count)
                continue;
            var town = world.Towns[capital];
            string race = Rumours.Peoples(RaceOf(f));
            string kind = people >= Rumours.Realm ? "realm" : "scattered";
            string size = people >= Rumours.GreatRealm ? "a great realm" : people >= Rumours.Realm ? "a realm" : "scattered villages";
            leads.Add(new Lead("faction:" + f, kind, "faction", f, town.X, town.Y, year, f, capital, size, race, null, null));
            leads.Add(new Lead("seat:" + f, "seat", "town", capital, town.X, town.Y, year, f, capital, null, race, null, null));
            if (RaceOf(f) is "human_bandit" or "orc_raider")
                leads.Add(new Lead("bandits:" + f, "bandits", "faction", f, town.X, town.Y, year, f, capital, null, race, null, null));
            if (RaceOf(f) is "human_nomad")
                leads.Add(new Lead("nomads:" + f, "travellers", "faction", f, town.X, town.Y, year, f, capital, null, race, null, null));
        }
    }

    // What happened in the 20 years before `year`, at a named place or to a faction (by its capital).
    void Events(int year, List<Lead> leads)
    {
        foreach (var (y, kind, facts, factions) in AllEvents())
        {
            if (y > year || y < year - 20)
                continue;
            string? lead = kind switch
            {
                "famine" or "drought" or "disease" => "hard_times",
                "colony" => "new_colony",
                "war" => "war",
                "peace" or "alliance" => "peace",
                "revolution" or "rebellion" => "turmoil",
                "path_learning" => "craft",
                "economic_boom" => "plenty",
                "migration" => "travellers",
                _ => null,
            };
            if (lead == null)
                continue;
            string? place = facts.GetValueOrDefault(kind == "colony" ? "target" : "place");
            int? town = place != null && towns.TryGetValue(place, out int t) ? t : null;
            int? faction = factions.Count > 0 ? factions[0] : null;
            if (town == null && faction is int f && world.CapitalOf(f, year) is int capital && capital < world.Towns.Count)
                town = capital;
            if (town is not int at)
                continue;
            var record = world.Towns[at];
            string? people = Rumours.Peoples(RaceOf(faction ?? HolderOf(at, y)));
            string? other = factions.Count > 1 ? Rumours.Peoples(RaceOf(factions[1])) : facts.GetValueOrDefault("path");
            if (factions.Count > 1 && other == people)
                other = "other " + people;                    // two realms of one people: "the humans and other humans"
            leads.Add(new Lead(kind + ":" + y + ":" + at, lead, "town", at, record.X, record.Y, y, faction, at,
                               SizeWord(world.SizeOf(world.Town(at, y)?.People ?? 0)), people, other, null));
        }
    }

    // ---- Ruins (§4.2) -----------------------------------------------------------------------------------------------

    void Ruins(int year, List<Lead> leads)
    {
        var lairs = Threats().Where(th => th.Risen <= year && (th.Ended == null || th.Ended > year))
            .SelectMany(th => th.Lairs.Select(l => (l.X, l.Y)).Append((th.X, th.Y))).ToList();
        var hidden = Hidden();
        var plagues = AllEvents().Where(e => e.Kind is "disease" || (e.Kind == "happening" && (e.Facts.GetValueOrDefault("place") ?? "") != ""
                                             && (e.Text()?.Contains("plague") ?? false)))
                                 .Select(e => (e.Year, Place: e.Facts.GetValueOrDefault("place"))).ToList();
        for (int t = 0; t < world.Towns.Count; t++)
        {
            var town = world.Towns[t];
            if (!ExportedWorld.RuinedAt(town, year))
                continue;
            int fell = town.Ruins.Where(r => r.Fell <= year).Max(r => r.Fell);
            int peak = ExportedWorld.PeakTo(town, fell);
            int? builder = town.Owners.Count > 0 ? town.Owners[0].Faction : null;
            string people = Rumours.Peoples(RaceOf(builder));
            bool sacked = town.Owners.Any(o => o.Year > town.From && o.Year >= fell - 10 && o.Year <= fell);
            double metal = hidden.Where(h => Near((h.X, h.Y), town.X, town.Y, 4) && h.Died <= year).Sum(h => h.Metal);
            string kind =
                lairs.Any(l => Near(l, town.X, town.Y, 4)) ? "haunted_ruin" :
                metal > 0 ? "ruin_treasure" :
                peak >= 5000 ? "fallen_city" :
                plagues.Any(p => p.Place == town.Name && p.Year <= fell && p.Year >= fell - 10) ? "plague_town" :
                sacked && year - fell > 50 ? "picked_over" :
                sacked ? "sacked_town" :
                year - fell > 100 && peak < 1000 ? "picked_over" :
                year - fell > 100 ? "old_ruins" : "abandoned";
            string? amount = metal <= 0 ? null : metal < 50 ? "a little" : metal < 150 ? "some" : metal < 400 ? "much" : "a hoard";
            leads.Add(new Lead("ruin:" + t, kind, "town", t, town.X, town.Y, fell, builder, t, SizeWord(world.SizeOf(peak)), people, null, amount));
        }
    }

    // ---- Threats (§4.3) ---------------------------------------------------------------------------------------------

    void ThreatLeads(int year, List<Lead> leads)
    {
        var all = Threats();
        for (int i = 0; i < all.Count; i++)
        {
            var th = all[i];
            if (th.Risen > year)
                continue;
            string kind = th.Kind.Replace('_', ' ');
            if (th.Ended is int ended && ended <= year)
            {
                leads.Add(new Lead("slain:" + i, "slain_threat", "threat", i, th.X, th.Y, ended, null, null, null, null, kind,
                                   th.Kind == "dragon" ? "a hoard" : null));
                continue;
            }
            string what = th.AsleepUntil is int until && until > year ? "sleeping_threat" : th.Raids > 0 ? "raider" : "threat";
            leads.Add(new Lead("threat:" + i, what, "threat", i, th.X, th.Y, th.Risen, null, null, null, null, kind, null));
            foreach (var (since, lx, ly) in th.Lairs.Where(l => l.Year <= year))
                leads.Add(new Lead("lair:" + i + ":" + lx + ":" + ly, "lair", "lair", i, lx, ly, since, null, null, null, null, kind, null));
        }
    }

    // ---- Reading the records ----------------------------------------------------------------------------------------

    /// <summary>The size word of a settlement tier (Review 58 §3.2).</summary>
    public static string SizeWord(string tier) => tier switch
    {
        "city" => "a great city",
        "town" => "a sizeable town",
        "village" => "a village",
        "settlement" => "a hamlet",
        _ => "a few huts",
    };

    static bool Near((int X, int Y) p, int x, int y, int cells) => Math.Abs(p.X - x) <= cells && Math.Abs(p.Y - y) <= cells;

    static List<(int X, int Y)> Points(JsonNode? node) => node is JsonArray list
        ? list.OfType<JsonObject>().Select(o => ((int)o["x"]!, (int)o["y"]!)).ToList()
        : new List<(int, int)>();

    // The threats: the game's (which carry on the export's) or the export's.
    List<Threat> Threats()
    {
        if (game != null)
            return game.Threats;
        var list = new List<Threat>();
        foreach (var node in world.Data["threats"] as JsonArray ?? new JsonArray())
            if (node is JsonObject o)
                list.Add(new Threat
                {
                    Name = (string?)o["name"] ?? "", Kind = (string?)o["kind"] ?? "something", X = (int)o["x"]!, Y = (int)o["y"]!,
                    Risen = (int?)o["risen"] ?? 0, AsleepUntil = (int?)o["asleep_until"], Ended = (int?)o["ended"],
                    Raids = (int?)o["raids"] ?? 0,
                    Lairs = (o["lairs"] as JsonArray ?? new JsonArray()).OfType<JsonArray>()
                        .Select(l => ((int)l[0]!, (int)l[1]!, (int)l[2]!)).ToList(),
                });
        return list;
    }

    // The mines, as (x, y, owner, metal).
    List<(int X, int Y, int? Owner, double Metal)> Mines()
    {
        if (game != null)
            return game.Mines.Select(m => (m.X, m.Y, m.Owner, m.Metal)).ToList();
        return (world.Data["mines"] as JsonArray ?? new JsonArray()).OfType<JsonObject>()
            .Select(m => ((int)m["x"]!, (int)m["y"]!, (int?)m["owner"], (double?)m["metal"] ?? 0)).ToList();
    }

    // The metal hidden where many died, in world cells (it is kept on the history's grid).
    List<(int X, int Y, double Metal, int Died)> Hidden()
    {
        int factor = Math.Max(1, world.HistoryFactor);
        if (game != null)
            return game.Hidden.Select(h => (h.X * factor + factor / 2, h.Y * factor + factor / 2, h.Metal, h.Died)).ToList();
        return (world.Data["continue"]?["underworld"]?["hidden"] as JsonArray ?? new JsonArray()).OfType<JsonArray>()
            .Select(h => ((int)h[0]! * factor + factor / 2, (int)h[1]! * factor + factor / 2, (double)h[2]!, (int)h[3]!)).ToList();
    }

    // Every event: the export's, then the game's years.
    List<(int Year, string Kind, Dictionary<string, string> Facts, List<int> Factions)> AllEvents() => events ??= ReadEvents();
    List<(int Year, string Kind, Dictionary<string, string> Facts, List<int> Factions)>? events;

    List<(int, string, Dictionary<string, string>, List<int>)> ReadEvents()
    {
        var list = new List<(int, string, Dictionary<string, string>, List<int>)>();
        foreach (var node in world.Data["events"] as JsonArray ?? new JsonArray())
            if (node is JsonObject e)
            {
                var facts = new Dictionary<string, string>();
                if (e["facts"] is JsonObject fo)
                    foreach (var (k, v) in fo)
                        if (v is JsonValue jv)
                            facts[k] = jv.ToString();
                facts["text"] = (string?)e["text"] ?? "";
                list.Add(((int)e["year"]!, (string)e["kind"]!, facts,
                          (e["factions"] as JsonArray ?? new JsonArray()).Select(n => (int)n!).ToList()));
            }
        if (game != null)
            foreach (var e in game.Events)
            {
                var facts = new Dictionary<string, string>(e.Facts) { ["text"] = e.Text };
                list.Add((e.Year, e.Kind, facts, e.Factions.ToList()));
            }
        return list;
    }
}

static class EventText
{
    // The text of an event, kept with its facts.
    public static string? Text(this (int Year, string Kind, Dictionary<string, string> Facts, List<int> Factions) e) =>
        e.Facts.GetValueOrDefault("text");
}
