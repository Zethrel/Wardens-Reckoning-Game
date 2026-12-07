// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using System.Globalization;

namespace WardensReckoning.Colony;

/// <summary>One line of an inspection: a label ("Doing") and what it says ("carrying timber to the house").</summary>
public sealed record Line(string Label, string Text);

/// <summary>What the inspector panel shows for a tile: a title and its lines.</summary>
public sealed record Inspection(string Title, IReadOnlyList<Line> Lines);

/// <summary>
/// Something the player may want to act on (step 26d, UI plan UI-05): a key naming the condition (the same while it
/// holds, so it is shown once, not again and again), how serious (3 a colonist in danger, 2 someone or the colony
/// in want, 1 work held up), the words, and who or where it is about, to go to.
/// </summary>
public sealed record Alert(string Key, int Severity, string Text, ColonistId? Who = null, (int X, int Y)? Where = null);

/// <summary>
/// One need on a colonist's card (step 26b, UI plan UI-02): its name, how pressing it is from 0 (not at all) to 100
/// (at its limit; the needs are counted as deficits, so a fuller bar is a more pressing need), the word for that
/// level ("fine", "peckish", "wants"..., or the free-time need's own words), and how pressing that word is: 0 fine, 1
/// a little, 2 wants it, 3 urgent, 4 critical (for the bar's colour).
/// </summary>
public sealed record NeedBar(string Name, double Level, string Word, int Pressing);

/// <summary>
/// A colonist in the inspector, in groups (step 26b, UI plan UI-02): who and in what state (`Status`, and their
/// `Schedule` now); what they are doing; their needs; then, behind More, their skills and interests (`Skills`) and the
/// rest (`More`: where, carrying); what needs seeing to now (`Alerts`: lacking, unwell) is always shown; and with the
/// developer's trace on, `Diagnostics`. The words are the same as the full list's (`Inspect.Worker`).
/// </summary>
public sealed record ColonistCard(string Name, string Status, string Schedule, string Doing, IReadOnlyList<NeedBar> Needs,
                                  IReadOnlyList<Line> Alerts, IReadOnlyList<Line> Skills, IReadOnlyList<Line> More,
                                  IReadOnlyList<Line> Diagnostics)
{
    /// <summary>Why they are doing it (step 26c, UI plan UI-03): a short reason, what would help, the trace.</summary>
    public Explanation Why { get; init; } = new("", "", "");
}

/// <summary>
/// Something the player can do from the inspector (step 18b): its button's words, the key that does it too, what it
/// does in a sentence, and doing it. A command that needs a second tile (moving a bedroll there) has no `Run`, but
/// `CheckAt` (whether that tile will do, and why not) and `RunAt` (doing it there): the screen lets the player pick
/// the tile first.
/// </summary>
public sealed record Command(string Label, char Key, string Tooltip, Action? Run,
                             Func<int, int, Placement>? CheckAt = null, Action<int, int>? RunAt = null);

/// <summary>A building that waits (FP-06): where, what, and why in the player's words (with the next step) and in
/// the developer's.</summary>
public sealed record Waiting(int X, int Y, string What, Explanation Why);

/// <summary>
/// What the colony screen shows when the player inspects a tile or a colonist (step 18a, library Review 38;
/// Shared Systems §19.2: identity, where, what it is doing, needs, what it carries, why something waits).
///
/// The screen (src/UI, Godot) only draws what these return: the words are made here, in plain .NET, so the tests
/// can check them, and so the screen cannot change the colony by looking at it (§19.1: closing a panel or changing
/// what is selected never alters the simulation). Nothing here changes anything.
/// </summary>
public static class Inspect
{
    /// <summary>
    /// The box a colonist's figure covers, in tiles (step A4): standing, 1 wide and 1.5 tall on their feet at (x, y);
    /// collapsed, lying on its side, 1.5 wide and 1 tall, its middle a quarter tile above the feet (as ColonyView
    /// draws it). Used for picking and for canopy fading, so both match what is on screen.
    /// </summary>
    public static Box FigureBox(double x, double y, bool lying) =>
        lying ? new Box(x - 0.75, y - 0.75, 1.5, 1) : new Box(x - 0.5, y - 1.5, 1, 1.5);

    /// <summary>
    /// The colonists whose feet are inside the box from (x0, y0) to (x1, y1), in tiles, either corner first (step 29a:
    /// a box dragged to select them), in the order of their numbers. `drawnAt` gives where each is drawn (default:
    /// where the simulation has them).
    /// </summary>
    public static List<ColonistId> WorkersIn(Colony colony, double x0, double y0, double x1, double y1,
                                             Func<Worker, (double X, double Y)>? drawnAt = null)
    {
        drawnAt ??= w => (w.X, w.Y);
        var (left, right) = (Math.Min(x0, x1), Math.Max(x0, x1));
        var (top, bottom) = (Math.Min(y0, y1), Math.Max(y0, y1));
        return (colony.Work?.Workers ?? Array.Empty<Worker>())
            .Where(w => drawnAt(w) is var (x, y) && x >= left && x <= right && y >= top && y <= bottom)
            .OrderBy(w => w.Id.Value).Select(w => w.Id).ToList();
    }

