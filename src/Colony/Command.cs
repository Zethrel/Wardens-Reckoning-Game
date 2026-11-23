// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
namespace WardensReckoning.Colony;

/// <summary>
/// Command (step 29a, library Review 46, Colonist Daily Life and Needs §14.4): the Warden's direct control of
/// selected colonists. A colonist *under command* drops their job and free time and stands where they are until the
/// player sends them somewhere; they do nothing for themselves (no eating, drinking or sleeping), while their needs go
/// on rising. Command ends when the player releases them, or by itself when hunger, thirst or fatigue reaches the
/// command limit (content/needs.json "command_limit", 85: 15 % left): they then leave command, see to the need and go
/// back to their schedule.
///
/// Like every other player control here (Stop, SetSchedule), an order changes the colony's state between two ticks
/// and the colonist thinks again on the next tick (`Urge`). So the same save and the same orders always play out the
/// same.
/// </summary>
public sealed partial class Work
{
    /// <summary>How far round the tile clicked colonists sent together are spread, in tiles.</summary>
    public const int SpreadTiles = 6;

    /// <summary>Everyone under command, in the order of their numbers.</summary>
    public IEnumerable<Worker> UnderCommand => workers.Values.Where(w => w.CommandSince != null);

    /// <summary>Held by an order: stopped, or under command. Such a colonist takes no job, keeps no free time and
    /// does nothing for themselves.</summary>
    static bool Held(Worker w) => w.Stopped || w.CommandSince != null && !w.Directed;

    /// <summary>The need of a colonist that has reached the command limit, or null: hunger, thirst or fatigue at
    /// the limit or above (hygiene never ends command).</summary>
    public string? AtCommandLimit(Worker w) =>
        new[] { content.Hunger, content.Thirst, content.Fatigue }
            .FirstOrDefault(rule => w.Needs[rule.Name].Level >= content.CommandLimit)?.Name;

    /// <summary>
    /// Takes a colonist under command. Returns null if they are now under command (or already were), or why not, in
    /// the player's words: collapsed, or a need already at the command limit.
    ///
    /// What they were doing stops at once: a job not yet carrying goods goes back to be taken by someone else, with its
    /// progress kept (Review 32); goods being carried stay in their arms, with the job, until they are released. Free
    /// time ends; an errand of their own (going to eat, eating) is given up and what it claimed let go; a sleeper wakes.
    /// </summary>
    public string? TakeCommand(ColonistId id)
    {
        var w = workers[id.Value];
        if (w.CommandSince != null)
            return null;
        if (w.Collapsed != null)
            return w.Name + " has collapsed.";
        if (AtCommandLimit(w) is string need)
            return w.Name + " is too " + NeedWord(need) + " to take orders.";
        w.CommandSince = colony.Now.Tick;
        w.CommandTo = null;
        w.LeftCommand = null;
        w.Stopped = false;                                 // command takes the place of a stop
        w.Lacking = null;
        w.BetweenSince = null;
        w.WorkedAt = null;
        EndOuting(w, interrupted: true);
        if (w.Personal is Personal p)
        {
            if (p.Claim is ReservationId claim)
                Stocks.Release(claim);
            w.Personal = null;
        }
        w.Asleep = false;
        w.OnBedroll = false;
        w.Heading = null;                                  // they stand where they are
        w.ActionDue = null;
        if (w.Job is TaskId t && jobs[t.Value] is var job && !InHand(job))
            Reopen(job, w);
        Urge(w);
        return null;
    }

    /// <summary>Releases a colonist from command: they go back to their schedule at once (they think on the next
    /// tick). Nothing happens to one not under command.</summary>
    public void Release(ColonistId id)
    {
        var w = workers[id.Value];
        if (w.CommandSince == null)
            return;
        EndCommand(w);
        Urge(w);
    }

    /// <summary>Releases everyone under command.</summary>
    public void ReleaseAll()
    {
        foreach (var w in UnderCommand.ToList())
            Release(w.Id);
    }

