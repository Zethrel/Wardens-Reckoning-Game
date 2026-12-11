// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using WardensReckoning.Sim;
using WardensReckoning.World;

namespace WardensReckoning.Colony;

/// <summary>A colony save that cannot be read: its `Message` says why, in words the player can act on.</summary>
public class ColonySaveException(string message) : Exception(message);

/// <summary>A save that reads well but whose checksum does not match: it was changed outside the game, or is
/// damaged (step 16, library Review 35). It may still be loaded, if the player says so (`acceptChanged`).</summary>
public sealed class ColonySaveChangedException(string message) : ColonySaveException(message);

/// <summary>A loaded colony, and what the player should be told about it (the content changed since, or the
/// save had been changed and they chose to load it anyway).</summary>
public sealed record Opened(Colony Colony, IReadOnlyList<string> Warnings);

/// <summary>
/// Saving and loading a colony (library Reviews 29 and 30): plain JSON, with a format name and a version.
///
/// - **Checked before loading.** A file that is not a colony save, is of another version, or has a part missing or
///   wrong is refused with a clear reason; nothing is half-loaded and the file is never changed.
/// - **Older and newer versions are refused** until release 1.0 (no conversion code before then).
/// - **Never destroyed by a failed save.** A save is written to a new file beside the old one and only then put in
///   its place, so if writing fails part-way the old save is still there, whole.
/// - **The same colony always writes the same text**: everything is written in a fixed order, so the text (and its
///   hash) can be compared to prove two runs ended the same (FP-07).
/// </summary>
public static class ColonySave
{
    public const string Format = "wardens-reckoning-colony";

    /// <summary>The save's version: raised whenever what a save holds changes its shape or meaning.</summary>
    // 2: the colony's goods (step 13a): inventories, reservations and the ledger. 3: the work (step 13b): what each
    // store takes, the workers, the workshops and their orders, the jobs. 4: the colonists' day (step 14a): needs,
    // schedule, sleep, collapse, what they do for themselves; the bedrolls; the springs. 5: the kinds of work each
    // colonist is not allowed (step 14b). 6: the ground (its size, what is in the way, the finished pieces) and the
    // construction projects (step 15a). 7: stockpiles (a store's tiles) and stores being emptied (step 15b). 8: the
    // ground's surfaces, each colonist's legs, the litres of each spring and well, takings-down (step 15c). 9: a
    // checksum and the content's fingerprint (step 16). 10: the ground's surfaces and obstacles as rows of letters,
    // one a tile, so that a local map of 256 by 256 tiles stays small (step 17b).
    // 11: water by its uses (step 19a): each water source's kind, litres and frost, the colony's cold, the stores'
    // capacity, wash places and sources, and washing.
    // 12: fouled water (step 19b): each source's fouling and sign, the stores' marks, the colonists' illnesses, the
    // boiling job, and what the player was told.
    // 13: the second tick (step 21a, library Review 39): every tick in a save is a second, no longer a minute; and
    // where each colonist is heading.
    // 14: thinking (step 21c): each colonist's rhythm, next think and last think; a job's and a meal's time left
    // in seconds, no longer minutes.
    // 15: skills (step 23a): each colonist's proficiency in each skill, and the work carried over between thinks
    // ("carry", which replaces "slow": it holds a skilled colonist's extra as well as an ill one's shortfall).
    // 16: learning (step 23b): for each skill [proficiency, best reached, aptitude, seconds practised, last practised].
    // 20: talk (step 25b): "talk" in "work" (the next talk's number, the talks under way, the finished talks kept,
    // what happened lately); an outing's "talk".
    // 19: free time (step 25a): each colonist's "free": their free-time needs, their outing (or null), the
    // activities waiting until a tick, and the last activity; "interests" also holds broad interests (leisure.json).
    // 18: interests (step 23c): each colonist's "interests", a table of skill and "enjoys" or "dislikes".
    // 17: the hybrid clock (step 24, library Review 41): each colonist's action deadline, the fourth of "think" (null
    // when nothing is due); 24 ticks are now a real second at ×1, so the same ticks mean slower walking.
    // 21: between jobs (step 25c, library Review 43): each colonist's "free" also holds "between_since" (a tick, or
    // null) and "worked_at" ([x, y], or null); an outing's "between"; "reconsider" in "work". An outing's activity may
    // be "idle".
    // 22: gathering places (step 25d): "gatherings" in "work", each { id, name, area: [x, y, width, height] }.
    // 23: felling (step 28a, library Review 44): a project's "felling" (its "piece" is then the kind of tree); the
    // forestry skill and the "fell" kind of work.
    // 24: schedule templates the player made (step 26e): "schedules" in "work", each { id, name, hours: 24 block
    // names }; a colonist's "schedule" may name one of them.
    // 25: command (step 29a, library Review 46): each colonist's "command" (null, or { since: a tick, to: [x, y] or
    // null }) and "left_command" (the need that ended it, or null).
    // 26: directed work (step 29b): each colonist's "directed" (true if their job was given by the player).
    // 27: squads (step 29c): "squads" in "work", each { number, name, members: colonist numbers }.
    // 32: crates and barrels (step 30c, library Review 48): a container's "capacity" is litres, filled by the goods'
    // volume; it holds food mixed, or liquids alone (checked, with what is on its way to it); its "accepts" say what
    // it is for (a barrel: water or food).
    // 31: a lot's life in millionths (the 31 review's fix; was ten thousandths).
    // 30: food that spoils (step 31b, library Review 47): an inventory's "covered" (the founders' carts); the ledger's
    // "Spoiled" lines.
    // 29: food batches (step 31a, library Review 47): an inventory's "lots": for each good that is not one fresh lot,
    // its lots as [life spent (in millionths since version 31), units], the first to spoil first, adding up to its count.
    // 28: stockpiles that count (step 30a, library Review 45): "stockpiles", each { number, name, area, accepts,
    // emptying }; each of its tiles an inventory of its own, with "pile": the stockpile's number and its tile as
    // "area"; a stockpile's own "accepts" and "emptying" are its tiles'. An inventory's "loose": a load put down
    // where it was (a store being emptied). A tile holds one good, no liquid, and no more than fits.
    // 33 (step 38, library Review 52): "knowledge": what the colony knows of the world beyond it: "whole" (the game
    // shows the whole world), and the "factions" and "towns" it knows of, by number (none yet: nothing discovers).
    // 34 (step 42, library Review 56): "world": { "years_before": the world's year before the colony's first,
    // "game": the world running beside it, as a game save holds it (SaveFile.ToJson), or null }.
    // 35 (step 44a, library Review 58): "world" gains "site": [x, y, world size] (null without a world); "pasts": each founder's past { colonist, name, people, home, home_name,
    // home_x, home_y, home_size, left }; "rumours": what the colony heard, each { claim { kind, x, y, size, people,
    // other, age, amount, certainty, name, direction, distance }, words, teller, heard, provenance { learned, truth,
    // garbled, about, subject, turn } }.
    // 36 (step 44b1, library Review 60): "work" gains "meeting_places" (each { id, name, area }) and "expeditions"
    // (each { id, name, members, destination [x, y], supplies { good: units }, margin, daylight, meeting_place, pack,
    // stage, edge, edge_tile [x, y], planned, left }); each colonist gains "expedition" (its id, or null) and "away"
    // (off the map with it); colonists away are listed with the others, by number.
    // 37 (step 44b2, library Review 60): an expedition gains "way" (its cells on the world map, [x, y] each), "at" (the
    // cell reached), "along" (kilometres on towards the next), "camping", and "threats_seen"; the stages "There" and
    // "Homeward".
    // 38 (step 44b3): an expedition gains "planned_days"; "work" gains "journal" (each [tick, expedition, text]).
    // 39 (step 44c2b): "visits" (each { expedition, colony }: a party's site, a colony save of its own inside this one,
    // sharing its identifier counters and time); the ledger's change "Left".
    // 40 (step 49): a journal entry gains the expedition's number ([tick, expedition, text, number]), so a renamed
    // expedition's entries follow its name.
    // 41 (step 50, library Review 62 F1): "kept_sites" (each a colony save of its own: a site a party left, paused at
    // the moment it left, its cell in its "world"."site"); the ledger's change "Taken".
    // 42 (step 54, library Review 63): an expedition gains "camp" (true: it makes camp where it heads; false: it waits
    // there on the world map) and "walking_out" (the tick its party began walking off its site's map, or null); a party
    // walking off its site has a visit while on its way (away or homeward).
    // 43 (step 55, library Review 63 G2): "knowledge" gains "found" and "met": [number, tick, expedition or null] for
    // each town found and each faction met, for the book's Places and peoples.
    // 44 (step 51a, library Review 62 F5): "knowledge" gains "seen", the world cells the colony has seen.
    public const int Version = 44;

