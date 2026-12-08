// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
namespace WardensReckoning.Colony;

/// <summary>A meeting place (step 44b1, library Review 60 E1): an area the player marks, where an expedition's party
/// gathers with what it takes before it sets off. Its number, its name ("Meeting place 1") and the tiles it covers.</summary>
public sealed record MeetingPlace(BuildingId Id, string Name, Area Area);

/// <summary>An entry in the expeditions' journal (step 44b3): when, which expedition, and what happened ("found Omyze
/// at (52, 55).").</summary>
/// <summary>An entry in the expeditions' journal: when, the expedition's name, what happened, and (step 49) the
/// expedition's number, so a renamed expedition's entries follow its new name.</summary>
public sealed record JournalEntry(long Tick, string Expedition, string Text, CaravanId? Of = null);

/// <summary>Where an expedition is (step 44b1).</summary>
public enum ExpeditionStage
{
    /// <summary>Its supplies are being carried to the meeting place; the members go on with their work.</summary>
    Packing,
    /// <summary>Everything is there: the members drop what they are doing and come to the meeting place.</summary>
    Gathering,
    /// <summary>All are there: they shoulder the packs and walk together to the edge of the map.</summary>
    Leaving,
    /// <summary>Off the map, on its way across the world map to where it heads (step 44b2).</summary>
    Away,
    /// <summary>Called back, or called off: the members walk to the meeting place and put down what they carry,
    /// and it is carried back to the stores.</summary>
    Back,
    /// <summary>Arrived where it headed: on the site's own map (step 44c2b, a visit), or waiting there on a world
    /// without local maps.</summary>
    There,
    /// <summary>On its way home across the world map (step 44b2): in at the edge it left by, then Back.</summary>
    Homeward,
}

/// <summary>
/// An expedition (step 44b1, library Review 60): who goes, where on the world map, what they take, how many days to
/// spare, whether they travel by daylight only, the meeting place they gather at, and where they are now. `Pack` is
/// the store at the meeting place its supplies are carried to (and what comes back is put down in); `Edge` and
/// `EdgeTile` the side of the map they leave by, and the tile there.
/// </summary>
public sealed class Expedition
{
    public CaravanId Id { get; init; }
    /// <summary>Its name: "Expedition 3", or one the player gave it (step 49, library Review 61 X3).</summary>
    public string Name { get; internal set; } = "";
    public List<ColonistId> Members { get; init; } = new();
    /// <summary>The world map's cell they head for (a new one when sent on, step 49).</summary>
    public (int X, int Y) Destination { get; internal set; }
    /// <summary>What they take: good and units.</summary>
    public SortedDictionary<string, int> Supplies { get; init; } = new(StringComparer.Ordinal);
    /// <summary>Days of food and water to spare, beyond the journey's estimate (Review 60 E4).</summary>
    public int MarginDays { get; init; }
    /// <summary>Travel by daylight only, camping at night (Review 60 E7; used from step 44b2).</summary>
    public bool DaylightOnly { get; init; }
    public BuildingId MeetingPlace { get; init; }
    public InventoryId Pack { get; internal set; }
    public ExpeditionStage Stage { get; internal set; }
    /// <summary>"north", "east", "south" or "west".</summary>
    public string Edge { get; init; } = "";
    public (int X, int Y) EdgeTile { get; init; }
    /// <summary>When it was planned, and when it left the map (null until then).</summary>
    public long Planned { get; init; }
    public long? Left { get; internal set; }

    /// <summary>Its way on the world map (step 44b2): the cells from the colony's to where it heads (homeward: back
    /// again), worked out when it is planned. Empty for a colony without a world.</summary>
    public List<(int X, int Y)> Way { get; internal set; } = new();
    /// <summary>The cell of `Way` it has reached, and how many kilometres it is on towards the next.</summary>
    public int At { get; internal set; }
    public double Along { get; internal set; }
    /// <summary>Camping: asleep for the night, or until rested (step 44b2).</summary>
    public bool Camping { get; internal set; }
    /// <summary>The days it was planned for (step 44b3): there and back, and the days to spare; 0 without a world.
    /// When the days out and the way home reach them, it turns home.</summary>
    public int PlannedDays { get; internal set; }
    /// <summary>Whether it makes camp where it heads (step 54, library Review 63 G4): true, it goes onto the site's map
    /// ("Make camp here", and every expedition planned); false, it waits there on the world map ("Go here").</summary>
    public bool Camp { get; internal set; } = true;
    /// <summary>Leaving its site's map (step 54, Review 63 G1): since when its party has been walking to the edge, or
    /// null.</summary>
    public long? WalkingOut { get; internal set; }

