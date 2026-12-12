// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using System.Text.Json.Nodes;

namespace WardensReckoning.Maker;

/// <summary>
/// How the world's plates and continents are shaped (game step 60, library Review 65 K9): the values in
/// content/world/plates.json, first set from the generator's north/plate_settings.py. Lengths are in **world units**
/// (a small world is one across); heights are rough elevations (0 at the coast, about -1 the deep sea floor, land
/// above 0) until the very end, when the highest point becomes 1 and the deepest 0.
/// </summary>
public sealed record PlateRules
{
    /// <summary>The world sizes: how many world units across, and how many plates.</summary>
    public required IReadOnlyDictionary<string, (double Across, int Plates)> Worlds { get; init; }
    /// <summary>The world size when none is asked for.</summary>
    public required string DefaultWorld { get; init; }
    /// <summary>The share of the world that is land: the coast is put at the crust's level that leaves this much above it.</summary>
    public required double LandShare { get; init; }
    /// <summary>How big the continents' shapes are (the crust's noise), and its layers and roughness.</summary>
    public required double ContinentSize { get; init; }
    public required int CoastLayers { get; init; }
    public required double CoastRoughness { get; init; }
    /// <summary>How far each plate leans towards land (+) or sea (-), at most.</summary>
    public required double PlateLean { get; init; }
    /// <summary>How much the plate borders bend (how far cells are pushed about), and how big the bends are.</summary>
    public required double Warp { get; init; }
    public required double WarpSize { get; init; }
    /// <summary>The ocean ring round the map: how wide (a share of the map), how deep the crust is pulled down, and the
    /// strip at the very edge that is always sea.</summary>
    public required double EdgeOcean { get; init; }
    public required double EdgeDrop { get; init; }
    public required double EdgeSure { get; init; }
    /// <summary>How the land rises: with the crust, and inland, up to InlandRise, most of it within InlandReach.</summary>
    public required double LandRise { get; init; }
    public required double InlandRise { get; init; }
    public required double InlandReach { get; init; }
    /// <summary>The sea floor: the shelf off the coast (how wide, how deep), then down to the abyss.</summary>
    public required double Shelf { get; init; }
    public required double ShelfDepth { get; init; }
    public required double Abyss { get; init; }
    /// <summary>Where plates push together on land: mountains this high and wide; at sea, island arcs, broken into beads.</summary>
    public required double MountainHeight { get; init; }
    public required double MountainWidth { get; init; }
    public required double ArcHeight { get; init; }
    public required double ArcWidth { get; init; }
    public required double BeadSize { get; init; }
    /// <summary>Where plates pull apart on land: rift valleys; at sea, ridges on the sea floor.</summary>
    public required double RiftDepth { get; init; }
    public required double RiftWidth { get; init; }
    public required double RidgeHeight { get; init; }
    public required double RidgeWidth { get; init; }
    /// <summary>Hills and wrinkles: their size and strength, rougher in the mountains, fading in towards the coast.</summary>
    public required double DetailSize { get; init; }
    public required double Detail { get; init; }
    public required double MountainRoughness { get; init; }
    public required double HillsInland { get; init; }
    /// <summary>Below 1 lifts the lowlands and hills, so one great peak does not leave the rest of the land flat.</summary>
    public required double LandCurve { get; init; }
    /// <summary>Volcanoes along borders pushing at least ArcPush, within VolcanoReach, VolcanoSpacing apart; in rifts
    /// pulling at least RiftPull, RiftVolcanoSpacing apart.</summary>
    public required double ArcPush { get; init; }
    public required double VolcanoReach { get; init; }
    public required double VolcanoSpacing { get; init; }
    public required double RiftPull { get; init; }
    public required double RiftVolcanoSpacing { get; init; }
    /// <summary>Hotspots per square world unit; their chains: how many volcanoes, how far apart, the newest's top and how
    /// much lower each older one is.</summary>
    public required double Hotspots { get; init; }
    public required (int Low, int High) ChainLength { get; init; }
    public required double ChainStep { get; init; }
    public required double HotspotTop { get; init; }
    public required double HotspotSink { get; init; }
    public required double ChainSinking { get; init; }
    /// <summary>A volcano's cone: its height and radius; the share that are calderas and how deep their crater; the
    /// share of border and rift volcanoes still active.</summary>
    public required double VolcanoHeight { get; init; }
    public required double VolcanoRadius { get; init; }
    public required double CalderaShare { get; init; }
    public required double CalderaDepth { get; init; }
    public required double ActiveShare { get; init; }
    /// <summary>Fault lines: on land, where plates slide past each other at least FaultSlide and push less than FaultPush.</summary>
    public required double FaultSlide { get; init; }
    public required double FaultPush { get; init; }