    void EndCommand(Worker w)
    {
        w.CommandSince = null;
        w.CommandTo = null;
        w.Heading = null;
    }

    /// <summary>
    /// Sends colonists under command to tile (`x`, `y`) by the ordinary paths. Those of `ids` not under command are
    /// left alone. Several are spread over the free tiles round it, one each, nearest first (`SpreadTiles` at most):
    /// in the order of their numbers, each takes the nearest free tile they can reach. A tile is free if it can be
    /// walked on and nobody else under command is sent there or standing there. Only tiles on the same side as the tile
    /// clicked count (or, if it can't be walked on, as the nearest tile that can): never inside a ring of walls next to
    /// it, nor across water.
    ///
    /// Someone who gets no tile (all near ones taken or out of reach) stays as they were, and keeps their tile: nobody
    /// else is sent onto it. Returns null if everyone was sent; otherwise the player's words for who was not. If nobody
    /// is sent, nobody moves: "Can't reach that." if none of them can reach the tile clicked, else "No room there.".
    /// </summary>
    public string? Send(IEnumerable<ColonistId> ids, int x, int y)
    {
        var going = ids.Distinct().Select(i => workers[i.Value]).Where(w => w.CommandSince != null)
                       .OrderBy(w => w.Id.Value).ToList();
        if (going.Count == 0)
            return null;
        // Tiles taken by others under command: where they are sent, or where they stand.
        var taken = new HashSet<(int, int)>(UnderCommand.Where(o => !going.Contains(o)).Select(TileOfPlace));
        var tiles = SpreadOrder(x, y).ToList();
        if (tiles.Count == 0)
            return "Can't reach that.";
        // The first tile in the order is the one clicked, if it can be walked on: the others must connect to it.
        var anchor = tiles[0];
        if (Ground is Ground g)
            tiles = tiles.Where(t => g.CanReach(anchor.X, anchor.Y, t.X, t.Y)).ToList();
        // Those who get no tile stay as they are (standing, or still on their way where they were sent before), so
        // their tile must not be given to anyone else. Who they are is only known after handing out the tiles: so
        // hand them out, keep the tiles of those left over, and hand out again, until nobody new is left over (each
        // round can only leave more over, so this ends within as many rounds as there are colonists).
        var refused = new HashSet<Worker>();
        List<(Worker W, (int X, int Y) Tile)> sent;
        while (true)
        {
            var reserved = new HashSet<(int, int)>(taken);
            foreach (var w in refused)
                reserved.Add(TileOfPlace(w));
            sent = new();
            var leftOver = new HashSet<Worker>();
            foreach (var w in going)
            {
                if (refused.Contains(w))
                {
                    leftOver.Add(w);
                    continue;
                }
                (int X, int Y)? pick = null;
                foreach (var tile in tiles)
                    if (!reserved.Contains(tile) && Reaches(w, tile))
                    {
                        pick = tile;
                        break;
                    }
                if (pick is not (int, int) chosen)
                {
                    leftOver.Add(w);
                    continue;
                }
                reserved.Add(chosen);
                sent.Add((w, chosen));
            }
            if (leftOver.SetEquals(refused))
                break;
            refused = leftOver;
        }
        var left = going.Where(refused.Contains).Select(w => w.Name).ToList();
        if (sent.Count == 0)
            return going.Any(w => tiles.Count > 0 && Reaches(w, tiles[0])) ? "No room there." : "Can't reach that.";
        foreach (var (w, (tx, ty)) in sent)
        {
            w.CommandTo = Ground is null ? ((double)tx, (double)ty) : Ground.Centre(tx, ty);
            w.Lacking = null;
            Urge(w);
        }
        return left.Count == 0 ? null : string.Join(", ", left) + (left.Count == 1 ? " has" : " have") + " no room there.";
    }

