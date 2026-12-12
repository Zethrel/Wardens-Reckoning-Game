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
    public static SettlementRules Read(string json)
    {
        var v = new JsonValues(json, "settlements.json");
        Dictionary<string, double> Table(string key) =>
            (v.O(key)).ToDictionary(p => p.Key, p => p.Value!.GetValue<double>());
        var comfortable = v.A("comfortable_temperature");
        return new SettlementRules(Table("site_weights"), Table("biome_food"), v.D("default_food"),
                                   (comfortable[0]!.GetValue<double>(), comfortable[1]!.GetValue<double>()),
                                   v.D("max_settlements"), v.D("min_distance"), v.D("border_height_cost"),
                                   v.D("border_river_cost"), v.D("min_site_score"), v.D("people_per_food"));
    }
}

/// <summary>The history (step 63; content/world/history.json, from history_settings.py): HistoryGrid regions per world unit.</summary>
public sealed record HistoryRules(int HistoryGrid)
{
    public static HistoryRules Read(string json) => new(new JsonValues(json, "history.json").I("history_grid"));
}
