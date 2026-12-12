// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace WardensReckoning.Colony;

/// <summary>Content that cannot be used: every problem found, each naming its file, its place and what is wrong.</summary>
public sealed class ContentException(IReadOnlyList<string> problems)
    : Exception("The colony's content has " + problems.Count + " problem" + (problems.Count == 1 ? "" : "s") + ":\n"
                + string.Join("\n", problems))
{
    public IReadOnlyList<string> Problems { get; } = problems;
}

/// <summary>One kind of goods: how heavy and how big one unit is.</summary>
public sealed record Good(string Id, string Name, double MassKg, double VolumeL)
{
    /// <summary>A liquid (step 30a, library Review 45: water and fouled water): kept only in water barrels and wash
    /// basins, or drawn from a source, never on an open stockpile tile.</summary>
    public bool Liquid { get; init; }

    /// <summary>For a food that spoils (step 31b, library Review 47): how many days it keeps in spring and autumn on
    /// open ground, in the founders' carts (covered wagons) and indoors (a closed room); null: it does not spoil.</summary>
    public Keeps? Keeps { get; init; }
}

/// <summary>Days a food keeps in spring and autumn, by where it lies (step 31b, library Review 47).</summary>
public sealed record Keeps(double Open, double Carts, double Indoors);

/// <summary>A kind of workshop (a hand quern...).</summary>
public sealed record Workshop(string Id, string Name);

/// <summary>How one need grows and when it matters (needs.json), on a scale from 0 (none) to 100 (the limit). A
/// need that never fells anyone (hygiene) has `"collapse_hours": null`: CollapseHours is then infinity.</summary>
/// <summary>A free-time need (step 25a, library Review 42: Daily Life §11.1): its name, how fast it rises (points a
/// game hour, awake), the level at which the colonist "wants" it eased, and the words the inspector says then.</summary>
public sealed record LeisureNeed(string Id, string Name, double PerHour, double Wants, string Words);

/// <summary>
/// A free-time activity (step 25a, leisure.json): what the inspector calls it (`Doing`); where it happens
/// (`Place`: "trees", "water", "open", "workplace" or "camp"); when (`When`: names of `LeisureRules.Times`); how
/// many stops and how long at each; which free-time needs it eases, by how much a game hour spent at it; which
/// interests draw a colonist to it (broad interests by id, or "enjoyed_skill"); and, for practice, what share of
/// the same time at work it teaches.
/// </summary>
public sealed record Activity(string Id, string Name, string Doing, string Place, IReadOnlyList<string> When, int Stops,
                             int MinutesEach, IReadOnlyDictionary<string, double> EasesPerHour, IReadOnlyList<string> DrawnBy,
                             double Teaches);

/// <summary>
/// Free time (step 25a, leisure.json): the two free-time needs; the parts of the day by hours (`Times`: from, to; a
/// part may run past midnight, as dark from 21 to 6); the broad interests, by id and the words for them; how far a
/// colonist goes for free time (`WithinMetres`), how far apart the stops of a walk are (`StrollMetres`), how long an
/// interrupted or unavailable activity waits before it is offered again (`RetryMinutes`), how long a colonist who
/// found nothing to do waits before looking again (`LookAgainMinutes`), and the activities.
/// </summary>
public sealed record LeisureRules(IReadOnlyDictionary<string, LeisureNeed> Needs, IReadOnlyDictionary<string, (int From, int To)> Times,
                                  IReadOnlyDictionary<string, string> Interests, double WithinMetres, double StrollMetres,
                                  int RetryMinutes, int LookAgainMinutes, IReadOnlyList<Activity> Activities)
{
    /// <summary>The places an activity may need ("company": with other colonists: a talk, step 25b).</summary>
    public static readonly string[] Places = { "trees", "water", "open", "workplace", "camp", "company" };
    /// <summary>How talks go (step 25b).</summary>
    public TalkRules Talk { get; init; } = null!;
    /// <summary>The words for what colonists talk about (step 25b).</summary>
    public Topics Topics { get; init; } = null!;
    /// <summary>Between jobs in Work hours (step 25c).</summary>
    public BetweenJobsRules BetweenJobs { get; init; } = null!;
    /// <summary>Gathering places (step 25d).</summary>
    public GatheringRules Gathering { get; init; } = null!;
    /// <summary>What draws a colonist to practising: any skill they enjoy.</summary>
    public const string EnjoyedSkill = "enjoyed_skill";

    /// <summary>Whether `hour` falls in the part of the day `time` (an hour from `From` up to, not including, `To`).</summary>
    public bool InTime(string time, int hour) => Times[time] is var (from, to) && (from <= to ? hour >= from && hour < to : hour >= from || hour < to);
}

/// <summary>
/// Gathering places (step 25d, leisure.json "gathering"): how much more readily a colonist agrees to talk when asked
/// to meet at one (`Willing`, added to the chance), and how much more a talk there draws (`Drawn`, times the weight).
/// </summary>
public sealed record GatheringRules(double Willing, double Drawn);

/// <summary>
/// Between jobs in Work hours (step 25c, leisure.json "between_jobs"; library Review 43, Daily Life §11.1): how long a
/// colonist with no work idles before they may take free time (`WaitMinutes`), how far from their work area that free
/// time may be (`WithinMetres`), what share of an activity's usual easing it gives then (`EasesShare`), and the idling
/// itself (`Idle`: an activity of its own, not in the catalogue, easing nothing, within `IdleMetres` of their work
/// area).
/// </summary>
public sealed record BetweenJobsRules(int WaitMinutes, double WithinMetres, double EasesShare, double IdleMetres, Activity Idle)
{
    /// <summary>The idling's id, which no activity in the catalogue may have.</summary>
    public const string IdleId = "idle";
}

/// <summary>
/// How talks go (step 25b, leisure.json "talk"; library Review 42): at most `Most` colonists in one talk; how willing
/// a colonist is to be asked (`Willing`, a chance from 0 to 1, raised by their Social need and an interest in
/// company); how many hours back the colony's happenings are talked about (`RecentHours`); how many finished talks
/// are kept for later (`Kept`, for the relationships to come); how long each speaker's bubble shows, in ticks
/// (`BubbleTicks`, from real seconds at ×1).
/// </summary>
public sealed record TalkRules(int Most, double Willing, int RecentHours, int Kept, int BubbleTicks);

/// <summary>
/// The words for what colonists talk about (step 25b, leisure.json "topics"): the colony's happenings (a piece built,
/// with {piece}; someone ill, with {name} and {illness}; someone collapsed, with {name}; the arrival), a speaker's own
/// state (hungry, thirsty, tired, unwashed), work and interests they enjoy (by skill or broad interest), the time of
/// day (dusk, dark), and everyday topics when nothing else applies.
/// </summary>
public sealed record Topics(string Built, string Ill, string Collapsed, string Arrived, string Hungry, string Thirsty, string Tired,
                            string Unwashed, IReadOnlyDictionary<string, string> Enjoys, string Dusk, string Dark, IReadOnlyList<string> Everyday);

public sealed record NeedRule(string Name, double PerHour, double AsleepPerHour, double Peckish, double Wants, double Urgent,
                              double Critical, double CollapseHours);

/// <summary>Eating or drinking: the good, how many points of the need one unit eases, and how long it takes.</summary>
public sealed record Consumption(string Good, double Eases, int Minutes);

/// <summary>Washing (step 19a, library Review 37: Daily Life §7.2): the litres of `Good` a wash at a wash basin
/// uses (at the bank of fresh water: none), the points of hygiene it eases, and how long it takes.</summary>
public sealed record Washing(string Good, int Litres, double Eases, int Minutes);

/// <summary>
/// Fouled water (step 19b, library Review 37: Sanitation and Environmental Contamination §10, the Stage 2 choice;
/// sanitation.json): the good fouled water is; how many days apart, on average, a natural source fouls, and for how
/// many days (from, to); the share of foulings that show a sign, and the signs; and boiling: the litres boiled at
/// once, the fuel and how much of it, the minutes it takes.
/// </summary>
public sealed record SanitationRules(string FouledGood, double DaysBetween, int LastsFrom, int LastsTo, double SignShare,
                                     IReadOnlyList<string> Signs, int BoilLitres, string Fuel, int FuelUnits, int BoilMinutes);

/// <summary>
/// An illness (step 19b, library Review 37: Healthcare §10 item 8; health.json): its name; the chance that one
/// exposure makes someone ill; the hours before it shows (from, to) and that it lasts (from, to); and while it does,
/// the share of their usual work speed, and how many times as fast thirst and fatigue grow.
/// </summary>
public sealed record IllnessRule(string Name, double Chance, int OnsetFrom, int OnsetTo, int LastsFrom, int LastsTo,
                                 double Work, double Thirst, double Fatigue);

/// <summary>
/// The water rules (step 19a, library Review 37; needs.json "water"): the litres one load carries; how much a
/// river or a lake has (more than a colony draws: topped up every hour); a brook's litres a day for each month
/// (January first); the months a cold biome's water freezes; the biomes that are cold; and the piece that is the
/// ice hole.
/// </summary>
public sealed record WaterRules(int LoadLitres, int PlentyLitres, IReadOnlyList<int> BrookByMonth, IReadOnlySet<int> FreezingMonths,
                                IReadOnlySet<string> ColdBiomes, string IceHole);

/// <summary>The five schedule blocks of the design library (Daily Life §4.2).</summary>
public enum Block
{
    Sleep,
    Work,
    Meals,
    Recreation,
    Flexible,
}

/// <summary>A schedule template: what each of the day's 24 hours is for.</summary>
public sealed record Schedule(string Id, string Name, IReadOnlyList<Block> Hours);

/// <summary>A recipe: the workshop that works it, what goes in and comes out (whole units), and how long it takes.</summary>
public sealed record Recipe(string Id, string Name, string Workshop, IReadOnlyDictionary<string, int> Inputs,
                            IReadOnlyDictionary<string, int> Outputs, int WorkMinutes);

/// <summary>A construction piece (construction.json): a wall, a door, a floor. It takes one tile; what it is made
/// of and how long building it takes; whether it blocks walking (a wall does, a door and a floor do not); and
/// whether it closes a room in (a wall and a door do, a floor does not).</summary>
public sealed record PieceKind(string Id, string Name, IReadOnlyDictionary<string, int> Materials, int WorkMinutes, bool Blocks,
                               bool Encloses = false)
{
    /// <summary>The walking speed on it (1 = a road's), or null: whatever is beneath it (step 15c).</summary>
    public double? Speed { get; init; }
    /// <summary>How many tiles it covers, across and down, from its top left tile (a well: 2 by 2).</summary>
    public int Width { get; init; } = 1;
    public int Height { get; init; } = 1;
    /// <summary>For a structure with a fixed footprint: the tile it is used and built from, counted from its top
    /// left tile (the well's is just below its left half), or null: worked from any tile beside it.</summary>
    public (int X, int Y)? Access { get; init; }
    /// <summary>Litres of water it gives each morning (a well), or 0.</summary>
    public int WaterPerDay { get; init; }
    /// <summary>Litres it holds, carried to it (step 19a: a barrel, a wash basin; step 30c, library Review 48: a
    /// crate), or 0: what it holds is by the goods' volume (goods.json "volume_l"), not their number.</summary>
    public int HoldsLitres { get; init; }
    /// <summary>Whether it may hold water (a barrel, a wash basin). Water is kept alone: never with food (step
    /// 30c, library Review 48 C8).</summary>
    public bool HoldsWater { get; init; }
    /// <summary>Whether it may hold the foods kept in containers (construction.json "containers.food"), mixed (step
    /// 30c, library Review 48 C5, C8: a crate, a barrel). A piece that holds both (the barrel) holds one or the
    /// other, switching only when empty (C9).</summary>
    public bool HoldsFood { get; init; }
    /// <summary>Whether it is a container: it holds something (water, food), so the build panel lists it under
    /// Containers (step 47e). A barrel, a crate, a wash basin.</summary>
    public bool IsContainer => HoldsLitres > 0;
    /// <summary>Whether colonists wash at it (a wash basin).</summary>
    public bool WashPlace { get; init; }
    /// <summary>Whether it is the work of opening frozen water (the ice hole): it opens the water it is planned on,
    /// leaves nothing standing, and is planned by the colony itself, not from the build panel.</summary>
    public bool OpensIce { get; init; }
}

/// <summary>
/// A kind of tree that can be felled (step 28a, library Review 44 D2; construction.json "trees"): its `Id` is the
/// obstacle's kind on the ground ("tree"), its `Yield` the goods a felled one leaves where it stood (4 timber), and
/// `WorkMinutes` the work of felling it at the usual pace. A record per kind of tree, so a later kind (a conifer, a
/// young tree) can give and take something else without a change to the code.
/// </summary>
public sealed record TreeKind(string Id, string Name, IReadOnlyDictionary<string, int> Yield, int WorkMinutes);

/// <summary>What the ground is (construction.json): grass, rough ground, a road. Walking on it goes at `Speed` of
/// a road's speed (1 = 100%).</summary>
public sealed record Surface(string Id, string Name, double Speed)
{
    /// <summary>
    /// How it meets other surfaces as drawn (step 35, library Review 50 G1): a surface with a higher rank reaches a
    /// ragged edge onto a neighbour with a lower one. Null: it gives and receives no edge, as the road (built, with
    /// straight sides). Water ranks lowest, so it only receives edges.
    /// </summary>
    public int? EdgeRank { get; init; }

    /// <summary>Whether the surface can be walked on (and built on): water has a speed of 0 and cannot.</summary>
    public bool CanWalk => Speed > 0;
}

/// <summary>A block of one surface on the test ground.</summary>
public sealed record Patch(string Surface, int X, int Y, int Width, int Height);

/// <summary>A building template (construction.json): pieces laid out on tiles, from the top left (0, 0), to plan
/// in one go (library Construction §3.3). The player may still change it after planning.</summary>
public sealed record Template(string Id, string Name, int Width, int Height, IReadOnlyList<(string Piece, int X, int Y)> Pieces);

/// <summary>How likely a teller's rumour is accurate, garbled or invented (rumours.json; Review 58 R9): together 1.</summary>
public sealed record Reliability(double Accurate, double Garbled, double Invented);