    // The tile a colonist under command holds: where they were sent, or where they stand.
    static (int X, int Y) TileOfPlace(Worker w)
    {
        var (px, py) = w.CommandTo ?? (w.X, w.Y);
        return Ground.TileOf(px, py);
    }

    // The tiles round (x, y), nearest first: the tile itself, then ring after ring (each ring row by row), up to
    // `SpreadTiles` away. Only tiles that can be walked on (on a ground; without one, any).
    IEnumerable<(int X, int Y)> SpreadOrder(int x, int y)
    {
        for (int r = 0; r <= SpreadTiles; r++)
            for (int ty = y - r; ty <= y + r; ty++)
                for (int tx = x - r; tx <= x + r; tx++)
                    if (Math.Max(Math.Abs(tx - x), Math.Abs(ty - y)) == r
                        && (Ground is not Ground g || g.Open(tx, ty) && !g.Water(tx, ty)))
                        yield return (tx, ty);
    }

    // Whether a colonist can walk to a tile from where they stand.
    bool Reaches(Worker w, (int X, int Y) tile)
    {
        if (Ground is not Ground g)
            return true;
        var (wx, wy) = Ground.TileOf(w.X, w.Y);
        return g.CanReach(wx, wy, tile.X, tile.Y);
    }

    /// <summary>
    /// A think under command (from `Live`): true if they stay under command (and do nothing more this think); false if
    /// they have just left it at the command limit, to see to the need like anyone else. Sent somewhere, they walk on;
    /// there, they stand. A way gone since they were sent (a wall built across it) leaves them where they are.
    /// </summary>
    bool Commanded(Worker w)
    {
        if (AtCommandLimit(w) is string need)
        {
            EndCommand(w);
            w.LeftCommand = need;                          // the notice (Inspect.Alerts), until the need is seen to
            Note("left command", w.Name);                  // something to talk about (step 25b)
            return false;
        }
        EndOuting(w, interrupted: true);
        if (w.CommandTo is var (tx, ty))
        {
            if (double.IsPositiveInfinity(Far(w.X, w.Y, tx, ty)))
            {
                w.CommandTo = null;
                w.Lacking = "can't reach where they were sent";
            }
            else if (Walk(w, tx, ty))
                w.CommandTo = null;                        // there: they stand
        }
        return true;
    }

    // ---- Directed work (step 29b) ---------------------------------------------------------------------------------

    /// <summary>
    /// The jobs on tile (x, y) a colonist could be sent to (step 29b): the building of a project covering it (a
    /// building under way, or a tree marked for felling) and the work of a workshop standing on it (an order being
    /// made), oldest first; with `carried` false (the default), only those nobody is carrying goods for. Hauls and
    /// boiling are not given this way (`Directable`).
    /// </summary>
    public List<Job> JobsAt(int x, int y, bool carried = false) =>
        jobs.Values.Where(j => (carried || !InHand(j)) && j.Kind switch
        {
            JobKind.Build => Covers(projects[j.Site!.Value.Value], x, y),
            JobKind.Craft => Ground.TileOf(sites[j.Site!.Value.Value].X, sites[j.Site!.Value.Value].Y) == (x, y),
            _ => false,
        }).OrderBy(j => j.Id.Value).ToList();

