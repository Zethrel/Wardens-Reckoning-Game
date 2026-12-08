// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
namespace WardensReckoning.Colony;

/// <summary>What the player says of the water in a store or a source (step 19b, library Review 37: Daily Life §7.1).
/// </summary>
public enum WaterMark
{
    /// <summary>Drunk from as it is (as every store is, until marked).</summary>
    None,
    /// <summary>Not drunk from as it is: its water is boiled first, and the boiled water carried to another store.</summary>
    BoilFirst,
    /// <summary>Not drunk from, nor fetched from for drinking (it may still be washed in).</summary>
    DoNotDrink,
}

/// <summary>What kind of place an inventory is.</summary>
public enum Holder
{
    /// <summary>A store: a stockpile, a granary, the founders' carts.</summary>
    Store,
    /// <summary>What a workshop has at hand to work with.</summary>
    WorkshopInput,
    /// <summary>What a workshop has made, waiting to be carried away.</summary>
    WorkshopOutput,
    /// <summary>What a person is carrying.</summary>
    Carrier,
    /// <summary>The materials brought to a construction project (step 15a).</summary>
    Construction,
    /// <summary>An expedition's packs at its meeting place (step 44b1): what it takes, and what it brings back.</summary>
    Expedition,
}

/// <summary>
/// One inventory: a place goods are, with whole units of each good. A store, a workshop's shelf and a carrier's
/// arms are all inventories, so every unit of goods is always in exactly one of them: it always has a custodian.
/// </summary>
public sealed class Inventory(InventoryId id, string name, Holder holder, double x, double y)
{
    public InventoryId Id { get; } = id;
    public string Name { get; } = name;
    public Holder Holder { get; } = holder;
    /// <summary>Where it is, in metres (step 13: points; the tile grid comes with construction, step 15).</summary>
    public double X { get; set; } = x;
    public double Y { get; set; } = y;

    readonly SortedDictionary<string, int> goods = new(StringComparer.Ordinal);
    readonly SortedDictionary<string, int> kept = new(StringComparer.Ordinal);

    readonly SortedSet<string> accepts = new(StringComparer.Ordinal);

    /// <summary>For a store: the goods it takes (empty: every good). Carriers and workshops ignore it. A stockpile
    /// tile's are its stockpile's, shared by all its tiles.</summary>
    public SortedSet<string> Accepts => Pile?.Accepts ?? accepts;

    bool emptying;

    /// <summary>For a store: being emptied (step 15b), as the founders' carts are once there is somewhere better:
    /// its goods are carried to other stores that take them, when nobody has other work, and nothing is brought
    /// here. A stockpile tile is emptied with its whole stockpile.</summary>
    public bool Emptying
    {
        get => Pile?.Emptying ?? emptying;
        set
        {
            if (Pile != null)
                Pile.Emptying = value;
            else
                emptying = value;
        }
    }

    /// <summary>A load put down where it was (step 30a fix): carried goods whose haul was cancelled, with no store
    /// that has room for all of them. It is emptied like the carts (Emptying), and gone once empty.</summary>
    public bool Loose { get; set; }

    /// <summary>For a stockpile tile (step 30a): its tile, one by one, or null for a store at a point.</summary>
    public Area? Area { get; internal set; }

    /// <summary>For a stockpile tile (step 30a, library Review 45 D5): the stockpile it is one tile of. Each tile is
    /// a store of its own, with its own goods, room and claims; the stockpile only groups them, under one name and
    /// one list of goods taken.</summary>
    public Stockpile? Pile { get; internal set; }

    /// <summary>For a store that only gives (step 19a): a river, a brook, a lake, a well. Water is drawn from it, but
    /// nothing is ever carried to it (the founders' water is not poured into the brook).</summary>
    public bool SourceOnly { get; set; }

    /// <summary>For a store that holds only so much (step 19a, library Review 37: a water barrel, 100 litres; a wash
    /// basin, 20): how many units in all, or null: no limit.</summary>
    public int? Capacity { get; set; }