/// <summary>
/// Rumours (rumours.json; step 44a, library Review 58): how many each founder brings, how old their knowledge may be,
/// how reliable a teller is, the distance words' bands (shares of the world's width), how a teller vouches for a
/// rumour, the words of each kind, how likely each kind is told, and the kinds a tall tale can take.
/// </summary>
public sealed record RumourRules((int Least, int Most) PerFounder, int LearnedYears, Reliability Founders, Reliability Bandits,
                                 double Near, double SomeDays, double Far,
                                 IReadOnlyList<string> CertaintyNear, IReadOnlyList<string> CertaintyRealm, IReadOnlyList<string> CertaintyRoad,
                                 IReadOnlyDictionary<string, string> Templates, IReadOnlyDictionary<string, double> Weights,
                                 IReadOnlyList<string> InventedKinds)
{
    /// <summary>Every kind the game can tell (step 44a: Review 58 §4.1 to §4.3, and the tall tales): rumours.json's
    /// "templates" must give words for each.</summary>
    public static readonly string[] Kinds =
    {
        "realm", "scattered", "city", "town", "village", "settlement", "hamlet", "seat", "new_colony", "harbour_town",
        "mining_town", "hard_times", "war", "peace", "turmoil", "craft", "plenty", "travellers",
        "old_ruins", "fallen_city", "sacked_town", "plague_town", "abandoned", "ruin_treasure", "haunted_ruin", "picked_over",
        "threat", "sleeping_threat", "lair", "raider", "slain_threat", "bandits", "false_treasure", "false_alarm",
        "home",
    };

    /// <summary>None: for content made in tests without rumours.json.</summary>
    public static readonly RumourRules None = new((0, 0), 0, new(1, 0, 0), new(1, 0, 0), 0.08, 0.2, 0.4,
        new[] { "{0}" }, new[] { "{0}" }, new[] { "{0}" }, Kinds.ToDictionary(k => k, k => k + " {where}"),
        new Dictionary<string, double>(), new[] { "threat" });
}

/// <summary>Who arrives to found the colony and what they bring (founding.json; library Review 33).</summary>
public sealed record FoundingRules(int Founders, IReadOnlyList<string> Names, IReadOnlyDictionary<string, int> Supplies, bool BedrollEach)
{
    /// <summary>For each skill, the range a founder's proficiency is drawn from (step 23a).</summary>
    public IReadOnlyDictionary<string, (int From, int To)> Skills { get; init; } = new Dictionary<string, (int, int)>();
    /// <summary>The chance, for each founder and each skill, that they enjoy that work, and that they dislike it
    /// (step 23c; founding.json "interests"). Otherwise neither. The two together are at most 1.</summary>
    public (double Enjoys, double Dislikes) Interests { get; init; }
    /// <summary>The workplaces the founders bring and set up beside their carts (step 28b, library Review 44 D8: a
    /// sawhorse), by workshop id.</summary>
    public IReadOnlyList<string> Workplaces { get; init; } = Array.Empty<string>();
    /// <summary>The pieces the founders bring and set up beside their carts (step 30a, library Review 45: a water
    /// barrel), by piece id. The liquids among the supplies arrive in them, never in the carts.</summary>
    public IReadOnlyList<string> Pieces { get; init; } = Array.Empty<string>();
}

/// <summary>
/// How skills are learned and lost (step 23b; skills.json "learning"). Work teaches `PointsPerHour` proficiency an
/// hour at its fullest; how full depends on how far the work's challenge is above the colonist's proficiency
/// (`(challenge + Reach - proficiency) / Reach`, at most `Most`, at least 0); times the colonist's aptitude; times
/// `Recovery` while below the best they ever reached. A skill not practised for `DecayAfterDays` loses
/// `DecayPerDay` each morning, never below `KeptShare` of the best. Aptitude is drawn for founders from
/// `AptitudeFrom` to `AptitudeTo`, and shown as quick or slow (`Quick`, `Slow`) after `AptitudeSeenHours` of practice.
/// </summary>
public sealed record LearningRules(double PointsPerHour, double Reach, double Most, double AptitudeFrom, double AptitudeTo,
                                   double AptitudeSeenHours, double Quick, double Slow, double DecayAfterDays, double DecayPerDay,
                                   double KeptShare, double Recovery);

/// <summary>
/// A skill (step 23a, design library: Skills, Traits and Knowledge Progression): how good a colonist is at a kind of
/// work, from 0 to 100. `UsedFor` names the work it is used for: "build" (construction), "boil" (boiling water),
/// or a workshop's id (working a recipe there).
/// </summary>
public sealed record Skill(string Id, string Name, IReadOnlyList<string> UsedFor);

/// <summary>Something in the way on the ground (a rock, a tree), on one tile.</summary>
public sealed record Obstacle(string Kind, int X, int Y);

/// <summary>The flat test ground the colony stands on until the world generator makes local terrain (Review 32):
/// its size in tiles (one tile is 1 m square) and what is in the way.</summary>
public sealed record TestGround(int Width, int Height, IReadOnlyList<Obstacle> Obstacles)
{
    /// <summary>The surface everywhere (step 15c), except where a patch says otherwise.</summary>
    public string Surface { get; init; } = "";
    public IReadOnlyList<Patch> Patches { get; init; } = Array.Empty<Patch>();
}

/// <summary>
/// The colony's content (the design library calls it "content definitions"): the goods, workshops and recipes the
/// colony knows, and its everyday numbers, read from the JSON files in `content/` (see content/README.md).
///
/// Everything is checked before the colony may use it (FP-10): broken JSON, a missing or misspelt key, a number
/// that is not allowed, two things with the same id, a recipe naming a good or workshop that does not exist, or a
/// good made from itself. All problems are gathered and reported together, so one run shows every mistake.
/// </summary>
public sealed class Content
{
    /// <summary>The shape of the content files this game reads.</summary>
    public const int Version = 1;

    public IReadOnlyDictionary<string, Good> Goods { get; }
    public IReadOnlyDictionary<string, Workshop> Workshops { get; }
    public IReadOnlyDictionary<string, Recipe> Recipes { get; }
    /// <summary>What one person carries by hand, in kg.</summary>
    public double CarryKg { get; }

    /// <summary>What one person carries on an expedition, in kilograms (step 44b1, library Review 60 E15:
    /// colony.json expedition_carry_kg, 35 to begin with).</summary>
    public double ExpeditionCarryKg { get; private init; }

    /// <summary>How far a party walks in a day on open land, in kilometres (Review 60 E15: colony.json
    /// expedition_km_per_day, 25 to begin with). Rough land is slower (step 44b2).</summary>
    public double ExpeditionKmPerDay { get; private init; }

    /// <summary>How much slower a party goes through each biome (step 44b2: colony.json expedition_slower), a share of
    /// the open-land pace; a biome not listed is open land (1).</summary>
    public IReadOnlyDictionary<string, double> ExpeditionSlower { get; private init; } = new Dictionary<string, double>();

    /// <summary>The share of the pace into a river cell (expedition_river), the metres of climbing that take as long
    /// again (expedition_climb_m), the cells round a party it sees (expedition_sight_cells), and the hours it travels
    /// by daylight (expedition_daylight: dawn, dusk).</summary>
    public double ExpeditionRiver { get; private init; } = 1;

    /// <summary>How much faster a party goes along a road on the world map (step 51a, library Review 62 F9: colony.json
    /// expedition_road, 1.25 times to begin with), once the road is seen.</summary>
    public double ExpeditionRoad { get; private init; } = 1;
    public double ExpeditionClimbMetres { get; private init; } = 1;
    public int ExpeditionSight { get; private init; }
    public (int Dawn, int Dusk) ExpeditionDaylight { get; private init; } = (6, 20);

    /// <summary>A site a party leaves is kept, paused, for this many days (step 50, library Review 62 F1: colony.json
    /// kept_site_days, 60 to begin with); after that, or once nothing is left there, it is gone.</summary>
    public int KeptSiteDays { get; private init; } = 60;

    /// <summary>While a kept site waits (step 50, F1), the share of each free good on it taken each day by chance
    /// beside a living settlement (kept_site_taken_per_day), falling off to none at kept_site_taken_reach_cells
    /// world cells from the nearest.</summary>
    public double KeptSiteTakenPerDay { get; private init; }
    public int KeptSiteTakenReach { get; private init; } = 1;
    /// <summary>Walking speed on a road, in metres a tick (step 24: colony.json walk_m_per_real_second, divided by
    /// `Calendar.TicksPerRealSecond` and not rounded: 1.2 m a real second are 0.05 m a tick).</summary>
    public double WalkMetresPerTick { get; }
    /// <summary>Time to load a haul, and to unload it, in ticks (step 24: colony.json pickup_real_seconds and
    /// drop_real_seconds, through `Calendar.TicksOf`: 5 real seconds are 120 ticks).</summary>
    public int PickupTicks { get; }
    public int DropTicks { get; }
    /// <summary>How often a colonist decides (step 21c): every so many ticks, drawn once for each colonist from
    /// `ThinkFrom` to `ThinkTo` (step 24: colony.json think_real_seconds, each end through `Calendar.TicksOf`: 2 to
    /// 7 real seconds are 48 to 168 ticks).</summary>
    public int ThinkFrom { get; private init; } = 1;
    public int ThinkTo { get; private init; } = 1;

    /// <summary>The skills (step 23a, skills.json), by id.</summary>
    public IReadOnlyDictionary<string, Skill> Skills { get; private init; } = new Dictionary<string, Skill>();
    /// <summary>For a kind of work ("build", "boil", a workshop's id), the skill it uses; work not here uses none.</summary>
    public IReadOnlyDictionary<string, string> SkillFor { get; private init; } = new Dictionary<string, string>();
    /// <summary>The names shown for proficiency (step 23a): each from the proficiency it starts at, in order.</summary>
    public IReadOnlyList<(int From, string Name)> Ranks { get; private init; } = new[] { (0, "Untrained") };
    /// <summary>How fast work goes at a proficiency: points (proficiency, speed) from 0 to 100, straight lines
    /// between them (step 23a).</summary>
    public IReadOnlyList<(double Proficiency, double Speed)> SkillSpeed { get; private init; } = new[] { (0.0, 1.0), (100.0, 1.0) };
    /// <summary>The proficiency a colonist has when nothing else gives one (one added by hand, as in the tests).</summary>
    public double StandardProficiency { get; private init; }

    /// <summary>How challenging each piece, recipe and "boil" is (step 23b), from 0 to 100.</summary>
    public IReadOnlyDictionary<string, double> Challenge { get; private init; } = new Dictionary<string, double>();
    /// <summary>How skills are learned and lost (step 23b).</summary>
    public LearningRules Learning { get; private init; } = null!;
    /// <summary>Free time (step 25a, leisure.json).</summary>
    public LeisureRules Leisure { get; private init; } = null!;

    /// <summary>The rank shown for a proficiency ("Journeyman").</summary>
    public string RankOf(double proficiency) => Ranks.Last(r => r.From <= Math.Max(0, proficiency)).Name;

    /// <summary>How fast work goes at a proficiency: on the straight line between the two points around it (1 is the
    /// usual pace).</summary>
    public double SpeedAt(double proficiency)
    {
        double p = Math.Clamp(proficiency, 0, 100);
        for (int i = 1; i < SkillSpeed.Count; i++)
        {
            var (p0, s0) = SkillSpeed[i - 1];
            var (p1, s1) = SkillSpeed[i];
            if (p <= p1)
                return s0 + (s1 - s0) * (p - p0) / (p1 - p0);
        }
        return SkillSpeed[^1].Speed;
    }

    /// <summary>The needs: "hunger", "thirst", "fatigue", "hygiene".</summary>
    public IReadOnlyDictionary<string, NeedRule> Needs { get; private init; } = new Dictionary<string, NeedRule>();
    public NeedRule Hunger => Needs["hunger"];
    public NeedRule Thirst => Needs["thirst"];
    public NeedRule Fatigue => Needs["fatigue"];
    public NeedRule Hygiene => Needs["hygiene"];
    public Consumption Eat { get; private init; } = new("", 0, 0);
    public Consumption Drink { get; private init; } = new("", 0, 0);
    public Washing Wash { get; private init; } = new("", 0, 0, 0);
    public WaterRules Water { get; private init; } = new(1, 1, Array.Empty<int>(), new HashSet<int>(), new HashSet<string>(), "");
    /// <summary>Fouled water and boiling (sanitation.json, step 19b).</summary>
    public SanitationRules Sanitation { get; private init; } = new("", 1, 1, 1, 0, Array.Empty<string>(), 1, "", 1, 1);
    /// <summary>The upset stomach (health.json, step 19b): the illness fouled water gives.</summary>
    public IllnessRule UpsetStomach { get; private init; } = new("", 0, 0, 0, 0, 0, 1, 1, 1);

    /// <summary>The goods a colonist drinks: water, and fouled water, which looks the same (step 19b).</summary>
    public IReadOnlyList<string> Drinkable => Sanitation.FouledGood == "" ? new[] { Drink.Good } : new[] { Drink.Good, Sanitation.FouledGood };
    /// <summary>Points of fatigue an hour of sleep eases, on a bedroll and on the bare ground.</summary>
    public double BedrollPerHour { get; private init; }
    public double GroundPerHour { get; private init; }
    /// <summary>Litres the spring has each morning (a stand-in for rivers and wells).</summary>
    public int SpringPerDay { get; private init; }
    /// <summary>The command limit (step 29a, library Review 46): hunger, thirst or fatigue at this level or above
    /// (0 to 100; 85: 15 % left) ends command and refuses directed work. needs.json "command_limit".</summary>
    public double CommandLimit { get; private init; }
    public IReadOnlyDictionary<string, Schedule> Schedules { get; private init; } = new Dictionary<string, Schedule>();
    public string DefaultSchedule { get; private init; } = "";
    /// <summary>The construction pieces, by id (step 15a).</summary>
    public IReadOnlyDictionary<string, PieceKind> Pieces { get; private init; } = new Dictionary<string, PieceKind>();
    public TestGround TestGround { get; private init; } = new(1, 1, Array.Empty<Obstacle>());
    /// <summary>The kinds of tree that can be felled, by the obstacle's kind (step 28a).</summary>
    public IReadOnlyDictionary<string, TreeKind> Trees { get; private init; } = new Dictionary<string, TreeKind>();
    /// <summary>What one open stockpile tile holds, in litres (step 30a, library Review 45: 1,000 L;
    /// construction.json "stockpiles"). A tile holds one good at a time: as many whole units as fit.</summary>
    public double StockpileTileLitres { get; private init; }

    /// <summary>The goods a container holding food may hold, mixed (step 30c, library Review 48 C5, C11: wheat,
    /// flour, travel rations; construction.json "containers.food").</summary>
    public IReadOnlyList<string> ContainerFood { get; private init; } = Array.Empty<string>();

    /// <summary>How many times longer food keeps in a container than where the container stands (step 30c, library
    /// Review 48 C6: 2; construction.json "containers.keeps").</summary>
    public double ContainerKeeps { get; private init; } = 1;