    /// <summary>
    /// The colonist under tile-space point (x, y) when colonists are drawn as figures (step A4). `drawnAt` gives where
    /// each colonist is drawn (between two ticks it can differ from where the simulation has them), and `order`
    /// lists them in drawing order, last on top; both default to the simulation's positions and list.
    ///
    /// Of the figures whose <see cref="FigureBox"/> covers the point, the one drawn last (the frontmost) is chosen; if
    /// none covers it, the one whose drawn feet are nearest within `reach`.
    /// </summary>
    public static Worker? WorkerUnder(Colony colony, double x, double y, Func<Worker, (double X, double Y)>? drawnAt = null,
                                      IReadOnlyList<Worker>? order = null, double reach = 0.7)
    {
        drawnAt ??= w => (w.X, w.Y);
        var workers = order ?? (colony.Work?.Workers ?? Array.Empty<Worker>()).ToList();
        for (int i = workers.Count - 1; i >= 0; i--)
        {
            var (wx, wy) = drawnAt(workers[i]);
            var box = FigureBox(wx, wy, workers[i].Collapsed != null);
            if (x >= box.X && x <= box.Right && y >= box.Y && y <= box.Bottom)
                return workers[i];
        }
        Worker? best = null;
        double near = reach * reach;
        foreach (var w in workers)
        {
            var (wx, wy) = drawnAt(w);
            double d = (wx - x) * (wx - x) + (wy - y) * (wy - y);
            if (d <= near)
                (best, near) = (w, d);
        }
        return best;
    }

    /// <summary>The colonist nearest the middle of tile-space point (x, y), within `reach` metres, or null.</summary>
    public static Worker? WorkerAt(Colony colony, double x, double y, double reach = 0.7)
    {
        Worker? best = null;
        double near = reach * reach;
        foreach (var w in colony.Work?.Workers ?? Array.Empty<Worker>())
        {
            double d = (w.X - x) * (w.X - x) + (w.Y - y) * (w.Y - y);
            if (d <= near)
                (best, near) = (w, d);
        }
        return best;
    }

    /// <summary>
    /// A colonist: what they are doing, where, their needs (each a level of 100 with the word the needs content
    /// gives that level: "fine", "peckish", "wants", "urgent", "critical"), their schedule's block now, and what they
    /// carry, and an illness once it shows (with `trace`, the developer's: one caught that has not shown yet too).
    /// </summary>
    public static Inspection Worker(Colony colony, ColonistId id, bool trace = false)
    {
        var work = colony.Work ?? throw new InvalidOperationException("the colony has no colonists");
        var w = work.Workers.First(x => x.Id == id);
        var lines = new List<Line>
        {
            new("Doing", work.Doing(id)),
            new("Where", Where(colony, w.X, w.Y)),
        };
        foreach (var (need, state) in w.Needs)
        {
            var rule = Rules(colony).Needs[need];
            lines.Add(new Line(Capital(rule.Name), Whole(state.Level) + " of 100, " + Word(rule, state.Level)));
        }
        // The free-time needs (step 25a): their level, and the content's words once they want easing.
        var leisure = Rules(colony).Leisure;
        foreach (var (need, level) in w.FreeNeeds)
        {
            var rule = leisure.Needs[need];
            lines.Add(new Line(rule.Name, Whole(level) + " of 100, " + (level >= rule.Wants ? rule.Words : "fine")));
        }
        // Broad interests (step 25a), openly, as skill interests are on the skill lines.
        string Broad(Interest interest) => string.Join(", ", leisure.Interests.Keys.Where(k => w.Interests.GetValueOrDefault(k) == interest)
                                                                       .Select(k => leisure.Interests[k]));
        string enjoys = Broad(Interest.Enjoys), dislikes = Broad(Interest.Dislikes);
        if (enjoys.Length > 0 || dislikes.Length > 0)
            lines.Add(new Line("Interests", string.Join("; ", new[] { enjoys.Length > 0 ? "enjoys " + enjoys : "", dislikes.Length > 0 ? "dislikes " + dislikes : "" }
                                                                  .Where(x => x.Length > 0))));
        lines.Add(new Line("Schedule", (work.ScheduleOf(w.Schedule)?.Name ?? w.Schedule) + ", now " + work.BlockOf(w).ToString().ToLowerInvariant()));
        // Skills (step 23a): the rank and the pace it gives, in words; the number only in the developer's trace
        // (design library: the player reads ranks, not raw numbers).
        // Aptitude (step 23b) only once seen in practice; the developer's trace has the numbers.
        var content = Rules(colony);
        foreach (var (skill, state) in w.Skills)
            lines.Add(new Line(content.Skills[skill].Name, content.RankOf(state.Proficiency) + ", works at "
                               + Whole(content.SpeedAt(state.Proficiency) * 100) + "% of the usual pace"
                               + (work.AptitudeSeen(state) is string seen ? "; " + seen : "")
                               // Interest (step 23c), shown openly: how they feel about the work, apart from how good
                               // they are at it.
                               + (w.Interests.GetValueOrDefault(skill) switch
                               {
                                   Interest.Enjoys => "; enjoys it",
                                   Interest.Dislikes => "; dislikes it",
                                   _ => "",
                               })
                               + (trace ? " (" + Number(state.Proficiency) + ", best " + Number(state.Peak) + ", aptitude "
                                          + state.Aptitude.ToString("0.00", CultureInfo.InvariantCulture) + ", practised "
                                          + Number(state.Practised / (double)Calendar.TicksPerHour) + " h)" : "")));
        lines.Add(new Line("Carrying", Goods(colony, colony.Stocks[w.Arms].Goods, trace)));
        // A founder's past and what they told the colony (step 44a, library Review 58); with the trace, how true each
        // rumour is (hidden from the player).
        if (colony.Pasts.TryGetValue(id, out var past) && colony.Site is var (sx, sy))
        {
            lines.Add(new Line("Past", Founders.PastLine(past, colony.WorldSize, sx, sy, Rules(colony).Rumours)[(past.Name.Length + 2)..]));
            foreach (var rumour in colony.Rumours.Where(r => r.Teller == past.Name))
            {
                lines.Add(new Line("Told", rumour.Words));
                if (trace)
                    lines.Add(new Line("Trace", rumour.Provenance.Truth + (rumour.Provenance.Garbled is string g ? " (" + g + ")" : "")
                                                + ", learned in year " + rumour.Provenance.Learned
                                                + (rumour.Provenance.About is string about ? ", about " + about + " " + rumour.Provenance.Subject : "")));
            }
        }
        if (w.Lacking != null)
            lines.Add(new Line("Lacking", w.Lacking));
        if (w.Illness is Illness illness && work.Ill(w))
            lines.Add(new Line("Unwell", illness.Name + ": working slower, thirsty and tired; until " + colony.Shown(new Moment(illness.Ends))));
        else if (trace && w.Illness is Illness coming)
            lines.Add(new Line("Trace", "caught " + coming.Name.ToLowerInvariant() + ", shows " + colony.Shown(new Moment(coming.Shows))));
        return new Inspection(w.Name, lines);
    }

