// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using WardensReckoning.Sim;

namespace WardensReckoning.Colony;

/// <summary>
/// The colony's state (step 12: only its foundations). Everything the colony is lives here or below, so that a save
/// can write all of it and the same colony with the same commands always comes out the same (FP-07):
/// - the clock (`Now`), which moves only when `Run` is called;
/// - the identifier counters (`Ids`);
/// - every system's dice (`DiceFor`), each made from the colony's seed and the system's name, as the history's are;
/// - the world beside it (`World`, step 42), which runs one year at each of the colony's new years.
/// </summary>
public sealed class Colony
{
    /// <summary>The seed every system's dice come from.</summary>
    public long Seed { get; }

    /// <summary>When the colony was founded.</summary>
    public Moment Founded { get; }

    /// <summary>What the colony knows of the world beyond it (step 38, library Review 52): only the land and the
    /// rumours, unless it was founded with the whole world shown.</summary>
    public WorldKnowledge Knowledge { get; set; } = new();

    /// <summary>
    /// The world the colony was founded in, running on beside it (step 42, library Review 56), or null: a colony
    /// founded on a world that cannot run on (an export without "continue"), or one made without a world (the
    /// tests). The world is the history's `Game`: its factions, towns and wars, a year at a time. Nothing passes
    /// between it and the colony yet (Y3): the world does not know of the colony, and the colony only keeps the
    /// world's years turning.
    /// </summary>
    public Game? World { get; private set; }

    /// <summary>
    /// The world's year before the colony's first (Y1): 300 for a colony founded in a world whose history ends in
    /// year 300, so the colony's first year shows as 301. 0 for a colony made without a world, which shows Year 1.
    /// The colony's clock still counts from its own Year 1; this is only added where a year is shown.
    /// </summary>
    public int YearsBefore { get; private set; }

    /// <summary>
    /// Joins the colony to its world (once, at its founding, before it runs; or when a save is loaded): `game` runs
    /// on beside it (null: a world that cannot run on), and the colony's years follow `worldYear`, the world's last
    /// year (game.Year with a game).
    /// </summary>
    public void Join(Game? game, int worldYear)
    {
        if (game != null && game.Year != worldYear + Now.Year - 1)
            throw new InvalidOperationException("the world is in year " + game.Year + ", the colony in " + (worldYear + Now.Year));
        World = game;
        YearsBefore = worldYear;
    }

    /// <summary>The world's year of a moment: its year counted from the colony's founding, plus `YearsBefore`.</summary>
    public int YearOf(Moment moment) => moment.Year + YearsBefore;

    /// <summary>A moment as the player sees it, with the world's year: "1st of Aven, Year 301, 08:00".</summary>
    public string Shown(Moment moment) => moment.Shown(YearsBefore);

    /// <summary>The founders' pasts (step 44a, library Review 58 R4): who each was before they set out, by colonist.
    /// Empty for a colony founded without a world (the tests).</summary>
    public Dictionary<ColonistId, FounderPast> Pasts { get; } = new();

    /// <summary>Where the colony stands on the world map (its founding site's cell), and the world's width in cells: to
    /// say where things lie from it (step 44a). Null for a colony founded without a world.</summary>
    public (int X, int Y)? Site { get; set; }

    /// <summary>The world's width in cells (with `Site`).</summary>
    public int WorldSize { get; set; }

    /// <summary>The rumours the colony has heard (step 44a: the founders', told at the founding), in the order heard.</summary>
    public List<Rumour> Rumours { get; } = new();

    /// <summary>The colony's time now.</summary>
    public Moment Now { get; private set; }

    /// <summary>The identifier counters: shared with the colony's visits (step 44c2b), so a colonist, their arms
    /// and the goods in them keep their numbers on the site's map and back, and no number is given out twice.</summary>
    public IdCounters Ids { get; }

    /// <summary>
    /// The places the colony's expeditions are at (step 44c2b, library Review 60 E5, E11): each a colony of its own on
    /// the site's local map, by expedition number, running in step with this one. Only the party is there; it lives
    /// there as at home, with what it carries, until it leaves.
    /// </summary>
    public IReadOnlyDictionary<long, Colony> Visits => visits;
    readonly SortedDictionary<long, Colony> visits = new();

    /// <summary>The visit of expedition `expedition`, or null.</summary>
    public Colony? VisitOf(CaravanId expedition) => visits.GetValueOrDefault(expedition.Value);

    /// <summary>For a visit (step 44c2b): the expedition it is the site of, at home. Null for a colony at home.</summary>
    public CaravanId? VisitFor { get; internal set; }

    internal void AddVisit(CaravanId expedition, Colony site)
    {
        if (site.Ids != Ids || site.Now != Now)
            throw new InvalidOperationException("a visit shares the colony's numbers and time");
        site.VisitFor = expedition;
        visits[expedition.Value] = site;
    }

    internal void RemoveVisit(CaravanId expedition) => visits.Remove(expedition.Value);

