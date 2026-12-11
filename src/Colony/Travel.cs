// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using WardensReckoning.World;

namespace WardensReckoning.Colony;

/// <summary>
/// An expedition on the world map (step 44b2, library Review 60 E2, E3, E6, E7): the second part, from the edge of the
/// colony's map to where it heads, and home again when called back.
///
/// **The way.** When the expedition is planned, its way is worked out over the world map's cells, from the colony's
/// cell to the one it heads for (`FindWay`, the A* search): by land only (the sea and lakes can't be crossed yet; a
/// river can), round any threat awake in the world this year (a threat's cell and those round it, E6), the quickest
/// in time. A cell takes longer through forest, marsh or ice (colony.json expedition_slower), into a river
/// (expedition_river), and uphill (each expedition_climb_m metres climbed takes as long again).
///
/// **A day on the road.** On every whole minute (`Travel`) the party's needs grow as at home; whoever is hungry or
/// thirsty eats or drinks from the packs (from a river or a fresh lake where there is one, saving its own water). By
/// daylight only, it walks from dawn to dusk (expedition_daylight) and camps at night; otherwise it walks until the
/// most tired of them is urgently tired, and camps until all are rested. Walking, it goes on at the day's pace
/// (expedition_km_per_day over the daylight hours) times the slowness of the cell it is going into. Anyone collapsed
/// stops the party where it is, until they come round (eating and drinking from their own pack).
///
/// **What it sees.** Each cell it reaches, and those within expedition_sight_cells of it: the settlements standing
/// there this year are discovered (WorldKnowledge, Review 52), with the factions holding them; threats are noted (it
/// goes round them).
///
/// **Arriving.** Where it heads, the party moves onto the site's own map (step 44c2b, Visits.cs), and lives there until
/// it is called back, its days are used up, or its food or water is down to the way home. Then it turns round and
/// walks home the way it came; at the colony's cell it comes in at the edge it left by (Back).
/// </summary>
public sealed partial class Work
{
    // The world the colony is in, or null (a colony founded without one: then a party away just waits).
    ExportedWorld? WorldMap => colony.World?.World;

