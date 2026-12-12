// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using System.Text.Json.Nodes;

namespace WardensReckoning.Maker;

/// <summary>A faction the world may have: its key, name, race, colour, path, and traits in the order the file gives
/// them (planning, risk and greed always; some have war_readiness, cohesion, faith or fertility too).</summary>
public sealed record FactionStart(string Key, string Name, string Race, (int R, int G, int B) Colour, string Path,
                                  IReadOnlyList<(string Trait, double Value)> Traits);

/// <summary>The factions (step 63; content/world/factions.json, from the generator's faction_settings.py): see that
/// file's "about". The tables the history uses (path harvest, steadiness and names) are kept as they are read, for step 64.</summary>
public sealed record FactionRules(IReadOnlyList<FactionStart> Factions, IReadOnlyList<string> AlwaysFirst, int Fewest,
                                  double TownsPerFaction, IReadOnlyList<(string Kind, string Trait, double Change)> LandInfluences,
                                  int MetalDeposits, (double Low, double High) DepositSize,
                                  IReadOnlyDictionary<string, double> MetalNeed, JsonObject Paths,
                                  IReadOnlyDictionary<string, IReadOnlyDictionary<string, double>> PathOpinions,
                                  double PathOpinionDefault,
                                  IReadOnlyDictionary<string, IReadOnlyDictionary<string, double>> RaceOpinions,
                                  IReadOnlyDictionary<string, IReadOnlyDictionary<string, double>> BeliefOpinions,
                                  IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> PathLand,
                                  JsonObject PathHarvest, JsonObject PathSteadiness, JsonObject PathNames,
                                  IReadOnlyList<(double Lowest, string Word)> Relations, FactionStart DefaultFaction)
{
    public static readonly string[] Traits = { "planning", "risk", "greed" };
    public static readonly string[] ExtraTraits = { "war_readiness", "cohesion", "faith", "fertility" };

    /// <summary>The faction with this key, or null.</summary>
    public FactionStart? Find(string key) => Factions.FirstOrDefault(f => f.Key == key);

    public static FactionRules Read(string json)
    {
        var v = new JsonValues(json, "factions.json");
        FactionStart Start(string key, JsonObject f)
        {
            var colour = f["colour"] as JsonArray;
            var traits = Traits.Concat(ExtraTraits).Where(t => f[t] != null).Select(t => (t, f[t]!.GetValue<double>())).ToList();
            foreach (var t in Traits.Where(t => f[t] == null))
                throw new InvalidDataException("factions.json: " + key + " " + t + " missing");
            return new FactionStart(key, (string?)f["name"] ?? "", (string?)f["race"] ?? "",
                                    colour == null ? (0, 0, 0) : (colour[0]!.GetValue<int>(), colour[1]!.GetValue<int>(), colour[2]!.GetValue<int>()),
                                    (string?)f["path"] ?? throw new InvalidDataException("factions.json: " + key + " path missing"), traits);
        }
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, double>> Table(string key) =>
            v.O(key).ToDictionary(p => p.Key,
                p => (IReadOnlyDictionary<string, double>)p.Value!.AsObject().ToDictionary(q => q.Key, q => q.Value!.GetValue<double>()));
        var factions = v.O("factions").Select(p => Start(p.Key, p.Value!.AsObject())).ToList();
        var paths = v.O("paths");
        foreach (var f in factions.Where(f => !paths.ContainsKey(f.Path)))
            throw new InvalidDataException("factions.json: " + f.Key + " follows an unknown path " + f.Path);
        var size = v.A("deposit_size");
        return new FactionRules(
            factions, v.A("always_first").Select(k => (string)k!).ToList(), v.I("fewest"), v.D("towns_per_faction"),
            v.A("land_influences").Select(i => ((string)i![0]!, (string)i[1]!, i[2]!.GetValue<double>())).ToList(),
            v.I("metal_deposits"), (size[0]!.GetValue<double>(), size[1]!.GetValue<double>()),
            v.O("metal_need").ToDictionary(p => p.Key, p => p.Value!.GetValue<double>()), paths,
            Table("path_opinions"), v.D("path_opinion_default"), Table("race_opinions"), Table("belief_opinions"),
            v.O("path_land").ToDictionary(p => p.Key,
                p => (IReadOnlyDictionary<string, string>)p.Value!.AsObject().ToDictionary(q => q.Key, q => (string)q.Value!)),
            v.O("path_harvest"), v.O("path_steadiness"), v.O("path_names"),
            v.A("relations").Select(r => (r![0]!.GetValue<double>(), (string)r[1]!)).ToList(),
            Start("default", v.O("default_faction")));
    }
}
