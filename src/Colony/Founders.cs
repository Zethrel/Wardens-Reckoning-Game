// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using WardensReckoning.Sim;
using WardensReckoning.World;

namespace WardensReckoning.Colony;

/// <summary>
/// A founder's past (step 44a, library Review 58 R4, R7): who they were before they set out. Their name, their people
/// ("dwarves"), the settlement they came from (a town's number in the world's records, and its name, which only they
/// may say: R6), and the world's year they left in.
/// </summary>
public sealed record FounderPast(string Name, string People, int Home, string HomeName, int HomeX, int HomeY, string HomeSize, int Left);

/// <summary>
/// What a rumour claims (Review 58 R9): each detail on its own, so a search area can be worked out from it and what an
/// expedition finds can be compared with it. A detail the teller did not give is null.
///
/// `X` and `Y` are where the teller places it, in world cells (null: "somewhere"). `Direction` and `Distance` are the
/// words for that place seen from the colony; they are filled in when the colony is founded (before, there is no
/// colony to see it from).
/// </summary>
public sealed record Claim(string Kind, int? X, int? Y, string? Size, string? People, string? Other, string? Age,
                           string? Amount, string Certainty, string? Name, string? Direction = null, string? Distance = null);

/// <summary>
/// How the teller came by a rumour (hidden from the player; Review 58 §2, §3.1): when they learned it (a world year),
/// how true it was then ("accurate", "garbled": one detail changed, "invented": a tall tale they believed), which
/// detail was garbled ("size", "direction" or "people"), and what in the world it is about ("town", "faction",
/// "threat", "lair", "hidden"... and its number), or null for an invented one. A garbled direction is turned one step
/// round the compass (`Turn`: -1 or +1) when the colony's place is known.
/// </summary>
public sealed record Provenance(int Learned, string Truth, string? Garbled, string? About, int? Subject, int Turn = 0);

/// <summary>
/// A rumour the colony heard (Review 58 §2): its kind, its claim, the words the player reads, who told it, when (a
/// tick of the colony's clock), and its provenance (hidden). `Words` is made from the claim; the claim keeps the
/// details.
/// </summary>
public sealed record Rumour(Claim Claim, string Words, string Teller, long Heard, Provenance Provenance)
{
    public string Kind => Claim.Kind;
}

/// <summary>One founder before founding: their past, and the rumours they bring (their claims' Direction and
/// Distance still empty).</summary>
public sealed record Founder(FounderPast Past, IReadOnlyList<Rumour> Rumours);