    /// <summary>
    /// The quickest way by land from cell `from` to cell `to` on the world map (A*, eight steps round a cell, a step on
    /// the slant √2 as long): its cells, `from` first; null if there is none. Ties go to the cell with the lower
    /// number (y × width + x), so the same world always gives the same way.
    /// </summary>
    public List<(int X, int Y)>? FindWay((int X, int Y) from, (int X, int Y) to)
    {
        if (WorldMap is not ExportedWorld world || KmPerCell is not double km)
            return null;
        int size = world.Size;
        bool Passable(int x, int y) => x >= 0 && y >= 0 && x < size && y < size && Land(world, x, y)
                                       && ((x, y) == to || !NearThreat(x, y));
        if (!Passable(from.X, from.Y) && from != to || !Passable(to.X, to.Y))
            return null;
        var islands = TerrainOf(world).Island;
        if (islands[from.Y * size + from.X] != islands[to.Y * size + to.X])
            return null;                                    // another stretch of land: no way, without searching
        var cost = new double[size * size];
        Array.Fill(cost, double.PositiveInfinity);
        var came = new int[size * size];
        int start = from.Y * size + from.X, goal = to.Y * size + to.X;
        cost[start] = 0;
        var todo = new PriorityQueue<int, (double, int)>();
        // The guess must never be more than the real time, or the search could miss the quickest way: so it counts the
        // straight line at the fastest pace there is (open land, along a road: step 51a).
        double Guess(int x, int y) => Math.Sqrt((x - to.X) * (double)(x - to.X) + (y - to.Y) * (double)(y - to.Y)) * km
                                      / (content.ExpeditionKmPerDay * content.ExpeditionRoad);
        todo.Enqueue(start, (Guess(from.X, from.Y), start));
        while (todo.TryDequeue(out int i, out var priority))
        {
            if (i == goal)
                break;
            int x = i % size, y = i / size;
            if (priority.Item1 - Guess(x, y) > cost[i] + 1e-12)
                continue;                                   // an older entry: done already
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dy == 0 || !Passable(x + dx, y + dy))
                        continue;
                    int n = (y + dy) * size + x + dx;
                    double through = cost[i] + StepDays(world, (x, y), (x + dx, y + dy), km);
                    if (through < cost[n])
                    {
                        cost[n] = through;
                        came[n] = i;
                        todo.Enqueue(n, (through + Guess(x + dx, y + dy), n));
                    }
                }
        }
        if (double.IsPositiveInfinity(cost[goal]))
            return null;
        var way = new List<(int X, int Y)>();
        for (int c = goal; ; c = came[c])
        {
            way.Add((c % size, c / size));
            if (c == start)
                break;
        }
        way.Reverse();
        return way;
    }

    // The world's cells as a party sees them, read once per world: water (0 land, 1 sea, 2 lake, 3 river), fresh
    // lakes, the share of the pace by biome, the height in metres, and the roads (step 51a: the export's routes).
    sealed record Terrain(ExportedWorld World, int[] Water, bool[] FreshLake, double[] BiomeShare, double[] Metres, int[] Island, bool[] Road);
    Terrain? terrain;

    Terrain TerrainOf(ExportedWorld world)
    {
        if (terrain?.World == world)
            return terrain;
        var names = world.Data["biomes"] as System.Text.Json.Nodes.JsonArray ?? new System.Text.Json.Nodes.JsonArray();
        var biomes = world.Grid("biomes").Values;
        double peak = world.Data["peak_metres"] is System.Text.Json.Nodes.JsonValue p && p.TryGetValue(out double pm) ? pm : 0;
        terrain = new Terrain(world, world.Grid("water").Values, world.Grid("lakes").Values.Select(v => v == 1).ToArray(),
            biomes.Select(b => b > 0 && b - 1 < names.Count && content.ExpeditionSlower.TryGetValue(names[b - 1]!.ToString(), out double s) ? s : 1).ToArray(),
            world.Grid("height").Values.Select(h => h / 65535.0 * peak).ToArray(), Islands(world), Roads(world));
        return terrain;
    }

    // The cells a road crosses (step 51a, library Review 62 F9): every cell of the export's routes between settlements.
    static bool[] Roads(ExportedWorld world)
    {
        int size = world.Size;
        var road = new bool[size * size];
        if (world.Data["routes"] is System.Text.Json.Nodes.JsonArray routes)
            foreach (var route in routes)
                if (route?["cells"] is System.Text.Json.Nodes.JsonArray cells)
                    foreach (var cell in cells)
                        if (cell is System.Text.Json.Nodes.JsonArray { Count: 2 } xy && (int)xy[0]! is int x && (int)xy[1]! is int y
                            && x >= 0 && y >= 0 && x < size && y < size)
                            road[y * size + x] = true;
        return road;
    }

    /// <summary>Whether the colony has seen world cell (x, y) (step 51a, library Review 62 F5): with the whole world shown,
    /// every cell; otherwise those its parties passed within sight of (WorldKnowledge.Seen), and those within sight of
    /// the colony itself.</summary>
    public bool Seen(int x, int y)
    {
        if (colony.Knowledge.Whole)
            return true;
        if (colony.Site is var (sx, sy) && Math.Abs(sx - x) <= content.ExpeditionSight && Math.Abs(sy - y) <= content.ExpeditionSight)
            return true;
        return colony.WorldSize > 0 && colony.Knowledge.Seen.Contains(y * colony.WorldSize + x);
    }

    /// <summary>Whether a road crosses world cell (x, y) that the colony has seen (step 51a): a party goes faster along
    /// it, and the way is found along it.</summary>
    public bool RoadSeen(int x, int y) => WorldMap is ExportedWorld world && x >= 0 && y >= 0 && x < world.Size && y < world.Size
                                          && TerrainOf(world).Road[y * world.Size + x] && Seen(x, y);

    // Which stretch of land each cell belongs to (step 44b2b): cells a party can walk between, eight steps round,
    // share a number (0 for the sea and lakes). A way between two stretches is answered at once, without searching.
    static int[] Islands(ExportedWorld world)
    {
        int size = world.Size;
        var water = world.Grid("water").Values;
        var island = new int[size * size];
        int next = 0;
        var todo = new Stack<int>();
        for (int start = 0; start < island.Length; start++)
        {
            if (island[start] != 0 || water[start] is not (0 or 3))
                continue;
            island[start] = ++next;
            todo.Push(start);
            while (todo.Count > 0)
            {
                int i = todo.Pop(), x = i % size, y = i / size;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int nx = x + dx, ny = y + dy;
                        if (nx < 0 || ny < 0 || nx >= size || ny >= size)
                            continue;
                        int n = ny * size + nx;
                        if (island[n] == 0 && water[n] is 0 or 3)
                        {
                            island[n] = next;
                            todo.Push(n);
                        }
                    }
            }
        }
        return island;
    }

    // Land a party can walk: land or a river (not the sea or a lake).
    bool Land(ExportedWorld world, int x, int y) => TerrainOf(world).Water[y * world.Size + x] is 0 or 3;

    // Whether a threat awake in the world this year stands on the cell or one round it (E6: gone round).
    bool NearThreat(int x, int y) => ThreatsNow().Any(t => Math.Abs(t.X - x) <= 1 && Math.Abs(t.Y - y) <= 1);

    // The threats risen and not ended in the world's year now, with their numbers.
    List<(int Number, int X, int Y, string Kind)> ThreatsNow()
    {
        if (colony.World is not WardensReckoning.Sim.Game game)
            return new();
        int year = game.Year;
        return game.Threats.Select((t, i) => (t, i))
                   .Where(p => p.t.Risen <= year && (p.t.Ended == null || p.t.Ended > year))
                   .Select(p => (p.i, p.t.X, p.t.Y, p.t.Kind.Replace('_', ' '))).ToList();
    }

    // The days a step from one cell to the next takes on the way (for finding the way and estimating).
    double StepDays(ExportedWorld world, (int X, int Y) from, (int X, int Y) to, double km) =>
        StepKm(from, to, km) / (content.ExpeditionKmPerDay * Slowness(world, from, to));

    static double StepKm((int X, int Y) from, (int X, int Y) to, double km) =>
        from.X != to.X && from.Y != to.Y ? km * Math.Sqrt(2) : km;

    /// <summary>The share of the open-land pace going from cell `from` into cell `to`: the biome's
    /// (expedition_slower), a river's, and climbing's.</summary>
    double Slowness(ExportedWorld world, (int X, int Y) from, (int X, int Y) to)
    {
        var land = TerrainOf(world);
        int i = to.Y * world.Size + to.X;
        double share = land.BiomeShare[i];
        if (land.Water[i] == 3)
            share *= content.ExpeditionRiver;
        // Along a road it has seen, faster (step 51a, F9): the road's way through rough land counts as well.
        if (land.Road[i] && Seen(to.X, to.Y))
            share *= content.ExpeditionRoad;
        double climb = land.Metres[i] - land.Metres[from.Y * world.Size + from.X];
        if (climb > 0)
            share /= 1 + climb / content.ExpeditionClimbMetres;
        return share;
    }

    /// <summary>The days a party takes along `way` (on the road, not counting nights).</summary>
    public double? WayDays(IReadOnlyList<(int X, int Y)> way)
    {
        if (WorldMap is not ExportedWorld world || KmPerCell is not double km)
            return null;
        double days = 0;
        for (int i = 1; i < way.Count; i++)
            days += StepDays(world, way[i - 1], way[i], km);
        // A day's walking is the daylight hours; the rest of the day is camp.
        return days;
    }

    /// <summary>Where a party is on the world map, in cells (the middle of a cell is x + 0.5): between the cell it has
    /// reached and the next, as far as it has got; null if it is not on the world map.</summary>
    public (double X, double Y)? WhereOnMap(Expedition expedition)
    {
        if (!expedition.OffTheMap || expedition.Way.Count == 0)
            return null;
        var cell = expedition.Way[expedition.At];
        if (expedition.At + 1 >= expedition.Way.Count || KmPerCell is not double km)
            return (cell.X + 0.5, cell.Y + 0.5);
        var next = expedition.Way[expedition.At + 1];
        double share = Math.Min(1, expedition.Along / StepKm(cell, next, km));
        return (cell.X + 0.5 + (next.X - cell.X) * share, cell.Y + 0.5 + (next.Y - cell.Y) * share);
    }

    // ---- On the road ------------------------------------------------------------------------------------------------

    /// <summary>Every party on the world map, a minute on (from `Minute`).</summary>
    void Travel()
    {
        foreach (var expedition in expeditions.Values.Where(e => e.Stage is ExpeditionStage.Away or ExpeditionStage.There or ExpeditionStage.Homeward).ToList())
        {
            if (WorldMap is not ExportedWorld world || KmPerCell is not double km || expedition.Way.Count == 0)
                continue;                                   // no world: they wait, as in step 44b1
            if (colony.VisitOf(expedition.Id) is Colony site)
            {
                // Leaving the site's map: walking to its edge (step 54, library Review 63 G1).
                if (expedition.WalkingOut is long since)
                {
                    WalkOut(expedition, site, since);
                    continue;
                }
                // On the site's map, living there (step 44c2b): it leaves by itself if a threat is seen nearby (step
                // 50, library Review 62 F2), or when WhyHome says so.
                LeaveIfThreatened(expedition);
                continue;
            }
            var party = expedition.Members.Select(m => away[m.Value]).ToList();
            // Camp: by daylight only, at night; otherwise when the most tired is urgently tired, until all are rested.
            int hour = colony.Now.Hour;
            bool day = hour >= content.ExpeditionDaylight.Dawn && hour < content.ExpeditionDaylight.Dusk;
            if (expedition.DaylightOnly)
                expedition.Camping = !day;
            else if (party.Any(w => w.Needs[content.Fatigue.Name].Level >= content.Fatigue.Urgent))
                expedition.Camping = true;
            else if (expedition.Camping && party.All(w => w.Needs[content.Fatigue.Name].Level < content.Fatigue.Peckish))
                expedition.Camping = false;
            var cell = expedition.Way[expedition.At];
            bool water = Fresh(world, cell.X, cell.Y);
            foreach (var w in party)
            {
                w.Asleep = expedition.Camping && w.Collapsed == null || w.Collapsed == content.Fatigue.Name;
                Grow(w);
                GrowFree(w);
                Fed(w, party, water);
                if (w.Collapsed != null)
                    Recover(w);
                w.NextThink = long.MaxValue;               // (a need turning critical urged them: nothing to decide away)
            }
            if (expedition.Stage == ExpeditionStage.There)
            {
                LeaveIfThreatened(expedition);              // waiting on the world map ("Go here", step 54)
                continue;
            }
            if (expedition.Camping || party.Any(w => w.Collapsed != null))
                continue;
            // Walking: the day's pace, over the daylight hours, slowed by the cell they go into.
            var next = expedition.Way[expedition.At + 1];
            var (dawn, dusk) = content.ExpeditionDaylight;
            expedition.Along += content.ExpeditionKmPerDay / (dusk - dawn) / Calendar.MinutesPerHour * Slowness(world, cell, next);
            double step = StepKm(cell, next, km);
            if (expedition.Along < step)
            {
                TurnHomeIfNeeded(expedition);
                continue;
            }
            expedition.Along = 0;
            expedition.At++;
            Sight(expedition, world);
            if (expedition.At == expedition.Way.Count - 1)
                Arrive(expedition);
            else
                TurnHomeIfNeeded(expedition);
        }
    }

    // Whether a cell has water to drink on the way: a river, or a fresh lake.
    bool Fresh(ExportedWorld world, int x, int y) =>
        TerrainOf(world).Water[y * world.Size + x] == 3 || TerrainOf(world).FreshLake[y * world.Size + x];

    // A member eats when they want to (hunger at "wants" or more), a ration from their own pack or, if theirs is
    // empty, from another's (the lowest number first); and drinks the same way, from the river or lake if there is one.
    void Fed(Worker w, List<Worker> party, bool freshWater)
    {
        if (w.Collapsed != null)
            return;                                         // (Recover feeds the collapsed from their own pack)
        if (w.Needs[content.Hunger.Name].Level >= content.Hunger.Wants && Take(w, party, content.Eat.Good))
            w.Needs[content.Hunger.Name].Level = Math.Max(0, w.Needs[content.Hunger.Name].Level - content.Eat.Eases);
        if (w.Needs[content.Thirst.Name].Level >= content.Thirst.Wants && (freshWater || Take(w, party, content.Drink.Good)))
            w.Needs[content.Thirst.Name].Level = Math.Max(0, w.Needs[content.Thirst.Name].Level - content.Drink.Eases);
    }

    // One unit of `good` used up from a pack: the member's own, or the first of the others' that has some.
    bool Take(Worker w, List<Worker> party, string good)
    {
        foreach (var carrier in party.OrderBy(p => p.Id == w.Id ? 0 : 1).ThenBy(p => p.Id.Value))
            if (Stocks.Free(carrier.Arms, good) > 0)
            {
                var claim = Stocks.Reserve(carrier.Arms, good, 1, "eaten on the road").Reservation!;
                Stocks.Make(colony.Ids.Next<OperationId>(), colony.Now.Tick, new[] { claim.Id }, carrier.Arms, new Dictionary<string, int>());
                return true;
            }
        return false;
    }

    // What the party sees from where it is: settlements standing this year (discovered, with who holds them) and
    // threats (noted) within sight.
    void Sight(Expedition expedition, ExportedWorld world)
    {
        if (colony.World is not WardensReckoning.Sim.Game game)
            return;
        var (cx, cy) = expedition.Way[expedition.At];
        int r = content.ExpeditionSight;
        // The cells within sight are seen (step 51a): what they hold is told from now on.
        for (int y = Math.Max(0, cy - r); y <= Math.Min(world.Size - 1, cy + r); y++)
            for (int x = Math.Max(0, cx - r); x <= Math.Min(world.Size - 1, cx + r); x++)
                colony.Knowledge.Seen.Add(y * world.Size + x);
        for (int i = 0; i < world.Towns.Count; i++)
        {
            var town = world.Towns[i];
            if (Math.Abs(town.X - cx) > r || Math.Abs(town.Y - cy) > r || world.Town(i, game.Year) is not TownState state)
                continue;
            if (colony.Knowledge.FindTown(i, colony.Now.Tick, expedition.Id))
                Log(expedition, "found " + town.Name + " at (" + town.X + ", " + town.Y + ")" + (state.Ruined ? ", in ruins." : "."));
            if (state.Holder is int holder && colony.Knowledge.Meet(holder, colony.Now.Tick, expedition.Id))
                Log(expedition, "met the " + world.Factions[holder].Name + ".");
        }
        foreach (var (number, x, y, kind) in ThreatsNow())
            if (Math.Abs(x - cx) <= r + 1 && Math.Abs(y - cy) <= r + 1 && expedition.ThreatsSeen.Add(number))
                Log(expedition, "saw signs of a " + kind + " near (" + x + ", " + y + ") and went round it.");
    }

    // A party at its place (on the site's map, or waiting on the world map) leaves by itself if a threat is seen nearby
    // (step 50, library Review 62 F2), or when WhyHome says so.
    void LeaveIfThreatened(Expedition expedition)
    {
        if (ThreatNearSite(expedition) is var (number, tx, ty, kind))
        {
            expedition.ThreatsSeen.Add(number);
            Log(expedition, "saw signs of a " + kind + " near (" + tx + ", " + ty + ") and left: a threat was seen nearby.");
            TurnHome(expedition);
        }
        else
            TurnHomeIfNeeded(expedition);
    }

    /// <summary>A threat awake in the world within sight of a party's site (step 50, library Review 62 F2: the same
    /// reach as on the road, expedition_sight_cells and one more), the lowest-numbered; null if none.</summary>
    public (int Number, int X, int Y, string Kind)? ThreatNearSite(Expedition expedition)
    {
        var (cx, cy) = expedition.Destination;
        int r = content.ExpeditionSight + 1;
        foreach (var threat in ThreatsNow())
            if (Math.Abs(threat.X - cx) <= r && Math.Abs(threat.Y - cy) <= r)
                return threat;
        return null;
    }

    // At the end of its way: home (in at the edge), or where it headed: onto the site's own map (step 44c2b), or,
    // on a world the game has no local maps for (content without local_maps.json's ground), it looks about and turns
    // home (as in step 44b3).
    void Arrive(Expedition expedition)
    {
        if (expedition.Stage == ExpeditionStage.Homeward)
        {
            ComeIn(expedition);
            foreach (var m in expedition.Members)
                Urge(workers[m.Value]);
            Log(expedition, "is back.");
            return;
        }
        if (!expedition.Camp)
        {
            // "Go here" (step 54, library Review 63 G4): it waits there, on the world map.
            expedition.Stage = ExpeditionStage.There;
            Log(expedition, "reached (" + expedition.Destination.X + ", " + expedition.Destination.Y + ") and waits there.");
            TurnHomeIfNeeded(expedition);
            return;
        }
        if (WorldMap is ExportedWorld world && content.Local.Ground.Count > 0)
        {
            Visit(expedition, world);
            TurnHomeIfNeeded(expedition);
            return;
        }
        expedition.Stage = ExpeditionStage.There;
        Log(expedition, "reached (" + expedition.Destination.X + ", " + expedition.Destination.Y + "), looked about, and turned home.");
        TurnHome(expedition);
    }

    /// <summary>
    /// Why a party on its way out, or at its site (step 44c2b), should turn home now (step 44b3, library Review 60 E7),
    /// or null: its days are used up (the days planned, less the way home); or its food, or its water, is down to what
    /// the way home needs, with half a day to spare. Water found on the way (rivers, fresh lakes) is not counted on.
    /// </summary>
    public string? WhyHome(Expedition expedition)
    {
        if (expedition.Stage is not (ExpeditionStage.Away or ExpeditionStage.There) || expedition.Way.Count == 0 || expedition.Left is not long left
            || WayDays(expedition.Way.Take(expedition.At + 1).Reverse().ToList()) is not double home)
            return null;
        double out_ = (colony.Now.Tick - left) / (double)Calendar.TicksPerDay;
        if (expedition.PlannedDays > 0 && out_ + home >= expedition.PlannedDays)
            return "its days were used up";
        var party = PartyOf(expedition);
        double DaysOf(string good, int perDay) => party.Sum(p => p.Stocks.Free(p.Worker.Arms, good)) / (double)(perDay * party.Count);
        if (DaysOf(content.Eat.Good, RationsPerDay) <= home + 0.5)
            return "its food was down to the way home";
        if (DaysOf(content.Drink.Good, WaterPerDay) <= home + 0.5)
            return "its water was down to the way home";
        return null;
    }

    /// <summary>What has happened to the colony's expeditions, oldest first (step 44b3): kept with the colony.</summary>
    public IReadOnlyList<JournalEntry> Journal => journal;
    readonly List<JournalEntry> journal = new();

    /// <summary>For a save: a journal entry.</summary>
    internal void PutJournal(JournalEntry entry) => journal.Add(entry);

    // An entry in the journal, also told on the bar: "Expedition 1 found Omyze at (52, 55)."
    void Log(Expedition expedition, string text)
    {
        journal.Add(new JournalEntry(colony.Now.Tick, expedition.Name, text, expedition.Id));
        Tell(expedition.Name + " " + text);
    }

    // On the way out, it turns home by itself when WhyHome says so (written in the journal).
    void TurnHomeIfNeeded(Expedition expedition)
    {
        if (WhyHome(expedition) is string why)
        {
            Log(expedition, "turned home: " + why + ".");
            TurnHome(expedition);
        }
    }

    // Called back on the world map: the way they came, back from where they are (walking off the site's map first, if
    // they are on it: step 54).
    void TurnHome(Expedition expedition)
    {
        StartWalkingOut(expedition);
        var back = expedition.Way.Take(expedition.At + 1).Reverse().ToList();
        expedition.Way = back;
        expedition.At = 0;
        expedition.Along = 0;
        expedition.Stage = ExpeditionStage.Homeward;
        if (back.Count == 1 && colony.VisitOf(expedition.Id) == null)
            Arrive(expedition);                             // still at the colony's cell: straight in
    }
}