    /// <summary>Covered, as the founders' carts are (step 31b, library Review 47 S7): food keeps here longer than on
    /// open ground, not as long as indoors.</summary>
    public bool Covered { get; set; }

    /// <summary>A wash basin (step 19a): colonists wash here with its water.</summary>
    public bool WashPlace { get; set; }

    /// <summary>The player's mark on a store or a water source (step 19b): drink freely, boil first, or do not
    /// drink.</summary>
    public WaterMark Mark { get; set; }

    /// <summary>Whether goods of `good` may be brought here to be stored (its room is the hauler's to check:
    /// Work.RoomIn).</summary>
    public bool Takes(string good) =>
        Holder == Holder.Store && !Emptying && !SourceOnly && (Accepts.Count == 0 || Accepts.Contains(good));

    /// <summary>Units of each good here (goods with none are left out).</summary>
    public IReadOnlyDictionary<string, int> Goods => goods;

    public int Count(string good) => goods.GetValueOrDefault(good);

    /// <summary>A protected reserve: units of a good that may not be taken from here (the library's "keep" policy).</summary>
    public IReadOnlyDictionary<string, int> Kept => kept;

    /// <summary>Keep at least `amount` of `good` here (0: keep none).</summary>
    public void Keep(string good, int amount)
    {
        if (amount < 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "a reserve cannot be below 0");
        if (amount == 0)
            kept.Remove(good);
        else
            kept[good] = amount;
    }

    // ---- Lots (step 31a, library Review 47) ----------------------------------------------------------------------
    // Every good here is kept as lots: units with the same share of their life spent. A lot's share is in millionths:
    // 0 is fresh, LifeSpan (1,000,000) is the end of its life (Review 47: food spoils; step 31b spends it). Millionths
    // (not ten thousandths, the 31 review's fix) so that rounding a day's share up costs at most a day, even for food
    // that keeps for years.
    // A good that does not spoil is always one fresh lot. The units of a good are always the sum of its lots.
    readonly Dictionary<string, SortedDictionary<int, int>> lots = new(StringComparer.Ordinal);

    /// <summary>A lot's whole life, in millionths: a lot that has spent this much is spoiled.</summary>
    public const int LifeSpan = 1_000_000;

    /// <summary>The lots of `good` here, the most spent (the first to spoil) first: (life spent, units).</summary>
    public IReadOnlyList<(int Spent, int Count)> Lots(string good) =>
        lots.TryGetValue(good, out var l) ? l.Reverse().Select(p => (p.Key, p.Value)).ToList() : new List<(int, int)>();

    /// <summary>Fresh units arriving, or units leaving (a negative amount: the first to spoil leave first).</summary>
    internal void Add(string good, int amount)
    {
        if (amount >= 0)
            Put(good, new[] { (0, amount) });
        else
            Take(good, -amount);
    }

    /// <summary>
    /// Takes `amount` of `good` out, the lots that have spent the most of their life first (first-expiring, first-out,
    /// library Logistics §3.7), and returns the lots taken, so wherever they go they keep the life they had.
    /// </summary>
    internal List<(int Spent, int Count)> Take(string good, int amount)
    {
        if (amount > Count(good))
            throw new InvalidOperationException(Name + " would hold " + (Count(good) - amount) + " " + good);   // never happens: callers check
        var taken = new List<(int, int)>();
        var mine = lots.GetValueOrDefault(good);
        int left = amount;
        while (left > 0)
        {
            var (spent, count) = mine!.Last();
            int n = Math.Min(left, count);
            taken.Add((spent, n));
            if (n == count)
                mine.Remove(spent);
            else
                mine[spent] = count - n;
            left -= n;
        }
        Recount(good);
        return taken;
    }

