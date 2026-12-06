// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using System.Globalization;

namespace WardensReckoning.Colony;

/// <summary>
/// A construction order (the design library's construction project): one piece (a wall, a door, a floor) planned on
/// one tile. Its materials are brought to it and kept in its own inventory (`Stock`, the building site's pile) until
/// a builder uses them up; the piece is finished when the builder has worked it the piece's minutes.
/// </summary>
public sealed class Project(BuildingId id, string piece, int x, int y, InventoryId stock)
{
    public BuildingId Id { get; } = id;
    public string Piece { get; } = piece;
    /// <summary>The tile it is planned on.</summary>
    public int X { get; } = x;
    public int Y { get; } = y;
    /// <summary>The materials brought so far.</summary>
    public InventoryId Stock { get; } = stock;
    /// <summary>Paused by the player: nothing is brought to it or built until it is resumed.</summary>
    public bool Paused { get; internal set; }
    /// <summary>Cancelled: its materials are carried back to a store, then it is gone.</summary>
    public bool Cancelled { get; internal set; }
    /// <summary>A taking down (step 15c), not a building: the piece on the tile is worked off, and half its
    /// materials (rounded down) come back.</summary>
    public bool Removing { get; init; }
    /// <summary>A felling (step 28a), not a building: `Piece` is the kind of tree on the tile (construction.json
    /// "trees"). Felled, the tree is gone and what it gives lies on the tile, to be carried to a store.</summary>
    public bool Felling { get; init; }
    /// <summary>Why it is waiting, for the player, and what they could do about it (null: it is not).</summary>
    public string? Blocked { get; internal set; }
    public string? NextStep { get; internal set; }
}

/// <summary>Whether a piece may be planned on a tile: if not, why not; if so, perhaps a warning (the design
/// library's "valid placement with a warning", Construction §4.1).</summary>
public sealed record Placement(bool Ok, string? Why = null, string? Warning = null);

/// <summary>
/// Construction (step 15a, FP-04): the fourth part of `Work`. The library's loop (Construction §5):
///
/// 1. **Plan** a piece on a tile (`Plan`). It is checked first (`Check`): on the ground, nothing in the way, no
///    piece there already (built or planned), and a wall not on top of a workshop, a store or a bedroll. A piece
///    nobody can reach yet may be planned, with a warning. It may be planned before the materials exist (§5.3).
/// 2. **Reserve and deliver**: each minute a project asks for the materials it lacks, as a workshop does (its
///    request is a haul from the nearest store with some free, no more than a person can carry).
/// 3. **Build**: with all its materials there, a build job claims them; a colonist allowed to "build" walks next
///    to the tile and works it the piece's minutes. Put down, it keeps its progress (Review 32).
/// 4. **Complete**: the materials are used up (one operation of the ledger) and the piece stands on the ground. A
///    wall blocks walking from then on; a door and a floor do not.
///
/// The player can **pause** a project (nothing is brought or built until resumed) or **cancel** it: the materials
/// are only used up when the piece is finished, so cancelling before that gives every unit back: what was
/// delivered is carried back to a store, and goods on their way are taken to a store instead.
/// </summary>
public sealed partial class Work
{
    public const string BuildWork = "build";
    /// <summary>Boiling water, as the skills name it (step 23a; as a kind of work allowed or forbidden it is carrying).</summary>
    public const string BoilWork = "boil";
    /// <summary>Felling trees (step 28a, library Review 44 D3: the Forestry skill), as a kind of work and as the
    /// skills name it.</summary>
    public const string FellWork = "fell";

    readonly SortedDictionary<long, Project> projects = new();

    public IReadOnlyCollection<Project> Projects => projects.Values;
    public Project? Project(BuildingId id) => projects.GetValueOrDefault(id.Value);

    // A felled tree's kind, as a piece (made once a kind of tree): no materials, the tree's minutes, one tile.
    readonly Dictionary<string, PieceKind> treePieces = new(StringComparer.Ordinal);