    /// <summary>
    /// The sites parties have left and the colony keeps (step 50, library Review 62 F1), by world cell: each a colony of
    /// its own, as a visit was, but **paused**: its clock stopped at the moment the party left (`Now`), and nothing on
    /// it runs. A party coming back to that cell within content.KeptSiteDays finds it as it was left, once the days away
    /// are caught up (Work.Visit). Only the colony at home keeps sites.
    /// </summary>
    public IReadOnlyDictionary<(int X, int Y), Colony> KeptSites => keptSites;
    readonly SortedDictionary<(int X, int Y), Colony> keptSites = new();

    // Keeps a site a party left (its Site is its cell); one at the same cell is replaced.
    internal void Keep(Colony site)
    {
        if (site.Site is not (int, int) cell || site.Ids != Ids || site.Now.Tick > Now.Tick)
            throw new InvalidOperationException("a kept site has a cell, shares the colony's numbers, and is not ahead of it");
        site.VisitFor = null;
        keptSites[cell] = site;
    }

    // Takes the kept site at `cell` out of the kept ones (to visit it again, or because it is gone); null if none.
    internal Colony? Unkeep((int X, int Y) cell) => keptSites.Remove(cell, out var site) ? site : null;

    /// <summary>The colony's goods: inventories, reservations and the ledger (step 13).</summary>
    public Stocks Stocks { get; }

    readonly SortedDictionary<string, Dice> dice = new(StringComparer.Ordinal);

    /// <summary>What the colony knows (goods, recipes...), or null for a colony with no work (as in step 12).</summary>
    public Content? Content { get; }

    /// <summary>The colony's work: its workers, workshops and jobs (step 13b; null without content).</summary>
    public Work? Work { get; }

    /// <summary>The ground it stands on (step 15a), or null: open ground without bounds, where colonists walk
    /// straight (as in steps 13 and 14).</summary>
    public Ground? Ground { get; private set; }

    /// <summary>Lays the colony on a ground (once, before anyone or anything is placed).</summary>
    public void Lay(Ground ground)
    {
        if (Ground != null)
            throw new InvalidOperationException("the colony already has its ground");
        if (Stocks.Inventories.Count > 0 || Work?.Workers.Count > 0 || Work?.Sites.Count > 0)
            throw new InvalidOperationException("lay the ground before placing anything");
        Ground = ground;
    }

    /// <summary>Puts back the ground a save kept.</summary>
    internal void SetGround(Ground? ground) => Ground = ground;

    /// <summary>A colony from `seed`, founded at `founded`; `ids`: the counters of the colony it is a visit of (step
    /// 44c2b), or null for new ones.</summary>
    public Colony(long seed, Moment founded, Content? content = null, IdCounters? ids = null)
    {
        Seed = seed;
        Founded = founded;
        Now = founded;
        Ids = ids ?? new IdCounters();
        Stocks = new Stocks(Ids);
        Content = content;
        Work = content == null ? null : new Work(this, content);
    }

    /// <summary>The dice of one system ("weather", "births"...): made the first time they are asked for, then kept,
    /// and kept in a save. One system rolling more never changes what another rolls.</summary>
    public Dice DiceFor(string system)
    {
        if (!dice.TryGetValue(system, out var found))
            dice[system] = found = new Dice(Seed, "colony " + system);
        return found;
    }

    /// <summary>Every system's dice made so far, by name (for a save).</summary>
    public IReadOnlyDictionary<string, Dice> AllDice => dice;

    /// <summary>Puts back dice a save kept.</summary>
    public void SetDice(string system, Dice saved) => dice[system] = saved;

    /// <summary>
    /// Runs the colony on by `ticks` seconds, one tick at a time: each second the work is done (Work.Tick: the
    /// walking every second, everything else on the whole minutes), then `eachTick`, if given (for the tests).
    ///
    /// At midnight on the first day of a year (a tick that is a whole number of years) the world runs the year just
    /// lived (step 42, Review 56 Y2): at the start of 302 it runs 301. `%` is the remainder, as in Python.
    ///
    /// The visits (step 44c2b) run their second first, then the colony's own work, so a visit made during this
    /// second (a party arriving) starts with the next one, at the same time as the colony.
    /// </summary>
    public void Run(long ticks, Action<Colony>? eachTick = null)
    {
        if (ticks < 0)
            throw new ArgumentOutOfRangeException(nameof(ticks), "time does not run backwards");
        for (long i = 0; i < ticks; i++)
        {
            Now = Now.After(1);
            if (World != null && Now.Tick % Calendar.TicksPerYear == 0)
                YearCore.RunYear(World);
            foreach (var visit in visits.Values.ToList())
                visit.Run(1);
            Work?.Tick();
            eachTick?.Invoke(this);
        }
    }

    /// <summary>Runs the colony on by `minutes` game minutes (60 ticks each), then `eachMinute` after each, if
    /// given: for tests and tools that think in minutes.</summary>
    public void RunMinutes(long minutes, Action<Colony>? eachMinute = null)
    {
        if (minutes < 0)
            throw new ArgumentOutOfRangeException(nameof(minutes), "time does not run backwards");
        for (long i = 0; i < minutes; i++)
        {
            Run(Calendar.TicksPerMinute);
            eachMinute?.Invoke(this);
        }
    }

    /// <summary>Sets the clock (only for loading a save).</summary>
    internal void SetNow(Moment now) => Now = now;
}