    /// <summary>
    /// What someone is doing, made short for the Colonists window (step 47c2, the maintainer, 6 Dec 2026): without the
    /// places in it. "fetch water for the founders' barrel at (126, 128)" becomes "fetch water for the founders'
    /// barrel"; the full words stay in the row's tooltip.
    /// </summary>
    public static string ShortTask(string doing)
    {
        string text = System.Text.RegularExpressions.Regex.Replace(doing, @"\s*(?:at|near|on|to|from|by)?\s*\(\d+, \d+\)", "");
        return System.Text.RegularExpressions.Regex.Replace(text, @"\s{2,}", " ").Trim().TrimEnd(',', ':');
    }

    /// <summary>A skill's words made short: "Novice, works at 70% of the usual pace; enjoys it" becomes
    /// "Novice · 70% · enjoys"; anything else is kept as it is.</summary>
    public static string ShortSkill(string text)
    {
        var m = System.Text.RegularExpressions.Regex.Match(text, @"^(?<rank>[^,]+), works at (?<pace>\d+)% of the usual pace(?:; (?<feel>enjoys|dislikes) it)?(?<rest>.*)$");
        if (!m.Success)
            return text;
        return m.Groups["rank"].Value + " · " + m.Groups["pace"].Value + "%" + (m.Groups["feel"].Success ? " · " + m.Groups["feel"].Value : "")
               + m.Groups["rest"].Value;
    }

    /// <summary>
    /// A colonist's card (step 26b): the full list (`Worker`) sorted into its groups, word for word, with the needs as
    /// levels for bars and a status in a few words.
    /// </summary>
    public static ColonistCard Card(Colony colony, ColonistId id, bool trace = false)
    {
        var work = colony.Work ?? throw new InvalidOperationException("the colony has no colonists");
        var w = work.Workers.First(x => x.Id == id);
        var lines = Worker(colony, id, trace).Lines;
        string Text(string label) => lines.FirstOrDefault(l => l.Label == label)?.Text ?? "";
        var content = Rules(colony);
        var needs = new List<NeedBar>();
        foreach (var (need, state) in w.Needs)
        {
            var rule = content.Needs[need];
            string word = Word(rule, state.Level);
            needs.Add(new NeedBar(Capital(rule.Name), state.Level, word,
                                  word switch { "fine" => 0, "peckish" => 1, "wants" => 2, "urgent" => 3, _ => 4 }));
        }
        foreach (var (need, level) in w.FreeNeeds)
        {
            var rule = content.Leisure.Needs[need];
            bool wants = level >= rule.Wants;
            needs.Add(new NeedBar(rule.Name, level, wants ? rule.Words : "fine", wants ? 2 : 0));
        }
        var skillNames = content.Skills.Values.Select(s => s.Name).ToHashSet();
        var diagnostics = lines.Where(l => l.Label == "Trace").ToList();
        var why = work.WhyDoing(id);
        if (trace)
            diagnostics.Add(new Line("Trace", why.Trace));
        if (trace)
            diagnostics.Add(new Line("Trace", "at (" + Number(w.X) + ", " + Number(w.Y) + "); thinks next at " + colony.Shown(new Moment(w.NextThink))
                                              + (w.BetweenSince is long since ? "; between jobs since " + colony.Shown(new Moment(since)) : "")));
        return new ColonistCard(
            w.Name, Status(work, w), Text("Schedule"), Text("Doing"), needs,
            lines.Where(l => l.Label is "Lacking" or "Unwell").ToList(),
            lines.Where(l => l.Label == "Interests" || skillNames.Contains(l.Label)).ToList(),
            lines.Where(l => l.Label is "Where" or "Carrying" or "Past" or "Told").ToList(),
            diagnostics) { Why = why };
    }