    /// <summary>The threats it has seen on its way, by number (and gone round).</summary>
    public SortedSet<int> ThreatsSeen { get; } = new();

    /// <summary>Where it is on the world map: the cell reached, or null for a colony without a world.</summary>
    public (int X, int Y)? Cell => Way.Count > 0 ? Way[At] : null;

    /// <summary>Off the map: on its way, there, or on its way home (step 44b2).</summary>
    public bool OffTheMap => Stage is ExpeditionStage.Away or ExpeditionStage.There or ExpeditionStage.Homeward;
}

/// <summary>
/// Expeditions (step 44b1, library Review 60, adopted 6 Dec 2026): the first part, from planning to walking off the map.
///
/// The player marks a **meeting place** (a zone, as a gathering place is) and plans an expedition: its members (one
/// colonist up to the whole colony, E8), a cell of the world map to head for, the food and water it takes (what one
/// person carries is limited: colony.json expedition_carry_kg, 35 kg, E15), days to spare and daylight-only travel.
///
/// Then, as the colony's own work, minute by minute (`Expeditions`): the supplies are carried from the stores to the
/// meeting place by whoever is free, as materials are to a building (**Packing**); when all is there the members come
/// to the meeting place (**Gathering**), each seeing first to an urgent need; when all are there, they share out the
/// supplies, each carrying their part in their arms, and walk together to the edge of the map on the side they head
/// for (**Leaving**: north, east, south or west, from the colony's cell to the one they head for, E1); there they
/// leave the map (**Away**). The colonists away are kept as they were, with what they carry, out of the colony's
/// work: until step 44b2 they wait there, as if time stood still for them.
///
/// The player may call an expedition off before it leaves, or back once it has left (step 44b3 brings them home by
/// themselves). Either way the members walk to the meeting place, put down what they carry, and it is carried back to
/// the stores (**Back**); then the expedition is over.
/// </summary>
public sealed partial class Work
{
    readonly SortedDictionary<long, MeetingPlace> meetingPlaces = new();
    readonly SortedDictionary<long, Expedition> expeditions = new();
    // The colonists away on an expedition, out of the colony's work (their state kept as it was).
    readonly SortedDictionary<long, Worker> away = new();

    /// <summary>The meeting places, in the order they were marked.</summary>
    public IReadOnlyCollection<MeetingPlace> MeetingPlaces => meetingPlaces.Values;

    /// <summary>The expeditions under way, in the order they were planned.</summary>
    public IReadOnlyCollection<Expedition> Expeditions => expeditions.Values;

    /// <summary>The colonists away from the colony on an expedition.</summary>
    public IReadOnlyCollection<Worker> Away => away.Values;

    /// <summary>A meeting place, an expedition, or a colonist away, from a save.</summary>
    internal void Put(MeetingPlace place) => meetingPlaces[place.Id.Value] = place;
    internal void Put(Expedition expedition) => expeditions[expedition.Id.Value] = expedition;
    internal void PutAway(Worker worker) => away[worker.Id.Value] = worker;

    /// <summary>The meeting place covering tile (x, y), if any.</summary>
    public MeetingPlace? MeetingPlaceAt(int x, int y) => meetingPlaces.Values.FirstOrDefault(m => m.Area.Covers(x, y));

    /// <summary>The expedition a colonist belongs to (home or away), or null.</summary>
    public Expedition? ExpeditionOf(ColonistId id) =>
        expeditions.Values.FirstOrDefault(e => e.Members.Contains(id));