    /// <summary>Puts lots of `good` here: each joins the lot with the same life spent, or is a lot of its own.</summary>
    internal void Put(string good, IEnumerable<(int Spent, int Count)> arriving)
    {
        // Checked before anything changes (the 31 review's fix): no lot is odd, and the good's units still fit in a
        // whole number (int) afterwards, so lots and count never disagree.
        var lotsIn = arriving.ToList();
        foreach (var (spent, count) in lotsIn)
            if (count < 0 || spent < 0 || spent > LifeSpan)
                throw new ArgumentException("a lot of " + count + " " + good + " with " + spent + " of its life spent");
        if ((long)Count(good) + lotsIn.Sum(l => (long)l.Count) > int.MaxValue)
            throw new InvalidOperationException(Name + " cannot hold more than " + int.MaxValue + " " + good);
        foreach (var (spent, count) in lotsIn)
        {
            if (count == 0)
                continue;
            if (!lots.TryGetValue(good, out var mine))
                lots[good] = mine = new SortedDictionary<int, int>();
            mine[spent] = mine.GetValueOrDefault(spent) + count;
        }
        Recount(good);
    }

    /// <summary>Each lot of `good` spends `share` more of its life (step 31b), no further than the end of it.</summary>
    internal void Spend(string good, int share)
    {
        if (!lots.TryGetValue(good, out var mine) || share <= 0)
            return;
        var aged = mine.Select(p => (Math.Min(LifeSpan, p.Key + share), p.Value)).ToList();
        mine.Clear();
        Put(good, aged);
    }

    // The units of a good: the sum of its lots (none left: the good is gone from here).
    void Recount(string good)
    {
        int now = lots.TryGetValue(good, out var mine) ? mine.Values.Sum() : 0;
        if (now == 0)
        {
            goods.Remove(good);
            lots.Remove(good);
        }
        else
            goods[good] = now;
    }
}

/// <summary>
/// A stockpile (step 15b; step 30a, library Review 45): a block of tiles the player marked for storing goods. Each
/// tile is a store of its own (an `Inventory` with `Pile` set): it holds one good at a time, as many units as fit in
/// its litres (construction.json "stockpiles"), and goods are carried to that tile. The stockpile itself holds
/// nothing: it is the tiles' shared name, the goods they take (`Accepts`) and whether they are being emptied.
/// Neighbouring tiles never share their goods.
/// </summary>
public sealed class Stockpile(int number, string name, Area area)
{
    /// <summary>Its number: 1, 2, 3... (the lowest free when it was made). Never changes.</summary>
    public int Number { get; } = number;
    public string Name { get; } = name;
    /// <summary>The tiles it covers.</summary>
    public Area Area { get; } = area;
    /// <summary>The goods its tiles take (empty: every good but liquids).</summary>
    public SortedSet<string> Accepts { get; } = new(StringComparer.Ordinal);
    /// <summary>Being emptied, to be removed (step 15b): its goods are carried to other stores, and nothing is
    /// brought here.</summary>
    public bool Emptying { get; set; }

    internal readonly List<Inventory> tiles = new();

    /// <summary>Its tiles' stores, row by row from the top left (those not closed yet: a stockpile being removed
    /// loses each tile as it is emptied).</summary>
    public IReadOnlyList<Inventory> Tiles => tiles;

    /// <summary>Its middle, in metres.</summary>
    public double X => Area.X + Area.Width / 2.0;
    public double Y => Area.Y + Area.Height / 2.0;

    /// <summary>Units of each good on all its tiles (goods with none are left out).</summary>
    public IReadOnlyDictionary<string, int> Goods =>
        tiles.SelectMany(t => t.Goods).GroupBy(g => g.Key, StringComparer.Ordinal)
             .ToDictionary(g => g.Key, g => g.Sum(p => p.Value), StringComparer.Ordinal);

    /// <summary>Units of `good` on all its tiles.</summary>
    public int Count(string good) => tiles.Sum(t => t.Count(good));

    /// <summary>Whether inventory `id` is one of its tiles.</summary>
    public bool Has(InventoryId id) => tiles.Any(t => t.Id == id);