    /// <summary>
    /// What a project works on, as a piece: the piece it builds or takes down, or, for a felling (step 28a), the tree
    /// as a piece of one tile that needs no materials and takes the tree's minutes. So everything that asks a project
    /// its size, its name or its minutes asks this, and need not know about trees.
    /// </summary>
    public PieceKind KindOf(Project p)
    {
        if (!p.Felling)
            return content.Pieces[p.Piece];
        if (!treePieces.TryGetValue(p.Piece, out var kind))
        {
            var tree = content.Trees[p.Piece];
            kind = new PieceKind(tree.Id, tree.Name, new Dictionary<string, int>(), tree.WorkMinutes, Blocks: true);
            treePieces[p.Piece] = kind;
        }
        return kind;
    }

    Ground? Ground => colony.Ground;

    /// <summary>Whether `piece` may be planned on tile (x, y), and why not.</summary>
    public Placement Check(string piece, int x, int y)
    {
        var ground = Ground ?? throw new InvalidOperationException("the colony has no ground to build on");
        if (!content.Pieces.TryGetValue(piece, out var kind))
            throw new ArgumentException("no piece \"" + piece + "\" in the content", nameof(piece));
        bool big = kind.Width > 1 || kind.Height > 1;
        foreach (var (tx, ty) in Footprint(kind, x, y))
        {
            // On a piece bigger than one tile, say which of its tiles is the trouble.
            string at = big ? "At (" + tx + ", " + ty + "): " : "";
            if (!ground.Inside(tx, ty))
                return new Placement(false, at + "It is outside the ground (" + ground.Width + " by " + ground.Height + " tiles).");
            if (ground.ObstacleAt(tx, ty) is string obstacle)
                return new Placement(false, at + "A " + obstacle + " is in the way.");
            if (ground.Water(tx, ty))
                return new Placement(false, at + "It is " + ground.SurfaceAt(tx, ty).Name.ToLowerInvariant() + ": nothing can be built on it yet.");
            if (ground.PieceAt(tx, ty) is string built)
                return new Placement(false, at + "There is already " + Article(content.Pieces[built].Name) + " there.");
            if (projects.Values.FirstOrDefault(p => Covers(p, tx, ty)) is Project planned)
                return new Placement(false, at + (planned.Felling
                    ? "What a felled tree gave still lies there, to be carried to a store."
                    : Article(KindOf(planned).Name, capital: true) + " is already planned there."));
            if (kind.Blocks && StandsOn(tx, ty) is string thing)
                return new Placement(false, at + thing + " there: " + Article(kind.Name) + " would block it.");
            // A container is a store of its own (step 30c, library Review 48 C3): not on a stockpile's tile, nor
            // where another store stands.
            if (kind.HoldsLitres > 0 && StandsOn(tx, ty) is string there)
                return new Placement(false, at + there + " there: " + Article(kind.Name) + " is a store of its own, on a tile of its own.");
            if (kind.Blocks && projects.Values.FirstOrDefault(p => AccessOf(p) == (tx, ty)) is Project used)
                return new Placement(false, at + "The planned " + KindOf(used).Name.ToLowerInvariant() + " is to be used from there.");
        }
        // A structure is built and used from its access tile: that tile must be open and stay so.
        if (kind.Access is var (dx, dy))
        {
            int ax = x + dx, ay = y + dy;
            if (!ground.Open(ax, ay) || projects.Values.Any(p => Covers(p, ax, ay) && KindOf(p).Blocks && !p.Felling))
                return new Placement(false, "It is used from (" + ax + ", " + ay + "), which must be open ground.");
        }
        string? warning = null;
        // Whether anyone can get there at all, from the areas (Ground.CanReach), without working out a way: the same
        // answer as asking for the way's length, but working out ways for every piece of a template, each time the
        // mouse moved to another tile, made the game stutter (step 47e, the maintainer saw it with the small house).
        var spot = WorkSpot(kind, x, y);
        var (cx, cy) = Ground.TileOf(spot.X, spot.Y);
        if (workers.Count > 0 && workers.Values.All(w => Ground.TileOf(w.X, w.Y) is var (wx, wy) && !ground.CanReach(wx, wy, cx, cy)))
            warning = "No colonist can reach it now; it waits until there is a way.";
        return new Placement(true, Warning: warning);
    }

    /// <summary>The tiles a piece on (x, y) covers: just that one, or a structure's whole footprint.</summary>
    static IEnumerable<(int X, int Y)> Footprint(PieceKind kind, int x, int y) =>
        Enumerable.Range(y, kind.Height).SelectMany(ty => Enumerable.Range(x, kind.Width).Select(tx => (tx, ty)));

