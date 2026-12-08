// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using WardensReckoning.World;

namespace WardensReckoning.Colony;

/// <summary>
/// A party at the place it headed (step 44c2b, library Review 60 E5 and E11): the site's local map, made by the game
/// (LocalMaker), playable while the colony goes on at home. "Two maps at once."
///
/// **The visit is a colony of its own.** When a party reaches the cell it headed for, a new Colony is made for the
/// site (`Visit`): its ground from the cell's local map, the same content, the same time, and the same identifier
/// counters as the colony at home, so nothing is ever numbered twice. The colony at home runs it on, second by
/// second, with itself (Colony.Run). There the party lives as at home: it eats and drinks from its packs, sleeps,
/// and can be commanded; there are no stores there, only what they carry.
///
/// **Moving between the two.** A colonist is moved, not copied: taken out of the one colony's work and put into the
/// other's, with their arms (Stocks.Hand and Stocks.Take, so each colony's ledger says the goods left or arrived).
/// They arrive at the edge of the site's map they came from, and wait there under command (step 54, library Review 63
/// G1).
///
/// **Leaving.** Called back, sent on, or when its days are used up or its food or water is down to the way home
/// (WhyHome), the party walks to the edge toward its next step (step 54, `WalkOut`), then leaves the site with whatever
/// it carries (`Leave`), and walks on across the world map. What was put down there stays behind; the site is kept for
/// a while if anything is left there (step 50, library Review 62 F1).
/// </summary>
public sealed partial class Work
{
    /// <summary>The party of an expedition, with the stocks each member's arms are in: at home's (on the world map, the
    /// colonists away) or at its visit's.</summary>
    internal List<(Worker Worker, Stocks Stocks)> PartyOf(Expedition expedition)
    {
        if (colony.VisitOf(expedition.Id) is Colony site)
            return expedition.Members.Select(m => (site.Work!.workers[m.Value], site.Stocks)).ToList();
        return expedition.Members.Select(m => (away[m.Value], Stocks)).ToList();
    }

    // A party reaches where it headed: a visit is made for the site (or the site kept from before is taken up again,
    // step 50), and the party moves in.
    void Visit(Expedition expedition, ExportedWorld world)
    {
        var (cx, cy) = expedition.Destination;
        // A site kept from an earlier visit (step 50, library Review 62 F1): caught up on the days away, and taken up
        // again if anything is left of it; otherwise it is gone and the site is made afresh.
        Colony? site = null;
        string found = "";
        if (colony.Unkeep((cx, cy)) is Colony kept && colony.Now.Tick - kept.Now.Tick <= KeptTicks)
        {
            long since = colony.Now.Tick - kept.Now.Tick;
            var (spoiled, taken) = CatchUp(kept, world);
            int days = (int)(since / Calendar.TicksPerDay);
            string ago = days == 0 ? "earlier today" : days == 1 ? "a day ago" : days + " days ago";
            if (Worth(kept))
            {
                site = kept;
                found = "found its camp as it was left " + ago
                    + (spoiled + taken == 0 ? "." : ": " + Counted(spoiled, "spoiled") + (spoiled > 0 && taken > 0 ? ", " : "") + Counted(taken, "taken by others") + ".");
            }
            else
                found = "found nothing left of its camp.";
        }
        LocalMap? map = null;
        if (site == null)
        {
            map = LocalMaker.Make(world, cx, cy, content.Local);
            // Its own seed (for its own dice), from the colony's and the expedition's number; its own ground; the same
            // time and numbers as home.
            site = new Colony(unchecked(colony.Seed * 1_000_003L + expedition.Id.Value * 4099L + cx * 131L + cy), colony.Now, content, colony.Ids);
            site.Join(null, colony.YearsBefore);
            site.Site = (cx, cy);
            site.WorldSize = world.Size;
            site.Lay(Ground.FromMap(map, content));
            site.Work!.Cold = map.Biome != null && content.Water.ColdBiomes.Contains(map.Biome);
        }
        var ground = site.Ground!;
        var siteWork = site.Work!;
        // The colony's own schedules go along, so each keeps theirs.
        foreach (var schedule in ownSchedules.Values)
            siteWork.PutSchedule(schedule);
        var used = new HashSet<(int, int)>();
        var (mx, my) = Founding.OpenNear(ground, ground.Width / 2, ground.Height / 2, used);
        // Water to drink on a new site, as at a founding: on the nearest bank, if the map has fresh water.
        if (map != null && map.FreshWater && Founding.Bank(ground, map, mx, my, used) is var (bx, by))
            siteWork.AddSpring(bx + 0.5, by + 0.5, Founding.WaterName(map.Water), kind: Founding.KindOf(map.Water));
        colony.AddVisit(expedition.Id, site);
        // They come in at the edge facing the way they came (step 54, library Review 63 G1): the side of the map the
        // last step on the world map came from, on open ground that connects to the middle. With no step to tell (a
        // party waiting in the cell, told to make camp), in the middle.
        var (dx, dy) = expedition.At > 0 ? WorldStep(expedition.Way[expedition.At - 1], expedition.Way[expedition.At]) : (0, 0);
        var (ex, ey) = (dx, dy) == (0, 0) ? (mx, my) : EdgePoint(ground, -dx, -dy);
        var operation = colony.Ids.Next<OperationId>();
        foreach (var member in expedition.Members)
        {
            var w = away[member.Value];
            away.Remove(member.Value);
            var arms = Stocks.Hand(operation, colony.Now.Tick, w.Arms);
            site.Stocks.Take(operation, colony.Now.Tick, arms);
            var (x, y) = OpenNearReaching(ground, ex, ey, used, mx, my);
            w.Expedition = null;                        // there, it is their colony (home keeps the expedition)
            siteWork.Join(w, x + 0.5, y + 0.5);
            // They wait where they came in, under command, until the player moves them or lets them go (G1).
            siteWork.TakeCommand(w.Id);
        }
        expedition.Camping = false;
        expedition.Stage = ExpeditionStage.There;
        siteWork.Asks();
        Log(expedition, "reached (" + cx + ", " + cy + ")" + ((dx, dy) == (0, 0) ? " and waits in the middle of the site." : " and waits at the " + SideName(-dx, -dy) + " edge of the site."));
        if (found != "")
            Log(expedition, found);
        Tell(expedition.Name + " waits under command where it came in: move them, or release them to make camp.");
    }