    /// <summary>Whether a meeting place may cover `area`: every tile on the map, open ground, and not already in
    /// another meeting place. It may lie over a stockpile, a road or a gathering place.</summary>
    public Placement CheckMeetingPlace(Area area)
    {
        var ground = Ground ?? throw new InvalidOperationException("a meeting place needs ground to lie on");
        foreach (var (x, y) in area.Tiles)
        {
            if (!ground.Inside(x, y))
                return new Placement(false, "(" + x + ", " + y + ") is off the map.");
            if (!ground.Open(x, y))
                return new Placement(false, "(" + x + ", " + y + ") is not open ground.");
            if (MeetingPlaceAt(x, y) is MeetingPlace other)
                return new Placement(false, "(" + x + ", " + y + ") is already in " + other.Name + ".");
        }
        return new Placement(true);
    }

    /// <summary>A meeting place over `area`, if CheckMeetingPlace allows it, named "Meeting place 1", "Meeting place
    /// 2"... (the lowest number not in use).</summary>
    public (MeetingPlace? Place, Placement Placement) PlaceMeetingPlace(Area area)
    {
        var check = CheckMeetingPlace(area);
        if (!check.Ok)
            return (null, check);
        var names = meetingPlaces.Values.Select(m => m.Name).ToHashSet();
        int n = 1;
        while (names.Contains("Meeting place " + n))
            n++;
        var place = new MeetingPlace(colony.Ids.Next<BuildingId>(), "Meeting place " + n, area);
        meetingPlaces[place.Id.Value] = place;
        return (place, check);
    }

    /// <summary>Removes a meeting place, unless an expedition gathers there (it says so).</summary>
    public string? RemoveMeetingPlace(BuildingId id)
    {
        if (!meetingPlaces.TryGetValue(id.Value, out var place))
            throw new ArgumentException("no meeting place " + id.Value, nameof(id));
        if (expeditions.Values.FirstOrDefault(e => e.MeetingPlace == id) is Expedition used)
            return used.Name + " gathers at " + place.Name + ".";
        meetingPlaces.Remove(id.Value);
        return null;
    }

    // ---- Planning ---------------------------------------------------------------------------------------------------

    /// <summary>Rations one person eats in a day: a day's hunger (awake 16 hours, asleep 8) over what one eases.</summary>
    public int RationsPerDay => (int)Math.Ceiling(DayOf(content.Hunger) / content.Eat.Eases);

    /// <summary>Litres of water one person drinks in a day, the same way.</summary>
    public int WaterPerDay => (int)Math.Ceiling(DayOf(content.Thirst) / content.Drink.Eases);

    static double DayOf(NeedRule need) => 16 * need.PerHour + 8 * need.AsleepPerHour;

    /// <summary>How wide a world map cell is, in kilometres: from the world's export, or a small world's 1,000 km
    /// over its width; null without a world.</summary>
    public double? KmPerCell =>
        colony.World?.World.MetresPerCell is double m ? m / 1000
        : colony.WorldSize > 0 ? 1000.0 / colony.WorldSize : null;

    /// <summary>
    /// The days an expedition to `destination` needs, there and back, at colony.json expedition_km_per_day, rounded
    /// up, plus `margin`: along its way by land and slowed by the land (step 44b2), or in a straight line on open land
    /// without a world map to look at (the tests). Null without a site, or with no way by land.
    /// </summary>
    public int? DaysFor((int X, int Y) destination, int margin)
    {
        if (colony.Site is not var (sx, sy) || KmPerCell is not double km)
            return null;
        // With a world (step 44b2): along the way it would take, by its land; none: null.
        if (WorldMap != null)
            return FindWay((sx, sy), destination) is { } way && WayDays(way) is double road ? (int)Math.Ceiling(2 * road) + margin : null;
        double cells = Math.Sqrt((destination.X - sx) * (double)(destination.X - sx) + (destination.Y - sy) * (double)(destination.Y - sy));
        return (int)Math.Ceiling(2 * cells * km / content.ExpeditionKmPerDay) + margin;
    }

    /// <summary>The kilograms of `supplies`.</summary>
    public double Kilograms(IReadOnlyDictionary<string, int> supplies) =>
        supplies.Sum(s => s.Value * content.Goods[s.Key].MassKg);