    /// <summary>The colony as JSON.</summary>
    public static JsonObject Write(Colony colony) => new()
    {
        ["content"] = colony.Content?.Fingerprint,
        ["format"] = Format,
        ["version"] = Version,
        // 64-bit numbers are written as text: JSON numbers are not exact beyond 2^53.
        ["seed"] = colony.Seed.ToString(CultureInfo.InvariantCulture),
        ["founded"] = colony.Founded.Tick,
        ["now"] = colony.Now.Tick,
        ["knowledge"] = new JsonObject
        {
            ["whole"] = colony.Knowledge.Whole,
            ["factions"] = new JsonArray(colony.Knowledge.Factions.Select(f => (JsonNode?)f).ToArray()),
            ["towns"] = new JsonArray(colony.Knowledge.Towns.Select(t => (JsonNode?)t).ToArray()),
            ["found"] = new JsonArray(colony.Knowledge.Found.Select(f => (JsonNode?)new JsonArray(f.Key, f.Value.Tick, f.Value.By?.Value)).ToArray()),
            ["seen"] = new JsonArray(colony.Knowledge.Seen.Select(c => (JsonNode?)c).ToArray()),
            ["met"] = new JsonArray(colony.Knowledge.Met.Select(f => (JsonNode?)new JsonArray(f.Key, f.Value.Tick, f.Value.By?.Value)).ToArray()),
        },
        ["world"] = new JsonObject
        {
            ["years_before"] = colony.YearsBefore,
            ["site"] = colony.Site is var (sx, sy) ? new JsonArray(sx, sy, colony.WorldSize) : null,
            ["game"] = colony.World == null ? null : SaveFile.ToJson(colony.World),
        },
        ["pasts"] = new JsonArray(colony.Pasts.OrderBy(p => p.Key.Value).Select(p => (JsonNode?)new JsonObject
        {
            ["colonist"] = p.Key.Value, ["name"] = p.Value.Name, ["people"] = p.Value.People, ["home"] = p.Value.Home,
            ["home_name"] = p.Value.HomeName, ["home_x"] = p.Value.HomeX, ["home_y"] = p.Value.HomeY,
            ["home_size"] = p.Value.HomeSize, ["left"] = p.Value.Left,
        }).ToArray()),
        ["rumours"] = new JsonArray(colony.Rumours.Select(r => (JsonNode?)new JsonObject
        {
            ["claim"] = new JsonObject
            {
                ["kind"] = r.Claim.Kind, ["x"] = r.Claim.X, ["y"] = r.Claim.Y, ["size"] = r.Claim.Size, ["people"] = r.Claim.People,
                ["other"] = r.Claim.Other, ["age"] = r.Claim.Age, ["amount"] = r.Claim.Amount, ["certainty"] = r.Claim.Certainty,
                ["name"] = r.Claim.Name, ["direction"] = r.Claim.Direction, ["distance"] = r.Claim.Distance,
            },
            ["words"] = r.Words, ["teller"] = r.Teller, ["heard"] = r.Heard,
            ["provenance"] = new JsonObject
            {
                ["learned"] = r.Provenance.Learned, ["truth"] = r.Provenance.Truth, ["garbled"] = r.Provenance.Garbled,
                ["about"] = r.Provenance.About, ["subject"] = r.Provenance.Subject, ["turn"] = r.Provenance.Turn,
            },
        }).ToArray()),
        ["ids"] = new JsonObject(colony.Ids.Last.Select(p => KeyValuePair.Create(p.Key, (JsonNode?)JsonValue.Create(p.Value)))),
        ["visits"] = new JsonArray(colony.Visits.Select(v => (JsonNode?)new JsonObject
        {
            ["expedition"] = v.Key, ["colony"] = Write(v.Value),
        }).ToArray()),
        ["kept_sites"] = new JsonArray(colony.KeptSites.Values.Select(k => (JsonNode?)Write(k)).ToArray()),
        ["dice"] = new JsonObject(colony.AllDice.Select(p => KeyValuePair.Create(p.Key,
            (JsonNode?)new JsonArray(p.Value.State.Select(n => (JsonNode?)n.ToString(CultureInfo.InvariantCulture)).ToArray())))),
        ["closed_inventories"] = new JsonArray(colony.Stocks.Closed.Select(c => (JsonNode?)c.Value).ToArray()),
        ["stockpiles"] = new JsonArray(colony.Stocks.Piles.Select(p => (JsonNode?)new JsonObject
        {
            ["number"] = p.Number,
            ["name"] = p.Name,
            ["area"] = new JsonArray(p.Area.X, p.Area.Y, p.Area.Width, p.Area.Height),
            ["accepts"] = new JsonArray(p.Accepts.Select(g => (JsonNode?)g).ToArray()),
            ["emptying"] = p.Emptying,
        }).ToArray()),
        ["inventories"] = new JsonArray(colony.Stocks.Inventories.Select(i => (JsonNode?)new JsonObject
        {
            ["id"] = i.Id.Value,
            ["name"] = i.Name,
            ["holder"] = i.Holder.ToString(),
            ["x"] = i.X,
            ["y"] = i.Y,
            ["goods"] = Amounts(i.Goods),
            // Each good's lots (step 31a), the first to spoil first, but only where it is more than one fresh lot.
            ["lots"] = new JsonObject(i.Goods.Keys.Where(g => i.Lots(g) is not [(0, _)])
                .Select(g => KeyValuePair.Create(g, (JsonNode?)new JsonArray(i.Lots(g)
                    .Select(l => (JsonNode?)new JsonArray(l.Spent, l.Count)).ToArray())))),
            ["kept"] = Amounts(i.Kept),
            ["accepts"] = new JsonArray((i.Pile == null ? i.Accepts : new SortedSet<string>()).Select(g => (JsonNode?)g).ToArray()),
            ["emptying"] = i.Pile == null && i.Emptying,
            ["pile"] = i.Pile?.Number,
            ["loose"] = i.Loose,
            ["covered"] = i.Covered,
            ["source_only"] = i.SourceOnly,
            ["capacity"] = i.Capacity,
            ["wash_place"] = i.WashPlace,
            ["mark"] = i.Mark.ToString(),
            ["area"] = i.Area is not Area a ? null : new JsonArray(a.X, a.Y, a.Width, a.Height),
        }).ToArray()),
        ["reservations"] = new JsonArray(colony.Stocks.Reservations.Select(r => (JsonNode?)new JsonObject
        {
            ["id"] = r.Id.Value, ["inventory"] = r.Inventory.Value, ["good"] = r.Good, ["amount"] = r.Amount, ["purpose"] = r.Purpose,
        }).ToArray()),
        ["ground"] = colony.Ground is not Ground g ? null : WriteGround(g),
        ["ledger"] = new JsonArray(colony.Stocks.Ledger.Select(e => (JsonNode?)new JsonArray(
            e.Operation.Value, e.Tick, e.Change.ToString(), e.Good, e.Amount,
            e.From is InventoryId f ? f.Value : null, e.To is InventoryId to ? to.Value : null)).ToArray()),
        ["work"] = colony.Work is not Work work ? null : new JsonObject
        {
            ["workers"] = new JsonArray(work.Workers.Concat(work.Away).OrderBy(w => w.Id.Value).Select(w => (JsonNode?)new JsonObject
            {
                ["id"] = w.Id.Value, ["name"] = w.Name, ["x"] = w.X, ["y"] = w.Y, ["arms"] = w.Arms.Value,
                ["expedition"] = w.Expedition is CaravanId ex ? ex.Value : null, ["away"] = work.Away.Contains(w),
                ["job"] = w.Job is TaskId j ? j.Value : null, ["stopped"] = w.Stopped, ["directed"] = w.Directed, ["legs"] = w.Legs,
                ["command"] = w.CommandSince is not long since ? null : new JsonObject
                {
                    ["since"] = since,
                    ["to"] = w.CommandTo is not var (cx, cy) ? null : new JsonArray(cx, cy),
                },
                ["left_command"] = w.LeftCommand,
                ["needs"] = new JsonObject(w.Needs.Select(n => KeyValuePair.Create(n.Key,
                    (JsonNode?)new JsonArray(n.Value.Level, n.Value.MinutesAtLimit)))),
                ["schedule"] = w.Schedule, ["asleep"] = w.Asleep, ["on_bedroll"] = w.OnBedroll, ["collapsed"] = w.Collapsed,
                ["lacking"] = w.Lacking,
                ["illness"] = w.Illness is not Illness ill ? null : new JsonArray(ill.Name, ill.Shows, ill.Ends),
                ["carry"] = w.Carry,
                ["skills"] = new JsonObject(w.Skills.Select(s => KeyValuePair.Create(s.Key,
                    (JsonNode?)new JsonArray(s.Value.Proficiency, s.Value.Peak, s.Value.Aptitude, s.Value.Practised, s.Value.LastPractised)))),
                ["interests"] = new JsonObject(w.Interests.Select(i => KeyValuePair.Create(i.Key,
                    (JsonNode?)(i.Value == Interest.Enjoys ? "enjoys" : "dislikes")))),
                ["free"] = new JsonObject
                {
                    ["needs"] = new JsonObject(w.FreeNeeds.Select(n => KeyValuePair.Create(n.Key, (JsonNode?)n.Value))),
                    ["outing"] = w.Outing is not Outing o ? null : new JsonObject
                    {
                        ["activity"] = o.Activity, ["x"] = o.X, ["y"] = o.Y, ["stops_left"] = o.StopsLeft, ["left"] = o.Left,
                        ["site"] = o.Site?.Value,
                        ["talk"] = o.Talk,
                        ["between"] = o.Between,
                    },
                    ["not_before"] = new JsonObject(w.NotBefore.Select(n => KeyValuePair.Create(n.Key, (JsonNode?)n.Value))),
                    ["last"] = w.LastActivity,
                    ["look_again"] = w.LookAgain,
                    ["between_since"] = w.BetweenSince,
                    ["worked_at"] = w.WorkedAt is not var (wx, wy) ? null : new JsonArray(wx, wy),
                },
                ["heading"] = w.Heading is not var (hx, hy, hnear) ? null : new JsonArray(hx, hy, hnear),
                ["think"] = new JsonArray(w.ThinkEvery, w.NextThink, w.Thought, w.ActionDue),
                ["forbidden"] = new JsonArray(w.Forbidden.Select(k => (JsonNode?)k).ToArray()),
                ["personal"] = w.Personal is not Personal p ? null : new JsonObject
                {
                    ["kind"] = p.Kind.ToString(), ["x"] = p.X, ["y"] = p.Y,
                    ["claim"] = p.Claim is ReservationId c ? c.Value : null, ["operation"] = p.Operation.Value,
                    ["bedroll"] = p.Bedroll, ["left"] = p.Left,
                },
            }).ToArray()),
            ["bedrolls"] = new JsonArray(work.Bedrolls.Select(b => (JsonNode?)new JsonObject
            {
                ["id"] = b.Id.Value, ["x"] = b.X, ["y"] = b.Y, ["owner"] = b.Owner is ColonistId o ? o.Value : null,
            }).ToArray()),
            ["springs"] = new JsonArray(work.Springs.Select(s => work.SourceOf(s) is var w ? (JsonNode?)new JsonArray(s.Value, w.Kind.ToString(),
                w.Litres, w.Frozen, w.FouledUntil, w.Sign, w.SignSeen) : null).ToArray()),
            ["cold"] = work.Cold,
            ["reconsider"] = work.Reconsider,
            ["schedules"] = new JsonArray(work.OwnSchedules.Select(t => (JsonNode?)new JsonObject
            {
                ["id"] = t.Id, ["name"] = t.Name,
                ["hours"] = new JsonArray(t.Hours.Select(h => (JsonNode?)h.ToString().ToLowerInvariant()).ToArray()),
            }).ToArray()),
            ["squads"] = new JsonArray(work.Squads.Select(q => (JsonNode?)new JsonObject
            {
                ["number"] = q.Number, ["name"] = q.Name,
                ["members"] = new JsonArray(q.Members.Select(m => (JsonNode?)m.Value).ToArray()),
            }).ToArray()),
            ["gatherings"] = new JsonArray(work.Gatherings.Select(g => (JsonNode?)new JsonObject
            {
                ["id"] = g.Id.Value, ["name"] = g.Name, ["area"] = new JsonArray(g.Area.X, g.Area.Y, g.Area.Width, g.Area.Height),
            }).ToArray()),
            ["meeting_places"] = new JsonArray(work.MeetingPlaces.Select(m => (JsonNode?)new JsonObject
            {
                ["id"] = m.Id.Value, ["name"] = m.Name, ["area"] = new JsonArray(m.Area.X, m.Area.Y, m.Area.Width, m.Area.Height),
            }).ToArray()),
            ["expeditions"] = new JsonArray(work.Expeditions.Select(e => (JsonNode?)new JsonObject
            {
                ["id"] = e.Id.Value, ["name"] = e.Name,
                ["members"] = new JsonArray(e.Members.Select(m => (JsonNode?)m.Value).ToArray()),
                ["destination"] = new JsonArray(e.Destination.X, e.Destination.Y),
                ["supplies"] = new JsonObject(e.Supplies.Select(s => KeyValuePair.Create(s.Key, (JsonNode?)s.Value))),
                ["margin"] = e.MarginDays, ["daylight"] = e.DaylightOnly, ["meeting_place"] = e.MeetingPlace.Value, ["pack"] = e.Pack.Value,
                ["stage"] = e.Stage.ToString(), ["edge"] = e.Edge, ["edge_tile"] = new JsonArray(e.EdgeTile.X, e.EdgeTile.Y),
                ["planned"] = e.Planned, ["left"] = e.Left,
                ["way"] = new JsonArray(e.Way.Select(c => (JsonNode?)new JsonArray(c.X, c.Y)).ToArray()),
                ["at"] = e.At, ["along"] = e.Along, ["camping"] = e.Camping, ["planned_days"] = e.PlannedDays,
                ["camp"] = e.Camp, ["walking_out"] = e.WalkingOut,
                ["threats_seen"] = new JsonArray(e.ThreatsSeen.Select(n => (JsonNode?)n).ToArray()),
            }).ToArray()),
            ["news"] = new JsonArray(work.Told.Select(n => (JsonNode?)new JsonArray(n.Tick, n.Text)).ToArray()),
            ["journal"] = new JsonArray(work.Journal.Select(j => (JsonNode?)new JsonArray(j.Tick, j.Expedition, j.Text, j.Of?.Value)).ToArray()),
            ["talk"] = new JsonObject
            {
                ["next"] = work.NextTalk,
                ["under_way"] = new JsonArray(work.Talks.Select(t => (JsonNode?)new JsonObject
                {
                    ["id"] = t.Id, ["with"] = new JsonArray(t.With.Select(i => (JsonNode?)i.Value).ToArray()), ["x"] = t.X, ["y"] = t.Y,
                    ["began"] = t.Began, ["topic"] = t.Topic, ["took"] = new JsonArray(t.Took.Select(i => (JsonNode?)i.Value).ToArray()),
                }).ToArray()),
                ["kept"] = new JsonArray(work.Talked.Select(r => (JsonNode?)new JsonArray(r.Began, r.Ended,
                    new JsonArray(r.Took.Select(i => (JsonNode?)i.Value).ToArray()), r.Topic)).ToArray()),
                ["happened"] = new JsonArray(work.Happenings.Select(h => (JsonNode?)new JsonArray(h.Tick, h.Kind, h.Words)).ToArray()),
            },
            ["projects"] = new JsonArray(work.Projects.Select(p => (JsonNode?)new JsonObject
            {
                ["id"] = p.Id.Value, ["piece"] = p.Piece, ["x"] = p.X, ["y"] = p.Y, ["stock"] = p.Stock.Value,
                ["paused"] = p.Paused, ["cancelled"] = p.Cancelled, ["removing"] = p.Removing, ["felling"] = p.Felling,
            }).ToArray()),
            ["sites"] = new JsonArray(work.Sites.Select(s => (JsonNode?)new JsonObject
            {
                ["id"] = s.Id.Value, ["workshop"] = s.Workshop, ["input"] = s.Input.Value, ["output"] = s.Output.Value,
                ["x"] = s.X, ["y"] = s.Y, ["recipe"] = s.Recipe, ["batches"] = s.Batches,
            }).ToArray()),
            ["jobs"] = new JsonArray(work.Jobs.Select(j => (JsonNode?)new JsonObject
            {
                ["id"] = j.Id.Value, ["kind"] = j.Kind.ToString(), ["good"] = j.Good, ["amount"] = j.Amount,
                ["from"] = j.From.Value, ["to"] = j.To.Value, ["site"] = j.Site is BuildingId b ? b.Value : null,
                ["recipe"] = j.Recipe, ["claims"] = new JsonArray(j.Claims.Select(c => (JsonNode?)c.Value).ToArray()),
                ["first"] = j.First.Value, ["second"] = j.Second.Value, ["third"] = j.Third.Value,
                ["boiling"] = j.Boiling is InventoryId bw ? bw.Value : null, ["worker"] = j.Worker is ColonistId c ? c.Value : null,
                ["step"] = j.Step.ToString(), ["left"] = j.Left, ["purpose"] = j.Purpose,
            }).ToArray()),
        },
    };

    static JsonObject Amounts(IReadOnlyDictionary<string, int> amounts) =>
        new(amounts.Select(p => KeyValuePair.Create(p.Key, (JsonNode?)JsonValue.Create(p.Value))));

    static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    /// <summary>
    /// The colony as the text a save file holds. Last comes its **checksum**: the SHA-256 of the save's text
    /// without it. Loading works it out again; if it differs, something changed the file after the game wrote it.
    /// </summary>
    public static string Text(Colony colony)
    {
        var save = Write(colony);
        save["checksum"] = Hash(save.ToJsonString(Indented));
        return save.ToJsonString(Indented);
    }