    /// <summary>The store of tile (x, y), or null if it is not one of its tiles.</summary>
    public Inventory? TileAt(int x, int y) => tiles.FirstOrDefault(t => t.Area!.X == x && t.Area.Y == y);
}

/// <summary>A block of tiles: `Width` by `Height` from tile (X, Y).</summary>
public sealed record Area(int X, int Y, int Width, int Height)
{
    public bool Covers(int x, int y) => x >= X && y >= Y && x < X + Width && y < Y + Height;
    public IEnumerable<(int X, int Y)> Tiles =>
        Enumerable.Range(Y, Height).SelectMany(y => Enumerable.Range(X, Width).Select(x => (x, y)));
}

/// <summary>A claim on goods in an inventory, for one purpose: claimed goods stay where they are, but nobody else
/// may claim or take them.</summary>
public sealed record Reservation(ReservationId Id, InventoryId Inventory, string Good, int Amount, string Purpose);

/// <summary>What happened to goods, as one line of the ledger.</summary>
public enum Change
{
    /// <summary>Goods arrived from outside the colony (the founders' supplies).</summary>
    Arrived,
    /// <summary>Goods moved from one inventory to another.</summary>
    Moved,
    /// <summary>Goods used up (a recipe's inputs).</summary>
    Used,
    /// <summary>Goods made (a recipe's outputs).</summary>
    Made,
    /// <summary>Food that spoiled, and rotted away (step 31b, library Review 47).</summary>
    Spoiled,
    /// <summary>Goods that left for another map, in a colonist's arms (step 44c2b: a party arriving at its site, or
    /// leaving it); on the other map they arrive (Arrived).</summary>
    Left,
    /// <summary>Goods taken by others from a site the party left and kept (step 50, library Review 62 F1): gone from
    /// the colony's hands.</summary>
    Taken,
}

/// <summary>One line of the ledger: which operation, when, what changed, how much, from where and to where.</summary>
public sealed record Entry(OperationId Operation, long Tick, Change Change, string Good, int Amount,
                           InventoryId? From, InventoryId? To);

/// <summary>Why something could not be done, in words for the player (null: it was done).</summary>
public sealed record Outcome(bool Done, string? Why = null, bool AlreadyDone = false)
{
    public static readonly Outcome Ok = new(true);
    public static Outcome No(string why) => new(false, why);
}

/// <summary>
/// The colony's goods (the design library's inventories, reservations and transfer transactions; step 13a).
///
/// - **Every change is an operation** with its own identifier, and is written in the ledger. An operation done
///   once is never done again: if the same operation comes a second time (a doubled order, a replay after a
///   load) nothing changes and it says so ("exactly once", FP-05).
/// - **Goods are counted, never lost**: they only come in through `Arrive` (from outside) or `Make` (a recipe),
///   and only leave through `Use` (a recipe). Every other change moves them between inventories.
/// - **Taking needs a claim**: goods are first reserved (`Reserve`), and only reserved goods are moved or used. A
///   reservation cannot claim goods someone else claimed, or a store's protected reserve.
/// </summary>
public sealed class Stocks(IdCounters ids)
{
    readonly SortedDictionary<long, Inventory> inventories = new();
    readonly SortedDictionary<long, Reservation> reservations = new();
    readonly HashSet<long> done = new();
    readonly List<Entry> ledger = new();

    public IReadOnlyCollection<Inventory> Inventories => inventories.Values;

    readonly SortedDictionary<int, Stockpile> piles = new();

    /// <summary>The stockpiles (step 30a), by number.</summary>
    public IReadOnlyCollection<Stockpile> Piles => piles.Values;

    /// <summary>A stockpile by number, or null.</summary>
    public Stockpile? Pile(int number) => piles.GetValueOrDefault(number);