    // ---- Edges (step 54, library Review 63 G1) -----------------------------------------------------------------------

    /// <summary>How long a party walking off its site may take before it leaves where it stands (step 54): 3 hours.</summary>
    public const int WalkOutTicks = 3 * Calendar.TicksPerHour;

    // A party on its site's map starts walking off it: from the next minute it walks to the edge (WalkOut). Nothing
    // happens to a party not on a site's map; one already walking goes on (to the edge of its new way, if that changed).
    void StartWalkingOut(Expedition expedition)
    {
        if (colony.VisitOf(expedition.Id) != null)
            expedition.WalkingOut ??= colony.Now.Tick;
    }

    // Each minute while a party walks off its site (step 54, Review 63 G1): each member, under command, is sent to the
    // edge toward its next step on the world map (the middle of that side, or its corner for a slant). Once everyone is
    // there (within SpreadTiles and one of it) or cannot reach it, or after WalkOutTicks, the party leaves (Leave). A
    // member out of command (collapsed, or a need at the command limit) is taken under command again when they can be.
    void WalkOut(Expedition expedition, Colony site, long since)
    {
        var siteWork = site.Work!;
        var ground = site.Ground!;
        var (dx, dy) = expedition.At + 1 < expedition.Way.Count ? WorldStep(expedition.Way[expedition.At], expedition.Way[expedition.At + 1]) : (0, 1);
        var (px, py) = EdgePoint(ground, dx, dy);
        var (ox, oy) = Founding.OpenNear(ground, px, py, new HashSet<(int, int)>());
        bool Near(double x, double y) => Math.Max(Math.Abs(Math.Floor(x) - ox), Math.Abs(Math.Floor(y) - oy)) <= SpreadTiles + 1;
        bool all = true;
        foreach (var member in expedition.Members)
        {
            var w = siteWork.workers[member.Value];
            var (tx, ty) = Ground.TileOf(w.X, w.Y);
            if (Near(w.X, w.Y) || !ground.CanReach(tx, ty, ox, oy))
                continue;                                   // there, or cannot get there: leaves from where they stand
            all = false;
            if (w.Collapsed != null || w.CommandSince == null && siteWork.TakeCommand(w.Id) != null)
                continue;                                   // cannot walk now
            if (w.CommandTo is not var (cx, cy) || !Near(cx, cy))
                siteWork.Send(new[] { w.Id }, ox, oy);
        }
        if (all || colony.Now.Tick - since >= WalkOutTicks)
        {
            expedition.WalkingOut = null;
            Leave(expedition);
            if (expedition.Stage == ExpeditionStage.Homeward && expedition.Way.Count == 1)
                Arrive(expedition);
        }
    }

    /// <summary>The direction of a step on the world map from one cell to the next: each of x and y -1, 0 or 1.</summary>
    internal static (int Dx, int Dy) WorldStep((int X, int Y) from, (int X, int Y) to) => (Math.Sign(to.X - from.X), Math.Sign(to.Y - from.Y));