    /// <summary>The seasons on the land (step 37, library Review 51; construction.json "ground_seasons").</summary>
    public GroundSeasons GroundSeasons { get; private init; } = GroundSeasons.None;

    /// <summary>How much longer food keeps in each season than in spring and autumn (step 31b, library Review 47),
    /// by season number (0 spring to 3 winter): winter 2, summer two thirds.</summary>
    public IReadOnlyList<double> SeasonKeeps { get; private init; } = new double[] { 1, 1, 1, 1 };

    /// <summary>How full a stockpile tile is for each of its pile pictures (step 30b, library Review 45 D3): rising
    /// shares of what it holds, the last 1. [0.25, 0.5, 0.75, 1]: small up to a quarter, then medium, large,
    /// full.</summary>
    public IReadOnlyList<double> PileTiers { get; private init; } = new[] { 1.0 };

    /// <summary>
    /// Which of a pile's pictures `count` units of `good` show (step 30b): 0 for none, else 1 (the smallest) to the
    /// number of tiers (full), by the share of a tile they fill. More than a tile holds (goods lying elsewhere)
    /// is full.
    /// </summary>
    public int PileTier(string good, int count)
    {
        if (count <= 0)
            return 0;
        int holds = TileHolds(good);
        if (count >= holds)                                // full (or more, lying elsewhere): always the last
            return PileTiers.Count;
        double share = (double)count / holds;
        for (int i = 0; i < PileTiers.Count; i++)
            if (share <= PileTiers[i] + 1e-9)
                return i + 1;
        return PileTiers.Count;
    }

    /// <summary>Units of `good` one stockpile tile holds: as many whole units as fit in its litres (1,000 L: 66
    /// timber, 250 lumber); none of a liquid.</summary>
    public int TileHolds(string good) =>
        Goods[good].Liquid ? 0 : (int)Math.Floor(StockpileTileLitres / Goods[good].VolumeL + 1e-9);
    /// <summary>
    /// A fingerprint of all the content (step 16): the SHA-256 of every file's JSON in a fixed form (spacing and
    /// line endings do not count, so a file checked out with Windows line endings has the same fingerprint). A save
    /// records it, so loading can say when the values were changed since.
    /// </summary>
    public string Fingerprint { get; private init; } = "";

    /// <summary>The surfaces, by id (step 15c).</summary>
    public IReadOnlyDictionary<string, Surface> Surfaces { get; private init; } = new Dictionary<string, Surface>();
    /// <summary>The building templates, by id (step 15b).</summary>
    public IReadOnlyDictionary<string, Template> Templates { get; private init; } = new Dictionary<string, Template>();
    public FoundingRules Founding { get; private init; } = new(0, Array.Empty<string>(), new Dictionary<string, int>(), false);

    /// <summary>The rumours the founders bring (rumours.json, step 44a).</summary>
    public RumourRules Rumours { get; private init; } = RumourRules.None;

    /// <summary>How the game makes a local map for a world cell (step 44c1: local_maps.json).</summary>
    public LocalRules Local { get; private init; } = LocalRules.None;

    Content(Dictionary<string, Good> goods, Dictionary<string, Workshop> workshops, Dictionary<string, Recipe> recipes,
            double carryKg, double walk, int pickup, int drop)
    {
        Goods = new SortedDictionary<string, Good>(goods, StringComparer.Ordinal);
        Workshops = new SortedDictionary<string, Workshop>(workshops, StringComparer.Ordinal);
        Recipes = new SortedDictionary<string, Recipe>(recipes, StringComparer.Ordinal);
        (CarryKg, WalkMetresPerTick, PickupTicks, DropTicks) = (carryKg, walk, pickup, drop);
    }

    /// <summary>Reads and checks the content in `folder` (every file of `Files`).</summary>
    public static Content Load(string folder)
    {
        var texts = new Dictionary<string, string?>();
        foreach (string name in Files)
        {
            string path = Path.Combine(folder, name);
            texts[name] = File.Exists(path) ? File.ReadAllText(path) : null;
        }
        return Read(texts);
    }

    static readonly Regex IdShape = new("^[a-z][a-z0-9_]*$");

