// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using WardensReckoning.World;

namespace WardensReckoning.Colony;

/// <summary>What sending a party on to a new cell would take (step 49, `Work.SendOnPlan`): the days of the new way
/// out, the days home from there (the way it came), and the days of food and water it carries. `Short` names what
/// would not last, or is null.</summary>
public sealed record SendOnPlan(double OutDays, double HomeDays, double FoodDays, double WaterDays, string? Short);

/// <summary>
/// Sending an expedition on, and naming it (step 49, library Review 61 X2 and X3).
///
/// **Sending on.** A party out on the world map, on its way out or home, or at its site, can be sent on to another cell
/// without coming home first. It leaves its site's map if it is on one (as when called back, with what it carries),
/// and from the cell it is in takes the cheapest way by land to the new cell. Its way home stays the way it came: the
/// way so far, and the new way, walked back. Its days planned become the days used so far, the new way out and the way
/// home from there, and the days to spare first chosen; the return rules (WhyHome) stay as they were.
///
/// **Names.** An expedition may be named when planned, or renamed later: up to 32 characters; names need not be
/// unique. Its journal entries follow it to the new name.
/// </summary>
public sealed partial class Work
{
    /// <summary>The longest name an expedition may have.</summary>
    public const int NameLength = 32;

    // What is wrong with a name the player gave, or null (null or blank: no name given, which is fine).
    static string? NameProblem(string? name) =>
        name != null && name.Trim().Length > NameLength ? "A name is " + NameLength + " letters at most." : null;

    /// <summary>Renames expedition `id` (step 49); its journal entries follow. Returns why not, or null.</summary>
    public string? Rename(CaravanId id, string name)
    {
        if (!expeditions.TryGetValue(id.Value, out var expedition))
            throw new ArgumentException("no expedition " + id.Value, nameof(id));
        if (string.IsNullOrWhiteSpace(name))
            return "A name needs at least one letter.";
        if (NameProblem(name) is string bad)
            return bad;
        expedition.Name = name.Trim();
        for (int i = 0; i < journal.Count; i++)
            if (journal[i].Of == id)
                journal[i] = journal[i] with { Expedition = expedition.Name };
        return null;
    }

    // The way it came, from the colony's cell to the cell it is in now (on its way home, its way walked back).
    static List<(int X, int Y)> Trail(Expedition e) => e.Stage == ExpeditionStage.Homeward
        ? e.Way.Skip(e.At).Reverse().ToList()
        : e.Way.Take(e.At + 1).ToList();

    /// <summary>What sending expedition `id` on to `to` would take, or why it cannot be sent there (step 49).</summary>
    public (SendOnPlan? Plan, string? Why) SendOnPlan(CaravanId id, (int X, int Y) to)
    {
        if (!expeditions.TryGetValue(id.Value, out var e))
            throw new ArgumentException("no expedition " + id.Value, nameof(id));
        if (e.Stage is not (ExpeditionStage.Away or ExpeditionStage.There or ExpeditionStage.Homeward) || e.Way.Count == 0
            || WorldMap == null || e.Cell is not var (cx, cy))
            return (null, e.Name + " is not out on the world map.");
        if (to.X < 0 || to.Y < 0 || to.X >= colony.WorldSize || to.Y >= colony.WorldSize)
            return (null, "That is off the world.");
        if (to == (cx, cy))
            return (null, e.Name + " is there already.");
        if (to == colony.Site)
            return (null, "That is home: call it back instead.");
        if (FindWay((cx, cy), to) is not { Count: > 1 } way)
            return (null, "There is no way by land to (" + to.X + ", " + to.Y + ").");
        var trail = Trail(e);
        var whole = trail.Concat(way.Skip(1)).ToList();
        double outDays = WayDays(way) ?? 0, homeDays = WayDays(whole) ?? 0;
        var party = PartyOf(e);
        double DaysOf(string good, int perDay) => party.Sum(p => p.Stocks.Free(p.Worker.Arms, good)) / (double)(perDay * party.Count);
        double food = DaysOf(content.Eat.Good, RationsPerDay), water = DaysOf(content.Drink.Good, WaterPerDay);
        // As WhyHome: what they carry should last the way there and home, with half a day to spare.
        string? @short = food <= outDays + homeDays + 0.5 ? "food" : water <= outDays + homeDays + 0.5 ? "water" : null;
        return (new SendOnPlan(outDays, homeDays, food, water, @short), null);
    }

    /// <summary>Sends expedition `id` on to `to` (step 49, library Review 61 X2): to make camp there (onto the site's
    /// map, "Make camp here"), or, with `camp` false, to wait there on the world map ("Go here", step 54, library Review
    /// 63 G4). Returns why not, or null.</summary>
    public string? SendOn(CaravanId id, (int X, int Y) to, bool camp = true)
    {
        var (plan, why) = SendOnPlan(id, to);
        if (plan == null)
            return why;
        var e = expeditions[id.Value];
        StartWalkingOut(e);                             // off its site's map first, if it is on one (step 54: by an edge)
        e.Camp = camp;
        var trail = Trail(e);
        var way = FindWay(trail[^1], to)!;
        e.Way = trail.Concat(way.Skip(1)).ToList();
        e.At = trail.Count - 1;
        e.Along = 0;
        e.Destination = to;
        e.Stage = ExpeditionStage.Away;
        double used = e.Left is long left ? (colony.Now.Tick - left) / (double)Calendar.TicksPerDay : 0;
        e.PlannedDays = (int)Math.Ceiling(used + plan.OutDays + plan.HomeDays) + e.MarginDays;
        Log(e, "was sent on to (" + to.X + ", " + to.Y + ")" + (camp ? "." : ", to wait there."));
        return null;
    }

    /// <summary>A party waiting on the world map where it went ("Go here") makes camp there: onto the site's map (step
    /// 54, library Review 63 G4, "Make camp here" on its own cell). Returns why not, or null.</summary>
    public string? MakeCamp(CaravanId id)
    {
        if (!expeditions.TryGetValue(id.Value, out var e))
            throw new ArgumentException("no expedition " + id.Value, nameof(id));
        if (colony.VisitOf(id) != null)
            return e.Name + " has made camp there already.";
        if (e.Stage != ExpeditionStage.There || e.Way.Count == 0)
            return e.Name + " is not waiting there.";
        if (WorldMap is not ExportedWorld world || content.Local.Ground.Count == 0)
            return "Sites can't be made on this world.";
        e.Camp = true;
        Visit(e, world);
        TurnHomeIfNeeded(e);
        return null;
    }
}