    /// <summary>
    /// What the player may want to act on now (step 26d, UI plan UI-05), worked out from the colony's state as it is,
    /// most serious first: a colonist collapsed, or with a need at critical; someone visibly unwell or lacking what
    /// they need; no food left in the stores; buildings held up, one alert for each reason. Each lasts as long as its
    /// condition, under the same key, so it is shown once and goes when the condition does. Few on purpose: an urgent
    /// need is part of a working day and not alerted; a critical one is.
    /// </summary>
    public static IReadOnlyList<Alert> Alerts(Colony colony)
    {
        var work = colony.Work;
        var alerts = new List<Alert>();
        if (work == null)
            return alerts;
        var content = Rules(colony);
        foreach (var w in work.Workers)
        {
            if (w.Collapsed is string felled)
                alerts.Add(new Alert("collapsed:" + w.Id.Value, 3, w.Name + " has collapsed (" + felled + ")", w.Id));
            else
                foreach (var (need, state) in w.Needs)
                    if (Word(content.Needs[need], state.Level) == "critical")
                        alerts.Add(new Alert("critical:" + w.Id.Value + ":" + need, 3, w.Name + "'s " + need + " is critical", w.Id));
            if (w.Illness is Illness illness && work.Ill(w))
                alerts.Add(new Alert("unwell:" + w.Id.Value, 2, w.Name + " is unwell: " + illness.Name.ToLowerInvariant(), w.Id));
            if (w.Lacking != null)
                alerts.Add(new Alert("lacking:" + w.Id.Value, 2, w.Name + ": " + w.Lacking, w.Id));
            if (w.LeftCommand is string left)
                alerts.Add(new Alert("left command:" + w.Id.Value, 2, w.Name + " left command: too " + Work.NeedWord(left), w.Id));
        }
        var stores = colony.Stocks.Inventories.Where(i => i.Holder == Holder.Store).ToList();
        // (Not at an expedition's site, step 44c2b: there are no stores there; the party eats from its packs.)
        if (colony.VisitFor == null && work.Workers.Count > 0 && content.Eat.Good != "" && stores.Sum(i => colony.Stocks.Free(i.Id, content.Eat.Good)) == 0)
            alerts.Add(new Alert("no food", 2, "No " + content.Goods[content.Eat.Good].Name.ToLowerInvariant() + " left free in the stores"));
        // Food that will rot by tomorrow morning (step 31b, library Review 47 S6), one alert a store.
        foreach (var store in colony.Stocks.Inventories)
        {
            var soon = work.SpoilsWithin(store, 1);
            if (soon.Count == 0)
                continue;
            var (tx, ty) = Ground.TileOf(store.X, store.Y);
            alerts.Add(new Alert("spoils:" + store.Id.Value, 2,
                string.Join(", ", soon.OrderBy(s => s.Key, StringComparer.Ordinal).Select(s => s.Value + " " + content.Goods[s.Key].Name.ToLowerInvariant()))
                + " will spoil by tomorrow at " + (store.Pile != null ? store.Name : char.ToLowerInvariant(store.Name[0]) + store.Name[1..]),
                Where: (tx, ty)));
        }
        foreach (var group in work.Projects.Where(p => !p.Paused && p.Blocked != null).GroupBy(p => p.Blocked!).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            var first = group.OrderBy(p => p.Id.Value).First();
            int n = group.Count();
            string what = n == 1 ? work.KindOf(first).Name + " at (" + first.X + ", " + first.Y + ") waits" : n + " buildings wait";
            alerts.Add(new Alert("waits:" + group.Key, 1, what + ": " + group.Key, Where: (first.X, first.Y)));
        }
        return alerts.OrderByDescending(a => a.Severity).ThenBy(a => a.Key, StringComparer.Ordinal).ToList();
    }

    /// <summary>
    /// A tile's hover hint (step 26d, UI plan UI-04): what is notable on it in a few words ("Tree", "Wall",
    /// "Building: Road", "Store: the carts", "Gathering place 1"), or null when there is nothing but ground.
    /// </summary>
    public static string? Hint(Colony colony, int x, int y)
    {
        var ground = colony.Ground;
        if (ground == null || !ground.Inside(x, y))
            return null;
        var parts = Tile(colony, x, y).Lines
            .Where(l => l.Label is "In the way" or "Built" or "Project" or "Store" or "Water" or "Gathering" or "Meeting" or "Bedroll" or "Workplace")
            .Select(l => l.Label switch
            {
                "In the way" or "Built" => l.Text,
                "Store" or "Water" or "Gathering" or "Meeting" or "Workplace" => l.Text.Split(':')[0],
                "Bedroll" => "Bedroll, " + l.Text,
                _ => l.Text,
            }).ToList();
        return parts.Count == 0 ? null : string.Join(" · ", parts);
    }

    /// <summary>
    /// What a member's expedition asks of them now (step 44b1), or null while it packs (they go on as usual) or
    /// they are not in one: "Expedition 1: gathering at Meeting place 1", "...: leaving by the north edge",
    /// "...: coming back".
    /// </summary>
    static string? ExpeditionStatus(Work work, Worker w)
    {
        if (w.Expedition is not CaravanId id || work.Expeditions.FirstOrDefault(e => e.Id == id) is not Expedition e)
            return null;
        string place = work.MeetingPlaces.FirstOrDefault(m => m.Id == e.MeetingPlace)?.Name ?? "the meeting place";
        return e.Stage switch
        {
            ExpeditionStage.Gathering => e.Name + ": gathering at " + place,
            ExpeditionStage.Leaving => e.Name + ": leaving by the " + e.Edge + " edge",
            ExpeditionStage.Back => e.Name + ": coming back to " + place,
            _ => null,
        };
    }

