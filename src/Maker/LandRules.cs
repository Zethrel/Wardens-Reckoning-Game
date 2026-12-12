// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using System.Text.Json.Nodes;

namespace WardensReckoning.Maker;

/// <summary>Dry and worn land (step 62; content/world/landforms.json, from the generator's erosion_settings.py): see
/// that file's "about".</summary>
public sealed record LandformRules(double MesaDry, double MesaFade, double MesaLowest, double MesaStep, double MesaRiser,
                                   double BadlandDry, double BadlandSize, double BadlandDepth, double SoftRockSize,
                                   double SoftRockShare, double RiverFlow, double CanyonDepth, double CanyonReach,
                                   double CanyonDry, double InlandCliffSlope, double MesaReach, double SmallestMesa,
                                   double SmallestCanyon)
{
    public static LandformRules Read(string json)
    {
        var v = new JsonValues(json, "landforms.json");
        return new LandformRules(v.D("mesa_dry"), v.D("mesa_fade"), v.D("mesa_lowest"), v.D("mesa_step"), v.D("mesa_riser"),
                                 v.D("badland_dry"), v.D("badland_size"), v.D("badland_depth"), v.D("soft_rock_size"),
                                 v.D("soft_rock_share"), v.D("river_flow"), v.D("canyon_depth"), v.D("canyon_reach"),
                                 v.D("canyon_dry"), v.D("inland_cliff_slope"), v.D("mesa_reach"), v.D("smallest_mesa"),
                                 v.D("smallest_canyon"));
    }
}

/// <summary>Coasts and deltas (step 62; content/world/coasts.json, from coast_settings.py): see that file's "about".</summary>
public sealed record CoastRules(double BeachSlope, double CliffSlope, double BeachWarmth, double BeachWidth,
                                double ShelterReach, double BayShelter, double CapeSea, double SmallestBay,
                                double SmallestCape, double TidalDepth, double TidalWidth, double TidalShelter,
                                double ReefWarmth, double ReefDepth, double ReefNear, double ReefFar, double AtollRadius,
                                double ReefPatchSize, double ReefGaps, double HarbourDepth, double HarbourShelter,
                                double HarbourSpacing, double DeltaFlow, double DeltaShallow, double DeltaSize,
                                int DeltaChannels, double DeltaRise, double DeltaSpread, double DeltaSpacing)
{
    public static CoastRules Read(string json)
    {
        var v = new JsonValues(json, "coasts.json");
        return new CoastRules(v.D("beach_slope"), v.D("cliff_slope"), v.D("beach_warmth"), v.D("beach_width"),
                              v.D("shelter_reach"), v.D("bay_shelter"), v.D("cape_sea"), v.D("smallest_bay"),
                              v.D("smallest_cape"), v.D("tidal_depth"), v.D("tidal_width"), v.D("tidal_shelter"),
                              v.D("reef_warmth"), v.D("reef_depth"), v.D("reef_near"), v.D("reef_far"), v.D("atoll_radius"),
                              v.D("reef_patch_size"), v.D("reef_gaps"), v.D("harbour_depth"), v.D("harbour_shelter"),
                              v.D("harbour_spacing"), v.D("delta_flow"), v.D("delta_shallow"), v.D("delta_size"),
                              v.I("delta_channels"), v.D("delta_rise"), v.D("delta_spread"), v.D("delta_spacing"));
    }
}

/// <summary>One biome: the temperature (°C) and rain (mm a year) it needs, from the first value up to but not
/// including the second; a height range (metres above the sea) if it asks for one; whether it needs wet ground; how
/// the map draws it.</summary>
public sealed record Biome(string Name, (double Low, double High) Temperature, (double Low, double High) Rainfall,
                           (double Low, double High)? Height, bool Wet, (int R, int G, int B) Colour);