    bool Covers(Project p, int x, int y)
    {
        var kind = KindOf(p);
        return x >= p.X && y >= p.Y && x < p.X + kind.Width && y < p.Y + kind.Height;
    }

    (int X, int Y)? AccessOf(Project p) =>
        KindOf(p).Access is var (dx, dy) && !p.Removing ? (p.X + dx, p.Y + dy) : null;

    /// <summary>Where a piece on (x, y) is worked from and its materials are put down: a structure's access tile,
    /// or the tile itself.</summary>
    static (double X, double Y) WorkSpot(PieceKind kind, int x, int y) =>
        kind.Access is var (dx, dy) ? Ground.Centre(x + dx, y + dy) : Ground.Centre(x, y);

    /// <summary>The minutes of work a project takes: a piece's own; taking one down, half of that (at least 1).</summary>
    int Minutes(Project p) =>
        p.Removing ? Math.Max(1, KindOf(p).WorkMinutes / 2) : KindOf(p).WorkMinutes;

    /// <summary>
    /// How far along a project is (step 32, library Review 49 P1): the share of its work done (0 to 1), and whether
    /// someone is working it now. Work a builder put down, or paused, keeps its share; a project nobody has started
    /// is at 0. A building, a taking down and a felling alike.
    /// </summary>
    public (double Share, bool Worked) Progress(BuildingId id)
    {
        var project = projects[id.Value];
        if (BuildJob(project) is not Job job || job.Left <= 0)
            return (0, false);
        return (Share(job.Left, Minutes(project)), job.Step == Step.Working && job.Worker != null);
    }

    /// <summary>How far along a workplace's job is (step 32, library Review 49 P1): the share of the batch done and
    /// whether someone is working it now; null if no job at it has begun (or none is there).</summary>
    public (double Share, bool Worked)? Progress(Site site)
    {
        if (jobs.Values.FirstOrDefault(j => j.Kind == JobKind.Craft && j.Site == site.Id && j.Left > 0) is not Job job)
            return null;
        return (Share(job.Left, content.Recipes[job.Recipe!].WorkMinutes), job.Step == Step.Working && job.Worker != null);
    }

    // The share of `minutes` of work done with `left` standard seconds still to do, from 0 to 1.
    static double Share(int left, int minutes) =>
        Math.Clamp(1 - left / (double)Math.Max(1, minutes * Calendar.TicksPerMinute), 0, 1);

    /// <summary>The store of the container (a barrel, a crate, a wash basin) standing on tile (x, y), or null.</summary>
    Inventory? ContainerAt(int x, int y) =>
        Stocks.Inventories.FirstOrDefault(i => i.Holder == Holder.Store && i.Capacity != null && i.Pile == null
                                               && Ground.TileOf(i.X, i.Y) == (x, y));

    /// <summary>What stands on a tile and must stay reachable (for the player), or null.</summary>
    string? StandsOn(int x, int y)
    {
        bool On(double px, double py) => Ground.TileOf(px, py) == (x, y);
        if (sites.Values.FirstOrDefault(s => On(s.X, s.Y)) is Site site)
            return "The " + content.Workshops[site.Workshop].Name.ToLowerInvariant() + " stands";
        if (bedrolls.Values.Any(b => On(b.X, b.Y)))
            return "A bedroll is laid";
        if (Stocks.Inventories.FirstOrDefault(i => i.Holder == Holder.Store && (i.Area?.Covers(x, y) ?? On(i.X, i.Y))) is Inventory store)
            return "A store (" + store.Name + ") is";
        return null;
    }

    static string Article(string name, bool capital = false) =>
        (capital ? "A" : "a") + ("aeiouAEIOU".Contains(name[0]) ? "n " : " ") + name.ToLowerInvariant();

    /// <summary>Plans `piece` on tile (x, y), if it may be (see `Check`): the new project, or null and why not.</summary>
    public (Project? Project, Placement Placement) Plan(string piece, int x, int y)
    {
        var placement = Check(piece, x, y);
        if (!placement.Ok)
            return (null, placement);
        var project = Planned(piece, x, y);
        Supply(project);                                  // it asks for its materials at once (step 21c)
        return (project, placement);
    }

