// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using System.Text.Json.Nodes;

namespace WardensReckoning.Maker;

/// <summary>A race: its group ("people", "special" or "threat"), how long it lives (null: undying), the biomes and
/// places its homelands may be in, how many homelands a small world has and how far apart (world units); a sub-race
/// names its race in Of.</summary>
public sealed record Race(string Name, string Group, int? Lifespan, IReadOnlyList<string> Biomes, IReadOnlyList<string>? Places,
                          double Homelands, double Spacing, string? Of, string? Note);

/// <summary>The races (step 63; content/world/races.json, from the generator's race_settings.py), in their order.</summary>
public sealed record RaceRules(IReadOnlyList<Race> Races, double SeaReach)
{
    public static readonly string[] Groups = { "people", "special", "threat" };

    public static RaceRules Read(string json)
    {
        var v = new JsonValues(json, "races.json");
        var races = v.A("races").Select(node =>
        {
            var r = node!.AsObject();
            string name = (string?)r["name"] ?? throw new InvalidDataException("races.json: a race without a name");
            string group = (string?)r["group"] ?? throw new InvalidDataException("races.json: " + name + " group missing");
            if (!Groups.Contains(group))
                throw new InvalidDataException("races.json: " + name + " has an unknown group " + group);
            List<string> Names(string key) => (r[key] as JsonArray)?.Select(n => (string)n!).ToList() ?? new List<string>();
            var places = r["places"] == null ? null : Names("places");
            foreach (var place in places ?? new List<string>())
                if (place != "sea" && !GeologyRules.Places.Contains(place))
                    throw new InvalidDataException("races.json: " + name + " lives in an unknown place " + place);
            return new Race(name, group, r["lifespan"]?.GetValue<int>(), Names("biomes"), places,
                            r["homelands"]?.GetValue<double>() ?? 0, r["spacing"]?.GetValue<double>() ?? 0,
                            (string?)r["of"], (string?)r["note"]);
        }).ToList();
        foreach (var race in races.Where(r => r.Of != null && races.All(o => o.Name != r.Of)))
            throw new InvalidDataException("races.json: " + race.Name + " is of an unknown race " + race.Of);
        return new RaceRules(races, v.D("sea_reach"));
    }
}

/// <summary>Settlements (step 63; content/world/settlements.json, from settlement_settings.py): see that file's "about".</summary>
public sealed record SettlementRules(IReadOnlyDictionary<string, double> SiteWeights, IReadOnlyDictionary<string, double> BiomeFood,
                                     double DefaultFood, (double Low, double High) ComfortableTemperature, double MaxSettlements,
                                     double MinDistance, double BorderHeightCost, double BorderRiverCost, double MinSiteScore,
                                     double PeoplePerFood)
{
    /// <summary>Each people's own site weights, in the order the file gives them (they are added in that order), and
    /// how many extra settlements it founds at the start; by the people's name.</summary>
    public IReadOnlyDictionary<string, (IReadOnlyList<(string Part, double Weight)> Weights, int Extra)> PeopleSites { get; init; } =
        new Dictionary<string, (IReadOnlyList<(string, double)>, int)>();

    /// <summary>How much food each biome grows for a people, by the people's name and the biome's.</summary>
    public IReadOnlyDictionary<string, IReadOnlyDictionary<string, double>> PeopleFood { get; init; } =
        new Dictionary<string, IReadOnlyDictionary<string, double>>();

    public static SettlementRules Read(string json)
    {
        var v = new JsonValues(json, "settlements.json");
        Dictionary<string, double> Table(string key) =>
            v.O(key).ToDictionary(p => p.Key, p => p.Value!.GetValue<double>());
        var comfortable = v.A("comfortable_temperature");
        var sites = v.O("people_sites").ToDictionary(p => p.Key, p =>
        {
            var wants = p.Value!.AsObject();
            IReadOnlyList<(string, double)> weights = (wants["weights"] as JsonObject ?? new JsonObject())
                .Select(w => (w.Key, w.Value!.GetValue<double>())).ToList();
            return (weights, wants["extra"]?.GetValue<int>() ?? 0);
        });
        var food = v.O("people_food").ToDictionary(p => p.Key,
            p => (IReadOnlyDictionary<string, double>)p.Value!.AsObject().ToDictionary(b => b.Key, b => b.Value!.GetValue<double>()));
        return new SettlementRules(Table("site_weights"), Table("biome_food"), v.D("default_food"),
                                   (comfortable[0]!.GetValue<double>(), comfortable[1]!.GetValue<double>()),
                                   v.D("max_settlements"), v.D("min_distance"), v.D("border_height_cost"),
                                   v.D("border_river_cost"), v.D("min_site_score"), v.D("people_per_food"))
        { PeopleSites = sites, PeopleFood = food };
    }
}