    /// <summary>
    /// A colonist's state in a few words (step 26b): collapsed, asleep, seeing to a need, stopped, working, between
    /// jobs, at their free time, or what their schedule's block is for. Each from the colony's own state, nothing
    /// guessed.
    /// </summary>
    public static string Status(Work work, Worker w) =>
        w.Collapsed != null ? "Collapsed"
        : ExpeditionStatus(work, w) is string going ? going
        : w.Asleep ? "Asleep"
        : w.CommandSince is long since ? "Under command (since " + new Moment(since).Clock + ")"
        : w.Personal != null ? "Seeing to a need"
        : w.Stopped ? "Stopped by order"
        : w.Job != null ? "Working"
        : w.BetweenSince != null ? "Between jobs · available for work"
        : w.Outing != null ? "Free time"
        : work.BlockOf(w) switch
        {
            Block.Work => "Waiting for work",
            Block.Meals => "Meal time",
            Block.Sleep => "Time to sleep",
            _ => "Free time",
        };

    /// <summary>The word for a need's level: "fine" below peckish, then "peckish", "wants", "urgent", "critical".</summary>
    public static string Word(NeedRule rule, double level) =>
        level >= rule.Critical ? "critical" : level >= rule.Urgent ? "urgent" : level >= rule.Wants ? "wants"
        : level >= rule.Peckish ? "peckish" : "fine";

    /// <summary>
    /// A tile: its surface (and how fast it is walked), what is in the way or built on it, a building under way and
    /// why it waits, the stores, the drinking place and bedrolls on it, whether it is indoors, and who stands there.
    /// </summary>
    public static Inspection Tile(Colony colony, int x, int y, bool trace = false)
    {
        var ground = colony.Ground ?? throw new InvalidOperationException("the colony has no ground");
        if (!ground.Inside(x, y))
            throw new ArgumentOutOfRangeException(nameof(x), "(" + x + ", " + y + ") is off the ground");
        var surface = ground.SurfaceAt(x, y);
        var lines = new List<Line>
        {
            new("Ground", surface.Name + (surface.CanWalk ? ", walked at " + Whole(ground.Speed(x, y) * 100) + "%" : ", cannot be walked on")),
        };
        if (ground.ObstacleAt(x, y) is string obstacle)
            lines.Add(new Line("In the way", Capital(obstacle)));
        if (ground.PieceAt(x, y) is string piece)
            lines.Add(new Line("Built", Rules(colony).Pieces[piece].Name));
        var work = colony.Work;
        foreach (var p in work?.Projects ?? Array.Empty<Project>())
        {
            var size = work!.KindOf(p);
            if (x < p.X || y < p.Y || x >= p.X + Math.Max(1, size.Width) || y >= p.Y + Math.Max(1, size.Height))
                continue;
            string what = p.Felling ? (p.Cancelled ? "Felled: " + size.Name.ToLowerInvariant() + ", carried away" : "Felling: " + size.Name)
                : (p.Removing ? "Taking down: " : "Building: ") + size.Name;
            lines.Add(new Line("Project", what + (p.Paused ? " (paused)" : "")));
            // How far along it is (step 32, library Review 49 P1), paused work included: it keeps its progress.
            if (!p.Cancelled)
                lines.Add(new Line("Progress", Percent(work.Progress(p.Id).Share) + " done"));
            if (work!.WhyBuild(p.Id) is Explanation why)
            {
                lines.Add(new Line("Waiting", why.Player));
                if (why.NextStep != "")
                    lines.Add(new Line("Next step", why.NextStep));
                // The developer's trace (FP-06: told apart from the player's words by its label, and shown only
                // when asked for: F3).
                if (trace)
                    lines.Add(new Line("Trace", why.Trace));
            }
        }
        foreach (var inventory in colony.Stocks.Inventories.Where(i => i.Holder == Holder.Store && On(i, x, y)))
        {
            bool spring = work?.Springs.Contains(inventory.Id) == true;
            // A container (step 30c): how full it is by the goods' volume, and what a barrel is for.
            string holds = inventory.Capacity is int capacity
                             ? " (" + (work != null ? work.LitresIn(inventory).ToString("0.#", CultureInfo.InvariantCulture) + " of " : "of ")
                               + capacity.ToString("N0", CultureInfo.InvariantCulture) + " L"
                               + (work != null && work.Switches(inventory) ? (work.ForFood(inventory) ? ", for food" : ", for water") : "") + ")"
                         : inventory.Pile != null && work != null ? TileFill(colony, work, inventory) : "";
            string? stays = work?.WhyStays(inventory);
            lines.Add(new Line(spring ? "Water" : "Store", inventory.Name + ": " + Goods(colony, inventory.Goods, trace) + holds
                                                         + (inventory.Emptying ? " (being emptied" + (stays != null ? ": " + stays : "") + ")" : "")));
            if (work != null)
                foreach (var keeps in Keeping(colony, work, inventory))
                    lines.Add(new Line("Keeps", keeps));
            if (spring)
                lines.Add(new Line("Source", Source(colony, work!, inventory.Id)));
            if (inventory.Mark != WaterMark.None)
                lines.Add(new Line("Marked", inventory.Mark == WaterMark.BoilFirst ? "boil first" : "do not drink"));
            if (work?.WhyNotBoiled(inventory.Id) is string why)
                lines.Add(new Line("Boiling", why));
            if (trace && spring && work!.SourceOf(inventory.Id) is { FouledUntil: long until } fouled)
                lines.Add(new Line("Trace", "fouled until " + colony.Shown(new Moment(until)) + (fouled.Sign is string s ? "; sign: " + s + (fouled.SignSeen ? " (seen)" : "") : "; no sign")));
        }
        // A workplace (step 28b: the sawhorse): its order, what it has at hand and has made, and why it waits.
        foreach (var site in work?.Sites.Where(s => Ground.TileOf(s.X, s.Y) == (x, y)) ?? Array.Empty<Site>())
        {
            var rules = Rules(colony);
            string order = site.Recipe is string r ? rules.Recipes[r].Name.ToLowerInvariant() + ", " + site.Batches + " more" : "no order";
            lines.Add(new Line("Workplace", rules.Workshops[site.Workshop].Name + ": " + order));
            if (colony.Stocks[site.Input].Goods.Count > 0)
                lines.Add(new Line("At hand", Goods(colony, colony.Stocks[site.Input].Goods, trace)));
            if (colony.Stocks[site.Output].Goods.Count > 0)
                lines.Add(new Line("Made", Goods(colony, colony.Stocks[site.Output].Goods, trace)));
            if (work!.Progress(site) is var (share, _))
                lines.Add(new Line("Progress", Percent(share) + " of the batch done"));
            if (site.Recipe != null && site.Blocked != null)
                lines.Add(new Line("Waiting", site.Blocked));
        }
        foreach (var bed in work?.Bedrolls ?? Array.Empty<Bedroll>())
            if (Ground.TileOf(bed.X, bed.Y) == (x, y))
            {
                string owner = bed.Owner is ColonistId o ? work!.Workers.FirstOrDefault(w => w.Id == o)?.Name ?? "" : "";
                lines.Add(new Line("Bedroll", owner == "" ? "nobody's" : owner + "'s"));
            }
        if (work?.GatheringAt(x, y) is Gathering gathering)
            lines.Add(new Line("Gathering", gathering.Name + ": talks happen here more often"));
        if (work?.MeetingPlaceAt(x, y) is MeetingPlace meeting)
            lines.Add(new Line("Meeting", meeting.Name + ": expeditions gather here before they set out"));
        if (surface.CanWalk)
            lines.Add(new Line("Shelter", ground.Indoors(x, y) ? "indoors (a room)" : "outdoors"));
        var here = (work?.Workers ?? Array.Empty<Worker>()).Where(w => Ground.TileOf(w.X, w.Y) == (x, y)).Select(w => w.Name).ToList();
        if (here.Count > 0)
            lines.Add(new Line("Here", string.Join(", ", here)));
        return new Inspection("Tile (" + x + ", " + y + ")", lines);
    }