    /// <summary>
    /// A new stockpile over `area`, numbered `number`: one empty store for each tile, row by row, each at its tile's
    /// middle and named after the stockpile.
    /// </summary>
    public Stockpile OpenPile(int number, string name, Area area)
    {
        if (piles.ContainsKey(number))
            throw new ArgumentException("there is already a stockpile " + number, nameof(number));
        var pile = new Stockpile(number, name, area);
        foreach (var (x, y) in area.Tiles)
        {
            var tile = Open(name, Holder.Store, x + 0.5, y + 0.5);
            tile.Area = new Area(x, y, 1, 1);
            tile.Pile = pile;
            pile.tiles.Add(tile);
        }
        piles[number] = pile;
        return pile;
    }

    /// <summary>Removes a stockpile whose tiles are all closed.</summary>
    internal void RemovePile(int number)
    {
        if (piles.TryGetValue(number, out var pile) && pile.tiles.Count > 0)
            throw new InvalidOperationException(pile.Name + " still has tiles");
        piles.Remove(number);
    }

    // For loading a save: the stockpile, then each tile store put into it.
    internal void PutPile(Stockpile pile) => piles[pile.Number] = pile;
    internal static void JoinPile(Inventory tile, Stockpile pile)
    {
        tile.Pile = pile;
        pile.tiles.Add(tile);
    }
    public IReadOnlyCollection<Reservation> Reservations => reservations.Values;
    public IReadOnlyList<Entry> Ledger => ledger;

    /// <summary>Whether an operation has been done.</summary>
    public bool Done(OperationId operation) => done.Contains(operation.Value);

    /// <summary>A new, empty inventory.</summary>
    public Inventory Open(string name, Holder holder, double x, double y)
    {
        var inventory = new Inventory(ids.Next<InventoryId>(), name, holder, x, y);
        inventories[inventory.Id.Value] = inventory;
        return inventory;
    }

    public Inventory this[InventoryId id] => inventories[id.Value];

    /// <summary>Units of `good` in `inventory` claimed by reservations.</summary>
    public int Reserved(InventoryId inventory, string good) =>
        reservations.Values.Where(r => r.Inventory == inventory && r.Good == good).Sum(r => r.Amount);

    /// <summary>Units of `good` in `inventory` free to claim: there, not claimed, not kept as a reserve.</summary>
    public int Free(InventoryId inventory, string good)
    {
        var here = this[inventory];
        return Math.Max(0, here.Count(good) - Reserved(inventory, good) - here.Kept.GetValueOrDefault(good));
    }

    /// <summary>Claims `amount` of `good` in `inventory` for `purpose`, or says why it cannot.</summary>
    public (Reservation? Reservation, Outcome Outcome) Reserve(InventoryId inventory, string good, int amount, string purpose)
    {
        if (amount < 1)
            return (null, Outcome.No("nothing to claim"));
        var here = this[inventory];
        int free = Free(inventory, good);
        if (free < amount)
        {
            int has = here.Count(good), claimed = Reserved(inventory, good), keep = here.Kept.GetValueOrDefault(good);
            string why = here.Name + " has " + has + " " + good;
            if (claimed > 0)
                why += ", " + claimed + " already claimed";
            if (keep > 0)
                why += ", " + keep + " kept as a reserve";
            return (null, Outcome.No(why + ": " + free + " free, " + amount + " wanted"));
        }
        var reservation = new Reservation(ids.Next<ReservationId>(), inventory, good, amount, purpose);
        reservations[reservation.Id.Value] = reservation;
        return (reservation, Outcome.Ok);
    }

    /// <summary>Lets a claim go: the goods stay, free again.</summary>
    public void Release(ReservationId reservation) => reservations.Remove(reservation.Value);

    /// <summary>Goods arriving from outside (the founders' supplies), as operation `operation` at `tick`: fresh, or
    /// with `spent` of their life already spent (in ten thousandths, Inventory.LifeSpan).</summary>
    public Outcome Arrive(OperationId operation, long tick, InventoryId to, string good, int amount, int spent = 0)
    {
        if (done.Contains(operation.Value))
            return new Outcome(true, "already done", AlreadyDone: true);
        if (amount < 1)
            return Outcome.No("nothing arrives");
        this[to].Put(good, new[] { (spent, amount) });
        Record(new Entry(operation, tick, Change.Arrived, good, amount, null, to));
        return Outcome.Ok;
    }