    static string Hash(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();

    /// <summary>Whether a save's checksum matches the rest of it: worked out from the save with its checksum taken
    /// out, written the way the game writes it (so spacing changed by hand does not count, but any value does).</summary>
    static bool ChecksumMatches(JsonObject save)
    {
        if (save["checksum"] is not JsonValue v || !v.TryGetValue(out string? stated))
            return false;
        var rest = save.DeepClone().AsObject();
        rest.Remove("checksum");
        return Hash(rest.ToJsonString(Indented)) == stated;
    }

    /// <summary>A short fingerprint of the colony's whole state (SHA-256 of its save text): equal fingerprints mean
    /// equal colonies.</summary>
    public static string Fingerprint(Colony colony) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Text(colony)))).ToLowerInvariant();

    /// <summary>
    /// Saves `colony` to `path` without ever putting a bad save in place of a good one (step 16, library Review 35):
    ///
    /// 1. written beside it first (`path.writing`);
    /// 2. read back and checked as if loading it: if that fails, nothing is replaced;
    /// 3. moved into place; the save it replaces is kept as `path.bak` (if `backup`).
    ///
    /// If any step fails (a full disk, a folder that is not there, no permission), it throws ColonySaveException
    /// saying so, the half-written file is removed, and the save that was at `path` is as it was.
    /// </summary>
    public static void Save(string path, Colony colony, bool backup = true) => Save(path, colony, backup, text => text);

    /// <summary>As `Save`, with `tamper` changing the text before it is written (only for the tests: a way to
    /// make a writing go wrong on purpose).</summary>
    internal static void Save(string path, Colony colony, bool backup, Func<string, string> tamper)
    {
        string fresh = path + ".writing";
        try
        {
            File.WriteAllText(fresh, tamper(Text(colony)), new UTF8Encoding(false));
            Read(File.ReadAllText(fresh), colony.Content);
            if (File.Exists(path))
                File.Replace(fresh, path, backup ? path + ".bak" : null);
            else
                File.Move(fresh, path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ColonySaveException)
        {
            try
            {
                if (File.Exists(fresh))
                    File.Delete(fresh);
            }
            catch (Exception tidy) when (tidy is IOException or UnauthorizedAccessException)
            {
                // Removing the half-written file is only tidying; the save at `path` is untouched either way.
            }
            throw new ColonySaveException("The colony could not be saved to " + path + " (" + e.Message + "). "
                + (File.Exists(path) ? "The save already there is as it was." : "Nothing was saved."));
        }
    }

    /// <summary>Loads the colony saved at `path`, or refuses it (ColonySaveException) without changing the file.
    /// A save changed outside the game is refused (ColonySaveChangedException) unless `acceptChanged`.</summary>
    public static Colony Load(string path, Content? content = null, bool acceptChanged = false) =>
        Open(path, content, acceptChanged).Colony;

    /// <summary>As `Load`, with what the player should be told about the save.</summary>
    public static Opened Open(string path, Content? content = null, bool acceptChanged = false)
    {
        string text;
        try
        {
            text = File.ReadAllText(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new ColonySaveException(path + " cannot be read: " + e.Message);
        }
        try
        {
            return Opening(text, content, acceptChanged);
        }
        catch (ColonySaveChangedException e)
        {
            throw new ColonySaveChangedException(path + ": " + e.Message);
        }
        catch (ColonySaveException e)
        {
            throw new ColonySaveException(path + ": " + e.Message);
        }
    }

    /// <summary>Why a container holding its goods and `coming` would be wrong (step 30c), or null: a liquid with
    /// another good, or more litres, by the goods' volume, than it holds.</summary>
    static string? Overfilled(Content content, Inventory container, IReadOnlyDictionary<string, int> coming)
    {
        var all = container.Goods.Keys.Union(coming.Keys).ToList();
        if (all.Any(g => content.Goods[g].Liquid) && all.Any(g => !content.Goods[g].Liquid))
            return "a liquid with other goods; water is kept alone";
        // In millilitres, as the game counts (Work.RoomIn); decimal, so no sum can wrap round.
        decimal ml = all.Sum(g => ((decimal)container.Count(g) + coming.GetValueOrDefault(g))
                                  * Math.Max(1, (long)Math.Round(content.Goods[g].VolumeL * 1000)));
        return ml > container.Capacity!.Value * 1000m
            ? "more than its " + container.Capacity + " L (" + Math.Ceiling(ml / 1000m) + " L)" : null;
    }

    /// <summary>The colony a save's text holds (see `Opening`), without its warnings.</summary>
    public static Colony Read(string text, Content? content = null, bool acceptChanged = false) =>
        Opening(text, content, acceptChanged).Colony;

    /// <summary>
    /// The colony a save's text holds, checked part by part (with `content`, everything it names must be in the
    /// content). Then, for a save that reads well (step 16, library Review 35):
    ///
    /// - its **checksum**: if it does not match, the save was changed outside the game or is damaged. It is refused
    ///   (ColonySaveChangedException) unless the player chose to load it anyway (`acceptChanged`), and then a
    ///   warning says so.
    /// - its **content fingerprint**: if the content was changed since, a warning says so, and the colony goes on
    ///   with the current values.
    /// </summary>
    public static Opened Opening(string text, Content? content = null, bool acceptChanged = false)
    {
        var colony = Build(text, content);
        var save = (JsonObject)JsonNode.Parse(text)!;
        var warnings = new List<string>();
        if (!ChecksumMatches(save))
        {
            if (!acceptChanged)
                throw new ColonySaveChangedException("this save was changed outside the game, or is damaged: its checksum does not "
                    + "match. Load it anyway only if you changed it yourself.");
            warnings.Add("This save was changed outside the game (its checksum does not match); it was loaded as you asked.");
        }
        string? made = save["content"] is JsonValue cv && cv.TryGetValue(out string? c) ? c : null;
        if (content != null && made != content.Fingerprint)
            warnings.Add("The game's content (goods, recipes, values) has changed since this save was made; the colony goes on "
                + "with the current values, so it may play out differently from before.");
        return new Opened(colony, warnings);
    }

    /// <summary>The colony a save's text holds, checked part by part; with `content`, every good it names must be
    /// one the content knows.</summary>
    static Colony Build(string text, Content? content)
    {
        JsonObject save;
        try
        {
            save = JsonNode.Parse(text) as JsonObject ?? throw new ColonySaveException("not a colony save (no JSON object)");
        }
        catch (JsonException e)
        {
            throw new ColonySaveException("not a colony save (broken JSON: " + e.Message + ")");
        }
        return Build(save, content, null);
    }

    // The colony a save's JSON holds. `shared`: for a visit (step 44c2b), the identifier counters of the colony it is
    // a visit of (its own "ids" are then the same, and not read again).
    static Colony Build(JsonObject save, Content? content, IdCounters? shared)
    {
        if (Get<string>(save, "format") != Format)
            throw new ColonySaveException("not a colony save of this game");
        int version = Get<int>(save, "version");
        if (version != Version)
            throw new ColonySaveException("colony save version " + version + "; this game reads only version " + Version
                + (version < Version ? " (older saves are not converted before release 1.0)" : " (made by a newer game)"));
        if (!long.TryParse(Get<string>(save, "seed"), NumberStyles.Integer, CultureInfo.InvariantCulture, out long seed))
            throw new ColonySaveException("its seed is not a whole number");
        long founded = Get<long>(save, "founded"), now = Get<long>(save, "now");
        if (founded < 0 || now < founded)
            throw new ColonySaveException("its clock is impossible (founded at tick " + founded + ", now " + now + ")");
        if (save.ContainsKey("work") && save["work"] is not null && content == null)
            throw new ColonySaveException("it holds work (workers, workshops, jobs), which needs the colony's content to load");
        var colony = new Colony(seed, new Moment(founded), save["work"] is null ? null : content, shared);
        colony.SetNow(new Moment(now));
        colony.Knowledge = ReadKnowledge(Get<JsonObject>(save, "knowledge"));
        ReadWorld(Get<JsonObject>(save, "world"), colony);
        ReadRumours(save, colony);
        var ids = Get<JsonObject>(save, "ids");
        try
        {
            if (shared == null)
                colony.Ids.Restore(ids.Select(p => KeyValuePair.Create(p.Key, Number(p.Value, "ids." + p.Key))));
        }
        catch (ArgumentOutOfRangeException e)
        {
            throw new ColonySaveException("an identifier counter is wrong: " + e.Message);
        }
        // The visits (step 44c2b): each a colony of its own, at the same time, sharing these counters; its expedition
        // is checked with the expeditions (ReadWork).
        foreach (var (node, i) in Get<JsonArray>(save, "visits").Select((n, i) => (n, i)))
        {
            string at = "visits[" + i + "]";
            if (node is not JsonObject v || v["colony"] is not JsonObject inner)
                throw new ColonySaveException(at + " is not { expedition, colony }");
            long expedition = Number(v["expedition"], at + ".expedition");
            if (colony.Visits.ContainsKey(expedition) || content == null)
                throw new ColonySaveException(at + ": expedition " + expedition + " has two visits, or there is no content");
            Colony site;
            try
            {
                site = Build(inner, content, colony.Ids);
            }
            catch (ColonySaveException e)
            {
                throw new ColonySaveException(at + ": " + e.Message);
            }
            if (site.Now != colony.Now || site.Visits.Count > 0 || site.Work == null)
                throw new ColonySaveException(at + " is not at the colony's time, holds visits of its own, or has no work");
            colony.AddVisit(new CaravanId(expedition), site);
        }
        // The kept sites (step 50): each a colony of its own, paused when its party left (not ahead of the colony),
        // with nobody on it, at a cell of its own.
        foreach (var (node, i) in Get<JsonArray>(save, "kept_sites").Select((n, i) => (n, i)))
        {
            string at = "kept_sites[" + i + "]";
            if (node is not JsonObject inner || content == null)
                throw new ColonySaveException(at + " is not a colony save, or there is no content");
            Colony site;
            try
            {
                site = Build(inner, content, colony.Ids);
            }
            catch (ColonySaveException e)
            {
                throw new ColonySaveException(at + ": " + e.Message);
            }
            if (site.Site is not (int, int) cell || colony.KeptSites.ContainsKey(cell) || site.Now.Tick > colony.Now.Tick
                || site.Visits.Count > 0 || site.KeptSites.Count > 0 || site.Work == null || site.Work.Workers.Count > 0)
                throw new ColonySaveException(at + " has no cell or the same cell as another, is ahead of the colony, holds visits, kept sites or people, or has no work");
            colony.Keep(site);
        }
        foreach (var (system, state) in Get<JsonObject>(save, "dice"))
        {
            if (state is not JsonArray numbers || numbers.Count != 4)
                throw new ColonySaveException("the dice of \"" + system + "\" are not four numbers");
            var values = new List<ulong>();
            foreach (var n in numbers)
                values.Add(n is JsonValue v && v.TryGetValue(out string? s)
                           && ulong.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out ulong u)
                    ? u : throw new ColonySaveException("the dice of \"" + system + "\" hold something that is not a number"));
            colony.SetDice(system, new Dice(values));
        }
        ReadStocks(save, colony, content);
        colony.SetGround(ReadGround(save, content));
        foreach (var pile in colony.Stocks.Piles)
            if (colony.Ground is not Ground g || pile.Area.Tiles.Any(tile => !g.Inside(tile.X, tile.Y)))
                throw new ColonySaveException("the stockpile \"" + pile.Name + "\" lies off the ground");
        if (colony.Work != null)
            ReadWork(Get<JsonObject>(save, "work"), colony, content!);
        return colony;
    }

    // The founders' pasts and the rumours (step 44a). The pasts are checked against the colonists after the work is
    // read (ReadPasts).
    static void ReadRumours(JsonObject save, Colony colony)
    {
        foreach (var node in Get<JsonArray>(save, "rumours"))
        {
            if (node is not JsonObject r || r["claim"] is not JsonObject c || r["provenance"] is not JsonObject p)
                throw new ColonySaveException("a rumour is not { claim, words, teller, heard, provenance }");
            string truth = Get<string>(p, "truth");
            if (truth is not ("accurate" or "garbled" or "invented"))
                throw new ColonySaveException("a rumour's truth is \"" + truth + "\" (accurate, garbled or invented)");
            string kind = Get<string>(c, "kind");
            if (!RumourRules.Kinds.Contains(kind))
                throw new ColonySaveException("a rumour of the kind \"" + kind + "\", which this game does not know");
            var claim = new Claim(kind, (int?)c["x"], (int?)c["y"], (string?)c["size"], (string?)c["people"], (string?)c["other"],
                                  (string?)c["age"], (string?)c["amount"], Get<string>(c, "certainty"), (string?)c["name"],
                                  (string?)c["direction"], (string?)c["distance"]);
            var provenance = new Provenance(Get<int>(p, "learned"), truth, (string?)p["garbled"], (string?)p["about"], (int?)p["subject"],
                                            Get<int>(p, "turn"));
            colony.Rumours.Add(new Rumour(claim, Get<string>(r, "words"), Get<string>(r, "teller"), Get<long>(r, "heard"), provenance));
        }
        foreach (var node in Get<JsonArray>(save, "pasts"))
        {
            if (node is not JsonObject o)
                throw new ColonySaveException("a founder's past is not a table");
            var id = new ColonistId(Get<int>(o, "colonist"));
            if (colony.Pasts.ContainsKey(id))
                throw new ColonySaveException("pasts: colonist " + id.Value + " has two pasts");
            colony.Pasts[id] = new FounderPast(Get<string>(o, "name"), Get<string>(o, "people"), Get<int>(o, "home"), Get<string>(o, "home_name"),
                                               Get<int>(o, "home_x"), Get<int>(o, "home_y"), Get<string>(o, "home_size"), Get<int>(o, "left"));
        }
    }

    // The world beside the colony (step 42): its year before the colony's, and the world itself, read as a game save
    // is. It needs the export the world came from, still where it was when the colony was founded.
    static void ReadWorld(JsonObject node, Colony colony)
    {
        int before = Get<int>(node, "years_before");
        if (node["site"] is JsonArray site)
        {
            if (site.Count != 3)
                throw new ColonySaveException("world.site should be [x, y, world size]");
            colony.Site = ((int)site[0]!, (int)site[1]!);
            colony.WorldSize = (int)site[2]!;
        }
        if (before < 0)
            throw new ColonySaveException("world.years_before is " + before + ", below 0");
        Game? game = null;
        if (node["game"] is JsonObject saved)
        {
            try
            {
                game = SaveFile.FromJson(saved, "its world");
            }
            catch (WorldFileException e)
            {
                throw new ColonySaveException("its world could not be read: " + e.Message);
            }
            if (game.Year != before + colony.Now.Year - 1)
                throw new ColonySaveException("its world is in year " + game.Year + " but the colony in year "
                                              + (before + colony.Now.Year) + " (the world should have run to the year before)");
        }
        colony.Join(game, before);
    }

    // What the colony knows of the world (step 38): numbers of 0 or more, each once.
    static WorldKnowledge ReadKnowledge(JsonObject node)
    {
        var knowledge = new WorldKnowledge(Get<bool>(node, "whole"));
        foreach (var (key, into) in new[] { ("factions", knowledge.Factions), ("towns", knowledge.Towns), ("seen", knowledge.Seen) })
            foreach (var n in Get<JsonArray>(node, key))
            {
                long number = Number(n, "knowledge." + key);
                if (number < 0 || number > int.MaxValue || !into.Add((int)number))
                    throw new ColonySaveException("knowledge." + key + " holds " + number + " twice or out of range");
            }
        // When each was found or met (step 55): one of the known, once, not in the future.
        foreach (var (key, known, into) in new[] { ("found", knowledge.Towns, knowledge.Found), ("met", knowledge.Factions, knowledge.Met) })
            foreach (var (n, i) in Get<JsonArray>(node, key).Select((n, i) => (n, i)))
            {
                string at = "knowledge." + key + "[" + i + "]";
                if (n is not JsonArray { Count: 3 } row)
                    throw new ColonySaveException(at + " is not [number, tick, expedition]");
                long number = Number(row[0], at), tick = Number(row[1], at);
                long? by = row[2] is null ? null : Number(row[2], at);
                if (number < 0 || number > int.MaxValue || !known.Contains((int)number) || into.ContainsKey((int)number) || tick < 0)
                    throw new ColonySaveException(at + " is not one of the known, is there twice, or has no time");
                into[(int)number] = (tick, by is long b ? new CaravanId(b) : null);
            }
        return knowledge;
    }

    static void ReadWork(JsonObject work, Colony colony, Content content)
    {
        var stocks = colony.Stocks;
        var held = new HashSet<long>(stocks.Inventories.Select(i => i.Id.Value));
        long Id(JsonObject o, string key, string at) => Number(o[key], at + "." + key);
        InventoryId Inv(JsonObject o, string key, string at)
        {
            long id = Id(o, key, at);
            return held.Contains(id) ? new InventoryId(id) : throw new ColonySaveException(at + "." + key + " names inventory " + id + ", which does not exist");
        }
        string Text(JsonObject o, string key, string at) =>
            o[key] is JsonValue v && v.TryGetValue(out string? s) ? s : throw new ColonySaveException(at + "." + key + " is not text");
        double Real(JsonObject o, string key, string at) =>
            o[key] is JsonValue v && v.TryGetValue(out double d) && double.IsFinite(d) ? d : throw new ColonySaveException(at + "." + key + " is not a number");
        void Given<T>(long id, string at) where T : IStableId<T>
        {
            if (id < 1 || id > colony.Ids.Last.GetValueOrDefault(T.Family))
                throw new ColonySaveException(at + " " + id + " was never given out");
        }
        JsonObject Item(JsonNode? n, string at) => n as JsonObject ?? throw new ColonySaveException(at + " is not a table");

        // The colony's own schedule templates (step 26e), first: the colonists below may follow them.
        var scheduleNames = colony.Work!.Schedules.Select(t => t.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var (node, i) in (work["schedules"] as JsonArray ?? throw new ColonySaveException("work.schedules is not a list")).Select((n, i) => (n, i)))
        {
            string at = "work.schedules[" + i + "]";
            var o = Item(node, at);
            string id = Text(o, "id", at), name = Text(o, "name", at);
            if (!Work.IsColonyScheduleId(id) || colony.Work.ScheduleOf(id) != null)
                throw new ColonySaveException(at + ".id \"" + id + "\" is not a new colony schedule");
            if (name.Trim().Length == 0 || name.Length > Work.ScheduleNameLength || !scheduleNames.Add(name))
                throw new ColonySaveException(at + ".name \"" + name + "\" is empty, too long or taken");
            var hours = o["hours"] as JsonArray ?? throw new ColonySaveException(at + ".hours is not a list");
            if (hours.Count != Calendar.HoursPerDay)
                throw new ColonySaveException(at + ".hours has " + hours.Count + " hours, not " + Calendar.HoursPerDay);
            var blocks = hours.Select((h, k) => h is JsonValue hv && hv.TryGetValue(out string? b)
                                                && Enum.TryParse<Block>(b, true, out var block) && Enum.IsDefined(block)
                                                && b == block.ToString().ToLowerInvariant()
                ? block : throw new ColonySaveException(at + ".hours[" + k + "] is not a block")).ToArray();
            colony.Work.PutSchedule(new Schedule(id, name, blocks));
        }

        var sites = new HashSet<long>();
        foreach (var (node, i) in (work["sites"] as JsonArray ?? throw new ColonySaveException("work.sites is not a list")).Select((n, i) => (n, i)))
        {
            string at = "work.sites[" + i + "]";
            var o = Item(node, at);
            long id = Id(o, "id", at);
            Given<BuildingId>(id, at + ".id");
            string kind = Text(o, "workshop", at);
            if (!content.Workshops.ContainsKey(kind))
                throw new ColonySaveException(at + ".workshop \"" + kind + "\" is not in the content");
            var site = new Site(new BuildingId(id), kind, Inv(o, "input", at), Inv(o, "output", at), Real(o, "x", at), Real(o, "y", at));
            if (o["recipe"] is not null)
            {
                string recipe = Text(o, "recipe", at);
                if (!content.Recipes.TryGetValue(recipe, out var r) || r.Workshop != kind)
                    throw new ColonySaveException(at + ".recipe \"" + recipe + "\" is not one this workshop can work");
                site.Recipe = recipe;
            }
            site.Batches = (int)Id(o, "batches", at);
            if (!sites.Add(id))
                throw new ColonySaveException(at + ".id " + id + " is given twice");
            colony.Work!.Put(site);
        }
        // Construction projects (step 15a): their numbers are buildings' numbers, so never a workshop's.
        var projects = new HashSet<long>();
        foreach (var (node, i) in (work["projects"] as JsonArray ?? throw new ColonySaveException("work.projects is not a list")).Select((n, i) => (n, i)))
        {
            string at = "work.projects[" + i + "]";
            var o = Item(node, at);
            long id = Id(o, "id", at);
            Given<BuildingId>(id, at + ".id");
            if (sites.Contains(id) || !projects.Add(id))
                throw new ColonySaveException(at + ".id " + id + " is given twice");
            string piece = Text(o, "piece", at);
            bool Flag(string key) => o[key] is JsonValue fv && fv.TryGetValue(out bool f) ? f : throw new ColonySaveException(at + "." + key + " is not true or false");
            bool removing = Flag("removing"), cancelled = Flag("cancelled"), felling = Flag("felling");
            // A felling's piece is a kind of tree (step 28a); anything else's, a piece.
            if (felling ? !content.Trees.ContainsKey(piece) : !content.Pieces.ContainsKey(piece))
                throw new ColonySaveException(at + ".piece \"" + piece + "\" is not " + (felling ? "a tree " : "") + "in the content");
            if (felling && removing)
                throw new ColonySaveException(at + " is both a felling and a taking down");
            int x = (int)Id(o, "x", at), y = (int)Id(o, "y", at);
            var kind = felling ? null : content.Pieces[piece];
            bool fits = colony.Ground is Ground ground
                && (felling
                    // A felling not yet done: the tree still stands there (once felled, it only carries away what it gave).
                    ? cancelled || ground.ObstacleAt(x, y) == piece
                    : removing
                    // A taking down not yet done: the piece is still there.
                    ? cancelled || ground.PieceAt(x, y) == piece
                    // A building: every tile of it free.
                    : Enumerable.Range(y, kind!.Height).All(ty => Enumerable.Range(x, kind.Width).All(tx =>
                        ground.Inside(tx, ty) && ground.ObstacleAt(tx, ty) == null && ground.PieceAt(tx, ty) == null)));
            if (!fits)
                throw new ColonySaveException(at + " is planned where it cannot be (" + x + ", " + y + ")");
            var stock = Inv(o, "stock", at);
            if (stocks[stock].Holder != Holder.Construction)
                throw new ColonySaveException(at + ".stock is not a building site's inventory");
            colony.Work!.Put(new Project(new BuildingId(id), piece, x, y, stock) { Paused = Flag("paused"), Cancelled = cancelled, Removing = removing, Felling = felling });
        }
        var claimsNow = new HashSet<long>(stocks.Reservations.Select(r => r.Id.Value));
        var jobIds = new HashSet<long>();
        var jobWorkers = new Dictionary<long, long>();
        var jobKinds = new Dictionary<long, JobKind>();      // for the check of "directed" (step 29b)
        foreach (var (node, i) in (work["jobs"] as JsonArray ?? throw new ColonySaveException("work.jobs is not a list")).Select((n, i) => (n, i)))
        {
            string at = "work.jobs[" + i + "]";
            var o = Item(node, at);
            long id = Id(o, "id", at);
            Given<TaskId>(id, at + ".id");
            if (!jobIds.Add(id))
                throw new ColonySaveException(at + ".id " + id + " is given twice");
            if (!Enum.TryParse<JobKind>(Text(o, "kind", at), out var kind) || !Enum.IsDefined(kind))
                throw new ColonySaveException(at + ".kind is not a kind of job");
            if (!Enum.TryParse<Step>(Text(o, "step", at), out var step) || !Enum.IsDefined(step))
                throw new ColonySaveException(at + ".step is not a step of a job");
            var claims = new List<ReservationId>();
            foreach (var c in o["claims"] as JsonArray ?? throw new ColonySaveException(at + ".claims is not a list"))
            {
                long claim = Number(c, at + ".claims");
                if (!claimsNow.Remove(claim))
                    throw new ColonySaveException(at + " holds claim " + claim + ", which does not exist or another job holds");
                claims.Add(new ReservationId(claim));
            }
            BuildingId? site = o["site"] is null ? null : new BuildingId(Id(o, "site", at));
            if (site is BuildingId s && !(kind == JobKind.Build ? projects : sites).Contains(s.Value))
                throw new ColonySaveException(at + ".site " + s.Value + " does not exist");
            if (kind == JobKind.Build && site == null)
                throw new ColonySaveException(at + " is a build without a project");
            string? recipe = o["recipe"] is null ? null : Text(o, "recipe", at);
            if (kind == JobKind.Craft && (site == null || recipe == null || !content.Recipes.ContainsKey(recipe)))
                throw new ColonySaveException(at + " is a craft without a workshop and a recipe it knows");
            ColonistId? worker = o["worker"] is null ? null : new ColonistId(Id(o, "worker", at));
            if ((worker == null) != (step == Step.Open))
                throw new ColonySaveException(at + " is " + step + (worker == null ? " with no worker" : " but has a worker"));
            if (worker is ColonistId w)
                jobWorkers[id] = w.Value;
            jobKinds[id] = kind;
            int amount = (int)Id(o, "amount", at), left = (int)Id(o, "left", at);
            string good = Text(o, "good", at);
            if (kind is JobKind.Haul or JobKind.Boil && (!content.Goods.ContainsKey(good) || amount < 1))
                throw new ColonySaveException(at + " hauls an unknown good or nothing");
            InventoryId? boiling = o["boiling"] is null ? null : Inv(o, "boiling", at);
            if ((kind == JobKind.Boil) != (boiling != null))
                throw new ColonySaveException(at + ": a boiling, and only a boiling, names the water it boils");
            colony.Work!.Put(new Job
            {
                Id = new TaskId(id), Kind = kind, Good = good, Amount = amount, From = Inv(o, "from", at), To = Inv(o, "to", at),
                Site = site, Recipe = recipe, Claims = claims, First = new OperationId(Id(o, "first", at)),
                Second = new OperationId(Id(o, "second", at)), Third = new OperationId(Id(o, "third", at)), Boiling = boiling,
                Worker = worker, Step = step, Left = left, Purpose = Text(o, "purpose", at),
            });
        }
        // What is on its way to a container (step 30c): with what it holds, liquids alone, no more litres than it holds.
        foreach (var container in stocks.Inventories.Where(i => i.Capacity != null))
        {
            var coming = colony.Work!.OnTheWay(container.Id);
            if (coming.Count == 0)
                continue;
            if (Overfilled(content, container, coming) is string why)
                throw new ColonySaveException("the jobs bring " + string.Join(", ", coming.Select(c => c.Value + " " + c.Key))
                    + " to " + container.Name + ": " + why);
        }
        // What is on its way to a stockpile tile (step 30a): with what it holds, one good, no liquid, no more than fits.
        foreach (var tile in stocks.Inventories.Where(i => i.Pile != null))
        {
            var coming = colony.Work!.OnTheWay(tile.Id);
            if (coming.Count == 0)
                continue;
            var goods = tile.Goods.Keys.Union(coming.Keys).ToList();
            string good = goods[0];
            // Compared with the room left, so no sum can grow past a whole number's limit and wrap round.
            if (goods.Count > 1 || content.Goods[good].Liquid
                || coming.GetValueOrDefault(good) > content.TileHolds(good) - tile.Count(good))
                throw new ColonySaveException("the jobs bring " + string.Join(", ", coming.Select(c => c.Value + " " + c.Key))
                    + " to a tile of " + tile.Pile!.Name + " holding " + (tile.Goods.Count == 0 ? "nothing" : string.Join(", ", tile.Goods.Select(g => g.Value + " " + g.Key)))
                    + ": more than it holds, or another good");
        }
        // Claims held by colonists eating or drinking are theirs, not a job's.
        var personalClaims = new HashSet<long>();
        foreach (var (node, i) in (work["workers"] as JsonArray ?? new JsonArray()).Select((n, i) => (n, i)))
        {
            if (node?["personal"] is not JsonObject po)
                continue;
            string at = "work.workers[" + i + "].personal";
            if (po["kind"]?.ToString() is "Eat" or "Drink" && po["claim"] is null)
                throw new ColonySaveException(at + ": eating and drinking hold a claim, sleeping none, washing one at a basin");
            if (po["claim"] is null)
                continue;
            long claim = Number(po["claim"], at + ".claim");
            if (!stocks.Reservations.Any(r => r.Id.Value == claim))
                throw new ColonySaveException(at + ".claim " + claim + " does not exist");
            personalClaims.Add(claim);
        }
        claimsNow.ExceptWith(personalClaims);
        if (claimsNow.Count > 0)
            throw new ColonySaveException("claim " + claimsNow.Min() + " belongs to no job"); 
        var workerIds = new HashSet<long>();
        // The party at a site (step 44c2b) are still the colony's: what is theirs at home (a bedroll) stays theirs.
        workerIds.UnionWith(colony.Visits.Values.SelectMany(v => v.Work!.Workers).Select(x => x.Id.Value));
        foreach (var (node, i) in (work["workers"] as JsonArray ?? throw new ColonySaveException("work.workers is not a list")).Select((n, i) => (n, i)))
        {
            string at = "work.workers[" + i + "]";
            var o = Item(node, at);
            long id = Id(o, "id", at);
            Given<ColonistId>(id, at + ".id");
            if (!workerIds.Add(id))
                throw new ColonySaveException(at + ".id " + id + " is given twice");
            var arms = Inv(o, "arms", at);
            if (stocks[arms].Holder != Holder.Carrier)
                throw new ColonySaveException(at + ".arms is not a carrier's inventory");
            bool Flag(string key) => o[key] is JsonValue fv && fv.TryGetValue(out bool f) ? f : throw new ColonySaveException(at + "." + key + " is not true or false");
            string schedule = Text(o, "schedule", at);
            if (colony.Work!.ScheduleOf(schedule) == null)
                throw new ColonySaveException(at + ".schedule \"" + schedule + "\" is not a schedule");
            string? collapsed = o["collapsed"] is null ? null : Text(o, "collapsed", at);
            if (collapsed != null && !content.Needs.ContainsKey(collapsed))
                throw new ColonySaveException(at + ".collapsed is not a need");
            var worker = new Worker(new ColonistId(id), Text(o, "name", at), Real(o, "x", at), Real(o, "y", at), arms)
            {
                Stopped = Flag("stopped"), Schedule = schedule, Asleep = Flag("asleep"), OnBedroll = Flag("on_bedroll"),
                Collapsed = collapsed, Lacking = o["lacking"] is null ? null : Text(o, "lacking", at),
            };
            // Command (step 29a): since a tick not after now; sent to a place, or standing. Not with a stop, and not
            // collapsed (nobody stays under command collapsed).
            if (o["command"] is JsonObject co)
            {
                long commandSince = Number(co["since"], at + ".command.since");
                if (commandSince > colony.Now.Tick)
                    throw new ColonySaveException(at + ".command.since is after now");
                if (worker.Stopped || worker.Collapsed != null)
                    throw new ColonySaveException(at + ".command: a colonist under command is neither stopped nor collapsed");
                worker.CommandSince = commandSince;
                if (co["to"] is JsonArray to)
                {
                    if (to.Count != 2 || to[0] is not JsonValue tx || !tx.TryGetValue(out double cx) || to[1] is not JsonValue ty || !ty.TryGetValue(out double cy)
                        || !double.IsFinite(cx) || !double.IsFinite(cy))
                        throw new ColonySaveException(at + ".command.to is not [x, y]");
                    worker.CommandTo = (cx, cy);
                }
                else if (co["to"] is not null)
                    throw new ColonySaveException(at + ".command.to is not [x, y] or null");
            }
            else if (o["command"] is not null)
                throw new ColonySaveException(at + ".command is not { since, to } or null");
            if (o["left_command"] is not null)
            {
                string left = Text(o, "left_command", at);
                if (left != content.Hunger.Name && left != content.Thirst.Name && left != content.Fatigue.Name)
                    throw new ColonySaveException(at + ".left_command is not hunger, thirst or fatigue");
                worker.LeftCommand = left;
            }
            double legs = Real(o, "legs", at);
            if (!(legs > 0 && legs <= 1))
                throw new ColonySaveException(at + ".legs is " + legs + ", which should be above 0 and at most 1");
            worker.Legs = legs;
            if (o["illness"] is JsonArray ill)
            {
                if (ill.Count != 3 || ill[0] is not JsonValue nv || !nv.TryGetValue(out string? illness) || illness != content.UpsetStomach.Name)
                    throw new ColonySaveException(at + ".illness is not [name, shows, ends] of an illness the content knows");
                long shows = Number(ill[1], at + ".illness"), ends = Number(ill[2], at + ".illness");
                if (ends <= shows)
                    throw new ColonySaveException(at + ".illness ends before it shows");
                worker.Illness = new Illness(illness, shows, ends);
            }
            else if (o["illness"] is not null)
                throw new ColonySaveException(at + ".illness is not [name, shows, ends]");
            double carry = Real(o, "carry", at);
            if (!(carry >= 0 && carry < 1))
                throw new ColonySaveException(at + ".carry is " + carry + ", which should be from 0 to below 1");
            worker.Carry = carry;
            // Skills (steps 23a, 23b): each one the content knows. One the content no longer has is refused; one the
            // content has added since starts at the usual proficiency, as for a colonist added by hand.
            if (o["skills"] is not JsonObject skills)
                throw new ColonySaveException(at + ".skills is not a table of skill and [proficiency, best, aptitude, practised, last practised]");
            foreach (var (skill, value) in skills)
            {
                if (!content.Skills.ContainsKey(skill))
                    throw new ColonySaveException(at + ".skills." + skill + " is not a skill the content knows");
                if (value is not JsonArray sa || sa.Count != 5
                    || !(sa[0] is JsonValue p0 && p0.TryGetValue(out double proficiency) && proficiency >= 0 && proficiency <= 100)
                    || !(sa[1] is JsonValue p1 && p1.TryGetValue(out double peak) && peak >= proficiency && peak <= 100)
                    || !(sa[2] is JsonValue p2 && p2.TryGetValue(out double aptitude) && aptitude > 0 && double.IsFinite(aptitude))
                    || !(sa[3] is JsonValue p3 && p3.TryGetValue(out long practised) && practised >= 0)
                    || !(sa[4] is JsonValue p4 && p4.TryGetValue(out long last) && last <= colony.Now.Tick))
                    throw new ColonySaveException(at + ".skills." + skill + " is not [proficiency (0 to 100), best reached (not below it, 100 at most), "
                                                  + "aptitude (above 0), seconds practised (0 or more), last practised (not after now)]");
                worker.Skills[skill] = new SkillState(proficiency, aptitude, last) { Peak = peak, Practised = practised };
            }
            foreach (string skill in content.Skills.Keys.Where(k => !worker.Skills.ContainsKey(k)))
                worker.Skills[skill] = new SkillState(content.StandardProficiency, 1, colony.Now.Tick);
            // Interests (step 23c): only of skills the content knows; a skill not listed is neither.
            if (o["interests"] is not JsonObject interests)
                throw new ColonySaveException(at + ".interests is not a table of skill and \"enjoys\" or \"dislikes\"");
            foreach (var (skill, value) in interests)
            {
                if (!content.Skills.ContainsKey(skill) && !content.Leisure.Interests.ContainsKey(skill))
                    throw new ColonySaveException(at + ".interests." + skill + " is not a skill or broad interest the content knows");
                worker.Interests[skill] = (value as JsonValue)?.TryGetValue(out string? word) == true ? word switch
                {
                    "enjoys" => Interest.Enjoys,
                    "dislikes" => Interest.Dislikes,
                    _ => throw new ColonySaveException(at + ".interests." + skill + " is \"" + word + "\", which should be \"enjoys\" or \"dislikes\""),
                } : throw new ColonySaveException(at + ".interests." + skill + " should be \"enjoys\" or \"dislikes\"");
            }
            // Free time (step 25a): needs from 0 to 100 for each the content has; an outing of an activity it knows; the
            // activities waiting; the last activity.
            var free = Item(o["free"], at + ".free");
            var freeNeeds = Item(free["needs"], at + ".free.needs");
            foreach (string need in content.Leisure.Needs.Keys)
                worker.FreeNeeds[need] = freeNeeds[need] is JsonValue fv && fv.TryGetValue(out double fl) && fl >= 0 && fl <= 100 ? fl
                    : throw new ColonySaveException(at + ".free.needs." + need + " is not a level from 0 to 100");
            bool Known(string? activity) => activity != null && content.Leisure.Activities.Any(a => a.Id == activity);
            bool KnownOrIdle(string? activity) => activity == BetweenJobsRules.IdleId || Known(activity);
            if (free["outing"] is JsonObject og)
            {
                string? activity = (og["activity"] as JsonValue)?.GetValue<string>();
                if (!KnownOrIdle(activity) || og["x"] is not JsonValue ox || !ox.TryGetValue(out double outX) || og["y"] is not JsonValue oy
                    || !oy.TryGetValue(out double outY) || og["stops_left"] is not JsonValue os || !os.TryGetValue(out int stopsLeft) || stopsLeft < 0)
                    throw new ColonySaveException(at + ".free.outing is not an outing: an activity the content knows, x, y and stops left");
                int? left = og["left"] is null ? null : og["left"] is JsonValue lv && lv.TryGetValue(out int l) && l > 0 ? l
                    : throw new ColonySaveException(at + ".free.outing.left is not a number of ticks above 0, or null");
                BuildingId? site = og["site"] is null ? null : og["site"] is JsonValue sv && sv.TryGetValue(out long sid) ? new BuildingId(sid)
                    : throw new ColonySaveException(at + ".free.outing.site is not a workshop's number, or null");
                long? talkId = og["talk"] is null ? null : og["talk"] is JsonValue tv2 && tv2.TryGetValue(out long tid) ? tid
                    : throw new ColonySaveException(at + ".free.outing.talk is not a talk's number, or null");
                bool between = og["between"] is JsonValue bv && bv.TryGetValue(out bool bb) ? bb
                    : throw new ColonySaveException(at + ".free.outing.between is not true or false");
                if (activity == BetweenJobsRules.IdleId && !between)
                    throw new ColonySaveException(at + ".free.outing is idling, which is only between jobs");
                worker.Outing = new Outing { Activity = activity!, X = outX, Y = outY, StopsLeft = stopsLeft, Left = left, Site = site, Talk = talkId, Between = between };
            }
            else if (free["outing"] is not null)
                throw new ColonySaveException(at + ".free.outing is not an outing, or null");
            foreach (var (activity, value) in Item(free["not_before"], at + ".free.not_before"))
                worker.NotBefore[Known(activity) ? activity : throw new ColonySaveException(at + ".free.not_before." + activity + " is not an activity the content knows")]
                    = value is JsonValue nv && nv.TryGetValue(out long until) ? until
                    : throw new ColonySaveException(at + ".free.not_before." + activity + " is not a tick");
            if (free["last"] is not null)
                worker.LastActivity = (free["last"] as JsonValue)?.TryGetValue(out string? last) == true && Known(last) ? last
                    : throw new ColonySaveException(at + ".free.last is not an activity the content knows, or null");
            worker.LookAgain = free["look_again"] is JsonValue la && la.TryGetValue(out long lookAgain) ? lookAgain
                : throw new ColonySaveException(at + ".free.look_again is not a tick");
            // Between jobs (step 25c).
            worker.BetweenSince = free["between_since"] is null ? null
                : free["between_since"] is JsonValue bs && bs.TryGetValue(out long since) && since <= colony.Now.Tick ? since
                : throw new ColonySaveException(at + ".free.between_since is not a tick up to now, or null");
            worker.WorkedAt = free["worked_at"] is null ? null
                : free["worked_at"] is JsonArray wa && wa.Count == 2 && wa[0] is JsonValue wax && wax.TryGetValue(out double ax)
                  && wa[1] is JsonValue way && way.TryGetValue(out double ay) ? (ax, ay)
                : throw new ColonySaveException(at + ".free.worked_at is not [x, y], or null");
            long dueTick = 0;
            if (o["think"] is not JsonArray think || think.Count != 4
                || !(think[0] is JsonValue t0 && t0.TryGetValue(out int every) && every >= 1)
                || !(think[1] is JsonValue t1 && t1.TryGetValue(out long next) && next > colony.Now.Tick)
                || !(think[2] is JsonValue t2 && t2.TryGetValue(out long thought) && thought <= colony.Now.Tick)
                || !(think[3] is null || think[3] is JsonValue t3 && t3.TryGetValue(out dueTick) && dueTick > colony.Now.Tick))
                throw new ColonySaveException(at + ".think is not [every (1 or more ticks), next think (after now), last processed (not after now), "
                                              + "action deadline (after now, or null)]");
            (worker.ThinkEvery, worker.NextThink, worker.Thought) = (every, next, thought);
            worker.ActionDue = think[3] is null ? null : dueTick;
            if (o["heading"] is JsonArray heading)
            {
                if (heading.Count != 3 || !(heading[0] is JsonValue h0 && h0.TryGetValue(out double hx) && double.IsFinite(hx))
                    || !(heading[1] is JsonValue h1 && h1.TryGetValue(out double hy) && double.IsFinite(hy))
                    || !(heading[2] is JsonValue h2 && h2.TryGetValue(out bool hnear)))
                    throw new ColonySaveException(at + ".heading is not [x, y, near]");
                worker.Heading = (hx, hy, hnear);
            }
            else if (o["heading"] is not null)
                throw new ColonySaveException(at + ".heading is not [x, y, near]");
            var kinds = colony.Work!.Kinds.ToHashSet();
            foreach (var k in o["forbidden"] as JsonArray ?? throw new ColonySaveException(at + ".forbidden is not a list"))
            {
                string kind = k is JsonValue kv && kv.TryGetValue(out string? s) ? s : throw new ColonySaveException(at + ".forbidden holds something that is not text");
                if (!kinds.Contains(kind))
                    throw new ColonySaveException(at + ".forbidden names \"" + kind + "\", which is no kind of work");
                worker.Forbidden.Add(kind);
            }
            var needs = Item(o["needs"], at + ".needs");
            foreach (string need in content.Needs.Keys)
            {
                if (needs[need] is not JsonArray pair || pair.Count != 2
                    || !(pair[0] is JsonValue lv && lv.TryGetValue(out double level) && level >= 0 && level <= 100)
                    || !(pair[1] is JsonValue mv && mv.TryGetValue(out int minutes) && minutes >= 0))
                    throw new ColonySaveException(at + ".needs." + need + " is not a level (0 to 100) and minutes at the limit");
                worker.Needs[need].Level = level;
                worker.Needs[need].MinutesAtLimit = minutes;
            }
            if (o["personal"] is JsonObject po)
            {
                string pat = at + ".personal";
                if (!Enum.TryParse<PersonalKind>(Text(po, "kind", pat), out var pk) || !Enum.IsDefined(pk))
                    throw new ColonySaveException(pat + ".kind is not eating, drinking, sleeping or washing");
                ReservationId? claim = po["claim"] is null ? null : new ReservationId(Id(po, "claim", pat));
                if (claim is ReservationId rc && !stocks.Reservations.Any(r => r.Id == rc))
                    throw new ColonySaveException(pat + ".claim " + rc.Value + " does not exist");
                if (pk is PersonalKind.Eat or PersonalKind.Drink && claim == null || pk == PersonalKind.Sleep && claim != null)
                    throw new ColonySaveException(pat + ": eating and drinking hold a claim, sleeping none, washing one at a basin");
                int? left = po["left"] is null ? null : (int)Id(po, "left", pat);
                worker.Personal = new Personal
                {
                    Kind = pk, X = Real(po, "x", pat), Y = Real(po, "y", pat), Claim = claim,
                    Operation = new OperationId(Id(po, "operation", pat)), Bedroll = po["bedroll"] is JsonValue bv && bv.TryGetValue(out bool bb) && bb,
                    Left = left,
                };
            }
            if (o["job"] is not null)
            {
                long job = Id(o, "job", at);
                if (jobWorkers.GetValueOrDefault(job) != id)
                    throw new ColonySaveException(at + " is doing job " + job + ", which is not theirs");
                worker.Job = new TaskId(job);
            }
            // Directed work (step 29b): only with a job of a kind that can be given (building or a workshop's work), and
            // not while stopped (a stopped colonist can't be sent).
            worker.Directed = Flag("directed");
            if (worker.Directed && (worker.Job is not TaskId given || worker.Stopped || !Work.Directable(jobKinds[given.Value])))
                throw new ColonySaveException(at + ".directed: a colonist sent to a job has one they can be sent to, and is not stopped");
            // An expedition (step 44b1): its number (checked against the expeditions below), and whether they are away
            // with it, off the map, out of the colony's work: then they are doing nothing at all.
            worker.Expedition = o["expedition"] is null ? null : new CaravanId(Id(o, "expedition", at));
            if (Flag("away"))
            {
                if (worker.Expedition == null || worker.Job != null || worker.Personal != null || worker.Heading != null
                    || worker.Outing != null || worker.CommandSince != null)
                    throw new ColonySaveException(at + ".away: a colonist away is with an expedition, and doing nothing here");
                colony.Work!.PutAway(worker);
            }
            else
                colony.Work!.Put(worker);
        }
        // Squads (step 29c), after the colonists: a number from 1 given once, a name as the game allows it (not empty,
        // not too long, not another squad's in any case), and members who are colonists, each in one squad at most.
        var inSquad = new HashSet<long>();
        foreach (var (node, i) in (work["squads"] as JsonArray ?? throw new ColonySaveException("work.squads is not a list")).Select((n, i) => (n, i)))
        {
            string at = "work.squads[" + i + "]";
            var o = Item(node, at);
            long number = Id(o, "number", at);
            if (number < 1 || number > int.MaxValue || colony.Work!.SquadOf((int)number) != null)
                throw new ColonySaveException(at + ".number " + number + " is too big or given twice");
            string name = Text(o, "name", at);
            try
            {
                if (colony.Work.CheckSquadName(name, null) != name)
                    throw new ArgumentException("spaces round it");
            }
            catch (ArgumentException e)
            {
                throw new ColonySaveException(at + ".name \"" + name + "\": " + e.Message);
            }
            var squad = new Squad((int)number, name);
            foreach (var (m, k) in (o["members"] as JsonArray ?? throw new ColonySaveException(at + ".members is not a list")).Select((m, k) => (m, k)))
            {
                long member = m is JsonValue mv && mv.TryGetValue(out long v) ? v : throw new ColonySaveException(at + ".members[" + k + "] is not a number");
                if (!workerIds.Contains(member) || !inSquad.Add(member))
                    throw new ColonySaveException(at + ".members[" + k + "] " + member + " is no colonist, or already in a squad");
                squad.members.Add(member);
            }
            colony.Work.PutSquad(squad);
        }
        var bedIds = new HashSet<long>();
        foreach (var (node, i) in (work["bedrolls"] as JsonArray ?? throw new ColonySaveException("work.bedrolls is not a list")).Select((n, i) => (n, i)))
        {
            string at = "work.bedrolls[" + i + "]";
            var o = Item(node, at);
            long id = Id(o, "id", at);
            Given<BuildingId>(id, at + ".id");
            if (sites.Contains(id) || projects.Contains(id) || !bedIds.Add(id))
                throw new ColonySaveException(at + ".id " + id + " is given twice");
            ColonistId? owner = o["owner"] is null ? null : new ColonistId(Id(o, "owner", at));
            if (owner is ColonistId ow && !workerIds.Contains(ow.Value))
                throw new ColonySaveException(at + ".owner " + ow.Value + " is no colonist");
            colony.Work!.Put(new Bedroll(new BuildingId(id), Real(o, "x", at), Real(o, "y", at), owner));
        }
        // Gathering places (step 25d).
        var gatheringIds = new HashSet<long>();
        foreach (var (node, i) in (work["gatherings"] as JsonArray ?? throw new ColonySaveException("work.gatherings is not a list")).Select((n, i) => (n, i)))
        {
            string at = "work.gatherings[" + i + "]";
            var o = Item(node, at);
            long id = Id(o, "id", at);
            Given<BuildingId>(id, at + ".id");
            if (sites.Contains(id) || projects.Contains(id) || bedIds.Contains(id) || !gatheringIds.Add(id))
                throw new ColonySaveException(at + ".id " + id + " is given twice");
            string name = o["name"] is JsonValue nv && nv.TryGetValue(out string? n) && !string.IsNullOrWhiteSpace(n) ? n
                : throw new ColonySaveException(at + ".name is not a name");
            if (o["area"] is not JsonArray area || area.Count != 4)
                throw new ColonySaveException(at + ".area is not [x, y, width, height]");
            long[] v = area.Select((a, k) => Number(a, at + ".area[" + k + "]")).ToArray();
            if (v[2] < 1 || v[3] < 1 || v.Any(a => a < 0 || a > int.MaxValue))
                throw new ColonySaveException(at + ".area is not a block of tiles");
            colony.Work!.Put(new Gathering(new BuildingId(id), name, new Area((int)v[0], (int)v[1], (int)v[2], (int)v[3])));
        }
        // Meeting places and expeditions (step 44b1).
        var meetingIds = new HashSet<long>();
        foreach (var (node, i) in (work["meeting_places"] as JsonArray ?? throw new ColonySaveException("work.meeting_places is not a list")).Select((n, i) => (n, i)))
        {
            string at = "work.meeting_places[" + i + "]";
            var o = Item(node, at);
            long id = Id(o, "id", at);
            Given<BuildingId>(id, at + ".id");
            if (sites.Contains(id) || projects.Contains(id) || bedIds.Contains(id) || gatheringIds.Contains(id) || !meetingIds.Add(id))
                throw new ColonySaveException(at + ".id " + id + " is given twice");
            string name = o["name"] is JsonValue nv && nv.TryGetValue(out string? n) && !string.IsNullOrWhiteSpace(n) ? n
                : throw new ColonySaveException(at + ".name is not a name");
            if (o["area"] is not JsonArray area || area.Count != 4)
                throw new ColonySaveException(at + ".area is not [x, y, width, height]");
            long[] v = area.Select((a, k) => Number(a, at + ".area[" + k + "]")).ToArray();
            if (v[2] < 1 || v[3] < 1 || v.Any(a => a < 0 || a > int.MaxValue))
                throw new ColonySaveException(at + ".area is not a block of tiles");
            colony.Work!.Put(new MeetingPlace(new BuildingId(id), name, new Area((int)v[0], (int)v[1], (int)v[2], (int)v[3])));
        }
        // The expeditions (step 44b1): each with members who are colonists of it (and of no other), named once; a
        // destination on the world; supplies of goods the content knows; a meeting place; its packs, an expedition's
        // inventory; a stage; one of the four edges and a tile on the ground; when planned and when it left (only once
        // away). Its members are away exactly when it is; and every expedition's inventory is one of theirs.
        {
            var seen = new HashSet<long>();
            var going = new HashSet<long>();
            var packs = new HashSet<long>();
            var expWork = colony.Work!;
            var all = expWork.Workers.Concat(expWork.Away).ToDictionary(x => x.Id.Value);
            foreach (var (node, i) in (work["expeditions"] as JsonArray ?? throw new ColonySaveException("work.expeditions is not a list")).Select((n, i) => (n, i)))
            {
                string at = "work.expeditions[" + i + "]";
                var o = Item(node, at);
                long id = Id(o, "id", at);
                Given<CaravanId>(id, at + ".id");
                if (!seen.Add(id))
                    throw new ColonySaveException(at + ".id " + id + " is given twice");
                string name = o["name"] is JsonValue nv && nv.TryGetValue(out string? n) && !string.IsNullOrWhiteSpace(n) ? n
                    : throw new ColonySaveException(at + ".name is not a name");
                var members = new List<ColonistId>();
                foreach (var m in o["members"] as JsonArray ?? throw new ColonySaveException(at + ".members is not a list"))
                {
                    long member = Number(m, at + ".members");
                    // At home or away, a member is with the expedition; at its site (step 44c2b) they are one of the visit's.
                    bool atSite = colony.VisitOf(new CaravanId(id)) is Colony v && v.Work!.Workers.Any(x => x.Id.Value == member);
                    if ((all.TryGetValue(member, out var who) ? who.Expedition?.Value != id || atSite : !atSite) || !going.Add(member))
                        throw new ColonySaveException(at + ".members: " + member + " is no colonist of this expedition, or named twice");
                    members.Add(new ColonistId(member));
                }
                if (members.Count == 0)
                    throw new ColonySaveException(at + ".members is empty");
                (int, int) Pair(string key)
                {
                    if (o[key] is not JsonArray p || p.Count != 2)
                        throw new ColonySaveException(at + "." + key + " is not [x, y]");
                    long px = Number(p[0], at + "." + key), py = Number(p[1], at + "." + key);
                    if (px < 0 || py < 0 || px > int.MaxValue || py > int.MaxValue)
                        throw new ColonySaveException(at + "." + key + " is not [x, y]");
                    return ((int)px, (int)py);
                }
                var destination = Pair("destination");
                if (colony.WorldSize > 0 && (destination.Item1 >= colony.WorldSize || destination.Item2 >= colony.WorldSize))
                    throw new ColonySaveException(at + ".destination is off the world");
                var supplies = new SortedDictionary<string, int>(StringComparer.Ordinal);
                foreach (var (good, units) in o["supplies"] as JsonObject ?? throw new ColonySaveException(at + ".supplies is not a table of good and units"))
                {
                    if (!content.Goods.ContainsKey(good))
                        throw new ColonySaveException(at + ".supplies." + good + " is not a good the content knows");
                    long u = Number(units, at + ".supplies." + good);
                    if (u < 1 || u > int.MaxValue)
                        throw new ColonySaveException(at + ".supplies." + good + " is not a whole number above 0");
                    supplies[good] = (int)u;
                }
                long margin = Number(o["margin"], at + ".margin");
                if (margin < 0 || margin > int.MaxValue)
                    throw new ColonySaveException(at + ".margin is not a whole number of days");
                bool daylight = o["daylight"] is JsonValue dv && dv.TryGetValue(out bool d) ? d : throw new ColonySaveException(at + ".daylight is not true or false");
                long meeting = Number(o["meeting_place"], at + ".meeting_place");
                if (!meetingIds.Contains(meeting))
                    throw new ColonySaveException(at + ".meeting_place " + meeting + " is not a meeting place");
                long pack = Number(o["pack"], at + ".pack");
                if (!colony.Stocks.Inventories.Any(inv => inv.Id.Value == pack && inv.Holder == Holder.Expedition) || !packs.Add(pack))
                    throw new ColonySaveException(at + ".pack " + pack + " is not an expedition's inventory of its own");
                if (!Enum.TryParse<ExpeditionStage>(o["stage"]?.ToString(), out var stage) || !Enum.IsDefined(stage))
                    throw new ColonySaveException(at + ".stage is not Packing, Gathering, Leaving, Away or Back");
                string edge = o["edge"]?.ToString() is "north" or "east" or "south" or "west" ? o["edge"]!.ToString()
                    : throw new ColonySaveException(at + ".edge is not north, east, south or west");
                var tile = Pair("edge_tile");
                if (colony.Ground is Ground g && !g.Inside(tile.Item1, tile.Item2))
                    throw new ColonySaveException(at + ".edge_tile is off the ground");
                long planned = Number(o["planned"], at + ".planned");
                long? left = o["left"] is null ? null : Number(o["left"], at + ".left");
                if (planned > colony.Now.Tick || left > colony.Now.Tick || left < planned
                    || stage is ExpeditionStage.Away or ExpeditionStage.There or ExpeditionStage.Homeward && left == null
                    || left != null && stage is not (ExpeditionStage.Away or ExpeditionStage.There or ExpeditionStage.Homeward or ExpeditionStage.Back))
                    throw new ColonySaveException(at + ": planned and left are not after now, in order, and left only once it has gone (away, or back)");
                // Its members are away exactly when it is, except at its site (step 44c2b): then they are all there.
                bool visiting = colony.VisitOf(new CaravanId(id)) != null;
                // Walking off its site (step 54): it has a visit, and is on its way on (away) or home.
                long? walkingOut = o["walking_out"] is null ? null : Number(o["walking_out"], at + ".walking_out");
                if (visiting && stage != ExpeditionStage.There && walkingOut == null
                    || walkingOut != null && (!visiting || walkingOut > colony.Now.Tick || stage is not (ExpeditionStage.Away or ExpeditionStage.Homeward or ExpeditionStage.There)))
                    throw new ColonySaveException(at + " has a visit but is neither there nor walking off it, or walks off a site it is not on");
                bool campThere = o["camp"] is JsonValue cpv && cpv.TryGetValue(out bool cp) ? cp : throw new ColonySaveException(at + ".camp is not true or false");
                foreach (var m in members)
                    if (expWork.Away.Any(x => x.Id == m) != (stage is ExpeditionStage.Away or ExpeditionStage.There or ExpeditionStage.Homeward && !visiting))
                        throw new ColonySaveException(at + ": its members are away exactly when it is");
                // Its way (step 44b2): cells on the world, one step apart; the cell reached on it; the kilometres on.
                var way = new List<(int X, int Y)>();
                foreach (var (c, k) in (o["way"] as JsonArray ?? throw new ColonySaveException(at + ".way is not a list")).Select((c, k) => (c, k)))
                {
                    if (c is not JsonArray cell || cell.Count != 2)
                        throw new ColonySaveException(at + ".way[" + k + "] is not [x, y]");
                    long wx = Number(cell[0], at + ".way"), wy = Number(cell[1], at + ".way");
                    if (wx < 0 || wy < 0 || colony.WorldSize > 0 && (wx >= colony.WorldSize || wy >= colony.WorldSize)
                        || way.Count > 0 && (Math.Abs(wx - way[^1].X) > 1 || Math.Abs(wy - way[^1].Y) > 1 || (wx, wy) == way[^1]))
                        throw new ColonySaveException(at + ".way[" + k + "] is off the world, or not a step on from the cell before");
                    way.Add(((int)wx, (int)wy));
                }
                long wayAt = Number(o["at"], at + ".at");
                if (way.Count > 0 ? wayAt < 0 || wayAt >= way.Count : wayAt != 0)
                    throw new ColonySaveException(at + ".at is not a cell of its way");
                double along = Real(o, "along", at);
                if (!(along >= 0) || !double.IsFinite(along))
                    throw new ColonySaveException(at + ".along is not 0 or more kilometres");
                long plannedDays = Number(o["planned_days"], at + ".planned_days");
                if (plannedDays < 0 || plannedDays > int.MaxValue)
                    throw new ColonySaveException(at + ".planned_days is not a whole number of days");
                bool camping = o["camping"] is JsonValue cmv && cmv.TryGetValue(out bool cm) ? cm : throw new ColonySaveException(at + ".camping is not true or false");
                var threatsSeen = new SortedSet<int>();
                foreach (var seenNode in o["threats_seen"] as JsonArray ?? throw new ColonySaveException(at + ".threats_seen is not a list"))
                {
                    long seenThreat = Number(seenNode, at + ".threats_seen");
                    if (seenThreat < 0 || seenThreat > int.MaxValue || !threatsSeen.Add((int)seenThreat))
                        throw new ColonySaveException(at + ".threats_seen holds " + seenThreat + " twice, or no threat's number");
                }
                var made = new Expedition
                {
                    Id = new CaravanId(id), Name = name, Members = members, Destination = destination, Supplies = supplies,
                    MarginDays = (int)margin, DaylightOnly = daylight, MeetingPlace = new BuildingId(meeting), Pack = new InventoryId(pack),
                    Stage = stage, Edge = edge, EdgeTile = tile, Planned = planned, Left = left,
                    Way = way, At = (int)wayAt, Along = along, Camping = camping, PlannedDays = (int)plannedDays,
                    Camp = campThere, WalkingOut = walkingOut,
                };
                made.ThreatsSeen.UnionWith(threatsSeen);
                expWork.Put(made);
            }
            foreach (var x in all.Values.Where(x => x.Expedition is CaravanId e && !seen.Contains(e.Value)))
                throw new ColonySaveException(x.Name + " is with expedition " + x.Expedition!.Value.Value + ", which is not under way");
            foreach (var (visitOf, site) in colony.Visits)
                if (!seen.Contains(visitOf) || site.Work!.Workers.Count(x => going.Contains(x.Id.Value)) != site.Work.Workers.Count)
                    throw new ColonySaveException("the visit of expedition " + visitOf + " is not of an expedition under way, or holds others than its party");
            foreach (var inv in colony.Stocks.Inventories.Where(inv => inv.Holder == Holder.Expedition && !packs.Contains(inv.Id.Value)))
                throw new ColonySaveException(inv.Name + " is an expedition's inventory, of no expedition");
        }
        foreach (var node in work["springs"] as JsonArray ?? throw new ColonySaveException("work.springs is not a list"))
        {
            if (node is not JsonArray entry || entry.Count != 7)
                throw new ColonySaveException("work.springs holds something that is not [store, kind, litres, frozen, fouled until, sign, sign seen]");
            long id = Number(entry[0], "work.springs"), litres = Number(entry[2], "work.springs");
            if (!held.Contains(id) || stocks[new InventoryId(id)].Holder != Holder.Store || !stocks[new InventoryId(id)].SourceOnly)
                throw new ColonySaveException("work.springs names " + id + ", which is not a store of water that only gives");
            if (!Enum.TryParse<WaterKind>(entry[1]?.ToString(), out var kind) || !Enum.IsDefined(kind))
                throw new ColonySaveException("work.springs gives " + id + " the kind \"" + entry[1] + "\", which is no kind of water");
            if (litres < 0 || litres > int.MaxValue)
                throw new ColonySaveException("work.springs gives " + id + " " + litres + " litres a day, which cannot be");
            if (entry[3] is not JsonValue fv || !fv.TryGetValue(out bool frozen))
                throw new ColonySaveException("work.springs gives " + id + " a frost that is not true or false");
            long? fouledUntil = entry[4] is null ? null : Number(entry[4], "work.springs");
            string? sign = entry[5] is null ? null : entry[5] is JsonValue sv && sv.TryGetValue(out string? s) ? s
                : throw new ColonySaveException("work.springs gives " + id + " a sign that is not text");
            if (entry[6] is not JsonValue ssv || !ssv.TryGetValue(out bool seen))
                throw new ColonySaveException("work.springs gives " + id + " a sign seen that is not true or false");
            if (sign != null && fouledUntil == null)
                throw new ColonySaveException("work.springs gives " + id + " a sign but no fouling");
            colony.Work!.PutSpring(new InventoryId(id), new WaterSource
            {
                Kind = kind, Litres = (int)litres, Frozen = frozen, FouledUntil = fouledUntil, Sign = sign, SignSeen = seen,
            });
        }
        foreach (var node in work["news"] as JsonArray ?? throw new ColonySaveException("work.news is not a list"))
        {
            if (node is not JsonArray item || item.Count != 2 || item[1] is not JsonValue tv || !tv.TryGetValue(out string? told))
                throw new ColonySaveException("work.news holds something that is not [tick, text]");
            colony.Work!.PutNews(new News(Number(item[0], "work.news"), told));
        }
        // The expeditions' journal (step 44b3): [tick, expedition, text, number (step 49, or null)], in order, none
        // after now.
        long lastEntry = 0;
        foreach (var node in work["journal"] as JsonArray ?? throw new ColonySaveException("work.journal is not a list"))
        {
            if (node is not JsonArray item || item.Count != 4 || item[1] is not JsonValue ev || !ev.TryGetValue(out string? who)
                || item[2] is not JsonValue xv || !xv.TryGetValue(out string? what))
                throw new ColonySaveException("work.journal holds something that is not [tick, expedition, text, number]");
            long tick = Number(item[0], "work.journal");
            if (tick < lastEntry || tick > colony.Now.Tick)
                throw new ColonySaveException("work.journal is not in order, or has an entry after now");
            CaravanId? of = null;
            if (item[3] is not null)
            {
                long number = Number(item[3], "work.journal");
                Given<CaravanId>(number, "work.journal");
                of = new CaravanId(number);
            }
            lastEntry = tick;
            colony.Work!.PutJournal(new JournalEntry(tick, who, what, of));
        }
        // Talk (step 25b).
        var talk = Item(work["talk"], "work.talk");
        List<ColonistId> Ids(JsonNode? node, string key) => (node as JsonArray ?? throw new ColonySaveException(key + " is not a list of colonists"))
            .Select(n => new ColonistId(Number(n, key))).ToList();
        var under = new List<Talk>();
        foreach (var node in talk["under_way"] as JsonArray ?? throw new ColonySaveException("work.talk.under_way is not a list"))
        {
            var t = Item(node, "work.talk.under_way");
            var made = new Talk
            {
                Id = Number(t["id"], "work.talk.under_way.id"),
                X = t["x"] is JsonValue xv && xv.TryGetValue(out double tx) ? tx : throw new ColonySaveException("work.talk.under_way.x is not a number"),
                Y = t["y"] is JsonValue yv && yv.TryGetValue(out double ty) ? ty : throw new ColonySaveException("work.talk.under_way.y is not a number"),
                Began = t["began"] is null ? null : Number(t["began"], "work.talk.under_way.began"),
                Topic = t["topic"] is null ? null : (t["topic"] as JsonValue)?.TryGetValue(out string? topic) == true ? topic
                    : throw new ColonySaveException("work.talk.under_way.topic is not words, or null"),
            };
            made.With.AddRange(Ids(t["with"], "work.talk.under_way.with"));
            made.Took.AddRange(Ids(t["took"], "work.talk.under_way.took"));
            under.Add(made);
        }
        var kept = new List<TalkRecord>();
        foreach (var node in talk["kept"] as JsonArray ?? throw new ColonySaveException("work.talk.kept is not a list"))
        {
            if (node is not JsonArray r || r.Count != 4 || r[3] is not JsonValue rv || !rv.TryGetValue(out string? about))
                throw new ColonySaveException("work.talk.kept holds something that is not [began, ended, [who], topic]");
            kept.Add(new TalkRecord(Number(r[0], "work.talk.kept"), Number(r[1], "work.talk.kept"), Ids(r[2], "work.talk.kept"), about));
        }
        var happened = new List<Happening>();
        foreach (var node in talk["happened"] as JsonArray ?? throw new ColonySaveException("work.talk.happened is not a list"))
        {
            if (node is not JsonArray h || h.Count != 3 || h[1] is not JsonValue kv || !kv.TryGetValue(out string? kind)
                || h[2] is not JsonValue wv || !wv.TryGetValue(out string? words))
                throw new ColonySaveException("work.talk.happened holds something that is not [tick, kind, words]");
            happened.Add(new Happening(Number(h[0], "work.talk.happened"), kind, words));
        }
        colony.Work!.PutTalks(Number(talk["next"], "work.talk.next"), under, kept, happened);
        colony.Work!.Cold = work["cold"] is JsonValue cv && cv.TryGetValue(out bool cold)
            ? cold : throw new ColonySaveException("work.cold is not true or false");
        colony.Work!.Reconsider = work["reconsider"] is JsonValue rv2 && rv2.TryGetValue(out bool reconsider)
            ? reconsider : throw new ColonySaveException("work.reconsider is not true or false");
        foreach (var (job, worker) in jobWorkers)
            if (colony.Work!.Worker(new ColonistId(worker)).Job != new TaskId(job))
                throw new ColonySaveException("work.jobs: job " + job + " names worker " + worker + ", who is not doing it");
    }

    /// <summary>The letters a save's rows use: the first surface (or obstacle kind) in its list is 'a', the next 'b',
    /// and so on; '.' is no obstacle.</summary>
    const string Letters = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ";

    /// <summary>
    /// The ground as JSON. Its surfaces and its obstacles are rows of letters, one row a line of tiles, top first:
    ///
    ///     "surfaces": [["grass", "Grass", 0.8], ["rough", "Rough ground", 0.55]],
    ///     "rows": ["aab", ...],                 // a, a: grass; b: rough ground
    ///     "obstacle_kinds": ["rock", "tree"],
    ///     "obstacle_rows": ["..b", ...],        // a tree on the third tile
    ///
    /// The finished pieces are few, so they stay a list of [piece, x, y].
    /// </summary>
    static JsonObject WriteGround(Ground g)
    {
        var surfaces = new SortedDictionary<string, Surface>(StringComparer.Ordinal) { [g.Surface.Id] = g.Surface };
        var kinds = new SortedSet<string>(StringComparer.Ordinal);
        for (int y = 0; y < g.Height; y++)
            for (int x = 0; x < g.Width; x++)
            {
                surfaces.TryAdd(g.SurfaceAt(x, y).Id, g.SurfaceAt(x, y));
                if (g.ObstacleAt(x, y) is string kind)
                    kinds.Add(kind);
            }
        if (surfaces.Count > Letters.Length || kinds.Count > Letters.Length)
            throw new InvalidOperationException("a ground of more than " + Letters.Length + " surfaces or kinds of obstacle cannot be saved");
        var surfaceLetter = surfaces.Keys.Select((id, i) => (id, Letters[i])).ToDictionary(p => p.id, p => p.Item2);
        var kindLetter = kinds.Select((k, i) => (k, Letters[i])).ToDictionary(p => p.k, p => p.Item2);
        var rows = new JsonArray();
        var obstacleRows = new JsonArray();
        var line = new System.Text.StringBuilder();
        for (int y = 0; y < g.Height; y++)
        {
            line.Clear();
            for (int x = 0; x < g.Width; x++)
                line.Append(surfaceLetter[g.SurfaceAt(x, y).Id]);
            rows.Add((JsonNode?)JsonValue.Create(line.ToString()));
            line.Clear();
            for (int x = 0; x < g.Width; x++)
                line.Append(g.ObstacleAt(x, y) is string kind ? kindLetter[kind] : '.');
            obstacleRows.Add((JsonNode?)JsonValue.Create(line.ToString()));
        }
        return new JsonObject
        {
            ["width"] = g.Width, ["height"] = g.Height,
            ["surfaces"] = new JsonArray(surfaces.Values.Select(s => (JsonNode?)new JsonArray(s.Id, s.Name, s.Speed)).ToArray()),
            ["surface"] = g.Surface.Id,
            ["rows"] = rows,
            ["obstacle_kinds"] = new JsonArray(kinds.Select(k => (JsonNode?)k).ToArray()),
            ["obstacle_rows"] = obstacleRows,
            ["pieces"] = new JsonArray(g.Pieces.Select(p => (JsonNode?)new JsonArray(p.Piece, p.X, p.Y)).ToArray()),
        };
    }

    /// <summary>The ground a save holds (or null: none), checked: every tile on it, no two things on one tile, and
    /// every piece one the content knows.</summary>
    static Ground? ReadGround(JsonObject save, Content? content)
    {
        if (!save.ContainsKey("ground"))
            throw new ColonySaveException("its \"ground\" is missing");
        if (save["ground"] is null)
            return null;
        if (save["ground"] is not JsonObject g)
            throw new ColonySaveException("its \"ground\" is not a table");
        long width = Number(g["width"], "ground.width"), height = Number(g["height"], "ground.height");
        if (width < 1 || height < 1 || width * height > 100_000_000)
            throw new ColonySaveException("its ground is " + width + " by " + height + " tiles, which cannot be");
        // Its surfaces: every one named once, with its speed; the ground's own, and the tiles of others.
        var surfaces = new Dictionary<string, Surface>(StringComparer.Ordinal);
        foreach (var (node, i) in (g["surfaces"] as JsonArray ?? throw new ColonySaveException("ground.surfaces is not a list")).Select((n, i) => (n, i)))
        {
            string at = "ground.surfaces[" + i + "]";
            if (node is not JsonArray e || e.Count != 3 || !(e[0] is JsonValue v0 && v0.TryGetValue(out string? sid))
                || !(e[1] is JsonValue v1 && v1.TryGetValue(out string? sname)) || !(e[2] is JsonValue v2 && v2.TryGetValue(out double speed)))
                throw new ColonySaveException(at + " is not [id, name, speed]");
            if (!(speed >= 0 && speed <= 1) || !surfaces.TryAdd(sid, new Surface(sid, sname, speed)))
                throw new ColonySaveException(at + " has a speed that cannot be, or is named twice");
        }
        string own = g["surface"] is JsonValue ov && ov.TryGetValue(out string? os) ? os : throw new ColonySaveException("ground.surface is not text");
        if (!surfaces.TryGetValue(own, out var ownSurface) || !ownSurface.CanWalk)
            throw new ColonySaveException("ground.surface \"" + own + "\" is not in ground.surfaces, or cannot be walked on");
        if (surfaces.Count > Letters.Length)
            throw new ColonySaveException("ground.surfaces has more than " + Letters.Length + " surfaces");
        var ground = new Ground((int)width, (int)height, ownSurface);
        // The order the surfaces are listed in gives their letters ('a' the first).
        var bySurfaceLetter = ((JsonArray)g["surfaces"]!).Select((n, i) => (surfaces[(string)n![0]!], Letters[i])).ToDictionary(p => p.Item2, p => p.Item1);
        var kinds = new List<string>();
        foreach (var (node, i) in (g["obstacle_kinds"] as JsonArray ?? throw new ColonySaveException("ground.obstacle_kinds is not a list")).Select((n, i) => (n, i)))
        {
            if (node is not JsonValue v || !v.TryGetValue(out string? kind) || kinds.Contains(kind) || kinds.Count == Letters.Length)
                throw new ColonySaveException("ground.obstacle_kinds[" + i + "] is not text, or is named twice");
            kinds.Add(kind);
        }
        // Each row: as many letters as the ground is wide, each one a letter its list gives.
        IEnumerable<(int X, int Y, char Letter)> Rows(string key)
        {
            if (g[key] is not JsonArray rows || rows.Count != height)
                throw new ColonySaveException("ground." + key + " should be " + height + " rows");
            for (int y = 0; y < height; y++)
            {
                if (rows[y] is not JsonValue rv || !rv.TryGetValue(out string? row) || row.Length != width)
                    throw new ColonySaveException("ground." + key + "[" + y + "] should be " + width + " letters");
                for (int x = 0; x < width; x++)
                    yield return (x, y, row[x]);
            }
        }
        foreach (var (x, y, letter) in Rows("rows").ToList())
        {
            if (!bySurfaceLetter.TryGetValue(letter, out var surface))
                throw new ColonySaveException("ground.rows[" + y + "] has '" + letter + "', which is not the letter of a surface in ground.surfaces");
            if (surface.Id != own)
                ground.SetSurface(x, y, surface);
        }
        foreach (var (x, y, letter) in Rows("obstacle_rows").ToList())
        {
            if (letter == '.')
                continue;
            int k = Letters.IndexOf(letter);
            if (k < 0 || k >= kinds.Count)
                throw new ColonySaveException("ground.obstacle_rows[" + y + "] has '" + letter + "', which is not the letter of a kind in ground.obstacle_kinds");
            ground.AddObstacle(kinds[k], x, y);
        }
        var used = new HashSet<(long, long)>();
        foreach (var (node, i) in (g["pieces"] as JsonArray ?? throw new ColonySaveException("ground.pieces is not a list")).Select((n, i) => (n, i)))
        {
            string at = "ground.pieces[" + i + "]";
            if (node is not JsonArray e || e.Count != 3 || !(e[0] is JsonValue v && v.TryGetValue(out string? piece)))
                throw new ColonySaveException(at + " is not [piece, x, y]");
            long x = Number(e[1], at), y = Number(e[2], at);
            if (x < 0 || y < 0 || x >= width || y >= height || !used.Add((x, y))
                || ground.ObstacleAt((int)x, (int)y) != null || ground.Water((int)x, (int)y))
                throw new ColonySaveException(at + " is off the ground, or on a tile that already holds something or is water");
            if (content == null || !content.Pieces.TryGetValue(piece, out var kind))
                throw new ColonySaveException("ground.pieces names \"" + piece + "\", which " + (content == null ? "needs the colony's content to load" : "is not in the content"));
            ground.AddPiece(piece, kind.Blocks, (int)x, (int)y, kind.Encloses, kind.Speed);
        }
        return ground;
    }

    static void ReadStocks(JsonObject save, Colony colony, Content? content)
    {
        var stocks = colony.Stocks;
        string Good(JsonNode? node, string at)
        {
            string good = node is JsonValue v && v.TryGetValue(out string? s) ? s : throw new ColonySaveException(at + " is not a good's id");
            if (content != null && !content.Goods.ContainsKey(good))
                throw new ColonySaveException(at + " names the good \"" + good + "\", which the content does not have");
            return good;
        }
        int Count(JsonNode? node, string at) =>
            node is JsonValue v && v.TryGetValue(out int n) && n >= 1 ? n : throw new ColonySaveException(at + " is not a whole number of 1 or more");
        // The stockpiles (step 30a): each read before the inventories that are its tiles.
        foreach (var (node, i) in Get<JsonArray>(save, "stockpiles").Select((n, i) => (n, i)))
        {
            string at = "stockpiles[" + i + "]";
            if (node is not JsonObject o)
                throw new ColonySaveException(at + " is not a table");
            long number = Number(o["number"], at + ".number");
            if (number < 1 || number > int.MaxValue || stocks.Pile((int)number) != null)
                throw new ColonySaveException(at + ".number " + number + " is not a whole number above 0, or is given twice");
            string name = o["name"] is JsonValue nv && nv.TryGetValue(out string? s) && s.Length > 0 ? s : throw new ColonySaveException(at + ".name is not text");
            if (o["area"] is not JsonArray area || area.Count != 4)
                throw new ColonySaveException(at + ".area is not [x, y, width, height]");
            long[] v = area.Select((n, k) => Number(n, at + ".area[" + k + "]")).ToArray();
            if (v[2] < 1 || v[3] < 1 || v.Any(n => n < 0 || n > int.MaxValue))
                throw new ColonySaveException(at + ".area is not a block of tiles");
            var pile = new Stockpile((int)number, name, new Area((int)v[0], (int)v[1], (int)v[2], (int)v[3]));
            foreach (var g in o["accepts"] as JsonArray ?? throw new ColonySaveException(at + ".accepts is not a list"))
                pile.Accepts.Add(Good(g, at + ".accepts"));
            pile.Emptying = o["emptying"] is JsonValue ev && ev.TryGetValue(out bool emptying)
                ? emptying : throw new ColonySaveException(at + ".emptying is not true or false");
            stocks.PutPile(pile);
        }
        var known = new HashSet<long>();
        foreach (var (node, i) in Get<JsonArray>(save, "inventories").Select((n, i) => (n, i)))
        {
            string at = "inventories[" + i + "]";
            if (node is not JsonObject o)
                throw new ColonySaveException(at + " is not a table");
            long id = Number(o["id"], at + ".id");
            string name = o["name"] is JsonValue nv && nv.TryGetValue(out string? s) ? s : throw new ColonySaveException(at + ".name is not text");
            if (!Enum.TryParse<Holder>(o["holder"]?.ToString(), out var holder) || !Enum.IsDefined(holder))
                throw new ColonySaveException(at + ".holder is not a kind of inventory");
            double x = o["x"] is JsonValue xv && xv.TryGetValue(out double dx) ? dx : throw new ColonySaveException(at + ".x is not a number");
            double y = o["y"] is JsonValue yv && yv.TryGetValue(out double dy) ? dy : throw new ColonySaveException(at + ".y is not a number");
            if (id < 1 || id > colony.Ids.Last.GetValueOrDefault(InventoryId.Family) || !known.Add(id))
                throw new ColonySaveException(at + ".id " + id + " was never given out, or is given twice");
            var inventory = new Inventory(new InventoryId(id), name, holder, x, y);
            foreach (var (good, n) in o["goods"] as JsonObject ?? throw new ColonySaveException(at + ".goods is not a table"))
                inventory.Add(Good(JsonValue.Create(good), at + ".goods"), Count(n, at + ".goods." + good));
            // The lots (step 31a): replacing the one fresh lot a good was read as, adding up to its count.
            foreach (var (good, list) in o["lots"] as JsonObject ?? throw new ColonySaveException(at + ".lots is not a table"))
            {
                string g = Good(JsonValue.Create(good), at + ".lots");
                if (list is not JsonArray entries || entries.Count == 0)
                    throw new ColonySaveException(at + ".lots." + good + " is not a list of lots");
                var read = new List<(int, int)>();
                foreach (var entry in entries)
                {
                    if (entry is not JsonArray pair || pair.Count != 2)
                        throw new ColonySaveException(at + ".lots." + good + " holds something that is not [life spent, units]");
                    long spent = Number(pair[0], at + ".lots." + good), units = Number(pair[1], at + ".lots." + good);
                    if (spent < 0 || spent > Inventory.LifeSpan || units < 1 || units > int.MaxValue)
                        throw new ColonySaveException(at + ".lots." + good + " has a lot of " + units + " with " + spent + " of " + Inventory.LifeSpan + " spent");
                    read.Add(((int)spent, (int)units));
                }
                if (read.Select(l => l.Item1).Distinct().Count() != read.Count || read.Sum(l => (long)l.Item2) != inventory.Count(g))
                    throw new ColonySaveException(at + ".lots." + good + " does not add up to its " + inventory.Count(g) + " units, or names a life twice");
                inventory.Take(g, inventory.Count(g));
                inventory.Put(g, read);
            }
            foreach (var (good, n) in o["kept"] as JsonObject ?? throw new ColonySaveException(at + ".kept is not a table"))
                inventory.Keep(Good(JsonValue.Create(good), at + ".kept"), Count(n, at + ".kept." + good));
            foreach (var g in o["accepts"] as JsonArray ?? throw new ColonySaveException(at + ".accepts is not a list"))
                inventory.Accepts.Add(Good(g, at + ".accepts"));
            inventory.Emptying = o["emptying"] is JsonValue ev && ev.TryGetValue(out bool emptying)
                ? emptying : throw new ColonySaveException(at + ".emptying is not true or false");
            inventory.SourceOnly = o["source_only"] is JsonValue sv && sv.TryGetValue(out bool sourceOnly)
                ? sourceOnly : throw new ColonySaveException(at + ".source_only is not true or false");
            inventory.WashPlace = o["wash_place"] is JsonValue wv && wv.TryGetValue(out bool washPlace)
                ? washPlace : throw new ColonySaveException(at + ".wash_place is not true or false");
            inventory.Mark = Enum.TryParse<WaterMark>(o["mark"]?.ToString(), out var mark) && Enum.IsDefined(mark)
                ? mark : throw new ColonySaveException(at + ".mark is not a mark (None, BoilFirst, DoNotDrink)");
            if (o["capacity"] is not null)
            {
                long capacity = Number(o["capacity"], at + ".capacity");
                if (capacity < 1 || capacity > int.MaxValue || holder != Holder.Store)
                    throw new ColonySaveException(at + ".capacity is not a whole number above 0, of a store");
                inventory.Capacity = (int)capacity;
            }
            if (o["area"] is not null)
            {
                if (o["area"] is not JsonArray area || area.Count != 4)
                    throw new ColonySaveException(at + ".area is not [x, y, width, height]");
                long[] v = area.Select((n, k) => Number(n, at + ".area[" + k + "]")).ToArray();
                if (v[2] < 1 || v[3] < 1 || v.Any(n => n < 0 || n > int.MaxValue) || holder != Holder.Store)
                    throw new ColonySaveException(at + ".area is not a block of tiles of a store");
                inventory.Area = new Area((int)v[0], (int)v[1], (int)v[2], (int)v[3]);
            }
            // A stockpile's tile (step 30a): one tile of its stockpile, with no list or emptying of its own, named
            // after it; a tile of no stockpile is not one.
            inventory.Covered = o["covered"] is JsonValue cv && cv.TryGetValue(out bool covered)
                ? covered : throw new ColonySaveException(at + ".covered is not true or false");
            // (Missing in saves from step 30a before its fix: not loose, as no loose pile existed then.)
            inventory.Loose = !o.ContainsKey("loose") ? false : o["loose"] is JsonValue lv && lv.TryGetValue(out bool loose)
                ? loose : throw new ColonySaveException(at + ".loose is not true or false");
            if (inventory.Loose && (holder != Holder.Store || !inventory.Emptying || o["pile"] is not null))
                throw new ColonySaveException(at + " is loose, so it is a store being emptied, and no stockpile's tile");
            if (o["pile"] is not null)
            {
                long number = Number(o["pile"], at + ".pile");
                var pile = number is >= 1 and <= int.MaxValue ? stocks.Pile((int)number) : null;
                if (pile == null)
                    throw new ColonySaveException(at + ".pile " + number + " is not a stockpile");
                if (inventory.Area is not Area tile || tile.Width != 1 || tile.Height != 1 || !pile.Area.Covers(tile.X, tile.Y)
                    || pile.TileAt(tile.X, tile.Y) != null || name != pile.Name || inventory.Accepts.Count > 0 || o["emptying"]!.GetValue<bool>()
                    || inventory.Capacity != null || inventory.SourceOnly || inventory.WashPlace)
                    throw new ColonySaveException(at + " is not a tile of " + pile.Name + " (its own one tile, named after it, with nothing of its own)");
                Stocks.JoinPile(inventory, pile);
                // What a tile holds (step 30a): one good, not a liquid, no more than fits.
                if (inventory.Goods.Count > 1)
                    throw new ColonySaveException(at + " holds " + inventory.Goods.Count + " goods; a stockpile tile holds one");
                if (content != null && inventory.Goods.FirstOrDefault() is { Key: not null } liquid && content.Goods[liquid.Key].Liquid)
                    throw new ColonySaveException(at + " holds " + liquid.Key + "; a stockpile tile never holds a liquid");
                if (content != null && inventory.Goods.FirstOrDefault() is { Key: not null } held && held.Value > content.TileHolds(held.Key))
                    throw new ColonySaveException(at + " holds " + held.Value + " " + held.Key + "; a stockpile tile holds at most " + content.TileHolds(held.Key));
            }
            else if (inventory.Area != null)
                throw new ColonySaveException(at + ".area: only a stockpile's tile has one");
            // What a container holds (step 30c, library Review 48): liquids alone, no more litres than it holds.
            if (content != null && inventory.Capacity != null
                && Overfilled(content, inventory, new Dictionary<string, int>()) is string over)
                throw new ColonySaveException(at + " (" + name + "): " + over);
            stocks.Put(inventory);
        }
        foreach (var pile in stocks.Piles)
            if (pile.Tiles.Count == 0 || !pile.Emptying && pile.Tiles.Count != pile.Area.Width * pile.Area.Height)
                throw new ColonySaveException("the stockpile \"" + pile.Name + "\" is missing tiles (only one being emptied loses them)");
        var claimed = new Dictionary<(long, string), int>();
        var reserved = new HashSet<long>();
        foreach (var (node, i) in Get<JsonArray>(save, "reservations").Select((n, i) => (n, i)))
        {
            string at = "reservations[" + i + "]";
            if (node is not JsonObject o)
                throw new ColonySaveException(at + " is not a table");
            long id = Number(o["id"], at + ".id"), where = Number(o["inventory"], at + ".inventory");
            if (!known.Contains(where))
                throw new ColonySaveException(at + " claims goods in inventory " + where + ", which does not exist");
            string good = Good(o["good"], at + ".good");
            int amount = Count(o["amount"], at + ".amount");
            string purpose = o["purpose"] is JsonValue pv && pv.TryGetValue(out string? p) ? p : throw new ColonySaveException(at + ".purpose is not text");
            if (id < 1 || id > colony.Ids.Last.GetValueOrDefault(ReservationId.Family) || !reserved.Add(id))
                throw new ColonySaveException(at + ".id " + id + " was never given out, or is given twice");
            claimed[(where, good)] = claimed.GetValueOrDefault((where, good)) + amount;
            if (claimed[(where, good)] > stocks[new InventoryId(where)].Count(good))
                throw new ColonySaveException(at + " claims more " + good + " than inventory " + where + " has");
            stocks.PutReservation(new Reservation(new ReservationId(id), new InventoryId(where), good, amount, purpose));
        }
        // Closed inventories (a finished building site's pile): gone, but the ledger's past lines may name them.
        var closed = new HashSet<long>();
        foreach (var node in Get<JsonArray>(save, "closed_inventories"))
        {
            long id = Number(node, "closed_inventories");
            if (id < 1 || id > colony.Ids.Last.GetValueOrDefault(InventoryId.Family) || known.Contains(id) || !closed.Add(id))
                throw new ColonySaveException("closed_inventories names " + id + ", which was never given out, is still open, or is named twice");
            stocks.PutClosed(new InventoryId(id));
        }
        foreach (var (node, i) in Get<JsonArray>(save, "ledger").Select((n, i) => (n, i)))
        {
            string at = "ledger[" + i + "]";
            if (node is not JsonArray e || e.Count != 7 || !Enum.TryParse<Change>(e[2]?.ToString(), out var change) || !Enum.IsDefined(change))
                throw new ColonySaveException(at + " is not a ledger line");
            InventoryId? Place(JsonNode? n)
            {
                if (n is null)
                    return null;
                long place = Number(n, at);
                return known.Contains(place) || closed.Contains(place) ? new InventoryId(place)
                    : throw new ColonySaveException(at + " names inventory " + place + ", which does not exist");
            }
            stocks.PutEntry(new Entry(new OperationId(Number(e[0], at)), Number(e[1], at), change, Good(e[3], at),
                                      Count(e[4], at), Place(e[5]), Place(e[6])));
        }
        foreach (string good in stocks.Inventories.SelectMany(i => i.Goods.Keys).Concat(stocks.Ledger.Select(e => e.Good)).Distinct())
            if (stocks.Total(good) != stocks.Accounted(good))
                throw new ColonySaveException("its goods do not add up: " + stocks.Total(good) + " " + good + " held, the ledger says "
                                              + stocks.Accounted(good));
    }

    // A part of the save that must be there, of the right kind.
    static T Get<T>(JsonObject save, string key)
    {
        if (!save.TryGetPropertyValue(key, out var node) || node is null)
            throw new ColonySaveException("its \"" + key + "\" is missing");
        if (typeof(T) == typeof(JsonObject))
            return node is JsonObject o ? (T)(object)o : throw new ColonySaveException("its \"" + key + "\" is not a table");
        if (typeof(T) == typeof(JsonArray))
            return node is JsonArray a ? (T)(object)a : throw new ColonySaveException("its \"" + key + "\" is not a list");
        if (typeof(T) == typeof(long))
            return (T)(object)Number(node, key);
        if (node is JsonValue value && value.TryGetValue(out T? got) && got is not null)
            return got;
        throw new ColonySaveException("its \"" + key + "\" is not " + (typeof(T) == typeof(string) ? "text" : "a whole number"));
    }

    static long Number(JsonNode? node, string key) =>
        node is JsonValue v && v.TryGetValue(out long n) ? n : throw new ColonySaveException("its \"" + key + "\" is not a whole number");
}