    /// <summary>
    /// What the player can do on tile (x, y) (step 18b, library Review 38): pause or resume a building under way,
    /// cancel it; take down a finished piece; move a bedroll; empty the carts (or another store) into the
    /// stockpiles; empty and remove a stockpile; remove a gathering place (step 25d). Each command's key is shown on its
    /// button, so the keyboard alone can do it too (FP-11).
    /// </summary>
    public static IReadOnlyList<Command> Commands(Colony colony, int x, int y)
    {
        var work = colony.Work;
        var ground = colony.Ground;
        var commands = new List<Command>();
        if (work == null || ground == null || !ground.Inside(x, y))
            return commands;
        bool underWay = false;
        foreach (var p in work.Projects.Where(p => !p.Cancelled))
        {
            var size = work.KindOf(p);
            if (x < p.X || y < p.Y || x >= p.X + Math.Max(1, size.Width) || y >= p.Y + Math.Max(1, size.Height))
                continue;
            underWay = true;
            var id = p.Id;
            if (p.Felling)
            {
                // A tree marked for felling (step 28a): pause it, or unmark it (the tree stays).
                commands.Add(p.Paused
                    ? new Command("Resume", 'P', "Go on felling this tree", () => work.Pause(id, false))
                    : new Command("Pause", 'P', "Stop felling this tree for now; it keeps its progress", () => work.Pause(id, true)));
                commands.Add(new Command("Leave standing", 'X', "Do not fell this tree", () => work.CancelBuild(id)));
                continue;
            }
            commands.Add(p.Paused
                ? new Command("Resume", 'P', "Go on with this " + size.Name.ToLowerInvariant(), () => work.Pause(id, false))
                : new Command("Pause", 'P', "Stop work on this " + size.Name.ToLowerInvariant() + " for now; it keeps its progress", () => work.Pause(id, true)));
            commands.Add(new Command(p.Removing ? "Leave standing" : "Cancel", 'X',
                p.Removing ? "Stop taking it down" : "Give up this " + size.Name.ToLowerInvariant() + "; what was brought is carried back",
                () => work.CancelBuild(id)));
        }
        // A tree that can be felled (step 28a, library Review 44 D1).
        if (!underWay && work.CheckFell(x, y).Ok)
            commands.Add(new Command("Fell", 'F', "Mark this tree for felling: someone allowed to fell trees cuts it down, and its timber is carried to a store",
                () => work.Fell(x, y)));
        if (!underWay && ground.PieceAt(x, y) is string piece)
        {
            var kind = Rules(colony).Pieces[piece];
            // A container too (step 30c): what it holds is carried to other stores first.
            if (kind.Width <= 1 && kind.Height <= 1)
                commands.Add(new Command("Take down", 'X', "Take down this " + kind.Name.ToLowerInvariant()
                    + (kind.HoldsLitres > 0 ? "; it is emptied first, and" : ";") + " half its materials come back",
                    () => work.TakeDown(x, y)));
        }
        // A workplace's order (step 28b): five more of its recipe (the first recipe, the only one so far), or none.
        foreach (var site in work.Sites.Where(s => Ground.TileOf(s.X, s.Y) == (x, y)).ToList())
        {
            var id = site.Id;
            var rules = Rules(colony);
            var recipe = rules.Recipes.Values.First(r => r.Workshop == site.Workshop);
            int more = (site.Recipe == recipe.Id ? site.Batches : 0) + 5;
            commands.Add(new Command("Order 5 more", 'O', recipe.Name + " at the " + rules.Workshops[site.Workshop].Name.ToLowerInvariant() + ", 5 more times",
                () => work.Order(id, recipe.Id, more)));
            if (site.Recipe is string ordered)
                commands.Add(new Command("Stop order", 'S', "No more " + rules.Recipes[ordered].Name.ToLowerInvariant() + " after the one under way",
                    () => work.Order(id, ordered, 0)));
        }
        foreach (var bed in work.Bedrolls.Where(b => Ground.TileOf(b.X, b.Y) == (x, y)).ToList())
        {
            var id = bed.Id;
            commands.Add(new Command("Move bedroll", 'M', "Lay this bedroll out somewhere else (pick the tile)", null,
                work.CheckBedroll, (tx, ty) => work.MoveBedroll(id, tx + 0.5, ty + 0.5)));
        }
        var springs = work.Springs.ToHashSet();
        foreach (var store in colony.Stocks.Inventories.Where(i => i.Holder == Holder.Store && i.Area == null && !i.Emptying
                     && !springs.Contains(i.Id) && i.Capacity == null && i.Goods.Count > 0 && Ground.TileOf(i.X, i.Y) == (x, y)).ToList())
            commands.Add(new Command("Empty", 'E', "Carry everything in " + store.Name + " to the stockpiles", () => store.Emptying = true));
        // Water marks (step 19b): on a source, a barrel, a basin, the carts, a stockpile: any store water may be in.
        string drinkGood = Rules(colony).Drink.Good;
        foreach (var store in colony.Stocks.Inventories.Where(i => i.Holder == Holder.Store && On(i, x, y)
                     && (i.Accepts.Count == 0 || i.Accepts.Contains(drinkGood) || Rules(colony).Drinkable.Any(g => i.Count(g) > 0))).ToList())
        {
            var id = store.Id;
            if (store.Mark != WaterMark.BoilFirst)
                commands.Add(new Command("Boil first", 'K', "Do not drink the water of " + store.Name + " as it is: boil it first", () => work.SetMark(id, WaterMark.BoilFirst)));
            if (store.Mark != WaterMark.DoNotDrink)
                commands.Add(new Command("Do not drink", 'N', "Nobody drinks the water of " + store.Name + " (it may still be washed in)", () => work.SetMark(id, WaterMark.DoNotDrink)));
            if (store.Mark != WaterMark.None)
                commands.Add(new Command("Drink freely", 'U', "The water of " + store.Name + " is drunk as it is again", () => work.SetMark(id, WaterMark.None)));
        }
        // What a barrel is for (step 30c, library Review 48 C9): food or water; it takes the new kind once empty.
        foreach (var barrel in colony.Stocks.Inventories.Where(i => i.Holder == Holder.Store && !i.Emptying && On(i, x, y) && work.Switches(i)).ToList())
        {
            var id = barrel.Id;
            if (!work.ForFood(barrel))
                commands.Add(new Command("Store food", 'T', "Keep wheat, flour and rations in " + barrel.Name + " (once its water is gone)",
                                         () => work.UseFor(id, food: true)));
            else
                commands.Add(new Command("Store water", 'Y', "Keep water in " + barrel.Name + " (once its food is gone)",
                                         () => work.UseFor(id, food: false)));
        }
        foreach (var pile in colony.Stocks.Piles.Where(p => p.Area.Covers(x, y) && !p.Emptying).ToList())
        {
            int number = pile.Number;
            commands.Add(new Command("Remove stockpile", 'R', "Carry everything in " + pile.Name + " to the other stores, then remove it",
                () => work.RemoveStockpile(number)));
        }
        if (work.GatheringAt(x, y) is Gathering gathering)
        {
            var id = gathering.Id;
            commands.Add(new Command("Remove gathering place", 'G', "Remove " + gathering.Name + "; talks there go on to their end",
                () => work.RemoveGathering(id)));
        }
        // A meeting place (step 44b1) can be removed while no expedition gathers there.
        if (work.MeetingPlaceAt(x, y) is MeetingPlace meeting && work.Expeditions.All(e => e.MeetingPlace != meeting.Id))
        {
            var id = meeting.Id;
            commands.Add(new Command("Remove meeting place", 'Q', "Remove " + meeting.Name,
                () => work.RemoveMeetingPlace(id)));
        }
        return commands;
    }