    /// <summary>The fingerprint of a set of content files that read without problems.</summary>
    static string FingerprintOf(IReadOnlyDictionary<string, string?> files)
    {
        var all = new System.Text.StringBuilder();
        foreach (string name in Files)
            all.Append(name).Append('\n').Append(JsonNode.Parse(files[name]!)!.ToJsonString()).Append('\n');
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(all.ToString()))).ToLowerInvariant();
    }

    /// <summary>The content's files.</summary>
    public static readonly string[] Files = { "goods.json", "recipes.json", "colony.json", "needs.json", "schedules.json", "construction.json", "founding.json",
                                              "sanitation.json", "health.json", "skills.json", "leisure.json", "rumours.json",
                                              "local_maps.json" };

    /// <summary>Checks content given as file name to text (null: the file is missing).</summary>
    public static Content Read(IReadOnlyDictionary<string, string?> files)
    {
        var problems = new List<string>();
        var check = new Checker(problems);

        JsonObject? Open(string file, params string[] keys)
        {
            string? text = files.GetValueOrDefault(file);
            if (text == null)
            {
                problems.Add(file + ": the file is missing");
                return null;
            }
            JsonObject? root;
            try
            {
                root = JsonNode.Parse(text) as JsonObject;
            }
            catch (JsonException e)
            {
                problems.Add(file + ": not valid JSON (" + e.Message + ")");
                return null;
            }
            if (root == null)
            {
                problems.Add(file + ": should be one JSON object { ... }");
                return null;
            }
            check.Keys(root, file, keys.Append("version").ToArray());
            if (check.Int(root, file, "version", 0) is int v && v != Version)
                problems.Add(file + ": version " + v + "; this game reads version " + Version);
            return root;
        }

        // Goods.
        var goods = new Dictionary<string, Good>();
        var seasonKeeps = new double[Calendar.SeasonNames.Length];
        if (Open("goods.json", "season_keeps", "goods") is JsonObject g)
        {
            // How much longer food keeps in each season (step 31b, library Review 47: winter twice as long, summer
            // two thirds).
            if (g["season_keeps"] is JsonObject seasons)
            {
                check.Keys(seasons, "goods.json.season_keeps", Calendar.SeasonNames);
                for (int s = 0; s < seasonKeeps.Length; s++)
                    seasonKeeps[s] = check.Positive(seasons, "goods.json.season_keeps", Calendar.SeasonNames[s]) ?? 1;
            }
            else
                problems.Add("goods.json.season_keeps: should be a table of the seasons (" + string.Join(", ", Calendar.SeasonNames) + ")");
            foreach (var (item, at) in check.List(g, "goods.json", "goods"))
            {
                check.Keys(item, at, "id", "name", "mass_kg", "volume_l", "liquid", "keeps");
                string? id = check.Id(item, at, IdShape);
                string? name = check.Text(item, at, "name");
                double? mass = check.Positive(item, at, "mass_kg");
                double? volume = check.Positive(item, at, "volume_l");
                bool? liquid = check.Bool(item, at, "liquid");
                // How long it keeps (step 31b): null, or days on open ground, in the carts and indoors, each at
                // least a day and no shorter than the place before it.
                Keeps? keeps = null;
                if (item["keeps"] is JsonObject kp)
                {
                    check.Keys(kp, at + ".keeps", "open", "carts", "indoors");
                    double? open = check.Positive(kp, at + ".keeps", "open"), carts = check.Positive(kp, at + ".keeps", "carts"),
                            indoors = check.Positive(kp, at + ".keeps", "indoors");
                    if (open != null && carts != null && indoors != null)
                    {
                        if (open < 1 || carts < open || indoors < carts)
                            problems.Add(at + ".keeps: should be at least a day, and keep no shorter in the carts than on open ground, nor indoors than in the carts");
                        keeps = new Keeps(open.Value, carts.Value, indoors.Value);
                    }
                }
                else if (item["keeps"] is not null || !item.ContainsKey("keeps"))
                    problems.Add(at + ".keeps: should be null (it does not spoil) or a table of days: open, carts, indoors");
                if (id == null)
                    continue;
                if (goods.ContainsKey(id))
                    problems.Add(at + ": a second good with the id \"" + id + "\"");
                else if (name != null && mass != null && volume != null && liquid != null)
                    goods[id] = new Good(id, name, mass.Value, volume.Value) { Liquid = liquid.Value, Keeps = keeps };
            }
        }

        // Workshops and recipes.
        var workshops = new Dictionary<string, Workshop>();
        var recipes = new Dictionary<string, Recipe>();
        if (Open("recipes.json", "workshops", "recipes") is JsonObject r)
        {
            foreach (var (item, at) in check.List(r, "recipes.json", "workshops"))
            {
                check.Keys(item, at, "id", "name");
                string? id = check.Id(item, at, IdShape);
                string? name = check.Text(item, at, "name");
                if (id == null)
                    continue;
                if (workshops.ContainsKey(id))
                    problems.Add(at + ": a second workshop with the id \"" + id + "\"");
                else if (name != null)
                    workshops[id] = new Workshop(id, name);
            }
            foreach (var (item, at) in check.List(r, "recipes.json", "recipes"))
            {
                check.Keys(item, at, "id", "name", "workshop", "inputs", "outputs", "work_minutes");
                string? id = check.Id(item, at, IdShape);
                string? name = check.Text(item, at, "name");
                string? workshop = check.Text(item, at, "workshop");
                if (workshop != null && !workshops.ContainsKey(workshop))
                    problems.Add(at + ".workshop: no workshop \"" + workshop + "\"");
                var inputs = check.Amounts(item, at, "inputs", goods);
                var outputs = check.Amounts(item, at, "outputs", goods);
                int? minutes = check.Int(item, at, "work_minutes", 1);
                if (id == null)
                    continue;
                if (recipes.ContainsKey(id))
                    problems.Add(at + ": a second recipe with the id \"" + id + "\"");
                else if (name != null && workshop != null && inputs != null && outputs != null && minutes != null)
                    recipes[id] = new Recipe(id, name, workshop, inputs, outputs, minutes.Value);
            }
            foreach (string loop in Loops(recipes.Values))
                problems.Add("recipes.json: " + loop);
        }

        // Everyday numbers.
        double carry = 0, walk = 0;
        int pickup = 0, drop = 0;
        (int, int)? think = null;
        // The physical values (step 24, library Review 41) are written in real seconds at ×1, for a pace that is
        // pleasant to watch, and turned into ticks here, once: durations by `Calendar.TicksOf`, the walking speed (a
        // rate) divided by the ticks of a real second.
        double expeditionCarry = 0, expeditionKm = 0, expeditionRiver = 1, expeditionClimb = 1, expeditionRoad = 1;
        int expeditionSight = 0;
        (int, int) expeditionDaylight = (6, 20);
        int keptDays = 60, keptReach = 1;
        double keptTaken = 0;
        var expeditionSlower = new SortedDictionary<string, double>(StringComparer.Ordinal);
        if (Open("colony.json", "carry_kg", "walk_m_per_real_second", "pickup_real_seconds", "drop_real_seconds", "think_real_seconds",
                 "expedition_carry_kg", "expedition_km_per_day", "expedition_slower", "expedition_river", "expedition_road", "expedition_climb_m",
                 "expedition_sight_cells", "expedition_daylight", "kept_site_days", "kept_site_taken_per_day",
                 "kept_site_taken_reach_cells") is JsonObject c)
        {
            // Kept sites (step 50, library Review 62 F1): how long a left site is kept, and how much is taken from it.
            keptDays = check.Int(c, "colony.json", "kept_site_days", 1) ?? 60;
            keptTaken = check.Share(c, "colony.json", "kept_site_taken_per_day", zeroAllowed: true) ?? 0;
            keptReach = check.Int(c, "colony.json", "kept_site_taken_reach_cells", 1) ?? 1;
            // On the world map (step 44b2, Review 60 E2): how much slower each biome is (a share of the open-land pace;
            // a biome not listed is open land), a river cell, and climbing (each `expedition_climb_m` metres up takes as
            // long again); how many cells round a party sees; the hours of daylight it travels by.
            if (c["expedition_slower"] is JsonObject slower)
                foreach (var (biome, _) in slower)
                    if (check.Positive(slower, "colony.json.expedition_slower", biome) is double share)
                        expeditionSlower[biome] = share > 1 ? Bad<double>("colony.json.expedition_slower." + biome + ": a share of the pace, 1 at most") : share;
            expeditionRiver = check.Positive(c, "colony.json", "expedition_river") ?? 1;
            expeditionRoad = check.Positive(c, "colony.json", "expedition_road") is double road
                ? road < 1 ? Bad<double>("colony.json.expedition_road: 1 or more (a road is never slower)") : road : 1;
            expeditionClimb = check.Positive(c, "colony.json", "expedition_climb_m") ?? 1;
            expeditionSight = check.Int(c, "colony.json", "expedition_sight_cells", 0) ?? 0;
            if (check.Range(c, "colony.json", "expedition_daylight") is var (dawn, dusk))
            {
                if (dawn >= dusk || dawn < 0 || dusk > 24)
                    problems.Add("colony.json.expedition_daylight: [dawn, dusk] hours, dawn before dusk");
                else
                    expeditionDaylight = ((int)dawn, (int)dusk);
            }
            // Expeditions (step 44b1, library Review 60 E15): what one person carries on an expedition, and how far a
            // party walks in a day on open land.
            expeditionCarry = check.Positive(c, "colony.json", "expedition_carry_kg") ?? 0;
            expeditionKm = check.Positive(c, "colony.json", "expedition_km_per_day") ?? 0;
            if (check.Range(c, "colony.json", "think_real_seconds") is var (from, to))
                think = from > to ? Bad<(int, int)?>("colony.json.think_real_seconds: the first should not be more than the second")
                                  : (Calendar.TicksOf(from), Calendar.TicksOf(to));
            carry = check.Positive(c, "colony.json", "carry_kg") ?? 0;
            walk = (check.Positive(c, "colony.json", "walk_m_per_real_second") ?? 0) / Calendar.TicksPerRealSecond;
            pickup = Calendar.TicksOf(check.NotNegative(c, "colony.json", "pickup_real_seconds") ?? 0);
            drop = Calendar.TicksOf(check.NotNegative(c, "colony.json", "drop_real_seconds") ?? 0);
        }

        // Needs, eating, drinking, sleeping, the spring.
        var needs = new SortedDictionary<string, NeedRule>(StringComparer.Ordinal);
        Consumption? eat = null, drink = null;
        Washing? wash = null;
        WaterRules? waterRules = null;
        double bedroll = 0, ground = 0;
        int spring = 0;
        double commandLimit = 0;
        if (Open("needs.json", "needs", "eat", "drink", "wash", "sleep", "spring_litres_per_day", "water", "command_limit") is JsonObject n)
        {
            if (n["needs"] is JsonObject table)
            {
                check.Keys(table, "needs.json.needs", "hunger", "thirst", "fatigue", "hygiene");
                foreach (var (name, node) in table)
                {
                    string at = "needs.json.needs." + name;
                    if (node is not JsonObject rule)
                    {
                        problems.Add(at + ": should be an object { ... }");
                        continue;
                    }
                    check.Keys(rule, at, "per_hour", "asleep_per_hour", "peckish", "wants", "urgent", "critical", "collapse_hours");
                    // "collapse_hours": null is a need that never fells anyone (hygiene).
                    bool never = rule.ContainsKey("collapse_hours") && rule["collapse_hours"] is null;
                    double?[] v = { check.NotNegative(rule, at, "per_hour"), check.NotNegative(rule, at, "asleep_per_hour"),
                                    check.NotNegative(rule, at, "peckish"), check.NotNegative(rule, at, "wants"),
                                    check.NotNegative(rule, at, "urgent"), check.NotNegative(rule, at, "critical"),
                                    never ? double.PositiveInfinity : check.NotNegative(rule, at, "collapse_hours") };
                    if (v.Any(x => x == null))
                        continue;
                    if (!(v[2] < v[3] && v[3] < v[4] && v[4] < v[5] && v[5] <= 100))
                        problems.Add(at + ": should have peckish < wants < urgent < critical <= 100");
                    else if (table.ContainsKey(name) && new[] { "hunger", "thirst", "fatigue", "hygiene" }.Contains(name))
                        needs[name] = new NeedRule(name, v[0]!.Value, v[1]!.Value, v[2]!.Value, v[3]!.Value, v[4]!.Value, v[5]!.Value, v[6]!.Value);
                }
            }
            else if (n.ContainsKey("needs"))
                problems.Add("needs.json.needs: should be an object { ... }");
            Consumption? Use(string key)
            {
                string at = "needs.json." + key;
                if (n[key] is not JsonObject o)
                {
                    if (n.ContainsKey(key))
                        problems.Add(at + ": should be an object { ... }");
                    return null;
                }
                check.Keys(o, at, "good", "eases", "minutes");
                string? good = check.Text(o, at, "good");
                if (good != null && !goods.ContainsKey(good))
                {
                    problems.Add(at + ".good: no good \"" + good + "\"");
                    good = null;
                }
                double? eases = check.Positive(o, at, "eases");
                int? minutes = check.Int(o, at, "minutes", 1);
                return good != null && eases != null && minutes != null ? new Consumption(good, eases.Value, minutes.Value) : null;
            }
            eat = Use("eat");
            drink = Use("drink");
            if (n["wash"] is JsonObject wo)
            {
                const string at = "needs.json.wash";
                check.Keys(wo, at, "good", "litres", "eases", "minutes");
                string? good = check.Text(wo, at, "good");
                if (good != null && !goods.ContainsKey(good))
                {
                    problems.Add(at + ".good: no good \"" + good + "\"");
                    good = null;
                }
                int? litres = check.Int(wo, at, "litres", 1);
                double? eases = check.Positive(wo, at, "eases");
                int? minutes = check.Int(wo, at, "minutes", 1);
                if (good != null && litres != null && eases != null && minutes != null)
                    wash = new Washing(good, litres.Value, eases.Value, minutes.Value);
            }
            else if (n.ContainsKey("wash"))
                problems.Add("needs.json.wash: should be an object { ... }");
            if (n["water"] is JsonObject wr)
            {
                const string at = "needs.json.water";
                check.Keys(wr, at, "load_litres", "plenty_litres", "brook_litres_by_month", "freezing_months", "cold_biomes", "ice_hole");
                int? load = check.Int(wr, at, "load_litres", 1);
                int? plenty = check.Int(wr, at, "plenty_litres", 1);
                var brook = new List<int>();
                if (wr["brook_litres_by_month"] is JsonArray bl && bl.Count == Calendar.MonthsPerYear
                    && bl.All(x => x is JsonValue xv && xv.TryGetValue(out int l) && l >= 0))
                    brook.AddRange(bl.Select(x => (int)x!));
                else if (wr.ContainsKey("brook_litres_by_month"))
                    problems.Add(at + ".brook_litres_by_month: should be " + Calendar.MonthsPerYear + " whole numbers of 0 or more, January first");
                var freezing = new HashSet<int>();
                if (wr["freezing_months"] is JsonArray fm && fm.All(x => x is JsonValue xv && xv.TryGetValue(out int m) && m is >= 1 and <= Calendar.MonthsPerYear))
                    freezing.UnionWith(fm.Select(x => (int)x!));
                else if (wr.ContainsKey("freezing_months"))
                    problems.Add(at + ".freezing_months: should be a list of months, 1 to " + Calendar.MonthsPerYear);
                var cold = new HashSet<string>(StringComparer.Ordinal);
                if (wr["cold_biomes"] is JsonArray cb && cb.All(x => x is JsonValue xv && xv.TryGetValue(out string? _)))
                    cold.UnionWith(cb.Select(x => (string)x!));
                else if (wr.ContainsKey("cold_biomes"))
                    problems.Add(at + ".cold_biomes: should be a list of biome names");
                string? ice = check.Text(wr, at, "ice_hole");
                if (load != null && plenty != null && brook.Count == Calendar.MonthsPerYear && ice != null)
                    waterRules = new WaterRules(load.Value, plenty.Value, brook, freezing, cold, ice);
            }
            else if (n.ContainsKey("water"))
                problems.Add("needs.json.water: should be an object { ... }");
            if (n["sleep"] is JsonObject s)
            {
                check.Keys(s, "needs.json.sleep", "bedroll_per_hour", "ground_per_hour");
                bedroll = check.Positive(s, "needs.json.sleep", "bedroll_per_hour") ?? 0;
                ground = check.Positive(s, "needs.json.sleep", "ground_per_hour") ?? 0;
            }
            else if (n.ContainsKey("sleep"))
                problems.Add("needs.json.sleep: should be an object { ... }");
            spring = check.Int(n, "needs.json", "spring_litres_per_day", 0) ?? 0;
            // The command limit (step 29a, library Review 46): above 0 and at most 100.
            if (check.Positive(n, "needs.json", "command_limit") is double limit)
            {
                if (limit > 100)
                    problems.Add("needs.json.command_limit: should be at most 100");
                commandLimit = limit;
            }
        }

        // Schedules.
        var schedules = new SortedDictionary<string, Schedule>(StringComparer.Ordinal);
        string? defaultSchedule = null;
        if (Open("schedules.json", "default", "templates") is JsonObject sc)
        {
            foreach (var (item, at) in check.List(sc, "schedules.json", "templates"))
            {
                check.Keys(item, at, "id", "name", "hours");
                string? id = check.Id(item, at, IdShape);
                string? name = check.Text(item, at, "name");
                var hours = new List<Block>();
                if (item["hours"] is JsonArray list && list.Count == Calendar.HoursPerDay)
                {
                    for (int h = 0; h < list.Count; h++)
                        if (list[h] is JsonValue hv && hv.TryGetValue(out string? word) && Enum.TryParse<Block>(word, ignoreCase: true, out var block)
                            && word == word.ToLowerInvariant() && Enum.IsDefined(block))
                            hours.Add(block);
                        else
                            problems.Add(at + ".hours[" + h + "]: should be one of sleep, work, meals, recreation, flexible");
                }
                else if (item.ContainsKey("hours"))
                    problems.Add(at + ".hours: should be a list of 24 blocks, one for each hour from midnight");
                if (id == null)
                    continue;
                if (schedules.ContainsKey(id))
                    problems.Add(at + ": a second schedule with the id \"" + id + "\"");
                else if (name != null && hours.Count == Calendar.HoursPerDay)
                    schedules[id] = new Schedule(id, name, hours);
            }
            defaultSchedule = check.Text(sc, "schedules.json", "default");
            if (defaultSchedule != null && !schedules.ContainsKey(defaultSchedule) && !problems.Any(p => p.StartsWith("schedules.json.templates")))
                problems.Add("schedules.json.default: no schedule \"" + defaultSchedule + "\"");
        }

        // Construction pieces and the test ground.
        var pieces = new SortedDictionary<string, PieceKind>(StringComparer.Ordinal);
        TestGround? testGround = null;
        var templates = new SortedDictionary<string, Template>(StringComparer.Ordinal);
        var surfaces = new SortedDictionary<string, Surface>(StringComparer.Ordinal);
        var trees = new SortedDictionary<string, TreeKind>(StringComparer.Ordinal);
        double stockpileLitres = 0;
        var tiers = new List<double>();
        var containerFood = new List<string>();
        double containerKeeps = 1;
        var groundSeasons = GroundSeasons.None;
        if (Open("construction.json", "stockpiles", "containers", "surfaces", "ground_seasons", "pieces", "trees", "templates", "test_ground") is JsonObject k)
        {
            // What one open stockpile tile holds (step 30a, library Review 45: 1,000 L, by volume).
            if (k["stockpiles"] is JsonObject sp)
            {
                check.Keys(sp, "construction.json.stockpiles", "tile_litres", "tiers");
                stockpileLitres = check.Positive(sp, "construction.json.stockpiles", "tile_litres") ?? 0;
                // How full a tile is for each of its pictures (step 30b, library Review 45 D3): rising shares, the
                // last 1 (full).
                if (sp["tiers"] is JsonArray ts && ts.Count > 0)
                {
                    foreach (var share in ts)
                        tiers.Add(share is JsonValue sv && sv.TryGetValue(out double d) && d > 0 && d <= 1 ? d : double.NaN);
                    if (tiers.Any(double.IsNaN) || tiers.Zip(tiers.Skip(1)).Any(p => p.Second <= p.First) || tiers[^1] != 1)
                        problems.Add("construction.json.stockpiles.tiers: should be rising shares above 0, the last 1");
                }
                else if (sp.ContainsKey("tiers"))
                    problems.Add("construction.json.stockpiles.tiers: should be a list of shares, the last 1");
            }
            else if (k.ContainsKey("stockpiles"))
                problems.Add("construction.json.stockpiles: should be a table with \"tile_litres\"");
            // What containers hold and how much longer food keeps in them (step 30c, library Review 48).
            if (k["containers"] is JsonObject co)
            {
                check.Keys(co, "construction.json.containers", "food", "keeps");
                containerKeeps = check.Positive(co, "construction.json.containers", "keeps") ?? 1;
                if (containerKeeps < 1)
                {
                    problems.Add("construction.json.containers.keeps: should be 1 or more (a container never makes food spoil sooner)");
                    containerKeeps = 1;
                }
                if (co["food"] is JsonArray fs)
                    foreach (var entry in fs)
                    {
                        string? good = entry is JsonValue fv && fv.TryGetValue(out string? named) ? named : null;
                        if (good == null || !goods.ContainsKey(good))
                            problems.Add("construction.json.containers.food: \"" + entry + "\" is not a good");
                        else if (goods[good].Liquid)
                            problems.Add("construction.json.containers.food: " + good + " is a liquid; water is kept alone");
                        else if (containerFood.Contains(good))
                            problems.Add("construction.json.containers.food: " + good + " is named twice");
                        else
                            containerFood.Add(good);
                    }
                else
                    problems.Add("construction.json.containers.food: should be a list of goods");
                if (co["food"] is JsonArray { Count: 0 })
                    problems.Add("construction.json.containers.food: should name at least one good (a container of food takes only these)");
            }
            else if (k.ContainsKey("containers"))
                problems.Add("construction.json.containers: should be a table with \"food\" and \"keeps\"");
            foreach (var (item, at) in check.List(k, "construction.json", "surfaces"))
            {
                check.Keys(item, at, "id", "name", "speed", "edge_rank");
                string? id = check.Id(item, at, IdShape);
                string? name = check.Text(item, at, "name");
                double? speed = check.Share(item, at, "speed", zeroAllowed: true);
                // Its edge rank (step 35): a whole number, 0 or more, or null for none.
                int? rank = item["edge_rank"] is null ? null : check.Int(item, at, "edge_rank", 0);
                bool rankOk = item["edge_rank"] is null || rank != null;
                if (id == null)
                    continue;
                if (surfaces.ContainsKey(id))
                    problems.Add(at + ": a second surface with the id \"" + id + "\"");
                else if (name != null && speed != null && rankOk)
                    surfaces[id] = new Surface(id, name, speed.Value) { EdgeRank = rank };
            }
            // The seasons on the land (step 37, library Review 51 W3, W7): how many days a season takes to spread, and
            // each surface's tint for each season (art batch 5 revision 2). Optional: without it the land looks the
            // same all year.
            if (k["ground_seasons"] is JsonObject gs)
            {
                const string at = "construction.json.ground_seasons";
                check.Keys(gs, at, "change_days", "tints", "tree_tints");
                int changeDays = check.Int(gs, at, "change_days", 1) ?? 1;
                // Each name's tints by season: {"grass": {"spring": {"multiply": [r, g, b], ...}, ...}, ...}. `whatIs`
                // says what is wrong with a name, or null if it is fine.
                Dictionary<(string, int), GroundTint> Tints(JsonNode? node, string where, Func<string, string?> whatIs)
                {
                    var tints = new Dictionary<(string, int), GroundTint>();
                    if (node is not JsonObject byName)
                    {
                        problems.Add(where + ": should be a table of names, each with its seasons");
                        return tints;
                    }
                    foreach (var (name, seasonsNode) in byName)
                    {
                        string here = where + "." + name;
                        if (whatIs(name) is string wrong)
                            problems.Add(here + ": " + wrong);
                        if (seasonsNode is not JsonObject bySeason)
                        {
                            problems.Add(here + ": should be a table of seasons");
                            continue;
                        }
                        foreach (var (seasonName, tintNode) in bySeason)
                        {
                            int season = Array.FindIndex(Calendar.SeasonNames, n => n.Equals(seasonName, StringComparison.OrdinalIgnoreCase));
                            string there = here + "." + seasonName;
                            if (season < 0)
                            {
                                problems.Add(there + ": not a season (spring, summer, autumn or winter)");
                                continue;
                            }
                            if (tintNode is not JsonObject tint)
                            {
                                problems.Add(there + ": should be a table with \"multiply\", \"brightness\" and \"saturation\"");
                                continue;
                            }
                            check.Keys(tint, there, "multiply", "brightness", "saturation");
                            double? brightness = check.NotNegative(tint, there, "brightness");
                            double? saturation = check.NotNegative(tint, there, "saturation");
                            double[]? multiply = tint["multiply"] is JsonArray { Count: 3 } m
                                && m.All(v => v is JsonValue jv && jv.TryGetValue(out double d) && d >= 0)
                                ? m.Select(v => v!.GetValue<double>()).ToArray() : null;
                            if (multiply == null)
                                problems.Add(there + ".multiply: should be three numbers, 0 or more (red, green, blue)");
                            if (multiply != null && brightness != null && saturation != null)
                                tints[(name, season)] = new GroundTint(multiply[0], multiply[1], multiply[2], brightness.Value, saturation.Value);
                        }
                    }
                    return tints;
                }
                var groundTints = Tints(gs["tints"], at + ".tints", name =>
                    !surfaces.TryGetValue(name, out var known) ? "not a surface"
                    : known.EdgeRank is 0 ? "water does not change with the seasons (frozen water is drawn as ice)" : null);
                // The trees' tints (step 40, library Review 54 T1): by kind of tree picture, only the summer picture is
                // recoloured; its other seasons have pictures of their own.
                var treeTints = gs.ContainsKey("tree_tints")
                    ? Tints(gs["tree_tints"], at + ".tree_tints", name => name is "deciduous" or "conifer" ? null : "not a kind of tree picture (deciduous or conifer)")
                    : new Dictionary<(string, int), GroundTint>();
                groundSeasons = new GroundSeasons(changeDays, groundTints, treeTints);
            }
            else if (k.ContainsKey("ground_seasons"))
                problems.Add("construction.json.ground_seasons: should be a table with \"change_days\" and \"tints\"");
            foreach (var (item, at) in check.List(k, "construction.json", "pieces"))
            {
                check.Keys(item, at, "id", "name", "materials", "work_minutes", "blocks", "encloses", "speed", "size", "access", "water_per_day",
                           "holds_litres", "holds_water", "holds_food", "wash_place", "opens_ice");
                string? id = check.Id(item, at, IdShape);
                string? name = check.Text(item, at, "name");
                var materials = check.Amounts(item, at, "materials", goods, emptyAllowed: true);
                double? pieceSpeed = item["speed"] is null ? null : check.Share(item, at, "speed");
                bool speedOk = item["speed"] is null || pieceSpeed != null;
                var size = check.Pair(item, at, "size", 1);
                (int, int)? access = item["access"] is null ? null : check.Pair(item, at, "access", -1);
                bool accessOk = item["access"] is null || access != null;
                int? water = check.Int(item, at, "water_per_day", 0);
                int? holds = check.Int(item, at, "holds_litres", 0);
                bool? holdsWater = check.Bool(item, at, "holds_water");
                bool? holdsFood = check.Bool(item, at, "holds_food");
                bool? washes = check.Bool(item, at, "wash_place");
                bool? opensIce = check.Bool(item, at, "opens_ice");
                if (washes == true && (holds == 0 || holdsWater == false))
                {
                    problems.Add(at + ".wash_place: a wash place holds water (holds_litres above 0, holds_water)");
                    washes = null;
                }
                // A container holds something (step 30c): litres, and water or food or both; anything else none.
                if (holds != null && holdsWater != null && holdsFood != null && (holds > 0) != (holdsWater.Value || holdsFood.Value))
                {
                    problems.Add(at + ": a piece with holds_litres above 0 holds water or food (holds_water, holds_food), and only such a piece");
                    holds = null;
                }
                if (size is var (sw, sh) && access is var (ax, ay) && ax >= 0 && ay >= 0 && ax < sw && ay < sh)
                {
                    problems.Add(at + ".access: (" + ax + ", " + ay + ") is under the piece itself; it should be a tile beside it");
                    accessOk = false;
                }
                if (size is var (w2, h2) && (w2 > 1 || h2 > 1) && access == null && accessOk)
                {
                    problems.Add(at + ".access: a piece bigger than one tile needs a tile it is built and used from");
                    accessOk = false;
                }
                int? minutes = check.Int(item, at, "work_minutes", 1);
                bool? blocks = check.Bool(item, at, "blocks");
                bool? encloses = check.Bool(item, at, "encloses");
                if (id == null)
                    continue;
                if (pieces.ContainsKey(id))
                    problems.Add(at + ": a second piece with the id \"" + id + "\"");
                else if (name != null && materials != null && minutes != null && blocks != null && encloses != null
                         && speedOk && size != null && accessOk && water != null && holds != null && washes != null && opensIce != null
                         && holdsWater != null && holdsFood != null)
                    pieces[id] = new PieceKind(id, name, materials, minutes.Value, blocks.Value, encloses.Value)
                    {
                        Speed = pieceSpeed, Width = size.Value.Item1, Height = size.Value.Item2, Access = access, WaterPerDay = water.Value,
                        HoldsLitres = holds.Value, HoldsWater = holdsWater.Value, HoldsFood = holdsFood.Value,
                        WashPlace = washes.Value, OpensIce = opensIce.Value,
                    };
            }
            foreach (var (item, at) in check.List(k, "construction.json", "templates"))
            {
                check.Keys(item, at, "id", "name", "rows", "key");
                string? id = check.Id(item, at, IdShape);
                string? name = check.Text(item, at, "name");
                // The key: one letter for each piece ('.' is a tile left as it is).
                var key = new Dictionary<char, string>();
                if (item["key"] is JsonObject keys)
                    foreach (var (letter, node) in keys)
                    {
                        string? piece = node is JsonValue v && v.TryGetValue(out string? s) ? s : null;
                        if (letter.Length != 1 || letter == ".")
                            problems.Add(at + ".key: \"" + letter + "\" should be one letter, not \".\"");
                        else if (piece == null || !pieces.ContainsKey(piece))
                            problems.Add(at + ".key." + letter + ": no piece \"" + (piece ?? "") + "\"");
                        else
                            key[letter[0]] = piece;
                    }
                else if (item.ContainsKey("key"))
                    problems.Add(at + ".key: should be a table of letters and pieces");
                var laid = new List<(string, int, int)>();
                int width = 0, height = 0;
                bool rowsOk = item["rows"] is JsonArray rows && rows.Count > 0;
                if (rowsOk)
                {
                    var lines = ((JsonArray)item["rows"]!).Select(n => n is JsonValue v && v.TryGetValue(out string? s) ? s : null).ToList();
                    width = lines[0]?.Length ?? 0;
                    height = lines.Count;
                    for (int y = 0; y < lines.Count; y++)
                    {
                        if (lines[y] is not string line || line.Length != width || width == 0)
                        {
                            problems.Add(at + ".rows[" + y + "]: every row should be text of the same length, not empty");
                            rowsOk = false;
                            break;
                        }
                        for (int x = 0; x < line.Length; x++)
                            if (line[x] == '.')
                                continue;
                            else if (key.TryGetValue(line[x], out var piece))
                                laid.Add((piece, x, y));
                            else if (item["key"] is JsonObject && !((JsonObject)item["key"]!).ContainsKey(line[x].ToString()))
                            {
                                problems.Add(at + ".rows[" + y + "]: \"" + line[x] + "\" is not in the key");
                                rowsOk = false;
                            }
                    }
                }
                else if (item.ContainsKey("rows"))
                    problems.Add(at + ".rows: should be a list of text rows, not empty");
                if (id == null)
                    continue;
                if (templates.ContainsKey(id))
                    problems.Add(at + ": a second template with the id \"" + id + "\"");
                else if (name != null && rowsOk && laid.Count > 0)
                    templates[id] = new Template(id, name, width, height, laid);
                else if (name != null && rowsOk)
                    problems.Add(at + ".rows: no pieces at all");
            }
            // The kinds of tree that can be felled (step 28a): an id (the obstacle's kind), a name, what one gives
            // and the minutes of work it takes.
            foreach (var (item, at) in check.List(k, "construction.json", "trees"))
            {
                check.Keys(item, at, "id", "name", "yield", "work_minutes");
                string? id = check.Id(item, at, IdShape);
                string? name = check.Text(item, at, "name");
                var yields = check.Amounts(item, at, "yield", goods, emptyAllowed: true);
                int? minutes = check.Int(item, at, "work_minutes", 1);
                if (id == null)
                    continue;
                if (trees.ContainsKey(id))
                    problems.Add(at + ": a second tree with the id \"" + id + "\"");
                else if (pieces.ContainsKey(id))
                    problems.Add(at + ": \"" + id + "\" is already a piece's id (a tree and a piece are told apart by it)");
                else if (name != null && yields != null && minutes != null)
                    trees[id] = new TreeKind(id, name, yields, minutes.Value);
            }
            if (k["test_ground"] is JsonObject tg)
            {
                const string at = "construction.json.test_ground";
                check.Keys(tg, at, "width", "height", "surface", "patches", "obstacles");
                int? width = check.Int(tg, at, "width", 1), height = check.Int(tg, at, "height", 1);
                string? surface = check.Text(tg, at, "surface");
                if (surface != null && !surfaces.ContainsKey(surface))
                    problems.Add(at + ".surface: no surface \"" + surface + "\"");
                else if (surface != null && !surfaces[surface].CanWalk)
                    problems.Add(at + ".surface: \"" + surface + "\" cannot be walked on, so the ground cannot be made of it");
                var patches = new List<Patch>();
                foreach (var (item, pat) in check.List(tg, at, "patches"))
                {
                    check.Keys(item, pat, "surface", "x", "y", "width", "height");
                    string? kind = check.Text(item, pat, "surface");
                    int? px = check.Int(item, pat, "x", 0), py = check.Int(item, pat, "y", 0);
                    int? pw = check.Int(item, pat, "width", 1), ph = check.Int(item, pat, "height", 1);
                    if (kind == null || px == null || py == null || pw == null || ph == null)
                        continue;
                    if (!surfaces.ContainsKey(kind))
                        problems.Add(pat + ".surface: no surface \"" + kind + "\"");
                    else if (width != null && height != null && (px + pw > width || py + ph > height))
                        problems.Add(pat + ": it reaches outside the ground (" + width + " by " + height + ")");
                    else
                        patches.Add(new Patch(kind, px.Value, py.Value, pw.Value, ph.Value));
                }
                var obstacles = new List<Obstacle>();
                var taken = new HashSet<(int, int)>();
                foreach (var (item, oat) in check.List(tg, at, "obstacles"))
                {
                    check.Keys(item, oat, "kind", "x", "y");
                    string? kind = check.Text(item, oat, "kind");
                    int? x = check.Int(item, oat, "x", 0), y = check.Int(item, oat, "y", 0);
                    if (kind == null || x == null || y == null)
                        continue;
                    if (!IdShape.IsMatch(kind))
                        problems.Add(oat + ".kind: \"" + kind + "\" should be lowercase letters, digits and _, starting with a letter");
                    else if (width != null && height != null && (x >= width || y >= height))
                        problems.Add(oat + ": (" + x + ", " + y + ") is outside the ground (" + width + " by " + height + ")");
                    else if (!taken.Add((x.Value, y.Value)))
                        problems.Add(oat + ": a second obstacle on (" + x + ", " + y + ")");
                    else
                        obstacles.Add(new Obstacle(kind, x.Value, y.Value));
                }
                if (width != null && height != null && surface != null)
                    testGround = new TestGround(width.Value, height.Value, obstacles) { Surface = surface, Patches = patches };
            }
            else if (k.ContainsKey("test_ground"))
                problems.Add("construction.json.test_ground: should be an object { ... }");
        }

        // Skills (step 23a): which work each is used for, the ranks shown for them, and how fast work goes.
        var skills = new SortedDictionary<string, Skill>(StringComparer.Ordinal);
        var skillFor = new SortedDictionary<string, string>(StringComparer.Ordinal);
        var ranks = new List<(int From, string Name)>();
        var paces = new List<(double Proficiency, double Speed)>();
        double? standard = null;
        var challenge = new SortedDictionary<string, double>(StringComparer.Ordinal);
        LearningRules? learning = null;
        if (Open("skills.json", "skills", "ranks", "speed", "standard", "challenge", "learning") is JsonObject sk)
        {
            // The work a skill can be used for: building, boiling, or any workshop.
            var work = new[] { Work.BuildWork, Work.BoilWork, Work.FellWork }.Concat(workshops.Keys).ToList();
            foreach (var (item, at) in check.List(sk, "skills.json", "skills"))
            {
                check.Keys(item, at, "id", "name", "used_for");
                string? id = check.Id(item, at, IdShape);
                string? name = check.Text(item, at, "name");
                var usedFor = new List<string>();
                if (item["used_for"] is JsonArray uses && uses.Count > 0)
                    for (int i = 0; i < uses.Count; i++)
                    {
                        string where = at + ".used_for[" + i + "]";
                        if (uses[i] is not JsonValue uv || !uv.TryGetValue(out string? use))
                            problems.Add(where + ": should be text");
                        else if (!work.Contains(use))
                            problems.Add(where + ": no work \"" + use + "\" (there is: " + string.Join(", ", work) + ")");
                        else if (skillFor.TryGetValue(use, out string? other))
                            problems.Add(where + ": \"" + use + "\" already uses the skill \"" + other + "\" (one skill for each kind of work)");
                        else
                        {
                            usedFor.Add(use);
                            if (id != null)
                                skillFor[use] = id;
                        }
                    }
                else if (item.ContainsKey("used_for"))
                    problems.Add(at + ".used_for: should be a list of at least one kind of work");
                if (id == null)
                    continue;
                if (skills.ContainsKey(id))
                    problems.Add(at + ": a second skill with the id \"" + id + "\"");
                else if (name != null && usedFor.Count > 0)
                    skills[id] = new Skill(id, name, usedFor);
            }
            if (sk["ranks"] is JsonArray rl && rl.Count > 0)
                for (int i = 0; i < rl.Count; i++)
                {
                    string at = "skills.json.ranks[" + i + "]";
                    if (rl[i] is JsonArray pair && pair.Count == 2 && pair[0] is JsonValue fv && fv.TryGetValue(out int from)
                        && pair[1] is JsonValue nv && nv.TryGetValue(out string? rank) && rank.Trim().Length > 0)
                    {
                        if (i == 0 && from != 0)
                            problems.Add(at + ": the first rank should start at 0");
                        else if (from < 0 || from > 100 || (ranks.Count > 0 && from <= ranks[^1].From))
                            problems.Add(at + ": should start above the rank before it, and at 100 at most");
                        else
                            ranks.Add((from, rank));
                    }
                    else
                        problems.Add(at + ": should be [the proficiency it starts at, its name], as [40, \"Journeyman\"]");
                }
            else if (sk.ContainsKey("ranks"))
                problems.Add("skills.json.ranks: should be a list of at least one rank");
            if (sk["speed"] is JsonArray sl && sl.Count >= 2)
                for (int i = 0; i < sl.Count; i++)
                {
                    string at = "skills.json.speed[" + i + "]";
                    if (sl[i] is JsonArray pair && pair.Count == 2 && pair[0] is JsonValue pv && pv.TryGetValue(out double at0)
                        && pair[1] is JsonValue vv && vv.TryGetValue(out double fast) && fast > 0 && double.IsFinite(fast))
                    {
                        if ((i == 0 && at0 != 0) || (i == sl.Count - 1 && at0 != 100) || at0 < 0 || at0 > 100 || (i > 0 && paces.Count > 0 && at0 <= paces[^1].Proficiency))
                            problems.Add(at + ": the proficiencies should go up from 0 (the first) to 100 (the last)");
                        else
                            paces.Add((at0, fast));
                    }
                    else
                        problems.Add(at + ": should be [a proficiency, the speed of work there (above 0; 1 is the usual pace)], as [40, 1.0]");
                }
            else if (sk.ContainsKey("speed"))
                problems.Add("skills.json.speed: should be a list of at least two points, from proficiency 0 to 100");
            standard = sk["standard"] is JsonValue stv && stv.TryGetValue(out double sd) && sd >= 0 && sd <= 100 ? sd
                : sk.ContainsKey("standard") ? Bad<double?>("skills.json.standard: should be a number from 0 to 100") : null;
            // How challenging each piece of work is (step 23b): every piece, every recipe, boiling, and felling each
            // kind of tree (step 28a).
            if (sk["challenge"] is JsonObject ch)
            {
                var items = pieces.Keys.Concat(recipes.Keys).Append(Work.BoilWork).Concat(trees.Keys).ToList();
                foreach (var (item, value) in ch)
                {
                    string at = "skills.json.challenge." + item;
                    if (!items.Contains(item))
                        problems.Add(at + ": no piece, recipe, tree or \"boil\" called \"" + item + "\"");
                    else if (value is JsonValue cv && cv.TryGetValue(out double hard) && hard >= 0 && hard <= 100)
                        challenge[item] = hard;
                    else
                        problems.Add(at + ": should be a number from 0 to 100");
                }
                foreach (string item in items.Where(i => !ch.ContainsKey(i)))
                    problems.Add("skills.json.challenge: no challenge for \"" + item + "\"");
            }
            else if (sk.ContainsKey("challenge"))
                problems.Add("skills.json.challenge: should be a table of piece, recipe or \"boil\" and a number from 0 to 100");
            if (sk["learning"] is JsonObject le)
            {
                const string at = "skills.json.learning";
                check.Keys(le, at, "points_per_hour", "reach", "most", "aptitude", "aptitude_seen_hours", "quick", "slow",
                           "decay_after_days", "decay_per_day", "kept_share", "recovery");
                double? perHour = check.NotNegative(le, at, "points_per_hour"), reach = check.Positive(le, at, "reach"),
                        most = check.Positive(le, at, "most"), seen = check.NotNegative(le, at, "aptitude_seen_hours"),
                        quick = check.Positive(le, at, "quick"), slow = check.Positive(le, at, "slow"),
                        after = check.NotNegative(le, at, "decay_after_days"), perDay = check.NotNegative(le, at, "decay_per_day"),
                        recovery = check.Positive(le, at, "recovery");
                double? kept = le["kept_share"] is JsonValue kv && kv.TryGetValue(out double share) && share >= 0 && share <= 1 ? share
                    : le.ContainsKey("kept_share") ? Bad<double?>(at + ".kept_share: should be a number from 0 to 1") : null;
                (double, double)? aptitude = null;
                if (le["aptitude"] is JsonArray ap && ap.Count == 2 && ap[0] is JsonValue a0 && a0.TryGetValue(out double lo)
                    && ap[1] is JsonValue a1 && a1.TryGetValue(out double hi) && lo > 0 && lo <= hi && double.IsFinite(hi))
                    aptitude = (lo, hi);
                else if (le.ContainsKey("aptitude"))
                    problems.Add(at + ".aptitude: should be [from, to], two numbers above 0, the first no more than the second");
                if (slow != null && quick != null && slow >= quick)
                {
                    problems.Add(at + ".slow: should be below quick");
                    slow = null;
                }
                if (perHour != null && reach != null && most != null && aptitude is var (af, at2) && seen != null && quick != null && slow != null
                    && after != null && perDay != null && kept != null && recovery != null)
                    learning = new LearningRules(perHour.Value, reach.Value, most.Value, af, at2, seen.Value, quick.Value, slow.Value,
                                                 after.Value, perDay.Value, kept.Value, recovery.Value);
            }
            else if (sk.ContainsKey("learning"))
                problems.Add("skills.json.learning: should be an object { ... }");
        }

        // Free time (step 25a, library Review 42).
        LeisureRules? leisure = null;
        if (Open("leisure.json", "needs", "times", "interests", "within_m", "stroll_m", "retry_minutes", "look_again_minutes", "between_jobs", "gathering", "activities", "talk", "topics") is JsonObject le2)
        {
            var lneeds = new Dictionary<string, LeisureNeed>();
            if (le2["needs"] is JsonObject ln && ln.Count > 0)
                foreach (var (id, node) in ln)
                {
                    string at = "leisure.json.needs." + id;
                    if (node is not JsonObject need)
                    {
                        problems.Add(at + ": should be an object { ... }");
                        continue;
                    }
                    check.Keys(need, at, "name", "per_hour", "wants", "words");
                    string? name = check.Text(need, at, "name"), words = check.Text(need, at, "words");
                    double? perHour = check.NotNegative(need, at, "per_hour"), wants = check.Positive(need, at, "wants");
                    if (needs.ContainsKey(id))
                        problems.Add(at + ": needs.json already has a need called \"" + id + "\"");
                    else if (name != null && words != null && perHour != null && wants != null)
                        lneeds[id] = new LeisureNeed(id, name, perHour.Value, wants.Value, words);
                }
            else if (le2.ContainsKey("needs"))
                problems.Add("leisure.json.needs: should be a table of at least one need");
            var times = new Dictionary<string, (int, int)>();
            if (le2["times"] is JsonObject tm && tm.Count > 0)
                foreach (var (id, node) in tm)
                {
                    if (node is JsonArray pair && pair.Count == 2 && pair[0] is JsonValue a && a.TryGetValue(out int from)
                        && pair[1] is JsonValue b && b.TryGetValue(out int to) && from is >= 0 and < 24 && to is >= 0 and <= 24 && from != to)
                        times[id] = (from, to);
                    else
                        problems.Add("leisure.json.times." + id + ": should be [from, to], two different hours from 0 to 24");
                }
            else if (le2.ContainsKey("times"))
                problems.Add("leisure.json.times: should be a table of at least one part of the day");
            var interests = new Dictionary<string, string>();
            if (le2["interests"] is JsonObject ins)
                foreach (var (id, node) in ins)
                {
                    if (skills.ContainsKey(id) || id == LeisureRules.EnjoyedSkill)
                        problems.Add("leisure.json.interests." + id + ": a skill has that id (broad interests need their own)");
                    else if (node is JsonValue v && v.TryGetValue(out string? words) && words.Trim().Length > 0)
                        interests[id] = words;
                    else
                        problems.Add("leisure.json.interests." + id + ": should be the words for it, as \"the sky\"");
                }
            else if (le2.ContainsKey("interests"))
                problems.Add("leisure.json.interests: should be a table of interest and the words for it");
            double? within = check.Positive(le2, "leisure.json", "within_m"), stroll = check.Positive(le2, "leisure.json", "stroll_m");
            int? retry = check.Int(le2, "leisure.json", "retry_minutes", 0), lookAgain = check.Int(le2, "leisure.json", "look_again_minutes", 0);
            var activities = new List<Activity>();
            foreach (var (item, at) in check.List(le2, "leisure.json", "activities"))
            {
                check.Keys(item, at, "id", "name", "doing", "place", "when", "stops", "minutes_each", "eases_per_hour", "drawn_by", "teaches");
                string? id = check.Id(item, at, IdShape), name = check.Text(item, at, "name"), doing = check.Text(item, at, "doing"),
                        place = check.Text(item, at, "place");
                if (place != null && !LeisureRules.Places.Contains(place))
                {
                    problems.Add(at + ".place: \"" + place + "\" is no place (there is: " + string.Join(", ", LeisureRules.Places) + ")");
                    place = null;
                }
                List<string>? Words(string key, Func<string, bool> known, string what)
                {
                    if (item[key] is not JsonArray list)
                    {
                        problems.Add(at + "." + key + ": should be a list of " + what);
                        return null;
                    }
                    var got = new List<string>();
                    for (int i = 0; i < list.Count; i++)
                        if (list[i] is JsonValue v && v.TryGetValue(out string? s) && known(s))
                            got.Add(s);
                        else
                            problems.Add(at + "." + key + "[" + i + "]: should be one of the " + what);
                    return got;
                }
                var when = Words("when", times.ContainsKey, "parts of the day in \"times\"");
                var drawn = Words("drawn_by", s => interests.ContainsKey(s) || s == LeisureRules.EnjoyedSkill, "broad interests, or \"enjoyed_skill\"");
                if (when is { Count: 0 })
                    problems.Add(at + ".when: should name at least one part of the day");
                int? stops = check.Int(item, at, "stops", 1), minutes = check.Int(item, at, "minutes_each", 1);
                var eases = new Dictionary<string, double>();
                if (item["eases_per_hour"] is JsonObject ep && ep.Count > 0)
                    foreach (var (need, node) in ep)
                        if (!lneeds.ContainsKey(need))
                            problems.Add(at + ".eases_per_hour." + need + ": no free-time need called that");
                        else if (node is JsonValue v && v.TryGetValue(out double pts) && pts > 0 && double.IsFinite(pts))
                            eases[need] = pts;
                        else
                            problems.Add(at + ".eases_per_hour." + need + ": should be a number above 0");
                else
                    problems.Add(at + ".eases_per_hour: should be a table of at least one free-time need and the points an hour eases");
                // What share of the same time at work it teaches (practice; 0 for the rest).
                double teaches = 0;
                if (item["teaches"] is JsonValue tv && tv.TryGetValue(out double t) && t >= 0 && t <= 1)
                    teaches = t;
                else if (item.ContainsKey("teaches"))
                    problems.Add(at + ".teaches: should be a share from 0 to 1");
                if (id == BetweenJobsRules.IdleId)
                    problems.Add(at + ": \"" + id + "\" is kept for idling between jobs; give the activity another id");
                else if (id != null && activities.Any(a => a.Id == id))
                    problems.Add(at + ": a second activity with the id \"" + id + "\"");
                else if (id != null && name != null && doing != null && place != null && when != null && drawn != null && stops != null
                         && minutes != null && eases.Count > 0)
                    activities.Add(new Activity(id, name, doing, place, when, stops.Value, minutes.Value, eases, drawn, teaches));
            }
            // Talk (step 25b): its rules, and the one activity that is a talk (place "company").
            TalkRules? talk = null;
            if (le2["talk"] is JsonObject tk)
            {
                const string at = "leisure.json.talk";
                check.Keys(tk, at, "most", "willing", "recent_hours", "kept", "bubble_real_seconds");
                int? most = check.Int(tk, at, "most", 2), recent = check.Int(tk, at, "recent_hours", 0), kept = check.Int(tk, at, "kept", 0);
                double? willing = tk["willing"] is JsonValue wv && wv.TryGetValue(out double wd) && wd >= 0 && wd <= 1 ? wd : null;
                if (willing == null)
                    problems.Add(at + ".willing: should be a chance from 0 to 1");
                double? bubble = check.Positive(tk, at, "bubble_real_seconds");
                if (most != null && willing != null && recent != null && kept != null && bubble != null)
                    talk = new TalkRules(most.Value, willing.Value, recent.Value, kept.Value, Calendar.TicksOf(bubble.Value));
            }
            else if (le2.ContainsKey("talk"))
                problems.Add("leisure.json.talk: should be an object { ... }");
            if (activities.Count(a => a.Place == "company") > 1)
                problems.Add("leisure.json.activities: only one activity may be done in company (the talk)");
            // The topics' words: each a few words; a pattern must have its blanks ({piece}, {name}, {illness}).
            Topics? topics = null;
            if (le2["topics"] is JsonObject tp)
            {
                const string at = "leisure.json.topics";
                check.Keys(tp, at, "built", "ill", "collapsed", "arrived", "hungry", "thirsty", "tired", "unwashed", "enjoys", "dusk", "dark", "everyday");
                string? Words(string key, params string[] blanks)
                {
                    string? text = check.Text(tp, at, key);
                    foreach (string blank in blanks)
                        if (text != null && !text.Contains("{" + blank + "}"))
                        {
                            problems.Add(at + "." + key + ": should have {" + blank + "} in it");
                            return null;
                        }
                    return text;
                }
                var enjoys = new Dictionary<string, string>();
                if (tp["enjoys"] is JsonObject ej)
                    foreach (var (id, node) in ej)
                        if (!skills.ContainsKey(id) && !interests.ContainsKey(id))
                            problems.Add(at + ".enjoys." + id + ": no skill or broad interest called that");
                        else if (node is JsonValue v && v.TryGetValue(out string? words) && words.Trim().Length > 0)
                            enjoys[id] = words;
                        else
                            problems.Add(at + ".enjoys." + id + ": should be the words for it");
                else if (tp.ContainsKey("enjoys"))
                    problems.Add(at + ".enjoys: should be a table of skill or interest and the words for talking about it");
                var everyday = new List<string>();
                if (tp["everyday"] is JsonArray ev && ev.Count > 0)
                    for (int i = 0; i < ev.Count; i++)
                        if (ev[i] is JsonValue v && v.TryGetValue(out string? words) && words.Trim().Length > 0)
                            everyday.Add(words);
                        else
                            problems.Add(at + ".everyday[" + i + "]: should be a few words");
                else if (tp.ContainsKey("everyday"))
                    problems.Add(at + ".everyday: should be a list of at least one topic");
                string? built = Words("built", "piece"), ill = Words("ill", "name", "illness"), collapsed = Words("collapsed", "name"),
                        arrived = Words("arrived"), hungry = Words("hungry"), thirsty = Words("thirsty"), tired = Words("tired"),
                        unwashed = Words("unwashed"), dusk = Words("dusk"), dark = Words("dark");
                if (built != null && ill != null && collapsed != null && arrived != null && hungry != null && thirsty != null && tired != null
                    && unwashed != null && dusk != null && dark != null && everyday.Count > 0)
                    topics = new Topics(built, ill, collapsed, arrived, hungry, thirsty, tired, unwashed, enjoys, dusk, dark, everyday);
            }
            else if (le2.ContainsKey("topics"))
                problems.Add("leisure.json.topics: should be an object { ... }");
            // Between jobs (step 25c): the wait, the reach and the share; and the idling, made into an activity of its own
            // that eases nothing and may be done at any time of day.
            BetweenJobsRules? between = null;
            if (le2["between_jobs"] is JsonObject bj)
            {
                const string at = "leisure.json.between_jobs";
                check.Keys(bj, at, "wait_minutes", "within_m", "eases_share", "idle");
                int? wait = check.Int(bj, at, "wait_minutes", 0);
                double? reach = check.Positive(bj, at, "within_m");
                double? share = bj["eases_share"] is JsonValue sv && sv.TryGetValue(out double sh) && sh >= 0 && sh <= 1 ? sh : null;
                if (share == null)
                    problems.Add(at + ".eases_share: should be a share from 0 to 1");
                Activity? idle = null;
                double? idleWithin = null;
                if (bj["idle"] is JsonObject id)
                {
                    const string iat = at + ".idle";
                    check.Keys(id, iat, "doing", "within_m", "stops", "minutes_each");
                    string? doing = check.Text(id, iat, "doing");
                    idleWithin = check.Positive(id, iat, "within_m");
                    int? stops = check.Int(id, iat, "stops", 1), minutes = check.Int(id, iat, "minutes_each", 1);
                    if (doing != null && stops != null && minutes != null)
                        idle = new Activity(BetweenJobsRules.IdleId, "Idling", doing, "near", times.Keys.ToList(), stops.Value, minutes.Value,
                                            new Dictionary<string, double>(), new List<string>(), 0);
                }
                else
                    problems.Add(at + ".idle: should be an object { ... }");
                if (wait != null && reach != null && share != null && idle != null && idleWithin != null)
                    between = new BetweenJobsRules(wait.Value, reach.Value, share.Value, idleWithin.Value, idle);
            }
            else
                problems.Add("leisure.json.between_jobs: should be an object { ... }");
            // Gathering places (step 25d).
            GatheringRules? gathering = null;
            if (le2["gathering"] is JsonObject ga)
            {
                const string at = "leisure.json.gathering";
                check.Keys(ga, at, "willing", "drawn");
                double? willing = ga["willing"] is JsonValue wv && wv.TryGetValue(out double wl) && wl >= 0 && wl <= 1 ? wl : null;
                if (willing == null)
                    problems.Add(at + ".willing: should be a chance from 0 to 1");
                double? drawn = check.Positive(ga, at, "drawn");
                if (willing != null && drawn != null)
                    gathering = new GatheringRules(willing.Value, drawn.Value);
            }
            else
                problems.Add("leisure.json.gathering: should be an object { ... }");
            if (within != null && stroll != null && retry != null && lookAgain != null && talk != null && topics != null && between != null
                && gathering != null)
                leisure = new LeisureRules(lneeds, times, interests, within.Value, stroll.Value, retry.Value, lookAgain.Value, activities)
                {
                    Talk = talk, Topics = topics, BetweenJobs = between, Gathering = gathering,
                };
        }

        // Who founds the colony.
        FoundingRules? founding = null;
        if (Open("founding.json", "founders", "names", "supplies", "workplaces", "pieces", "bedroll_each", "skills", "interests") is JsonObject f)
        {
            int? founders = check.Int(f, "founding.json", "founders", 1);
            var names = new List<string>();
            if (f["names"] is JsonArray list)
                for (int i = 0; i < list.Count; i++)
                    if (list[i] is JsonValue v && v.TryGetValue(out string? s) && s.Trim().Length > 0)
                    {
                        if (names.Contains(s))
                            problems.Add("founding.json.names[" + i + "]: \"" + s + "\" is there twice");
                        names.Add(s);
                    }
                    else
                        problems.Add("founding.json.names[" + i + "]: should be text that is not empty");
            else if (f.ContainsKey("names"))
                problems.Add("founding.json.names: should be a list of names");
            if (founders != null && names.Count < founders)
                problems.Add("founding.json.names: " + names.Count + " names for " + founders + " founders; there should be at least as many names");
            var supplies = check.Amounts(f, "founding.json", "supplies", goods);
            // The workplaces they bring (step 28b): each a workshop of recipes.json.
            var workplaces = new List<string>();
            if (f["workplaces"] is JsonArray wl)
                for (int i = 0; i < wl.Count; i++)
                    if (wl[i] is JsonValue wv && wv.TryGetValue(out string? place) && workshops.ContainsKey(place))
                        workplaces.Add(place);
                    else
                        problems.Add("founding.json.workplaces[" + i + "]: should be a workshop of recipes.json (there are: " + string.Join(", ", workshops.Keys) + ")");
            else if (f.ContainsKey("workplaces"))
                problems.Add("founding.json.workplaces: should be a list of workshops");
            // The pieces they bring, set up beside the carts (step 30a, library Review 45: a water barrel, holding
            // the water they bring): each a piece of construction.json; the liquids they bring must fit in them.
            var foundingPieces = new List<string>();
            if (f["pieces"] is JsonArray pl)
                for (int i = 0; i < pl.Count; i++)
                    if (pl[i] is JsonValue pv && pv.TryGetValue(out string? piece) && pieces.ContainsKey(piece))
                        foundingPieces.Add(piece);
                    else
                        problems.Add("founding.json.pieces[" + i + "]: should be a piece of construction.json (there are: " + string.Join(", ", pieces.Keys) + ")");
            else if (f.ContainsKey("pieces"))
                problems.Add("founding.json.pieces: should be a list of pieces");
            if (supplies != null)
            {
                int liquid = supplies.Where(s => goods.TryGetValue(s.Key, out var good) && good.Liquid).Sum(s => s.Value);
                int holds = foundingPieces.Where(p => pieces[p].HoldsWater).Sum(p => pieces[p].HoldsLitres);
                if (liquid > holds)
                    problems.Add("founding.json: the founders bring " + liquid + " L of liquids, but their pieces hold only " + holds
                                 + " L (liquids are never kept on open ground: bring a barrel in \"pieces\")");
            }
            bool? each = check.Bool(f, "founding.json", "bedroll_each");
            // A founder's proficiency in each skill is drawn from its range (step 23a); every skill has one.
            var drawn = new SortedDictionary<string, (int, int)>(StringComparer.Ordinal);
            if (f["skills"] is JsonObject fs)
            {
                foreach (var (skill, _) in fs)
                    if (!skills.ContainsKey(skill))
                        problems.Add("founding.json.skills." + skill + ": no skill \"" + skill + "\" in skills.json");
                    else if (Ordered(check.Pair(fs, "founding.json.skills", skill, 0), "founding.json.skills." + skill) is var (lo, hi))
                    {
                        if (hi > 100)
                            problems.Add("founding.json.skills." + skill + ": should be at most 100");
                        else
                            drawn[skill] = (lo, hi);
                    }
                foreach (string skill in skills.Keys.Where(k => !fs.ContainsKey(k)))
                    problems.Add("founding.json.skills: no range for the skill \"" + skill + "\"");
            }
            else if (f.ContainsKey("skills"))
                problems.Add("founding.json.skills: should be a table of skill and [from, to]");
            // How likely a founder is to enjoy, or to dislike, each kind of work (step 23c): two chances from 0 to 1,
            // together at most 1.
            (double, double) interests = (0, 0);
            if (f["interests"] is JsonObject fi)
            {
                check.Keys(fi, "founding.json.interests", "enjoys", "dislikes");
                double Chance(string key)
                {
                    if (fi[key] is JsonValue v && v.TryGetValue(out double d) && d >= 0 && d <= 1)
                        return d;
                    if (fi.ContainsKey(key))
                        problems.Add("founding.json.interests." + key + ": should be a chance from 0 to 1");
                    return 0;
                }
                double enjoys = Chance("enjoys"), dislikes = Chance("dislikes");
                if (enjoys + dislikes > 1)
                    problems.Add("founding.json.interests: enjoys and dislikes together should be at most 1");
                interests = (enjoys, dislikes);
            }
            else if (f.ContainsKey("interests"))
                problems.Add("founding.json.interests: should be a table with \"enjoys\" and \"dislikes\"");
            if (founders != null && supplies != null && each != null)
                founding = new FoundingRules(founders.Value, names, supplies, each.Value) { Skills = drawn, Interests = interests, Workplaces = workplaces, Pieces = foundingPieces };
        }

        // The ice hole named by the water rules is a piece that opens ice; the wash's good is the drink's.
        if (waterRules != null && pieces.Count > 0 && !(pieces.TryGetValue(waterRules.IceHole, out var hole) && hole.OpensIce))
            problems.Add("needs.json.water.ice_hole: \"" + waterRules.IceHole + "\" is not a piece of construction.json with \"opens_ice\": true");
        if (wash != null && drink != null && wash.Good != drink.Good)
            problems.Add("needs.json.wash.good: should be the drink's good, \"" + drink.Good + "\" (colonists wash in water)");
        // Fouled water and boiling (sanitation.json), the upset stomach (health.json): step 19b.
        SanitationRules? sanitation = null;
        if (Open("sanitation.json", "fouled_good", "fouling", "boil") is JsonObject sa)
        {
            string? fouled = check.Text(sa, "sanitation.json", "fouled_good");
            if (fouled != null && !goods.ContainsKey(fouled))
            {
                problems.Add("sanitation.json.fouled_good: no good \"" + fouled + "\"");
                fouled = null;
            }
            else if (fouled != null && drink != null && fouled == drink.Good)
            {
                problems.Add("sanitation.json.fouled_good: should not be the drink's good itself");
                fouled = null;
            }
            double? between = null, share = null;
            (int, int)? lasts = null;
            var signs = new List<string>();
            if (sa["fouling"] is JsonObject fo)
            {
                const string at = "sanitation.json.fouling";
                check.Keys(fo, at, "days_between", "lasts_days", "sign_share", "signs");
                between = check.Positive(fo, at, "days_between");
                lasts = Ordered(check.Pair(fo, at, "lasts_days", 1), at + ".lasts_days");
                share = fo["sign_share"] is JsonValue sv && sv.TryGetValue(out double s) && s >= 0 && s <= 1 ? s
                    : Bad<double?>(at + ".sign_share: should be a number from 0 to 1");
                if (fo["signs"] is JsonArray sl && sl.Count > 0 && sl.All(x => x is JsonValue xv && xv.TryGetValue(out string? w) && w.Length > 0))
                    signs.AddRange(sl.Select(x => (string)x!));
                else
                    problems.Add(at + ".signs: should be a list of at least one sign, in words");
            }
            else
                problems.Add("sanitation.json.fouling: should be an object { ... }");
            int? litres = null, fuelUnits = null, minutes = null;
            string? fuel = null;
            if (sa["boil"] is JsonObject bo)
            {
                const string at = "sanitation.json.boil";
                check.Keys(bo, at, "litres", "fuel", "fuel_units", "minutes");
                litres = check.Int(bo, at, "litres", 1);
                fuel = check.Text(bo, at, "fuel");
                if (fuel != null && !goods.ContainsKey(fuel))
                {
                    problems.Add(at + ".fuel: no good \"" + fuel + "\"");
                    fuel = null;
                }
                fuelUnits = check.Int(bo, at, "fuel_units", 1);
                minutes = check.Int(bo, at, "minutes", 1);
            }
            else
                problems.Add("sanitation.json.boil: should be an object { ... }");
            if (fouled != null && between != null && lasts is var (lf, lt) && share != null && signs.Count > 0
                && litres != null && fuel != null && fuelUnits != null && minutes != null)
                sanitation = new SanitationRules(fouled, between.Value, lf, lt, share.Value, signs, litres.Value, fuel, fuelUnits.Value, minutes.Value);
        }
        IllnessRule? stomach = null;
        if (Open("health.json", "upset_stomach") is JsonObject he)
        {
            if (he["upset_stomach"] is JsonObject us)
            {
                const string at = "health.json.upset_stomach";
                check.Keys(us, at, "name", "chance", "onset_hours", "lasts_hours", "work", "thirst", "fatigue");
                string? name = check.Text(us, at, "name");
                double? chance = us["chance"] is JsonValue cv && cv.TryGetValue(out double odds) && odds >= 0 && odds <= 1 ? odds
                    : Bad<double?>(at + ".chance: should be a number from 0 to 1");
                var onset = Ordered(check.Pair(us, at, "onset_hours", 0), at + ".onset_hours");
                var lastsHours = Ordered(check.Pair(us, at, "lasts_hours", 1), at + ".lasts_hours");
                double? work = check.Share(us, at, "work");
                double? thirst = check.Positive(us, at, "thirst");
                double? fatigue = check.Positive(us, at, "fatigue");
                if (name != null && chance != null && onset is var (of, ot) && lastsHours is var (hf, ht) && work != null && thirst != null && fatigue != null)
                    stomach = new IllnessRule(name, chance.Value, of, ot, hf, ht, work.Value, thirst.Value, fatigue.Value);
            }
            else
                problems.Add("health.json.upset_stomach: should be an object { ... }");
        }
        // A pair [from, to] with from no more than to.
        (int, int)? Ordered((int, int)? pair, string at)
        {
            if (pair is var (a, b) && a > b)
            {
                problems.Add(at + ": the first should not be more than the second");
                return null;
            }
            return pair;
        }
        T? Bad<T>(string problem)
        {
            problems.Add(problem);
            return default;
        }

        // Rumours (step 44a, library Review 58).
        RumourRules? rumourRules = null;
        // Local maps the game makes (step 44c1, library Review 60 E10): the generator's rules, ported.
        var localRules = LocalRules.None;
        if (Open("local_maps.json", "about", "size", "clearing", "river_offset", "river_winding", "river_width", "beach",
                 "mud_bank", "mud_bank_scale", "landform_rough", "landform_rocks", "biome_ground", "stream_width") is JsonObject lm)
        {
            const string at = "local_maps.json";
            var biomeGround = new SortedDictionary<string, BiomeGround>(StringComparer.Ordinal);
            if (lm["biome_ground"] is JsonObject biomes)
                foreach (var (biome, node) in biomes)
                {
                    if (node is not JsonObject b)
                    {
                        problems.Add(at + ".biome_ground." + biome + ": not { surface, rough, trees, rocks }");
                        continue;
                    }
                    string where = at + ".biome_ground." + biome;
                    check.Keys(b, where, "surface", "rough", "trees", "rocks");
                    string surface = b["surface"] is JsonValue sv && sv.TryGetValue(out string? s) ? s : "";
                    if (!surfaces.ContainsKey(surface))
                        problems.Add(where + ".surface: \"" + surface + "\" is not a surface construction.json knows");
                    biomeGround[biome] = new BiomeGround(surface, check.NotNegative(b, where, "rough") ?? 0,
                                                    check.NotNegative(b, where, "trees") ?? 0, check.NotNegative(b, where, "rocks") ?? 0);
                }
            else
                problems.Add(at + ".biome_ground: not a table of biomes");
            localRules = new LocalRules(check.Int(lm, at, "size", 16) ?? 256, check.Int(lm, at, "clearing", 0) ?? 0,
                check.NotNegative(lm, at, "river_offset") ?? 0, check.NotNegative(lm, at, "river_winding") ?? 0,
                check.Range(lm, at, "river_width") ?? (1, 1), check.Int(lm, at, "beach", 0) ?? 0,
                check.NotNegative(lm, at, "landform_rough") ?? 0, check.NotNegative(lm, at, "landform_rocks") ?? 1, biomeGround,
                // Mud along fresh water (step 51b, library Review 62 F6).
                check.Range(lm, at, "mud_bank") ?? (0, 0), check.Positive(lm, at, "mud_bank_scale") ?? 12,
                // A stream across a founding site's map (step 64d), narrower than a river.
                check.Range(lm, at, "stream_width") ?? (1.5, 3));
        }
        if (Open("rumours.json", "about", "per_founder", "learned_years", "founders", "bandits", "distance", "certainty", "templates", "weights", "invented") is JsonObject ru)
        {
            const string at = "rumours.json";
            var per = check.Pair(ru, at, "per_founder", 0);
            int? learnedYears = check.Int(ru, at, "learned_years", 0);
            Reliability? Chances(string key)
            {
                if (ru[key] is not JsonObject o)
                    return Bad<Reliability>(at + "." + key + ": should be { \"accurate\", \"garbled\", \"invented\" }");
                check.Keys(o, at + "." + key, "accurate", "garbled", "invented");
                double[] c = { (double?)o["accurate"] ?? -1, (double?)o["garbled"] ?? -1, (double?)o["invented"] ?? -1 };
                if (c.Any(v => v < 0 || v > 1) || Math.Abs(c.Sum() - 1) > 1e-9)
                    return Bad<Reliability>(at + "." + key + ": three chances from 0 to 1 that add up to 1");
                return new Reliability(c[0], c[1], c[2]);
            }
            var founderChances = Chances("founders");
            var banditChances = Chances("bandits");
            double[]? bands = ru["distance"] is JsonArray db && db.Count == 3 ? db.Select(band => (double?)band ?? -1).ToArray() : null;
            if (bands == null || bands.Any(b => b <= 0 || b > 1) || bands[0] >= bands[1] || bands[1] >= bands[2])
                problems.Add(at + ".distance: three shares of the world's width, growing, each from 0 to 1");
            List<string> Phrases(string key)
            {
                var list = new List<string>();
                if (ru["certainty"]?[key] is JsonArray a && a.Count > 0)
                    foreach (var phrase in a)
                        if (phrase is JsonValue v && v.TryGetValue(out string? text) && text.Contains("{0}"))
                            list.Add(text);
                        else
                            problems.Add(at + ".certainty." + key + ": every phrase should be text with {0} where the rumour goes");
                else
                    problems.Add(at + ".certainty." + key + ": should be a list of phrases");
                return list;
            }
            var near = Phrases("near");
            var realm = Phrases("realm");
            var road = Phrases("road");
            var templatesOf = new Dictionary<string, string>(StringComparer.Ordinal);
            if (ru["templates"] is JsonObject to)
                foreach (var (kind, node) in to)
                    if (!RumourRules.Kinds.Contains(kind))
                        problems.Add(at + ".templates." + kind + ": no such kind (there are: " + string.Join(", ", RumourRules.Kinds) + ")");
                    else if (node is JsonValue tv && tv.TryGetValue(out string? text) && text.Trim().Length > 0)
                        templatesOf[kind] = text;
                    else
                        problems.Add(at + ".templates." + kind + ": should be text");
            foreach (string kind in RumourRules.Kinds.Where(k => !templatesOf.ContainsKey(k)))
                problems.Add(at + ".templates: no words for the kind \"" + kind + "\"");
            var weights = new Dictionary<string, double>(StringComparer.Ordinal);
            if (ru["weights"] is JsonObject wo)
                foreach (var (kind, node) in wo)
                    if (!RumourRules.Kinds.Contains(kind))
                        problems.Add(at + ".weights." + kind + ": no such kind");
                    else if (node is JsonValue wv && wv.TryGetValue(out double weight) && weight >= 0)
                        weights[kind] = weight;
                    else
                        problems.Add(at + ".weights." + kind + ": should be a number, 0 or more");
            var invented = new List<string>();
            if (ru["invented"] is JsonArray ia && ia.Count > 0)
                foreach (var entry in ia)
                    if (entry is JsonValue iv && iv.TryGetValue(out string? kind) && RumourRules.Kinds.Contains(kind))
                        invented.Add(kind);
                    else
                        problems.Add(at + ".invented: every entry should be a kind of \"templates\"");
            else
                problems.Add(at + ".invented: should be a list of kinds");
            if (Ordered(per, at + ".per_founder") is var (least, most) && learnedYears != null && founderChances != null
                && banditChances != null && bands != null)
                rumourRules = new RumourRules((least, most), learnedYears.Value, founderChances, banditChances, bands[0], bands[1], bands[2],
                                              near, realm, road, templatesOf, weights, invented);
        }

        if (problems.Count > 0)
            throw new ContentException(problems);
        return new Content(goods, workshops, recipes, carry, walk, pickup, drop)
        {
            Needs = needs, Eat = eat!, Drink = drink!, Wash = wash!, Water = waterRules!, Sanitation = sanitation!, UpsetStomach = stomach!, BedrollPerHour = bedroll, GroundPerHour = ground, SpringPerDay = spring, CommandLimit = commandLimit,
            Schedules = schedules, DefaultSchedule = defaultSchedule!, Pieces = pieces, Trees = trees, StockpileTileLitres = stockpileLitres, ContainerFood = containerFood, ContainerKeeps = containerKeeps, GroundSeasons = groundSeasons, SeasonKeeps = seasonKeeps, PileTiers = tiers.Count > 0 && !tiers.Any(double.IsNaN) ? tiers : new[] { 1.0 }, TestGround = testGround!,
            Templates = templates, Founding = founding!, Surfaces = surfaces,
            ThinkFrom = think!.Value.Item1, ThinkTo = think.Value.Item2,
            Skills = skills, SkillFor = skillFor, Ranks = ranks, SkillSpeed = paces, StandardProficiency = standard!.Value,
            Challenge = challenge, Learning = learning!, Leisure = leisure!, Rumours = rumourRules!, Local = localRules,
            ExpeditionCarryKg = expeditionCarry, ExpeditionKmPerDay = expeditionKm, ExpeditionSlower = expeditionSlower,
            ExpeditionRiver = expeditionRiver, ExpeditionRoad = expeditionRoad, ExpeditionClimbMetres = expeditionClimb, ExpeditionSight = expeditionSight,
            KeptSiteDays = keptDays, KeptSiteTakenPerDay = keptTaken, KeptSiteTakenReach = keptReach,
            ExpeditionDaylight = expeditionDaylight,
            Fingerprint = FingerprintOf(files),
        };
    }

    /// <summary>
    /// Every good that can be made from itself, through one recipe or a chain of them ("prohibited dependency cycles"
    /// in the library): a good leads to every good a recipe makes from it, and none may lead back to itself.
    /// </summary>
    static IEnumerable<string> Loops(IEnumerable<Recipe> recipes)
    {
        var leadsTo = new SortedDictionary<string, SortedSet<string>>(StringComparer.Ordinal);
        foreach (var recipe in recipes.OrderBy(x => x.Id, StringComparer.Ordinal))
            foreach (string input in recipe.Inputs.Keys)
                foreach (string output in recipe.Outputs.Keys)
                {
                    if (!leadsTo.TryGetValue(input, out var set))
                        leadsTo[input] = set = new SortedSet<string>(StringComparer.Ordinal);
                    set.Add(output);
                }
        foreach (string start in leadsTo.Keys)
        {
            // Walk every good reachable from `start`; if `start` is among them, it is made from itself.
            var seen = new HashSet<string>();
            var waiting = new Stack<string>(leadsTo[start]);
            while (waiting.Count > 0)
            {
                string good = waiting.Pop();
                if (good == start)
                {
                    yield return "\"" + start + "\" is made from itself (through the recipes)";
                    break;
                }
                if (seen.Add(good) && leadsTo.TryGetValue(good, out var next))
                    foreach (string n in next)
                        waiting.Push(n);
            }
        }
    }

    /// <summary>Small checks of one JSON object's parts, each adding a problem when something is wrong.</summary>
    sealed class Checker(List<string> problems)
    {
        public void Keys(JsonObject item, string at, params string[] allowed)
        {
            foreach (var (key, _) in item)
                if (!allowed.Contains(key))
                    problems.Add(at + ": unknown key \"" + key + "\" (allowed: " + string.Join(", ", allowed) + ")");
            foreach (string key in allowed.Where(k => !item.ContainsKey(k)))
                problems.Add(at + ": \"" + key + "\" is missing");
        }

        public IEnumerable<(JsonObject Item, string At)> List(JsonObject root, string file, string key)
        {
            if (root[key] is not JsonArray list)
            {
                if (root.ContainsKey(key))
                    problems.Add(file + "." + key + ": should be a list [ ... ]");
                yield break;
            }
            for (int i = 0; i < list.Count; i++)
                if (list[i] is JsonObject o)
                    yield return (o, file + "." + key + "[" + i + "]");
                else
                    problems.Add(file + "." + key + "[" + i + "]: should be an object { ... }");
        }

        public string? Id(JsonObject item, string at, Regex shape)
        {
            string? id = Text(item, at, "id");
            if (id != null && !shape.IsMatch(id))
            {
                problems.Add(at + ".id: \"" + id + "\" should be lowercase letters, digits and _, starting with a letter");
                return null;
            }
            return id;
        }

        public string? Text(JsonObject item, string at, string key)
        {
            if (!item.ContainsKey(key))
                return null;                         // reported by Keys
            if (item[key] is JsonValue v && v.TryGetValue(out string? s) && s.Trim().Length > 0)
                return s;
            problems.Add(at + "." + key + ": should be text that is not empty");
            return null;
        }

        public double? Positive(JsonObject item, string at, string key)
        {
            if (!item.ContainsKey(key))
                return null;
            if (item[key] is JsonValue v && v.TryGetValue(out double d) && d > 0 && double.IsFinite(d))
                return d;
            problems.Add(at + "." + key + ": should be a number above 0");
            return null;
        }

        public double? NotNegative(JsonObject item, string at, string key)
        {
            if (!item.ContainsKey(key))
                return null;
            if (item[key] is JsonValue v && v.TryGetValue(out double d) && d >= 0 && double.IsFinite(d))
                return d;
            problems.Add(at + "." + key + ": should be a number of 0 or more");
            return null;
        }

        /// <summary>A share above 0 and at most 1 (a speed: 0.8 is 80%); with `zeroAllowed`, 0 too (a surface that
        /// cannot be walked on, such as water).</summary>
        public double? Share(JsonObject item, string at, string key, bool zeroAllowed = false)
        {
            if (!item.ContainsKey(key))
                return null;
            if (item[key] is JsonValue v && v.TryGetValue(out double d) && (d > 0 || (zeroAllowed && d == 0)) && d <= 1)
                return d;
            problems.Add(at + "." + key + ": should be a number " + (zeroAllowed ? "from 0 (cannot be walked on)" : "above 0")
                         + " and at most 1 (1 is a road's speed)");
            return null;
        }

        /// <summary>Two numbers [a, b], each above 0 (a range of real seconds, step 24).</summary>
        public (double, double)? Range(JsonObject item, string at, string key)
        {
            if (!item.ContainsKey(key))
                return null;
            if (item[key] is JsonArray a && a.Count == 2 && a[0] is JsonValue v0 && v0.TryGetValue(out double x) && a[1] is JsonValue v1
                && v1.TryGetValue(out double y) && x > 0 && y > 0 && double.IsFinite(x) && double.IsFinite(y))
                return (x, y);
            problems.Add(at + "." + key + ": should be two numbers [a, b] above 0");
            return null;
        }

        /// <summary>Two whole numbers [a, b], each at least `least`.</summary>
        public (int, int)? Pair(JsonObject item, string at, string key, int least)
        {
            if (!item.ContainsKey(key))
                return null;
            if (item[key] is JsonArray a && a.Count == 2 && a[0] is JsonValue v0 && v0.TryGetValue(out int x) && a[1] is JsonValue v1
                && v1.TryGetValue(out int y) && x >= least && y >= least)
                return (x, y);
            problems.Add(at + "." + key + ": should be two whole numbers [a, b] of " + least + " or more");
            return null;
        }

        public bool? Bool(JsonObject item, string at, string key)
        {
            if (!item.ContainsKey(key))
                return null;
            if (item[key] is JsonValue v && v.TryGetValue(out bool b))
                return b;
            problems.Add(at + "." + key + ": should be true or false");
            return null;
        }

        public int? Int(JsonObject item, string at, string key, int least)
        {
            if (!item.ContainsKey(key))
                return null;
            if (item[key] is JsonValue v && v.TryGetValue(out int n) && n >= least)
                return n;
            problems.Add(at + "." + key + ": should be a whole number of " + least + " or more");
            return null;
        }

        /// <summary>A table of good id to whole units (1 or more), every good known.</summary>
        public IReadOnlyDictionary<string, int>? Amounts(JsonObject item, string at, string key, Dictionary<string, Good> goods, bool emptyAllowed = false)
        {
            if (!item.ContainsKey(key))
                return null;
            if (item[key] is not JsonObject table || (table.Count == 0 && !emptyAllowed))
            {
                problems.Add(at + "." + key + ": should be a table of goods and amounts" + (emptyAllowed ? "" : ", not empty"));
                return null;
            }
            var amounts = new SortedDictionary<string, int>(StringComparer.Ordinal);
            bool ok = true;
            foreach (var (good, amount) in table)
            {
                if (!goods.ContainsKey(good))
                {
                    problems.Add(at + "." + key + "." + good + ": no good \"" + good + "\"");
                    ok = false;
                }
                if (amount is JsonValue v && v.TryGetValue(out int n) && n >= 1)
                    amounts[good] = n;
                else
                {
                    problems.Add(at + "." + key + "." + good + ": should be a whole number of 1 or more");
                    ok = false;
                }
            }
            return ok ? amounts : null;
        }
    }
}