    /// <summary>The side of the map a party heading for `destination` leaves by: "north", "east", "south" or "west"
    /// (the larger of the two steps from the colony's cell; east or west on a tie). Null without a world, or for the
    /// colony's own cell.</summary>
    public string? EdgeFor((int X, int Y) destination)
    {
        if (colony.Site is not var (sx, sy) || destination == (sx, sy))
            return null;
        int dx = destination.X - sx, dy = destination.Y - sy;
        return Math.Abs(dx) >= Math.Abs(dy) ? (dx > 0 ? "east" : "west") : (dy > 0 ? "south" : "north");
    }

    /// <summary>
    /// Plans an expedition (Review 60). Returns it, or why not in the player's words: no members, someone collapsed or
    /// already going, no such meeting place, a destination off the world or the colony's own cell, more than they can
    /// carry, or no way from the meeting place to that edge of the map. The supplies start being carried to the
    /// meeting place at once.
    /// </summary>
    public (Expedition? Expedition, string? Why) PlanExpedition(IReadOnlyList<ColonistId> members, (int X, int Y) destination,
        IReadOnlyDictionary<string, int> supplies, int marginDays, bool daylightOnly, BuildingId meetingPlace, string? name = null)
    {
        // A name the player gave (step 49, library Review 61 X3): optional; without one it is "Expedition N".
        if (NameProblem(name) is string bad)
            return (null, bad);
        var ground = Ground ?? throw new InvalidOperationException("an expedition needs ground to leave from");
        if (members.Count == 0)
            return (null, "Nobody is going.");
        if (members.Distinct().Count() != members.Count)
            return (null, "Someone is named twice.");
        foreach (var id in members)
        {
            if (!workers.TryGetValue(id.Value, out var w))
                return (null, "Colonist " + id.Value + " is not here.");
            if (w.Collapsed != null)
                return (null, w.Name + " has collapsed.");
            if (ExpeditionOf(id) is Expedition going)
                return (null, w.Name + " is already going with " + going.Name + ".");
        }
        if (!meetingPlaces.TryGetValue(meetingPlace.Value, out var place))
            return (null, "There is no such meeting place.");
        if (colony.Site == null || colony.WorldSize <= 0)
            return (null, "This colony has no world to set out into.");
        if (destination.X < 0 || destination.Y < 0 || destination.X >= colony.WorldSize || destination.Y >= colony.WorldSize)
            return (null, "That is off the world.");
        if (EdgeFor(destination) is not string edge)
            return (null, "That is where the colony is.");
        if (marginDays < 0)
            return (null, "The days to spare cannot be fewer than none.");
        foreach (var (good, units) in supplies)
        {
            if (!content.Goods.ContainsKey(good))
                throw new ArgumentException("no good \"" + good + "\" in the content", nameof(supplies));
            if (units < 0)
                return (null, "A supply cannot be fewer than none.");
        }
        double kg = Kilograms(supplies), most = members.Count * content.ExpeditionCarryKg;
        if (kg > most)
            return (null, "That is " + Math.Round(kg, 1) + " kg; " + members.Count + (members.Count == 1 ? " person carries " : " people carry ") + most + " kg at most.");
        var (mx, my) = Ground.Centre(place.Area.X + place.Area.Width / 2, place.Area.Y + place.Area.Height / 2);
        if (EdgeTile(ground, edge, mx, my) is not var (ex, ey))
            return (null, "There is no way from " + place.Name + " to the " + edge + " edge of the map.");
        // Its way on the world map (step 44b2), when the colony has a world: by land, round threats.
        var way = new List<(int X, int Y)>();
        if (WorldMap != null && colony.Site is var (sx, sy))
            way = FindWay((sx, sy), destination) ?? new List<(int X, int Y)>();
        if (WorldMap != null && way.Count == 0)
            return (null, "There is no way by land to (" + destination.X + ", " + destination.Y + ").");
        int number = 1;
        // A name not used before, by one under way or in the journal (step 44b3), so the journal never mixes two up.
        var names = expeditions.Values.Select(e => e.Name).Concat(journal.Select(j => j.Expedition)).ToHashSet();
        while (names.Contains("Expedition " + number))
            number++;
        name = string.IsNullOrWhiteSpace(name) ? "Expedition " + number : name.Trim();
        var expedition = new Expedition
        {
            Id = colony.Ids.Next<CaravanId>(), Name = name, Members = members.ToList(), Destination = destination,
            Supplies = new SortedDictionary<string, int>(supplies.Where(s => s.Value > 0).ToDictionary(s => s.Key, s => s.Value), StringComparer.Ordinal),
            MarginDays = marginDays, DaylightOnly = daylightOnly, MeetingPlace = meetingPlace,
            Pack = Stocks.Open(name + "'s packs at " + place.Name, Holder.Expedition, mx, my).Id,
            Stage = ExpeditionStage.Packing, Edge = edge, EdgeTile = (ex, ey), Planned = colony.Now.Tick, Way = way,
            PlannedDays = way.Count > 0 && WayDays(way) is double road ? (int)Math.Ceiling(2 * road) + marginDays : 0,
        };
        expeditions[expedition.Id.Value] = expedition;
        foreach (var id in members)
            workers[id.Value].Expedition = expedition.Id;
        Pack(expedition);
        return (expedition, null);
    }