    /// <summary>
    /// Sends a colonist to do the work on tile (x, y) next (step 29b, library Review 46 C7): ahead of the job
    /// allocation, at any hour of their schedule. Returns null if they were sent, or why not, in the player's words.
    ///
    /// Refused if there is no work there yet (a building still waiting for its materials, a workshop without an
    /// order or without its inputs), if they may not do that kind of work (the Work panel), cannot reach it, are
    /// collapsed or stopped, carry goods for another job, or have a need at the command limit; a paused building is
    /// refused too. Otherwise what they were doing is put down as when taken under command (its progress kept), and
    /// the job is theirs, taken from whoever had it (who chooses again). They do it before anything else, needs
    /// below the command limit included; then they choose as usual. Under command they stay under command, and
    /// stand where they finished.
    /// </summary>
    public string? Direct(ColonistId id, int x, int y)
    {
        var w = workers[id.Value];
        var here = JobsAt(x, y);
        // (Building and workshop jobs carry no goods today, only hauls and boiling do, so the second answer can't
        // come yet: it is there so a job kind that carries goods later is refused with its reason, not moved to.)
        if (here.Count == 0)
            return JobsAt(x, y, carried: true).Count > 0 ? "Someone is already carrying goods for that." : "Nothing to do there yet.";
        if (w.Collapsed != null)
            return w.Name + " has collapsed.";
        if (w.Stopped)
            return w.Name + " is stopped.";
        if (AtCommandLimit(w) is string need)
            return w.Name + " is too " + NeedWord(need) + " to take orders.";
        if (w.Job is TaskId mine && jobs[mine.Value] is var holding && InHand(holding))
            return w.Name + " is carrying goods for another job.";
        var allowed = here.Where(j => !w.Forbidden.Contains(KindOf(j))).ToList();
        if (allowed.Count == 0)
            return w.Name + " may not do this work (the Work panel).";
        var open = allowed.Where(j => !(j.Kind == JobKind.Build && projects[j.Site!.Value.Value].Paused)).ToList();
        if (open.Count == 0)
            return "That building is paused.";
        // Their own job first, if it is here; else one nobody has, else one someone else has.
        var job = open.FirstOrDefault(j => j.Id == w.Job) ?? open.FirstOrDefault(j => j.Worker == null) ?? open[0];
        var (sx, sy) = Spot(job);
        if (double.IsPositiveInfinity(Far(w.X, w.Y, sx, sy)))
            return w.Name + " can't reach it.";
        // What they were doing stops (as when taken under command); their own job here they simply keep.
        EndOuting(w, interrupted: true);
        if (w.Personal is Personal p)
        {
            if (p.Claim is ReservationId claim)
                Stocks.Release(claim);
            w.Personal = null;
        }
        w.Asleep = false;
        w.OnBedroll = false;
        w.Lacking = null;
        w.BetweenSince = null;
        w.CommandTo = null;                                // under command: no walking off elsewhere
        if (w.Job != job.Id)
        {
            if (w.Job is TaskId old)
                Reopen(jobs[old.Value], w);
            if (job.Worker is ColonistId other && other != w.Id)
            {
                var them = workers[other.Value];
                Reopen(job, them);
                Urge(them);
            }
            w.Job = job.Id;
            job.Worker = w.Id;
            job.Step = Step.Going;
        }
        w.Directed = true;
        w.Heading = null;
        w.ActionDue = null;
        Urge(w);
        return null;
    }

    /// <summary>
    /// A think with a job given by the player (from `Live`): true if they get on with it (nothing for themselves, no
    /// free time); false once a need has reached the command limit: the job is then an ordinary one again (put down,
    /// or a delivery finished, by the usual rules), they leave command too, and see to the need.
    /// </summary>
    bool GetsOnWithDirected(Worker w)
    {
        if (w.Job is null)
        {
            w.Directed = false;
            return false;
        }
        if (AtCommandLimit(w) is string need)
        {
            w.Directed = false;
            if (w.CommandSince != null)
            {
                EndCommand(w);
                w.LeftCommand = need;
            }
            return false;
        }
        EndOuting(w, interrupted: true);
        return true;
    }

    /// <summary>The kinds of job the player can send someone to (step 29b): building (felling too) and a workshop's
    /// work.</summary>
    public static bool Directable(JobKind kind) => kind is JobKind.Build or JobKind.Craft;

    /// <summary>"hunger" → "hungry", for the player's words.</summary>
    public static string NeedWord(string need) => need switch
    {
        "hunger" => "hungry",
        "thirst" => "thirsty",
        "fatigue" => "tired",
        _ => need,
    };
}