    /// <summary>The side of a map in direction (dx, dy): "north", "south-east" and so on (north is up, y smaller).</summary>
    internal static string SideName(int dx, int dy)
    {
        string ns = dy < 0 ? "north" : dy > 0 ? "south" : "", we = dx < 0 ? "west" : dx > 0 ? "east" : "";
        return ns != "" && we != "" ? ns + "-" + we : ns + we;
    }

    /// <summary>The tile at the middle of the side of `ground` in direction (dx, dy), or its corner for a slant.</summary>
    internal static (int X, int Y) EdgePoint(Ground ground, int dx, int dy) =>
        (dx < 0 ? 0 : dx > 0 ? ground.Width - 1 : ground.Width / 2, dy < 0 ? 0 : dy > 0 ? ground.Height - 1 : ground.Height / 2);

    // The open tile nearest (x, y), not yet used, from which (gx, gy) can be reached on foot (so nobody arrives on a
    // patch cut off by water); if there is none, the nearest open one (Founding.OpenNear).
    static (int X, int Y) OpenNearReaching(Ground ground, int x, int y, HashSet<(int, int)> used, int gx, int gy)
    {
        for (int r = 0; r < Math.Max(ground.Width, ground.Height); r++)
            for (int ty = y - r; ty <= y + r; ty++)
                for (int tx = x - r; tx <= x + r; tx++)
                    if (Math.Max(Math.Abs(tx - x), Math.Abs(ty - y)) == r && ground.Open(tx, ty) && !used.Contains((tx, ty))
                        && ground.CanReach(tx, ty, gx, gy))
                    {
                        used.Add((tx, ty));
                        return (tx, ty);
                    }
        return Founding.OpenNear(ground, x, y, used);
    }

    static string Counted(int units, string what) => units == 0 ? "" : units + (units == 1 ? " thing " : " things ") + what;

    // The party leaves its site for home, with what it carries: back among the colonists away, on the world map. The
    // site is kept, paused, if anything lies or stands there (step 50, F1).
    void Leave(Expedition expedition)
    {
        if (colony.VisitOf(expedition.Id) is not Colony site)
            return;
        var siteWork = site.Work!;
        var operation = colony.Ids.Next<OperationId>();
        foreach (var member in expedition.Members)
        {
            var w = siteWork.workers[member.Value];
            siteWork.Detach(w);
            // Whatever they still had claimed in their arms (food for a meal they were starting, say) is let go.
            foreach (var claim in site.Stocks.Reservations.Where(r => r.Inventory == w.Arms).Select(r => r.Id).ToList())
                site.Stocks.Release(claim);
            Stocks.Take(operation, colony.Now.Tick, site.Stocks.Hand(operation, colony.Now.Tick, w.Arms));
            w.Expedition = expedition.Id;
            away[member.Value] = w;
        }
        colony.RemoveVisit(expedition.Id);
        if (Worth(site))
        {
            colony.Keep(site);
            Log(expedition, "left its camp at (" + site.Site!.Value.X + ", " + site.Site.Value.Y + "); what is there is kept for "
                + content.KeptSiteDays + " days.");
        }
    }

    // ---- Kept sites (step 50, library Review 62 F1) ------------------------------------------------------------------

    // How long a left site is kept, in ticks.
    long KeptTicks => (long)content.KeptSiteDays * Calendar.TicksPerDay;

    /// <summary>Whether anything of the party's is left at a site: goods lying anywhere (not counting the water a
    /// spring gives), a stockpile, or anything built or marked to be built. A site with nothing is not kept.</summary>
    internal static bool Worth(Colony site) =>
        site.Ground?.Pieces.Any() == true || site.Stocks.Piles.Any()
        || site.Stocks.Inventories.Any(i => !i.SourceOnly && i.Goods.Count > 0);