    /// <summary>A project for `piece` on tile (x, y), already checked.</summary>
    Project Planned(string piece, int x, int y)
    {
        var (cx, cy) = WorkSpot(content.Pieces[piece], x, y);
        var stock = Stocks.Open(content.Pieces[piece].Name + " at (" + x + ", " + y + ") (site)", Holder.Construction, cx, cy);
        var project = new Project(colony.Ids.Next<BuildingId>(), piece, x, y, stock.Id);
        projects[project.Id.Value] = project;
        return project;
    }

    /// <summary>
    /// Plans a whole template (library Construction §3.3) with its top left corner on tile (x, y), turned
    /// `turns` quarter turns clockwise and, if `mirror`, flipped left to right first. All or nothing: if any piece
    /// may not go where it would, nothing is planned and the first such piece is named. The pieces are then
    /// ordinary projects, so the player may still cancel or add to them one by one.
    /// </summary>
    public (IReadOnlyList<Project> Projects, Placement Placement) PlanTemplate(string template, int x, int y, int turns = 0, bool mirror = false)
    {
        if (!content.Templates.TryGetValue(template, out var t))
            throw new ArgumentException("no template \"" + template + "\" in the content", nameof(template));
        var laid = Lay(t, turns, mirror).Select(p => (p.Piece, X: x + p.X, Y: y + p.Y)).ToList();
        var warnings = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var (piece, px, py) in laid)
        {
            var check = Check(piece, px, py);
            if (!check.Ok)
                return (Array.Empty<Project>(), new Placement(false, "At (" + px + ", " + py + "): " + check.Why));
            if (check.Warning != null)
                warnings.Add(check.Warning);
        }
        var planned = laid.Select(p => Planned(p.Piece, p.X, p.Y)).ToList();
        foreach (var project in planned)
            Supply(project);
        return (planned, new Placement(true, Warning: warnings.Count == 0 ? null : string.Join(" ", warnings)));
    }

    /// <summary>A template's pieces, flipped and turned, still counted from the top left (0, 0).</summary>
    internal static IEnumerable<(string Piece, int X, int Y)> Lay(Template t, int turns, bool mirror)
    {
        int quarter = ((turns % 4) + 4) % 4;
        foreach (var (piece, px, py) in t.Pieces)
        {
            int x = mirror ? t.Width - 1 - px : px, y = py, w = t.Width, h = t.Height;
            for (int i = 0; i < quarter; i++)
                (x, y, w, h) = (h - 1 - y, x, h, w);         // a quarter turn clockwise
            yield return (piece, x, y);
        }
    }

    /// <summary>
    /// Takes down the piece on tile (x, y) (step 15c, library Construction §5.4): a project like a building, of half
    /// the piece's minutes, with no materials to bring. When it is done the tile is as it was beneath, and half the
    /// piece's materials, rounded down, are left there and carried to a store. A structure bigger than one tile (a
    /// well) cannot be taken down yet.
    /// </summary>
    public (Project? Project, Placement Placement) TakeDown(int x, int y)
    {
        var ground = Ground ?? throw new InvalidOperationException("the colony has no ground to build on");
        if (ground.PieceAt(x, y) is not string piece)
            return (null, new Placement(false, "There is nothing built there to take down."));
        var kind = content.Pieces[piece];
        if (kind.Width > 1 || kind.Height > 1)
            return (null, new Placement(false, Article(kind.Name, capital: true) + " cannot be taken down yet."));
        if (projects.Values.Any(p => p.X == x && p.Y == y))
            return (null, new Placement(false, "It is already being taken down."));
        var (cx, cy) = Ground.Centre(x, y);
        // A container is emptied first (library Review 45 D8): it takes nothing more, and what it holds is carried
        // to other stores (Tidy), each lot keeping its life.
        if (ContainerAt(x, y) is Inventory container)
            container.Emptying = true;
        var stock = Stocks.Open(kind.Name + " at (" + x + ", " + y + ") (taking down)", Holder.Construction, cx, cy);
        var project = new Project(colony.Ids.Next<BuildingId>(), piece, x, y, stock.Id) { Removing = true };
        projects[project.Id.Value] = project;
        Supply(project);
        return (project, new Placement(true));
    }

    /// <summary>Whether the tree on tile (x, y) may be marked for felling (step 28a, library Review 44 D1): a kind of
    /// tree the content knows stands there, and it is not marked already.</summary>
    public Placement CheckFell(int x, int y)
    {
        var ground = Ground ?? throw new InvalidOperationException("the colony has no ground");
        if (ground.ObstacleAt(x, y) is not string obstacle || !content.Trees.ContainsKey(obstacle))
            return new Placement(false, "There is no tree there to fell.");
        if (projects.Values.Any(p => p.Felling && p.X == x && p.Y == y))
            return new Placement(false, "It is already marked for felling.");
        string? warning = null;
        var (cx, cy) = Ground.Centre(x, y);
        if (workers.Count > 0 && workers.Values.All(w => double.IsPositiveInfinity(Far(w.X, w.Y, cx, cy))))
            warning = "No colonist can reach it now; it waits until there is a way.";
        return new Placement(true, Warning: warning);
    }

    /// <summary>
    /// Marks the tree on tile (x, y) for felling (step 28a, library Review 44): a project like a building, of the
    /// tree's minutes, with no materials to bring, worked from beside the tree by a colonist allowed to fell trees
    /// (Forestry). When it is done the tree is gone, the tile is open ground, and what the tree gives (4 timber) lies
    /// there to be carried to a store. Unmarking it (cancelling) before then leaves the tree standing; a felling put
    /// down part-way keeps its progress, as building does.
    /// </summary>
    public (Project? Project, Placement Placement) Fell(int x, int y)
    {
        var placement = CheckFell(x, y);
        if (!placement.Ok)
            return (null, placement);
        string tree = Ground!.ObstacleAt(x, y)!;
        var (cx, cy) = Ground.Centre(x, y);
        var stock = Stocks.Open(content.Trees[tree].Name + " at (" + x + ", " + y + ") (felling)", Holder.Construction, cx, cy);
        var project = new Project(colony.Ids.Next<BuildingId>(), tree, x, y, stock.Id) { Felling = true };
        projects[project.Id.Value] = project;
        Supply(project);
        return (project, placement);
    }

    /// <summary>What taking a piece down gives back: half of each material, rounded down (library Review 33).</summary>
    public static IReadOnlyDictionary<string, int> Recovered(PieceKind kind) =>
        kind.Materials.Where(m => m.Value / 2 > 0).ToDictionary(m => m.Key, m => m.Value / 2);

    /// <summary>Pauses or resumes a project. Paused, nothing more is brought to it and its building is put down
    /// (keeping its progress); goods already on their way (in someone's arms) are still delivered, and hauls not
    /// yet picked up are dropped, letting their goods go.</summary>
    public void Pause(BuildingId id, bool paused)
    {
        var project = projects[id.Value];
        project.Paused = paused;
        if (paused && BuildJob(project) is Job job && job.Worker is ColonistId w)
            Reopen(job, workers[w.Value]);
        if (paused)
            foreach (var haul in jobs.Values.Where(j => j.Kind == JobKind.Haul && j.To == project.Stock
                                                        && j.Step is Step.Open or Step.Going or Step.Loading).ToList())
                Cancel(haul.Id);
        Supply(project);
    }

    /// <summary>Cancels a project: its building job is dropped (letting its materials go), hauls not yet carrying
    /// are dropped, hauls carrying are taken to a store instead, and what was delivered is carried back.</summary>
    public void CancelBuild(BuildingId id)
    {
        var project = projects[id.Value];
        // A container no longer to be taken down takes goods again.
        if (project.Removing && !project.Cancelled && ContainerAt(project.X, project.Y) is Inventory container)
            container.Emptying = false;
        project.Cancelled = true;
        project.Paused = false;
        foreach (var job in jobs.Values.Where(j => (j.Kind == JobKind.Build && j.Site == project.Id)
                                                   || (j.Kind == JobKind.Haul && j.To == project.Stock)).ToList())
            Cancel(job.Id);
        Supply(project);
    }

    Job? BuildJob(Project project) => jobs.Values.FirstOrDefault(j => j.Kind == JobKind.Build && j.Site == project.Id);

    /// <summary>A project's minute: asks for what it lacks, or makes its building job; a cancelled one carries
    /// its materials back, and is gone once they are.</summary>
    void Supply(Project project)
    {
        (project.Blocked, project.NextStep) = (null, null);
        var kind = KindOf(project);
        var (cx, cy) = (Stocks[project.Stock].X, Stocks[project.Stock].Y);
        if (project.Cancelled)
        {
            foreach (var (good, _) in Stocks[project.Stock].Goods.ToList())
            {
                int free = Stocks.Free(project.Stock, good);
                if (free == 0)
                    continue;
                var store = NearestStore(good, cx, cy);
                if (store == null)
                {
                    (project.Blocked, project.NextStep) = ("no store takes " + Lower(good) + (project.Felling ? "" : " back"), "Let a store take " + Lower(good) + ".");
                    continue;
                }
                NewHaul(project.Stock, store.Id, good, Math.Min(Math.Min(free, CarryUnits(good)), RoomIn(store, good)),
                        project.Felling ? "carry felled " + Lower(good) + " to a store" : "take " + Lower(good) + " back to a store");
            }
            if (Stocks[project.Stock].Goods.Count == 0 && !jobs.Values.Any(j => j.From == project.Stock || j.To == project.Stock))
            {
                projects.Remove(project.Id.Value);
                Stocks.Close(project.Stock);
            }
            return;
        }
        if (project.Paused)
        {
            (project.Blocked, project.NextStep) = ("it is paused", "Resume it.");
            return;
        }
        if (BuildJob(project) != null)
            return;
        // Nobody can get to it (walled in): nothing is brought until there is a way. (A tree stands on its tile; the
        // way to a tile that blocks ends beside it, so a tree is reached as a wall is.)
        if (workers.Count > 0 && workers.Values.All(w => double.IsPositiveInfinity(Far(w.X, w.Y, cx, cy))))
        {
            (project.Blocked, project.NextStep) = ("no colonist can reach it", "Open a way to it: leave a gap or put a door in the wall.");
            return;
        }
        // A container is taken down only once it is empty, with nothing on its way to it.
        if (project.Removing && ContainerAt(project.X, project.Y) is Inventory full
            && (full.Goods.Count > 0 || jobs.Values.Any(j => j.To == full.Id || j.From == full.Id)))
        {
            (project.Blocked, project.NextStep) = ("it is being emptied first" + (WhyStays(full) is string stays ? ": " + stays : ""),
                                                   "Wait: what it holds is carried to other stores.");
            return;
        }
        if (project.Removing || kind.Materials.All(m => Stocks.Free(project.Stock, m.Key) >= m.Value))
        {
            var claims = project.Removing ? new List<ReservationId>()
                : kind.Materials.Select(m => Stocks.Reserve(project.Stock, m.Key, m.Value, "build " + Article(kind.Name)).Reservation!.Id).ToList();
            var job = new Job
            {
                Id = colony.Ids.Next<TaskId>(), Kind = JobKind.Build, Site = project.Id, Claims = claims,
                First = colony.Ids.Next<OperationId>(), Second = colony.Ids.Next<OperationId>(),
                From = project.Stock, To = project.Stock,
                Purpose = (project.Felling ? "fell " : project.Removing ? "take down " : "build ") + Article(kind.Name) + " at (" + project.X + ", " + project.Y + ")",
            };
            jobs[job.Id.Value] = job;
            Reconsider = true;                            // a new job: those between jobs may take it (step 25c)
            return;
        }
        foreach (var (good, needed) in kind.Materials)
            if (Bring(project.Stock, cx, cy, good, needed, "bring " + Lower(good) + " to " + Article(kind.Name) + " at (" + project.X + ", " + project.Y + ")") is string why)
                (project.Blocked, project.NextStep) = (why, "Bring " + Lower(good) + " to a store, or let some free.");
    }

    string Lower(string good) => content.Goods[good].Name.ToLowerInvariant();

    /// <summary>The builder's last minute: the materials are used up and the piece stands.</summary>
    void Complete(Job job, long now)
    {
        var project = projects[job.Site!.Value.Value];
        var kind = KindOf(project);
        if (project.Felling)
        {
            // Felled (step 28a): the tree is gone, the tile is open ground, and what it gives lies there (an operation
            // of the ledger, made once), to be carried to a store as a cancelled project's materials are.
            var tree = content.Trees[project.Piece];
            Ground!.RemoveObstacle(project.X, project.Y);
            if (tree.Yield.Count > 0)
                Stocks.Make(job.First, now, Array.Empty<ReservationId>(), project.Stock, tree.Yield);
            project.Cancelled = true;
            if (tree.Yield.Count == 0)
            {
                projects.Remove(project.Id.Value);
                Stocks.Close(project.Stock);
            }
            return;
        }
        if (project.Removing)
        {
            // Taken down: the tile is bare again, and what can be used again is left there to be carried away. A
            // container's store (empty: see Supply) goes with it.
            if (ContainerAt(project.X, project.Y) is Inventory emptied)
                Stocks.Close(emptied.Id);
            Ground!.RemovePiece(project.X, project.Y);
            var back = Recovered(kind);
            if (back.Count > 0)
                Stocks.Make(job.First, now, Array.Empty<ReservationId>(), project.Stock, back);
            project.Cancelled = true;                          // from here on it only carries its materials away
            if (back.Count == 0)
            {
                projects.Remove(project.Id.Value);
                Stocks.Close(project.Stock);
            }
            return;
        }
        Stocks.Make(job.First, now, job.Claims, project.Stock, new Dictionary<string, int>());
        job.Claims.Clear();
        projects.Remove(project.Id.Value);
        Stocks.Close(project.Stock);
        // An ice hole leaves nothing standing: it opens the frozen water it was cut in (Water.cs).
        if (kind.OpensIce)
        {
            OpenIce(project.X, project.Y);
            return;
        }
        foreach (var (tx, ty) in Footprint(kind, project.X, project.Y))
            Ground!.AddPiece(project.Piece, kind.Blocks, tx, ty, kind.Encloses, kind.Speed);
        Note("built", kind.Name.ToLowerInvariant());          // something to talk about (step 25b)
        // A water barrel or a wash basin holds water on its tile.
        if (kind.HoldsLitres > 0)
            AddContainer(kind, project.X, project.Y);
        // A well gives water from its access tile, every morning.
        if (kind.WaterPerDay > 0 && kind.Access is var (dx, dy))
        {
            var (wx, wy) = Ground.Centre(project.X + dx, project.Y + dy);
            AddSpring(wx, wy, kind.Name, kind.WaterPerDay, WaterKind.Well);
        }
    }

    /// <summary>
    /// A piece the founders brought, set up finished on tile (x, y) without being built (step 30a, library Review
    /// 45: their water barrel): on the ground as a built one is, and, if it holds water, its store, which is
    /// returned (otherwise null).
    /// </summary>
    public Inventory? SetUp(string piece, int x, int y, string? name = null)
    {
        var kind = content.Pieces[piece];
        foreach (var (tx, ty) in Footprint(kind, x, y))
            Ground!.AddPiece(piece, kind.Blocks, tx, ty, kind.Encloses, kind.Speed);
        return kind.HoldsLitres > 0 ? AddContainer(kind, x, y, name) : null;
    }

    /// <summary>Why a project is waiting (FP-04, FP-06): for the player, a next step and a trace; null if it is
    /// being worked or does not exist.</summary>
    public Explanation? WhyBuild(BuildingId id)
    {
        if (!projects.TryGetValue(id.Value, out var project))
            return null;
        var kind = KindOf(project);
        string name = (project.Felling ? "Felling " + Article(kind.Name) : project.Removing ? "Taking down " + Article(kind.Name) : Article(kind.Name, capital: true))
                      + " at (" + project.X + ", " + project.Y + ")";
        string trace = "project " + id.Value + " (" + project.Piece + " at " + project.X + "," + project.Y + ") at tick "
                       + colony.Now.Tick.ToString(CultureInfo.InvariantCulture) + ": ";
        if (!project.Paused && !project.Cancelled && BuildJob(project) is Job job)
        {
            var why = Why(job.Id);
            return why == null ? null : why with { Trace = trace + why.Trace };
        }
        if (project.Blocked != null)
            return new Explanation(name + " is waiting: " + project.Blocked + ".", project.NextStep ?? "",
                                   trace + (project.Cancelled ? "cancelled; " : "") + (project.Paused ? "paused; " : "")
                                   + string.Join(", ", kind.Materials.Select(m => m.Key + " " + Stocks[project.Stock].Count(m.Key) + "/" + m.Value)));
        return new Explanation(name + " is waiting for its materials to be carried there.", "Wait: they are on their way.",
                               trace + "hauls " + jobs.Values.Count(j => j.To == project.Stock));
    }

    internal void Put(Project project) => projects[project.Id.Value] = project;
}
