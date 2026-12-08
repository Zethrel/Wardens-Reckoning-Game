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
/// They arrive in the clearing at the middle of the site's map.
///
/// **Leaving.** Called back, or when its days are used up or its food or water is down to the way home (WhyHome),
/// the party leaves the site with whatever it carries (`Leave`), and walks home across the world map. The visit is
/// over: what was put down there stays behind, and the site's map is made again, the same, the next time.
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

    // A party reaches where it headed: a visit is made for the site, and the party moves in.
    void Visit(Expedition expedition, ExportedWorld world)
    {
        var (cx, cy) = expedition.Destination;
        var map = LocalMaker.Make(world, cx, cy, content.Local);
        // Its own seed (for its own dice), from the colony's and the expedition's number; its own ground; the same time
        // and numbers as home.
        var site = new Colony(unchecked(colony.Seed * 1_000_003L + expedition.Id.Value * 4099L + cx * 131L + cy), colony.Now, content, colony.Ids);
        site.Join(null, colony.YearsBefore);
        site.Site = (cx, cy);
        site.WorldSize = world.Size;
        var ground = Ground.FromMap(map, content);
        site.Lay(ground);
        var siteWork = site.Work!;
        siteWork.Cold = map.Biome != null && content.Water.ColdBiomes.Contains(map.Biome);
        // The colony's own schedules go along, so each keeps theirs.
        foreach (var schedule in ownSchedules.Values)
            siteWork.PutSchedule(schedule);
        var used = new HashSet<(int, int)>();
        var (mx, my) = Founding.OpenNear(ground, map.Size / 2, map.Size / 2, used);
        // Water to drink, as at a founding: on the nearest bank, if the map has fresh water.
        if (map.FreshWater && Founding.Bank(ground, map, mx, my, used) is var (bx, by))
            siteWork.AddSpring(bx + 0.5, by + 0.5, Founding.WaterName(map.Water), kind: Founding.KindOf(map.Water));
        colony.AddVisit(expedition.Id, site);
        var operation = colony.Ids.Next<OperationId>();
        foreach (var member in expedition.Members)
        {
            var w = away[member.Value];
            away.Remove(member.Value);
            var arms = Stocks.Hand(operation, colony.Now.Tick, w.Arms);
            site.Stocks.Take(operation, colony.Now.Tick, arms);
            var (x, y) = Founding.OpenNear(ground, mx, my, used);
            w.Expedition = null;                        // there, it is their colony (home keeps the expedition)
            siteWork.Join(w, x + 0.5, y + 0.5);
        }
        expedition.Camping = false;
        expedition.Stage = ExpeditionStage.There;
        siteWork.Asks();
        Log(expedition, "reached (" + cx + ", " + cy + ") and made camp.");
    }

    // The party leaves its site for home, with what it carries: back among the colonists away, on the world map.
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
