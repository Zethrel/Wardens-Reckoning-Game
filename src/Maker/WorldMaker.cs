// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
namespace WardensReckoning.Maker;

/// <summary>Every rule the world maker reads, from the files in content/world.</summary>
public sealed record WorldRules(PlateRules Plates, ClimateRules Climate, LakeRules Lakes, ErosionRules Erosion, FjordRules Fjords,
                                LandformRules Landforms, CoastRules Coasts, BiomeRules Biomes, GeologyRules Geology,
                                RaceRules Races, SettlementRules Settlements, HistoryRules History, CultureRules Cultures,
                                RegionRules Regions, FactionRules Factions, string Folder)
{
    /// <summary>The rules in `folder` (content/world).</summary>
    public static WorldRules Read(string folder)
    {
        string Text(string file) => File.ReadAllText(Path.Combine(folder, file));
        return new WorldRules(PlateRules.Read(Text("plates.json")), ClimateRules.Read(Text("climate.json")),
                              LakeRules.Read(Text("lakes.json")), ErosionRules.Read(Text("erosion.json")),
                              FjordRules.Read(Text("fjords.json")), LandformRules.Read(Text("landforms.json")),
                              CoastRules.Read(Text("coasts.json")), BiomeRules.Read(Text("biomes.json")),
                              GeologyRules.Read(Text("geology.json")), RaceRules.Read(Text("races.json")),
                              SettlementRules.Read(Text("settlements.json")), HistoryRules.Read(Text("history.json")),
                              CultureRules.Read(Text("cultures.json")), RegionRules.Read(Text("regions.json")),
                              FactionRules.Read(Text("factions.json")), folder);
    }
}

/// <summary>What the game's dice would make, given instead: the tests give the generator's (the land's shape from its
/// plates, the first factions, the deposits' sizes), to compare the rest with it.</summary>
public sealed record Given(IReadOnlyList<Starter>? Starters = null, IReadOnlyList<double>? DepositSizes = null, Shape? Shape = null);

/// <summary>A world as the maker made it, before its history: the map (every cell) and the history's world (region by
/// region; the map itself when it is no finer).</summary>
public sealed class MadeWorld
{
    public required long Seed { get; init; }
    public required string WorldSize { get; init; }
    public required int Size { get; init; }
    public required double SeaLevel { get; init; }
    public required WorldRules Rules { get; init; }
    public required Shape Shape { get; init; }
    public required double[,] Heights { get; init; }
    public required WaterMap Water { get; init; }
    public required double[,] Temperature { get; init; }
    public required double[,] Rainfall { get; init; }
    public required int[,] Biomes { get; init; }
    public required List<Fjord> Fjords { get; init; }
    public required List<Delta> Deltas { get; init; }
    public required LandformMap Landforms { get; init; }
    public required CoastMap Coasts { get; init; }
    public required GeologyMap Geology { get; init; }
    public required List<Homeland> Homelands { get; init; }
    public required HistoryLand Land { get; init; }
    public required Settled Settled { get; init; }
    public required Dictionary<string, bool[,]> NearPlaces { get; init; }
    public required PeopleMap Folk { get; init; }
    public required Powers Powers { get; init; }
    public required List<int> Extras { get; init; }
    public required int[,] TravelKind { get; init; }
    public required double[,] TravelCost { get; init; }
    public required List<Route> Routes { get; init; }
    /// <summary>Every people's own site score the start worked out, by people and path.</summary>
    public required IReadOnlyDictionary<(int People, string? Path), double[,]> TasteScores { get; init; }
    /// <summary>How wide the world is in world units, and its area.</summary>
    public double Across => Rules.Plates.Worlds[WorldSize].Across;
}

/// <summary>
/// The world maker: every stage of the generator's worldgen.py, in its order, from the plates to the routes (game
/// steps 60 to 63). The history (step 64) starts from what this makes.
/// </summary>
public static class WorldMaker
{
    public const double SeaLevel = 0.45;