    /// <summary>
    /// A kept site catches up on the days it waited (step 50, F1), as if they had passed, though nothing ran: each
    /// morning in between, its food spoils (Spoil, as every morning), and others take a share of what lies there
    /// unclaimed, each thing by chance (`TakenShare`: more the nearer a living settlement). Its clock then stands at
    /// the colony's again. Gives the things spoiled and taken.
    /// </summary>
    internal (int Spoiled, int Taken) CatchUp(Colony site, ExportedWorld? world)
    {
        var siteWork = site.Work!;
        long before = site.Stocks.Ledger.Count;
        double share = world == null || site.Site is not (int, int) cell ? 0 : TakenShare(world, cell);
        var dice = site.DiceFor("kept site");
        // The first morning after it was left, then each one up to now.
        long morning = site.Now.AbsoluteDay * Calendar.TicksPerDay + (long)Autosave.MorningMinute * Calendar.TicksPerMinute;
        if (morning <= site.Now.Tick)
            morning += Calendar.TicksPerDay;
        for (; morning <= colony.Now.Tick; morning += Calendar.TicksPerDay)
        {
            site.SetNow(new Moment(morning));
            siteWork.Spoil();
            if (share <= 0)
                continue;
            foreach (var inventory in site.Stocks.Inventories.Where(i => !i.SourceOnly).ToList())
                foreach (string good in inventory.Goods.Keys.ToList())
                {
                    int free = site.Stocks.Free(inventory.Id, good), gone = 0;
                    for (int unit = 0; unit < free; unit++)
                        if (dice.Chance(share))
                            gone++;
                    if (gone > 0)
                        site.Stocks.Lose(colony.Ids.Next<OperationId>(), morning, inventory.Id, good, gone);
                }
        }
        site.SetNow(colony.Now);
        var lines = site.Stocks.Ledger.Skip((int)before).ToList();
        return (lines.Where(e => e.Change == Change.Spoiled).Sum(e => e.Amount), lines.Where(e => e.Change == Change.Taken).Sum(e => e.Amount));
    }

    /// <summary>The share of each free thing at a kept site in world cell `cell` taken in a day (step 50, F1): content's
    /// KeptSiteTakenPerDay beside a living settlement (in the same cell or the next), falling off in a straight line
    /// to none KeptSiteTakenReach cells away (counting cells across or on the slant alike); 0 without a world
    /// running.</summary>
    public double TakenShare(ExportedWorld world, (int X, int Y) cell)
    {
        if (colony.World is not WardensReckoning.Sim.Game game)
            return 0;
        int nearest = int.MaxValue;
        for (int i = 0; i < world.Towns.Count; i++)
            if (world.Town(i, game.Year) is TownState state && !state.Ruined)
                nearest = Math.Min(nearest, Math.Max(Math.Abs(world.Towns[i].X - cell.X), Math.Abs(world.Towns[i].Y - cell.Y)));
        if (nearest == int.MaxValue)
            return 0;
        double reach = content.KeptSiteTakenReach;
        return content.KeptSiteTakenPerDay * Math.Clamp((reach - Math.Max(0, nearest - 1)) / reach, 0, 1);
    }

    // Each morning at home: kept sites older than content.KeptSiteDays are gone.
    void ForgetOldSites()
    {
        foreach (var (cell, site) in colony.KeptSites.ToList())
            if (colony.Now.Tick - site.Now.Tick > KeptTicks)
                colony.Unkeep(cell);
    }

    /// <summary>A colonist from another map joins this colony's work at (`x`, `y`) (step 44c2b): they think at once.</summary>
    internal void Join(Worker w, double x, double y)
    {
        w.X = x;
        w.Y = y;
        Stocks[w.Arms].X = x;
        Stocks[w.Arms].Y = y;
        w.Asleep = false;
        w.OnBedroll = false;
        w.Heading = null;
        w.ActionDue = null;
        if (ScheduleOf(w.Schedule) == null)
            w.Schedule = content.DefaultSchedule;
        w.NextThink = colony.Now.Tick + 1;
        workers[w.Id.Value] = w;
    }

    /// <summary>
    /// A colonist leaves this colony's work for another map (an expedition stepping off the map, or a party leaving
    /// its site): whatever they were doing ends, and they leave every squad. A job with goods in their arms goes with
    /// the goods (it is over: they keep the goods); any other job goes back to be taken by someone else.
    /// </summary>
    internal void Detach(Worker w)
    {
        EndCommand(w);
        EndOuting(w, interrupted: true);
        if (w.Personal is Personal p)
        {
            if (p.Claim is ReservationId claim)
                Stocks.Release(claim);
            w.Personal = null;
        }
        if (w.Job is TaskId t && jobs.TryGetValue(t.Value, out var job))
        {
            if (InHand(job))
            {
                foreach (var claim in job.Claims)
                    Stocks.Release(claim);
                jobs.Remove(t.Value);
                w.Job = null;
                w.Directed = false;
            }
            else
                Reopen(job, w);
        }
        w.Heading = null;
        w.ActionDue = null;
        w.NextThink = long.MaxValue;                    // nothing to decide away (until they join a colony again)
        w.BetweenSince = null;
        w.WorkedAt = null;
        w.Asleep = false;
        w.OnBedroll = false;
        foreach (var squad in squads.Values)
            squad.members.Remove(w.Id.Value);
        workers.Remove(w.Id.Value);
    }
}