    // The tile a party leaves the map by on `edge`: of the open tiles along that edge that can be reached from
    // (x, y), the nearest to it in a straight line (ties: the lowest column, then row). Null if none can be.
    static (int X, int Y)? EdgeTile(Ground ground, string edge, double x, double y)
    {
        var (fx, fy) = Ground.TileOf(x, y);
        IEnumerable<(int X, int Y)> along = edge switch
        {
            "north" => Enumerable.Range(0, ground.Width).Select(i => (i, 0)),
            "south" => Enumerable.Range(0, ground.Width).Select(i => (i, ground.Height - 1)),
            "west" => Enumerable.Range(0, ground.Height).Select(i => (0, i)),
            _ => Enumerable.Range(0, ground.Height).Select(i => (ground.Width - 1, i)),
        };
        return along.Where(t => ground.Open(t.X, t.Y) && !ground.Water(t.X, t.Y) && ground.CanReach(fx, fy, t.X, t.Y))
                    .OrderBy(t => (t.X + 0.5 - x) * (t.X + 0.5 - x) + (t.Y + 0.5 - y) * (t.Y + 0.5 - y))
                    .ThenBy(t => t.X).ThenBy(t => t.Y)
                    .Select(t => ((int X, int Y)?)t).FirstOrDefault();
    }

    // ---- Calling off and back -------------------------------------------------------------------------------------

    /// <summary>
    /// Calls an expedition off before it has left, or back once it has (step 44b1; 44b3 brings parties home by
    /// themselves). Before the packs are shouldered the members are free at once. After, they walk to the meeting
    /// place (a party away coming in at the tile it left by) and put down what they carry. What was packed is carried
    /// back to the stores. Returns why not, or null.
    /// </summary>
    public string? CallBack(CaravanId id)
    {
        if (!expeditions.TryGetValue(id.Value, out var expedition))
            throw new ArgumentException("no expedition " + id.Value, nameof(id));
        if (expedition.Stage is ExpeditionStage.Back or ExpeditionStage.Homeward)
            return expedition.Name + " is already coming back.";
        // On the world map (step 44b2): they turn round and walk home the way they came.
        if (expedition.Stage is ExpeditionStage.Away or ExpeditionStage.There && expedition.Way.Count > 0)
        {
            Log(expedition, "was called back.");
            TurnHome(expedition);
            return null;
        }
        if (expedition.OffTheMap)
            ComeIn(expedition);
        // Before the packs are shouldered the members carry nothing of it: they are free at once. Once shouldered,
        // they come back to the meeting place to put it down.
        bool carrying = expedition.Stage is ExpeditionStage.Leaving or ExpeditionStage.Back;
        expedition.Stage = ExpeditionStage.Back;
        foreach (var member in expedition.Members)
        {
            if (!carrying)
                workers[member.Value].Expedition = null;
            Urge(workers[member.Value]);
        }
        Pack(expedition);
        return null;
    }

    // The party comes in at the tile it left by (from the world map, or called back without one), and walks to the
    // meeting place to put down what it carries (Back).
    void ComeIn(Expedition expedition)
    {
        var (ex, ey) = Ground.Centre(expedition.EdgeTile.X, expedition.EdgeTile.Y);
        foreach (var member in expedition.Members)
        {
            var w = away[member.Value];
            away.Remove(member.Value);
            w.X = ex;
            w.Y = ey;
            w.Asleep = false;
            w.NextThink = colony.Now.Tick + 1;
            workers[member.Value] = w;
        }
        expedition.Camping = false;
        expedition.Stage = ExpeditionStage.Back;
    }