/// <summary>
/// The founders and what they know (step 44a, library Review 58): drawn once per game, when the world is opened for a
/// new game (the maintainer, 6 Dec 2026), by the colony's seed, so the same world and seed always give the same
/// founders and the same rumours, whichever site is chosen.
///
/// Each founder comes from a living settlement anywhere in the world, chosen with a chance by its size (R7), and is
/// named as their people name their own (the world's name lists). Each brings one or two rumours (rumours.json),
/// learned in the years before they left, mostly about the land near home, then their own realm, then tales from the
/// road. Each rumour is accurate, garbled or invented by the first values of rumours.json (R9), and stale where the
/// world has moved on since (nothing to do: the claim is as the world was when they learned it).
/// </summary>
public static class Founders
{
    /// <summary>Draws the founders of a colony on `world` (with `game`, the world as it stands; null: a world that
    /// cannot run on), by the colony's `seed`.</summary>
    public static IReadOnlyList<Founder> Draw(ExportedWorld world, Game? game, long seed, Content content)
    {
        var dice = new Dice(seed, "colony founders' past");
        var rules = content.Rumours;
        int now = game?.Year ?? world.Years;
        var facts = new WorldFacts(world, game);

        // Homes: living settlements this year, by their people.
        var homes = Enumerable.Range(0, world.Towns.Count)
            .Select(t => (Town: t, State: world.Town(t, now)))
            .Where(t => t.State is { Ruined: false, People: > 0 })
            .Select(t => (t.Town, People: t.State!.People, Holder: t.State.Holder))
            .ToList();
        var founders = new List<Founder>();
        var usedNames = new HashSet<string>(StringComparer.Ordinal);
        var usedLeads = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < content.Founding.Founders; i++)
        {
            FounderPast past;
            if (homes.Count == 0)
            {
                // A world with no one living: founders from nowhere, named from founding.json.
                past = new FounderPast(NameFrom(content.Founding.Names, usedNames, dice), "strangers", -1, "", world.Size / 2, world.Size / 2, "", now);
            }
            else
            {
                var home = Weighted(homes, h => h.People, dice);
                var town = world.Towns[home.Town];
                string people = Rumours.Peoples(facts.RaceOf(home.Holder));
                var names = facts.PersonNames(home.Holder);
                string name = NameFrom(names.Count > 0 ? names : content.Founding.Names, usedNames, dice);
                past = new FounderPast(name, people, home.Town, town.Name, town.X, town.Y, world.SizeOf(home.People), now);
            }
            int count = dice.Int(rules.PerFounder.Least, rules.PerFounder.Most);
            var rumours = new List<Rumour>();
            for (int r = 0; r < count; r++)
                if (Hear(facts, past, rules, dice, usedLeads) is Rumour heard)
                    rumours.Add(heard);
            founders.Add(new Founder(past, rumours));
        }
        return founders;
    }

    /// <summary>
    /// The rumours of `founders` as the colony hears them when it is founded at (`x`, `y`) at moment `heard`: each
    /// claim gets its direction and distance from the colony (a garbled direction turned one step), and its words.
    /// </summary>
    public static IReadOnlyList<Rumour> Told(IReadOnlyList<Founder> founders, int worldSize, int x, int y, long heard, Content content) =>
        founders.SelectMany(f => f.Rumours.Select(r => Place(r, f.Past, worldSize, x, y, heard, content.Rumours))).ToList();

    /// <summary>
    /// The founders arrive (step 44a): `colony`'s workers, founded with the founders' names in order, get their pasts,
    /// and the colony hears their rumours, placed for its site at (`x`, `y`) on the world map.
    /// </summary>
    public static void Arrive(Colony colony, IReadOnlyList<Founder> founders, int worldSize, int x, int y)
    {
        colony.Site = (x, y);
        colony.WorldSize = worldSize;
        var workers = colony.Work!.Workers.ToList();
        for (int i = 0; i < founders.Count && i < workers.Count; i++)
            colony.Pasts[workers[i].Id] = founders[i].Past;
        colony.Rumours.AddRange(Told(founders, worldSize, x, y, colony.Now.Tick, colony.Content!));
    }

    /// <summary>A rumour placed for a colony at (`x`, `y`): its direction and distance words, and its sentence.</summary>
    public static Rumour Place(Rumour rumour, FounderPast teller, int worldSize, int x, int y, long heard, RumourRules rules)
    {
        var claim = rumour.Claim;
        string? direction = null, distance = null;
        if (claim.X is int cx && claim.Y is int cy)
        {
            int eighth = Eighth(cx - x, cy - y);
            if (eighth >= 0)
            {
                direction = Compass[((eighth + rumour.Provenance.Turn) % 8 + 8) % 8];
                distance = DistanceWord(Math.Sqrt((cx - x) * (double)(cx - x) + (cy - y) * (double)(cy - y)) / worldSize, rules);
            }
            else
                distance = "near";
        }
        var placed = claim with { Direction = direction, Distance = distance };
        return rumour with { Claim = placed, Words = WordsOf(placed, rules), Heard = heard, Teller = teller.Name };
    }

    /// <summary>The same rumour's words before a colony exists, seen from the middle of the world ("in the north of the
    /// world"), for the map's book of rumours.</summary>
    public static string WordsOnTheMap(Rumour rumour, int worldSize, RumourRules rules)
    {
        var claim = rumour.Claim;
        string where = "somewhere";
        if (claim.X is int cx && claim.Y is int cy)
        {
            // Turned one step for a garbled direction, as it will be from the colony.
            string seen = Rumours.Where(worldSize, cx, cy);
            int at = Array.IndexOf(Compass, seen.Replace("in the ", ""));
            if (at >= 0)
                seen = "in the " + Compass[((at + rumour.Provenance.Turn) % 8 + 8) % 8];
            where = seen == "in the heart of the land" ? "in the heart of the world" : seen + " of the world";
        }
        return Sentence(TemplateOf(claim, rules), claim, where, rules);
    }

    /// <summary>The sentence of a placed claim: its kind's words with the details filled in, as its teller says it.</summary>
    public static string WordsOf(Claim claim, RumourRules rules) =>
        Sentence(TemplateOf(claim, rules), claim, WherePhrase(claim), rules);

    // The words of a claim's kind; for a teller's own home town (R6), "home"'s words, which name it.
    static string TemplateOf(Claim claim, RumourRules rules) =>
        claim.Name != null && claim.Kind is "city" or "town" or "village" or "settlement" or "hamlet" ? rules.Templates["home"] : rules.Templates[claim.Kind];

    /// <summary>A founder's past before a colony exists, seen from the middle of the world: "Kari, of the dwarves, from
    /// Brasshold, a town in the north of the world".</summary>
    public static string PastOnTheMap(FounderPast past, int worldSize)
    {
        if (past.Home < 0)
            return past.Name + ", from nowhere anyone knows";
        string seen = Rumours.Where(worldSize, past.HomeX, past.HomeY);
        string where = seen == "in the heart of the land" ? "in the heart of the world" : seen + " of the world";
        return past.Name + ", of the " + past.People + ", from " + past.HomeName + ", " + Article(past.HomeSize) + " " + past.HomeSize + " " + where;
    }

    /// <summary>A founder's past in a line: "Kari, of the dwarves, from Brasshold, a town far to the north" (the same
    /// distance words as the rumours).</summary>
    public static string PastLine(FounderPast past, int worldSize, int x, int y, RumourRules rules)
    {
        if (past.Home < 0)
            return past.Name + ", from nowhere anyone knows";
        int eighth = Eighth(past.HomeX - x, past.HomeY - y);
        double d = Math.Sqrt((past.HomeX - x) * (double)(past.HomeX - x) + (past.HomeY - y) * (double)(past.HomeY - y)) / worldSize;
        string where = eighth < 0 ? "close by" : WherePhrase(new Claim("", 0, 0, null, null, null, null, null, "", null, Compass[eighth], DistanceWord(d, rules)));
        return past.Name + ", of the " + past.People + ", from " + past.HomeName + ", " + Article(past.HomeSize) + " " + past.HomeSize + " " + where;
    }

    // The distance word for `share` of the world's width (rumours.json "distance").
    static string DistanceWord(double share, RumourRules rules) =>
        share < rules.Near ? "near" : share < rules.SomeDays ? "some days away" : share < rules.Far ? "far" : "at the edge of the world";

    // ---- Hearing a rumour -------------------------------------------------------------------------------------------

    // One rumour a founder heard before leaving: when, what (a lead from the world, near home first), and how true.
    static Rumour? Hear(WorldFacts facts, FounderPast past, RumourRules rules, Dice dice, HashSet<string> used)
    {
        int learned = Math.Max(0, past.Left - dice.Int(0, rules.LearnedYears));
        double roll = dice.Random();
        string truth = roll < rules.Founders.Accurate ? "accurate" : roll < rules.Founders.Accurate + rules.Founders.Garbled ? "garbled" : "invented";
        if (truth == "invented")
            return Invented(facts, past, rules, dice, learned);
        var leads = facts.LeadsAt(learned, past.Left).Where(l => !used.Contains(l.Key) && rules.Templates.ContainsKey(l.Kind)).ToList();
        if (leads.Count == 0)
            return Invented(facts, past, rules, dice, learned);
        // Near home first: a lead's chance falls with its distance from home; the founder's own realm's leads count
        // three times; and each kind has its own weight (rumours.json "kinds").
        int? realm = facts.HolderOf(past.Home, learned);
        var lead = Weighted(leads, l =>
        {
            double d = Math.Sqrt((l.X - past.HomeX) * (double)(l.X - past.HomeX) + (l.Y - past.HomeY) * (double)(l.Y - past.HomeY)) / facts.Size;
            double near = 1 / (1 + d / rules.Near);
            return near * (l.Faction != null && l.Faction == realm ? 3 : 1) * rules.Weights.GetValueOrDefault(l.Kind, 1);
        }, dice);
        used.Add(lead.Key);
        double fromHome = Math.Sqrt((lead.X - past.HomeX) * (double)(lead.X - past.HomeX) + (lead.Y - past.HomeY) * (double)(lead.Y - past.HomeY)) / facts.Size;
        string certainty = Certainty(rules, dice, fromHome, lead.Faction != null && lead.Faction == realm);
        if (lead.Town == past.Home && lead.Kind is "city" or "town" or "village" or "settlement" or "hamlet")
            certainty = "{0}";                          // their own home: no need to vouch for it
        var claim = new Claim(lead.Kind, lead.X, lead.Y, lead.Size, lead.People, lead.Other, AgeWord(past.Left - lead.Year),
                              lead.Amount, certainty, lead.Town == past.Home ? past.HomeName : null);
        string? garbled = null;
        int turn = 0;
        if (truth == "garbled")
        {
            var details = new List<string> { "direction" };
            if (claim.Size != null && SizeSteps.Contains(claim.Size))
                details.Add("size");
            if (claim.People != null && facts.AllPeoples.Count > 1)
                details.Add("people");
            garbled = details[dice.Int(0, details.Count - 1)];
            switch (garbled)
            {
                case "direction":
                    turn = dice.Chance(0.5) ? -1 : 1;
                    break;
                case "size":
                    int at = Array.IndexOf(SizeSteps, claim.Size);
                    int to = at == 0 ? 1 : at == SizeSteps.Length - 1 ? at - 1 : at + (dice.Chance(0.5) ? -1 : 1);
                    claim = claim with { Size = SizeSteps[to] };
                    break;
                case "people":
                    var others = facts.AllPeoples.Where(p => p != claim.People).ToList();
                    claim = claim with { People = others[dice.Int(0, others.Count - 1)] };
                    break;
            }
        }
        var provenance = new Provenance(learned, truth, garbled, lead.About, lead.Subject, turn);
        return new Rumour(claim, "", past.Name, 0, provenance);
    }

    // A tall tale the founder believed (R2): one of the invented kinds, at a place chosen at random on the land.
    static Rumour Invented(WorldFacts facts, FounderPast past, RumourRules rules, Dice dice, int learned)
    {
        string kind = rules.InventedKinds[dice.Int(0, rules.InventedKinds.Count - 1)];
        var (x, y) = facts.RandomLand(dice);
        string? people = facts.AllPeoples.Count > 0 ? facts.AllPeoples[dice.Int(0, facts.AllPeoples.Count - 1)] : null;
        string? size = SizeSteps[dice.Int(1, SizeSteps.Length - 1)];
        string? amount = Amounts[dice.Int(1, Amounts.Length - 1)];
        string? threat = facts.ThreatKinds.Count > 0 ? facts.ThreatKinds[dice.Int(0, facts.ThreatKinds.Count - 1)] : "beast";
        var claim = new Claim(kind, x, y, size, people, threat, AgeWord(dice.Int(0, 150)), amount,
                              Certainty(rules, dice, 1, false), null);
        return new Rumour(claim, "", past.Name, 0, new Provenance(learned, "invented", null, null, null));
    }

    // ---- Words ------------------------------------------------------------------------------------------------------

    /// <summary>The size words, smallest first: a garbled size is one step off (Review 58 §3.1).</summary>
    public static readonly string[] SizeSteps = { "a few huts", "a hamlet", "a village", "a sizeable town", "a great city" };

    /// <summary>The amount words (Review 58 §3.2).</summary>
    public static readonly string[] Amounts = { "a little", "some", "much", "a hoard" };

    static readonly string[] Compass = { "east", "north-east", "north", "north-west", "west", "south-west", "south", "south-east" };

    // Which eighth of the compass (dx, dy) points to, 0 east counting towards the north; -1 for no way at all.
    static int Eighth(int dx, int dy)
    {
        if (dx == 0 && dy == 0)
            return -1;
        double angle = Math.Atan2(-dy, dx);              // y grows southwards
        return (((int)Math.Round(angle / (Math.PI / 4))) % 8 + 8) % 8;
    }

    /// <summary>The age word for something `years` before the teller left (Review 58 §3.2).</summary>
    public static string AgeWord(int years) => years <= 3 ? "lately" : years <= 20 ? "some years ago" : years <= 100 ? "long ago" : "in the old days";

    // "far to the north", "near, to the east", "somewhere".
    static string WherePhrase(Claim claim) => claim.Direction == null
        ? (claim.Distance == "near" ? "close by" : "somewhere")
        : claim.Distance switch
        {
            "near" => "close by to the " + claim.Direction,
            "some days away" => "some days to the " + claim.Direction,
            "far" => "far to the " + claim.Direction,
            _ => "at the edge of the world, to the " + claim.Direction,
        };

    // The sentence: the kind's words with {size}, {people}, {other}, {where}, {age}, {amount} and {name} filled in, then
    // put in the teller's certainty ("They say {0}."), with a capital first letter.
    internal static string Sentence(string template, Claim claim, string where, RumourRules rules)
    {
        string said = template.Replace("{size}", claim.Size ?? "a place").Replace("{people}", claim.People ?? "strangers")
            .Replace("{a_other}", claim.Other is string o ? Article(o) + " " + o : "something")
            .Replace("{other}", claim.Other ?? "something").Replace("{where}", where).Replace("{age}", claim.Age ?? "once")
            .Replace("{amount}", claim.Amount ?? "some").Replace("{name}", claim.Name ?? "a town");
        // An exclaimed claim keeps its "!" only at the end of the sentence: in the middle ("…in the north!, so a drunk at
        // an inn told me") it goes (step 47e, seen in the rumours book).
        if (said.EndsWith('!') && !claim.Certainty.EndsWith("{0}"))
            said = said[..^1];
        string sentence = claim.Certainty.Replace("{0}", said);
        return char.ToUpperInvariant(sentence[0]) + sentence[1..] + (sentence.EndsWith('.') || sentence.EndsWith('!') ? "" : ".");
    }

    // How the teller vouches for it: near home they saw it or everyone knew; further off it is hearsay.
    static string Certainty(RumourRules rules, Dice dice, double fromHome, bool ownRealm)
    {
        var words = fromHome < rules.Near ? rules.CertaintyNear : ownRealm || fromHome < rules.SomeDays ? rules.CertaintyRealm : rules.CertaintyRoad;
        return words[dice.Int(0, words.Count - 1)];
    }

    static string Article(string word) => word.Length > 0 && "aeiou".Contains(char.ToLowerInvariant(word[0])) ? "an" : "a";

    // ---- Dice helpers -----------------------------------------------------------------------------------------------

    // One of `items`, each with a chance by its weight (the first if all weigh nothing).
    static T Weighted<T>(IReadOnlyList<T> items, Func<T, double> weight, Dice dice)
    {
        double total = items.Sum(i => Math.Max(0, weight(i)));
        if (total <= 0)
            return items[0];
        double roll = dice.Random() * total;
        foreach (var item in items)
        {
            roll -= Math.Max(0, weight(item));
            if (roll < 0)
                return item;
        }
        return items[^1];
    }

    // A name from `names` not yet used (a numbered one if all are).
    static string NameFrom(IReadOnlyList<string> names, HashSet<string> used, Dice dice)
    {
        var free = names.Where(n => !used.Contains(n)).ToList();
        string name = free.Count > 0 ? free[dice.Int(0, free.Count - 1)] : names[dice.Int(0, names.Count - 1)] + " " + (used.Count + 1);
        used.Add(name);
        return name;
    }
}