    // "a brook, 250 litres a day, frozen: nothing to draw until spring".
    static string Source(Colony colony, Work work, InventoryId id)
    {
        var source = work.SourceOf(id);
        string what = source.Kind switch
        {
            WaterKind.River => "a river, more than the colony draws",
            WaterKind.Lake => "a lake, more than the colony draws",
            WaterKind.Brook => "a brook, " + work.LitresOf(id) + " litres a day this month",
            WaterKind.Well => "a well, " + work.LitresOf(id) + " litres a day",
            _ => "a spring, " + work.LitresOf(id) + " litres a day",
        };
        if (source.Frozen)
            what += source.Kind == WaterKind.Brook ? "; frozen: nothing to draw until the thaw" : "; frozen over: an ice hole must be cut";
        return what;
    }

    /// <summary>Every building under way that waits, and why (FP-06), in the order they were planned.</summary>
    public static IReadOnlyList<Waiting> Waiting(Colony colony)
    {
        var list = new List<Waiting>();
        foreach (var p in colony.Work?.Projects ?? Array.Empty<Project>())
            if (colony.Work!.WhyBuild(p.Id) is Explanation why)
                list.Add(new Waiting(p.X, p.Y, (p.Felling ? "Felling: " : p.Removing ? "Taking down: " : "") + colony.Work!.KindOf(p).Name, why));
        return list;
    }