    /// <summary>Moves the goods `reservation` claimed to `to`; the claim is used up.</summary>
    public Outcome Move(OperationId operation, long tick, ReservationId reservation, InventoryId to)
    {
        if (done.Contains(operation.Value))
            return new Outcome(true, "already done", AlreadyDone: true);
        if (!reservations.TryGetValue(reservation.Value, out var claim))
            return Outcome.No("the claim is gone (it was used or let go)");
        if (claim.Inventory == to)
            return Outcome.No("the goods are already there");
        // Checked before anything changes (the 31 fix review): goods taken out and then refused would be lost.
        if ((long)this[to].Count(claim.Good) + claim.Amount > int.MaxValue)
            return Outcome.No("more than a whole number holds would be there");
        // The lots that spoil first go first, and keep their life where they go (step 31a).
        this[to].Put(claim.Good, this[claim.Inventory].Take(claim.Good, claim.Amount));
        reservations.Remove(reservation.Value);
        Record(new Entry(operation, tick, Change.Moved, claim.Good, claim.Amount, claim.Inventory, to));
        return Outcome.Ok;
    }

    /// <summary>
    /// A recipe's work done: the goods `inputs` claimed are used up and `outputs` are made in `into`, all in one
    /// operation, so a recipe is never half done.
    /// </summary>
    public Outcome Make(OperationId operation, long tick, IReadOnlyList<ReservationId> inputs, InventoryId into,
                        IReadOnlyDictionary<string, int> outputs)
    {
        if (done.Contains(operation.Value))
            return new Outcome(true, "already done", AlreadyDone: true);
        var claims = new List<Reservation>();
        foreach (var id in inputs)
            if (reservations.TryGetValue(id.Value, out var claim))
                claims.Add(claim);
            else
                return Outcome.No("a claim on the inputs is gone (it was used or let go)");
        foreach (var claim in claims)
        {
            this[claim.Inventory].Add(claim.Good, -claim.Amount);
            reservations.Remove(claim.Id.Value);
            Record(new Entry(operation, tick, Change.Used, claim.Good, claim.Amount, claim.Inventory, null), first: false);
        }
        foreach (var (good, amount) in outputs)
        {
            this[into].Add(good, amount);
            Record(new Entry(operation, tick, Change.Made, good, amount, null, into), first: false);
        }
        done.Add(operation.Value);
        return Outcome.Ok;
    }

    /// <summary>
    /// Food at the end of its life rots away (step 31b, library Review 47 S4): up to `amount` units of `good` in
    /// `inventory` that have spent all their life, none of them claimed. Recorded in the ledger as spoiled.
    /// </summary>
    public Outcome Spoil(OperationId operation, long tick, InventoryId inventory, string good, int amount)
    {
        if (done.Contains(operation.Value))
            return new Outcome(true, "already done", AlreadyDone: true);
        var here = this[inventory];
        int spoiled = here.Lots(good).Where(l => l.Spent >= Inventory.LifeSpan).Sum(l => l.Count);
        if (amount < 1 || amount > spoiled || amount > here.Count(good) - Reserved(inventory, good))
            return Outcome.No("not that much has spoiled, unclaimed");
        here.Take(good, amount);                            // the most spent first: the spoiled ones
        Record(new Entry(operation, tick, Change.Spoiled, good, amount, inventory, null));
        return Outcome.Ok;
    }

    /// <summary>
    /// Goods taken by others (step 50, library Review 62 F1: from a kept site while nobody is there): `amount` units of
    /// `good` from `inventory`, none of them claimed, the most spent first. Recorded in the ledger as taken.
    /// </summary>
    public Outcome Lose(OperationId operation, long tick, InventoryId inventory, string good, int amount)
    {
        if (done.Contains(operation.Value))
            return new Outcome(true, "already done", AlreadyDone: true);
        if (amount < 1 || amount > Free(inventory, good))
            return Outcome.No("not that much is there, unclaimed");
        this[inventory].Take(good, amount);
        Record(new Entry(operation, tick, Change.Taken, good, amount, inventory, null));
        return Outcome.Ok;
    }