/// <summary>The biomes (step 62; content/world/biomes.json, from climate_settings.py), the first that fits a cell
/// taking it; and what wet ground is.</summary>
public sealed record BiomeRules(IReadOnlyList<Biome> Biomes, double WetHighest, double WetSlope, double WetReach,
                                double WetFlow, double WetRain)
{
    public static BiomeRules Read(string json)
    {
        var v = new JsonValues(json, "biomes.json");
        (double, double) Pair(JsonNode? node, string what) =>
            node is JsonArray { Count: 2 } a ? (a[0]!.GetValue<double>(), a[1]!.GetValue<double>())
                                              : throw new InvalidDataException("biomes.json: " + what + " needs two numbers");
        var biomes = v.A("biomes").Select(node =>
        {
            var b = node!.AsObject();
            string name = (string?)b["name"] ?? throw new InvalidDataException("biomes.json: a biome without a name");
            var colour = b["colour"] as JsonArray ?? throw new InvalidDataException("biomes.json: " + name + " colour missing");
            return new Biome(name, Pair(b["temperature"], name + " temperature"), Pair(b["rainfall"], name + " rainfall"),
                             b["height"] == null ? null : Pair(b["height"], name + " height"),
                             (bool?)b["wet"] ?? false,
                             (colour[0]!.GetValue<int>(), colour[1]!.GetValue<int>(), colour[2]!.GetValue<int>()));
        }).ToList();
        return new BiomeRules(biomes, v.D("wet_highest"), v.D("wet_slope"), v.D("wet_reach"), v.D("wet_flow"), v.D("wet_rain"));
    }
}

/// <summary>A resource mined: the places it may be found, how many a small world has, how far apart (world units).</summary>
public sealed record Resource(string Name, IReadOnlyList<string> Where, double Count, double Spacing);

/// <summary>A kind of cave: how many a small world has, how far apart.</summary>
public sealed record CaveRule(string Name, double Count, double Spacing);

/// <summary>Mines and caves (step 62; content/world/geology.json, from geology_settings.py): see that file's "about".</summary>
public sealed record GeologyRules(IReadOnlyList<Resource> Resources, double MountainMetres, double HillMetres,
                                  double DryRain, double Near, IReadOnlyList<CaveRule> Caves, double KarstRain,
                                  double KarstSize)
{
    /// <summary>The places a resource may need.</summary>
    public static readonly string[] Places =
        { "land", "mountains", "hills", "lowland", "faults", "volcanoes", "salt_flats", "dry", "wet_low", "coast", "cliffs" };

    /// <summary>The caves the maker knows how to place.</summary>
    public static readonly string[] CaveKinds = { "limestone", "lava_tube", "sea_cave" };

    public static GeologyRules Read(string json)
    {
        var v = new JsonValues(json, "geology.json");
        var resources = v.A("resources").Select(node =>
        {
            var r = node!.AsObject();
            string name = (string?)r["name"] ?? throw new InvalidDataException("geology.json: a resource without a name");
            var where = (r["where"] as JsonArray ?? throw new InvalidDataException("geology.json: " + name + " where missing"))
                        .Select(p => (string)p!).ToList();
            foreach (var place in where.Where(p => !Places.Contains(p)))
                throw new InvalidDataException("geology.json: " + name + " is found in an unknown place: " + place);
            return new Resource(name, where, r["count"]!.GetValue<double>(), r["spacing"]!.GetValue<double>());
        }).ToList();
        var caves = v.A("caves").Select(node =>
        {
            var c = node!.AsObject();
            string name = (string?)c["name"] ?? throw new InvalidDataException("geology.json: a cave without a name");
            if (!CaveKinds.Contains(name))
                throw new InvalidDataException("geology.json: unknown cave " + name);
            return new CaveRule(name, c["count"]!.GetValue<double>(), c["spacing"]!.GetValue<double>());
        }).ToList();
        return new GeologyRules(resources, v.D("mountain_metres"), v.D("hill_metres"), v.D("dry_rain"), v.D("near"),
                                caves, v.D("karst_rain"), v.D("karst_size"));
    }
}