    // How long each food in a store keeps there (step 31b, library Review 47 S6): "Flour: the freshest has about 9 days
    // left, outdoors in summer; 12 spoil within 3 days".
    static IEnumerable<string> Keeping(Colony colony, Work work, Inventory store)
    {
        var rules = Rules(colony);
        string where = (work.ContainerKind(store) is PieceKind kind ? "in a " + kind.Name.ToLowerInvariant() + " " : "")
            + work.ShelterOf(store) switch
            {
                Work.Shelter.Carts => "in the carts",
                Work.Shelter.Indoors => "indoors",
                _ => "outdoors",
            } + " in " + Calendar.SeasonNames[colony.Now.Season].ToLowerInvariant();
        var soon = work.SpoilsWithin(store, 3);
        foreach (var good in store.Goods.Keys.Where(g => rules.Goods[g].Keeps != null).OrderBy(g => g, StringComparer.Ordinal))
        {
            int freshest = store.Lots(good).Min(l => l.Spent);
            int days = work.DaysLeft(store, good, freshest);
            yield return rules.Goods[good].Name + ": the freshest " + (days == 1 ? "spoils by tomorrow" : "has about " + days + " days left")
                         + ", " + where
                         + (soon.TryGetValue(good, out int n) ? "; " + n + " spoil within 3 days" : "");
        }
    }

    // How full a stockpile tile is (step 30a, library Review 45 D3): " (40 of 66 timber, 12 on the way)"; an empty
    // one says what it may hold.
    static string TileFill(Colony colony, Work work, Inventory tile)
    {
        var rules = Rules(colony);
        var coming = work.OnTheWay(tile.Id);
        string? good = tile.Goods.Keys.FirstOrDefault() ?? coming.Keys.FirstOrDefault();
        if (good == null)
            return " (one good, up to " + rules.StockpileTileLitres.ToString("0", CultureInfo.InvariantCulture) + " L; no water)";
        int on = coming.GetValueOrDefault(good);
        return " (" + tile.Count(good) + " of " + work.TileHolds(good) + " " + rules.Goods[good].Name.ToLowerInvariant()
               + (on > 0 ? ", " + on + " on the way" : "") + ")";
    }

    // Whether an inventory is on tile (x, y): its area covers it, or it stands there.
    static bool On(Inventory inventory, int x, int y) =>
        inventory.Area is Area area ? area.Covers(x, y) : Ground.TileOf(inventory.X, inventory.Y) == (x, y);

    // "(12, 40), on grass".
    static string Where(Colony colony, double x, double y)
    {
        var (tx, ty) = Ground.TileOf(x, y);
        string on = colony.Ground is Ground g && g.Inside(tx, ty) ? ", on " + g.SurfaceAt(tx, ty).Name.ToLowerInvariant() : "";
        return "(" + tx + ", " + ty + ")" + on;
    }

    /// <summary>Goods in words, by name: "60 Timber, 30 Travel ration", or "nothing". Fouled water looks like water
    /// (step 19b: the truth is not shown to the player): it is counted as water, unless `trace` (the developer's
    /// view) asks for the truth.</summary>
    public static string Goods(Colony colony, IReadOnlyDictionary<string, int> goods, bool trace = false)
    {
        var rules = Rules(colony);
        var seen = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (var (good, n) in goods.Where(g => g.Value > 0))
        {
            string shown = !trace && good == rules.Sanitation.FouledGood ? rules.Drink.Good : good;
            seen[shown] = seen.GetValueOrDefault(shown) + n;
        }
        var listed = seen.Select(g => g.Value.ToString(CultureInfo.InvariantCulture) + " " + rules.Goods[g.Key].Name).ToList();
        return listed.Count == 0 ? "nothing" : string.Join(", ", listed);
    }

    // The colony's content: a colony on the ground always has it (it is made with it, or loaded with it).
    static Content Rules(Colony colony) => colony.Content ?? throw new InvalidOperationException("the colony has no content");

    static string Whole(double value) => Math.Round(value).ToString(CultureInfo.InvariantCulture);

    /// <summary>A number with one decimal (72.4), as the trace shows proficiency.</summary>
    static string Number(double value) => value.ToString("0.0", CultureInfo.InvariantCulture);
    static string Capital(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];

    /// <summary>A share (0 to 1) as a whole percent, rounded down so 100% means done ("40%").</summary>
    public static string Percent(double share) =>
        ((int)Math.Floor(share * 100 + 1e-9)).ToString(CultureInfo.InvariantCulture) + "%";
}