    /// <summary>The rules in a plates.json text. A missing or wrong value stops with its name.</summary>
    public static PlateRules Read(string json)
    {
        var root = JsonNode.Parse(json)?.AsObject() ?? throw new InvalidDataException("plates.json: not a JSON object");
        double D(string key) => root[key]?.GetValue<double>() ?? throw new InvalidDataException("plates.json: " + key + " missing");
        int I(string key) => root[key]?.GetValue<int>() ?? throw new InvalidDataException("plates.json: " + key + " missing");
        var worlds = new Dictionary<string, (double, int)>();
        foreach (var (name, value) in root["worlds"]?.AsObject() ?? throw new InvalidDataException("plates.json: worlds missing"))
            worlds[name] = (value!["across"]!.GetValue<double>(), value["plates"]!.GetValue<int>());
        var chain = root["chain_length"]?.AsArray() ?? throw new InvalidDataException("plates.json: chain_length missing");
        var rules = new PlateRules
        {
            Worlds = worlds, DefaultWorld = (string?)root["default_world"] ?? "small",
            LandShare = D("land_share"), ContinentSize = D("continent_size"), CoastLayers = I("coast_layers"),
            CoastRoughness = D("coast_roughness"), PlateLean = D("plate_lean"), Warp = D("warp"), WarpSize = D("warp_size"),
            EdgeOcean = D("edge_ocean"), EdgeDrop = D("edge_drop"), EdgeSure = D("edge_sure"), LandRise = D("land_rise"),
            InlandRise = D("inland_rise"), InlandReach = D("inland_reach"), Shelf = D("shelf"), ShelfDepth = D("shelf_depth"),
            Abyss = D("abyss"), MountainHeight = D("mountain_height"), MountainWidth = D("mountain_width"),
            ArcHeight = D("arc_height"), ArcWidth = D("arc_width"), BeadSize = D("bead_size"), RiftDepth = D("rift_depth"),
            RiftWidth = D("rift_width"), RidgeHeight = D("ridge_height"), RidgeWidth = D("ridge_width"),
            DetailSize = D("detail_size"), Detail = D("detail"), MountainRoughness = D("mountain_roughness"),
            HillsInland = D("hills_inland"), LandCurve = D("land_curve"), ArcPush = D("arc_push"),
            VolcanoReach = D("volcano_reach"), VolcanoSpacing = D("volcano_spacing"), RiftPull = D("rift_pull"),
            RiftVolcanoSpacing = D("rift_volcano_spacing"), Hotspots = D("hotspots"),
            ChainLength = (chain[0]!.GetValue<int>(), chain[1]!.GetValue<int>()), ChainStep = D("chain_step"),
            HotspotTop = D("hotspot_top"), HotspotSink = D("hotspot_sink"), ChainSinking = D("chain_sinking"),
            VolcanoHeight = D("volcano_height"), VolcanoRadius = D("volcano_radius"), CalderaShare = D("caldera_share"),
            CalderaDepth = D("caldera_depth"), ActiveShare = D("active_share"), FaultSlide = D("fault_slide"),
            FaultPush = D("fault_push"),
        };
        if (rules.LandShare is <= 0 or >= 1)
            throw new InvalidDataException("plates.json: land_share must be between 0 and 1");
        if (!rules.Worlds.ContainsKey(rules.DefaultWorld))
            throw new InvalidDataException("plates.json: default_world is not one of the worlds");
        return rules;
    }
}