    // ---- Minute by minute -------------------------------------------------------------------------------------------

    /// <summary>Each expedition moves on as far as it can (on the whole minutes, with the colony's other asking, and
    /// when a job is finished).</summary>
    void MoveExpeditionsOn()
    {
        foreach (var expedition in expeditions.Values.ToList())
            Pack(expedition);
    }

    void Pack(Expedition expedition)
    {
        var place = meetingPlaces[expedition.MeetingPlace.Value];
        var pack = Stocks[expedition.Pack];
        var members = expedition.Members.Where(m => workers.ContainsKey(m.Value)).Select(m => workers[m.Value]).ToList();
        switch (expedition.Stage)
        {
            case ExpeditionStage.Packing:
                bool all = true;
                foreach (var (good, units) in expedition.Supplies)
                {
                    Bring(expedition.Pack, pack.X, pack.Y, good, units, "pack " + Lower(good) + " for " + expedition.Name);
                    if (Stocks.Free(expedition.Pack, good) < units)
                        all = false;
                }
                if (!all)
                    break;
                expedition.Stage = ExpeditionStage.Gathering;
                foreach (var w in members)
                    Urge(w);
                break;
            case ExpeditionStage.Gathering:
                // All there, standing, with nothing in hand and no errand of their own: they shoulder the packs.
                if (!members.All(w => In(place, w) && w.Heading == null && w.Job == null && w.Personal == null && w.Collapsed == null))
                    break;
                Shoulder(expedition, members);
                expedition.Stage = ExpeditionStage.Leaving;
                foreach (var w in members)
                    Urge(w);
                break;
            case ExpeditionStage.Leaving:
                if (!members.All(w => Ground.TileOf(w.X, w.Y) == expedition.EdgeTile && w.Heading == null && w.Collapsed == null))
                    break;
                foreach (var w in members)
                    Depart(w);
                expedition.Stage = ExpeditionStage.Away;
                expedition.Left = colony.Now.Tick;
                Log(expedition, "set out by the " + expedition.Edge + " edge for (" + expedition.Destination.X + ", " + expedition.Destination.Y + ")"
                                + (expedition.PlannedDays > 0 ? ", for " + expedition.PlannedDays + " days." : "."));
                break;
            case ExpeditionStage.Back:
                // What has been put down is carried back to the stores; over when everyone is back and all is stored.
                foreach (var (good, _) in pack.Goods.ToList())
                {
                    int free = Stocks.Free(expedition.Pack, good);
                    while (free > 0 && NearestStore(good, pack.X, pack.Y) is Inventory store && RoomIn(store, good) > 0)
                    {
                        int amount = Math.Min(Math.Min(free, CarryUnits(good)), RoomIn(store, good));
                        NewHaul(expedition.Pack, store.Id, good, amount, "take " + Lower(good) + " back to a store");
                        free -= amount;
                    }
                }
                // Everyone back and nothing on its way: what no store has room for now (water with no barrel to take
                // it, say) is put down there as loose piles, carried on when there is room (as a store being emptied),
                // and the expedition is over.
                if (members.All(w => w.Expedition == null)
                    && !jobs.Values.Any(j => j.From == expedition.Pack || j.To == expedition.Pack))
                {
                    foreach (var (good, units) in pack.Goods.ToList())
                    {
                        var (claim, outcome) = Stocks.Reserve(expedition.Pack, good, units, expedition.Name + ": put down");
                        if (claim == null)
                            throw new InvalidOperationException(outcome.Why);
                        Stocks.Move(colony.Ids.Next<OperationId>(), colony.Now.Tick, claim.Id, PutDown(good, pack.X, pack.Y).Id);
                    }
                    Stocks.Close(expedition.Pack);
                    expeditions.Remove(expedition.Id.Value);
                }
                break;
        }
    }

    bool In(MeetingPlace place, Worker w) => Ground.TileOf(w.X, w.Y) is var (x, y) && place.Area.Covers(x, y);