/// <summary>The history (step 63; content/world/history.json, from history_settings.py): HistoryGrid regions per world unit.</summary>
public sealed record HistoryRules(int HistoryGrid)
{
    public static HistoryRules Read(string json) => new(new JsonValues(json, "history.json").I("history_grid"));
}

/// <summary>One people's culture: its name (a race), its colour, the homeland it prefers (coast, rivers, highlands or
/// lowlands), its names' syllables, how many a name has, and the endings for each kind of name.</summary>
public sealed record Culture(string Name, (int R, int G, int B) Colour, string Homeland, IReadOnlyList<string> Syllables,
                             (int Fewest, int Most) Length, IReadOnlyDictionary<string, IReadOnlyList<string>> Endings,
                             double EndingChance);

/// <summary>The cultures (step 63; content/world/cultures.json, from culture_settings.py), in their order.</summary>
public sealed record CultureRules(IReadOnlyList<Culture> Cultures)
{
    public static readonly string[] Homelands = { "coast", "rivers", "highlands", "lowlands" };

    public static CultureRules Read(string json)
    {
        var v = new JsonValues(json, "cultures.json");
        return new CultureRules(v.A("cultures").Select(node =>
        {
            var c = node!.AsObject();
            string name = (string?)c["name"] ?? throw new InvalidDataException("cultures.json: a culture without a name");
            string Need(string key) => (string?)c[key] ?? throw new InvalidDataException("cultures.json: " + name + " " + key + " missing");
            JsonArray List(string key) => c[key] as JsonArray ?? throw new InvalidDataException("cultures.json: " + name + " " + key + " missing");
            string homeland = Need("homeland");
            if (!Homelands.Contains(homeland))
                throw new InvalidDataException("cultures.json: " + name + " has an unknown homeland " + homeland);
            var syllables = List("syllables").Select(s => (string)s!).ToList();
            if (syllables.Count == 0)
                throw new InvalidDataException("cultures.json: " + name + " has no syllables");
            var colour = List("colour");
            var length = List("length");
            var endings = (c["endings"] as JsonObject ?? new JsonObject())
                .ToDictionary(p => p.Key, p => (IReadOnlyList<string>)p.Value!.AsArray().Select(s => (string)s!).ToList());
            return new Culture(name, (colour[0]!.GetValue<int>(), colour[1]!.GetValue<int>(), colour[2]!.GetValue<int>()), homeland,
                               syllables, (length[0]!.GetValue<int>(), length[1]!.GetValue<int>()), endings,
                               c["ending_chance"]?.GetValue<double>() ?? 0);
        }).ToList());
    }
}

/// <summary>Which parts of the land and sea get names (step 63; content/world/regions.json, from region_settings.py):
/// see that file's "about". BiomeNames maps a biome to its kind of name (null: none).</summary>
public sealed record RegionRules(double SmallestIsland, double LandSize, double SeaReach, double SmallestSea,
                                 double RangeMetres, double SmallestRange, IReadOnlyDictionary<string, string?> BiomeNames,
                                 double SmallestBiomeRegion)
{
    public static RegionRules Read(string json)
    {
        var v = new JsonValues(json, "regions.json");
        return new RegionRules(v.D("smallest_island"), v.D("land_size"), v.D("sea_reach"), v.D("smallest_sea"),
                               v.D("range_metres"), v.D("smallest_range"),
                               v.O("biome_names").ToDictionary(p => p.Key, p => (string?)p.Value),
                               v.D("smallest_biome_region"));
    }
}