    void Record(Entry entry, bool first = true)
    {
        ledger.Add(entry);
        if (first)
            done.Add(entry.Operation.Value);
    }

    /// <summary>Units of `good` in the whole colony.</summary>
    public int Total(string good) => inventories.Values.Sum(i => i.Count(good));

    /// <summary>
    /// Units of `good` the ledger says there should be: what arrived and was made, less what was used. Equal to
    /// `Total` always, or goods were lost or made from nothing.
    /// </summary>
    public int Accounted(string good) => ledger.Where(e => e.Good == good).Sum(e => e.Change switch
    {
        Change.Arrived or Change.Made => e.Amount,
        Change.Used or Change.Spoiled or Change.Left or Change.Taken => -e.Amount,
        _ => 0,
    });

    /// <summary>Closes an inventory that is empty and has no claims on it (a finished or cancelled building
    /// site): it is gone, and its number is never used again.</summary>
    public void Close(InventoryId id)
    {
        if (this[id].Goods.Count > 0 || reservations.Values.Any(r => r.Inventory == id))
            throw new InvalidOperationException(this[id].Name + " still holds goods or claims");
        this[id].Pile?.tiles.Remove(this[id]);           // a stockpile's tile: no longer one of its tiles
        inventories.Remove(id.Value);
        closed.Add(id.Value);
    }

    /// <summary>
    /// Hands inventory `id` over to another map (step 44c2b: a colonist's arms, as a party arrives at its site or leaves
    /// it): it leaves these stocks, with everything in it, each good written in the ledger as having left. It may have
    /// no claims on it. Its number is kept among the closed ones (the ledger names it) until it comes back (`Take`).
    /// </summary>
    public Inventory Hand(OperationId operation, long tick, InventoryId id)
    {
        var inventory = this[id];
        if (reservations.Values.Any(r => r.Inventory == id) || inventory.Pile != null)
            throw new InvalidOperationException(inventory.Name + " has claims on it, or is a stockpile's tile");
        foreach (var (good, amount) in inventory.Goods.OrderBy(g => g.Key, StringComparer.Ordinal))
            Record(new Entry(operation, tick, Change.Left, good, amount, id, null));
        done.Add(operation.Value);
        inventories.Remove(id.Value);
        closed.Add(id.Value);
        return inventory;
    }

    /// <summary>Takes in an inventory handed over from another map (step 44c2b), with everything in it, each good
    /// written in the ledger as arrived. It keeps its number (and its goods their age).</summary>
    public void Take(OperationId operation, long tick, Inventory inventory)
    {
        if (inventories.ContainsKey(inventory.Id.Value))
            throw new InvalidOperationException(inventory.Name + " is here already");
        closed.Remove(inventory.Id.Value);
        inventories[inventory.Id.Value] = inventory;
        foreach (var (good, amount) in inventory.Goods.OrderBy(g => g.Key, StringComparer.Ordinal))
            Record(new Entry(operation, tick, Change.Arrived, good, amount, null, inventory.Id));
        done.Add(operation.Value);
    }

    // Inventories closed (step 16): the ledger may still name them, so a save keeps their numbers.
    readonly SortedSet<long> closed = new();

    /// <summary>The inventories closed so far: gone, but named in the ledger's past lines.</summary>
    public IEnumerable<InventoryId> Closed => closed.Select(c => new InventoryId(c));

    internal void PutClosed(InventoryId id) => closed.Add(id.Value);

    // For loading a save.
    internal void Put(Inventory inventory) => inventories[inventory.Id.Value] = inventory;
    internal void PutReservation(Reservation reservation) => reservations[reservation.Id.Value] = reservation;
    internal void PutEntry(Entry entry)
    {
        ledger.Add(entry);
        done.Add(entry.Operation.Value);
    }
}