    // The packs are shared out: each good in turn, a unit at a time, to whoever carries least by weight (the lower
    // number on a tie), each taking no more than they can carry. Each one's part is moved into their arms.
    void Shoulder(Expedition expedition, List<Worker> members)
    {
        var load = members.ToDictionary(w => w.Id.Value, w => Stocks[w.Arms].Goods.Sum(g => g.Value * content.Goods[g.Key].MassKg));
        var share = members.ToDictionary(w => w.Id.Value, _ => new SortedDictionary<string, int>(StringComparer.Ordinal));
        foreach (var (good, units) in expedition.Supplies)
        {
            double kg = content.Goods[good].MassKg;
            for (int u = 0; u < units; u++)
            {
                var taker = members.Where(w => load[w.Id.Value] + kg <= content.ExpeditionCarryKg + 1e-9)
                                   .OrderBy(w => load[w.Id.Value]).ThenBy(w => w.Id.Value).FirstOrDefault();
                if (taker == null)
                    break;                               // (planning made sure it fits; a full pair of arms keeps the rest)
                load[taker.Id.Value] += kg;
                share[taker.Id.Value][good] = share[taker.Id.Value].GetValueOrDefault(good) + 1;
            }
        }
        foreach (var w in members)
            foreach (var (good, units) in share[w.Id.Value])
            {
                var (claim, outcome) = Stocks.Reserve(expedition.Pack, good, units, expedition.Name + ": " + w.Name + "'s pack");
                if (claim == null)
                    throw new InvalidOperationException(outcome.Why);     // never: all was there and free
                Stocks.Move(colony.Ids.Next<OperationId>(), colony.Now.Tick, claim.Id, w.Arms);
            }
    }

    // A member steps off the map: whatever they were doing ends, they leave every squad, and they are kept away from
    // the colony's work as they are, with what they carry (Detach, in Visits.cs).
    void Depart(Worker w)
    {
        Detach(w);
        away[w.Id.Value] = w;
    }

    /// <summary>
    /// A member's think while their expedition gathers, leaves or comes back (from `Live`): true if they did what it
    /// asks (and nothing more this think). While it packs they go on as usual (false). An urgent need, or a delivery
    /// in hand, comes first (false). Gathering, they go to the meeting place and wait there; leaving, to the edge tile;
    /// coming back, to the meeting place, where they put down what they carry and are free again.
    /// </summary>
    bool Departing(Worker w)
    {
        if (w.Expedition is not CaravanId id || !expeditions.TryGetValue(id.Value, out var expedition)
            || expedition.Stage is ExpeditionStage.Packing or ExpeditionStage.Away)
            return false;
        if (Level(w) >= 3)
            return false;
        if (w.Job is TaskId t && jobs[t.Value] is var job)
        {
            if (InHand(job))
                return false;                           // a delivery in hand is finished first
            Reopen(job, w);
        }
        EndOuting(w, interrupted: true);
        var place = meetingPlaces[expedition.MeetingPlace.Value];
        if (expedition.Stage == ExpeditionStage.Leaving)
        {
            var (ex, ey) = Ground.Centre(expedition.EdgeTile.X, expedition.EdgeTile.Y);
            Walk(w, ex, ey);
            return true;
        }
        var (mx, my) = Ground.Centre(place.Area.X + place.Area.Width / 2, place.Area.Y + place.Area.Height / 2);
        if (!In(place, w))
        {
            Walk(w, mx, my);
            return true;
        }
        w.Heading = null;
        if (expedition.Stage == ExpeditionStage.Back)
        {
            // Back at the meeting place: what they carry is put down in the packs (to be carried back to the
            // stores), and they are free again.
            foreach (var (good, units) in Stocks[w.Arms].Goods.ToList())
            {
                int free = Stocks.Free(w.Arms, good);
                if (free <= 0)
                    continue;
                var (claim, outcome) = Stocks.Reserve(w.Arms, good, free, expedition.Name + ": unpacking");
                if (claim == null)
                    throw new InvalidOperationException(outcome.Why);
                Stocks.Move(colony.Ids.Next<OperationId>(), colony.Now.Tick, claim.Id, expedition.Pack);
            }
            w.Expedition = null;
            Pack(expedition);
            return false;
        }
        return true;                                    // gathering: they wait for the others
    }
}