    /// <summary>Makes the world of `seed`, `size` cells across, of the world size `world` ("small", "medium", "large").</summary>
    public static MadeWorld Make(long seed, int size, string world, WorldRules rules, Given? given = null)
    {
        var shape = given?.Shape ?? Plates.ShapeWorld(size, size, seed, world, rules.Plates, seaLevel: SeaLevel);
        var h = shape.Heights;
        double cell = shape.Cell, across = rules.Plates.Worlds[world].Across, area = across * across;
        // Rivers wear the land down; dry land is terraced and gullied; the fjords follow the valleys.
        var (_, rainGuess) = Erosion.Erode(h, SeaLevel, cell, rules.Climate, rules.Lakes, rules.Erosion, seed);
        var badland = Landforms.ShapeDryLands(h, rainGuess, SeaLevel, cell, rules.Landforms, seed);
        var fjords = Fjords.Carve(h, SeaLevel, cell, rules.Climate, rules.Fjords, seed);
        var water = Water.ShapeWater(h, SeaLevel);
        Erosion.SiltLakes(h, water, rules.Erosion.SiltedDepth);
        var temperature = Climate.Temperature(h, SeaLevel, rules.Climate);
        var rainfall = Climate.Rainfall(h, water, SeaLevel, rules.Climate, seed);
        Water.AddFlow(water, rainfall, temperature, rules.Lakes);
        double mineralReach = rules.Lakes.MineralReach / cell;
        Water.BalanceLakes(water, h, temperature, rules.Lakes, shape.Volcanoes, mineralReach);
        // Deltas build new land at the mouths of big rivers; the coast has moved, so the water is worked out again.
        var (deltas, made) = Maker.Deltas.Add(h, water, temperature, rainfall, cell, SeaLevel, rules.Coasts, rules.Lakes,
                                              shape.Volcanoes, mineralReach, seed);
        var biomes = Climate.BiomeMap(temperature, rainfall, made, h, SeaLevel, rules.Climate.PeakHeightMetres, cell, rules.Biomes);
        var forms = Maker.Landforms.Find(h, made, rainfall, badland, cell, SeaLevel, rules.Landforms);
        var shores = Maker.Coasts.Shape(h, made, temperature, shape.Volcanoes, cell, SeaLevel, rules.Coasts, seed, fjords);
        double peak = rules.Climate.PeakHeightMetres;
        var rocks = Geology.Find(h, made, rainfall, biomes, rules.Biomes, cell, shape.Faults, shape.Volcanoes, shores, SeaLevel, peak,
                                 rules.Geology, seed, area);
        var homelands = Races.FindHomelands(h, made, rainfall, biomes, rules.Biomes, cell, shape.Faults, shape.Volcanoes, shores,
                                            SeaLevel, peak, rules.Geology, rules.Races, seed, area);
        var where = Geology.Places(h, made, rainfall, biomes, rules.Biomes, cell, shape.Faults, shape.Volcanoes, shores, SeaLevel,
                                   peak, rules.Geology);

        // The history's world: region by region, or the map itself if it is no finer.
        int f = HistoryWorld.Factor(size, across, rules.History.HistoryGrid);
        var land = f > 1
            ? HistoryWorld.Shrink(f, h, cell, shape.Faults, shape.Volcanoes, homelands, where, SeaLevel, rules.Climate, rules.Lakes,
                                  rules.Erosion, rules.Biomes, seed)
            : new HistoryLand(1, h, made, temperature, rainfall, biomes, cell, shape.Volcanoes, shape.Faults, homelands, where,
                              mineralReach);

        var settled = Settlements.Build(land.Heights, land.Water, land.Temperature, land.Biomes, rules.Biomes, SeaLevel, peak,
                                        rules.Settlements, seed, area, rules.Lakes.RiverFlow);
        int rows = land.Heights.GetLength(0), columns = land.Heights.GetLength(1);
        var near = HistoryWorld.NearPlaces(land.Places, Math.Max(1, Settlements.DistanceCells(rules.Settlements.MinDistance, columns, rows) / 2));
        var starters = given?.Starters?.ToList()
                       ?? Factions.ChooseFirst(land.Homelands, settled.Settlements.Count, rules.Cultures.Cultures, rules.Factions, rules.Races, seed);
        var folk = Peoples.Build(land.Heights, land.Water, settled, SeaLevel, rules.Cultures.Cultures, rules.Lakes.RiverFlow,
                                 rules.Lakes.MinLakeSize, seed, starters);
        // Each people its own land: extra settlements on its favourite sites, and its own food.
        var deposits = Factions.PlaceDeposits(land.Heights, land.Water, SeaLevel, rules.Factions, seed, given?.DepositSizes);
        var likes = new Tastes(rules.Cultures.Cultures, rules.Settlements, rules.Factions, land.Biomes, rules.Biomes, land.Heights,
                               land.Water, SeaLevel, settled);
        var extras = likes.FoundExtras(folk, deposits, seed);
        likes.Recount(seed, folk);
        var powers = Factions.Build(land.Heights, land.Water, settled, folk, SeaLevel, rules.Factions, rules.Races, deposits);
        var (kind, cost) = Routes.TravelCosts(land.Water, settled, rules.Lakes.RiverFlow);
        var routes = Routes.Build(settled.Settlements, cost);
        return new MadeWorld
        {
            Seed = seed, WorldSize = world, Size = size, SeaLevel = SeaLevel, Rules = rules, Shape = shape, Heights = h, Water = made,
            Temperature = temperature, Rainfall = rainfall, Biomes = biomes, Fjords = fjords, Deltas = deltas, Landforms = forms,
            Coasts = shores, Geology = rocks, Homelands = homelands, Land = land, Settled = settled, NearPlaces = near, Folk = folk,
            Powers = powers, Extras = extras, TravelKind = kind, TravelCost = cost, Routes = routes,
            TasteScores = likes.Scores,
        };
    }
}
