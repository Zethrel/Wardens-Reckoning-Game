// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using System.IO.Compression;
using System.Text.Json.Nodes;
using WardensReckoning.Maker;

namespace WardensReckoning.Tests;

/// <summary>Step 62's land, checked stage by stage against what the generator saved in one folder (made by
/// tests/fixtures/make_port_land.py): each stage gets the generator's inputs, and must give its outputs.</summary>
public sealed class LandCheck
{
    readonly string folder;
    public readonly JsonNode Meta;
    public readonly long Seed;
    public readonly double Cell;
    const double SeaLevel = 0.45;
    static string Content(string file) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "content", "world", file));
    public static readonly ClimateRules Climate_ = ClimateRules.Read(Content("climate.json"));
    public static readonly LakeRules Lakes = LakeRules.Read(Content("lakes.json"));
    public static readonly ErosionRules ErosionRules_ = ErosionRules.Read(Content("erosion.json"));
    public static readonly LandformRules LandformRules_ = LandformRules.Read(Content("landforms.json"));
    public static readonly CoastRules CoastRules_ = CoastRules.Read(Content("coasts.json"));
    public static readonly BiomeRules BiomeRules_ = BiomeRules.Read(Content("biomes.json"));
    public static readonly GeologyRules GeologyRules_ = GeologyRules.Read(Content("geology.json"));
    public static readonly RaceRules RaceRules_ = RaceRules.Read(Content("races.json"));
    public static readonly SettlementRules SettlementRules_ = SettlementRules.Read(Content("settlements.json"));
    public static readonly CultureRules CultureRules_ = CultureRules.Read(Content("cultures.json"));
    public static readonly RegionRules RegionRules_ = RegionRules.Read(Content("regions.json"));
    public static readonly FactionRules FactionRules_ = FactionRules.Read(Content("factions.json"));

    /// <summary>The factions and routes the last Run made.</summary>
    public Powers? Powers_;
    public Settled? LastSettled;
    public List<Route>? Routes_;

    /// <summary>The peoples the last Run made, and the land they live on (for tests of the names).</summary>
    public PeopleMap? Folk;
    public double[,]? LastHeights;
    public WaterMap? LastWater;
    public int[,]? LastBiomes;

    public LandCheck(string folder)
    {
        this.folder = folder;
        Meta = JsonNode.Parse(File.ReadAllText(Path.Combine(folder, "meta.json")))!;
        Seed = (long)Meta["seed"]!;
        Cell = (double)Meta["cell"]!;
    }

    public double[,] Load(string name)
    {
        using var file = File.OpenRead(Path.Combine(folder, name + ".f64.gz"));
        using var unzipped = new GZipStream(file, CompressionMode.Decompress);
        using var bytes = new MemoryStream();
        unzipped.CopyTo(bytes);
        var b = bytes.ToArray();
        int n = (int)Math.Sqrt(b.Length / 8);
        var grid = new double[n, n];
        for (int i = 0; i < n * n; i++)
            grid[i / n, i % n] = BitConverter.ToDouble(b, i * 8);
        return grid;
    }

    public List<string> Problems = new();

    void Same(string what, double[,] expected, double[,] actual, double tolerance)
    {
        double worst = 0;
        int differ = 0;
        for (int r = 0; r < expected.GetLength(0); r++)
            for (int c = 0; c < expected.GetLength(1); c++)
            {
                double d = Math.Abs(expected[r, c] - actual[r, c]) / Math.Max(1, Math.Abs(expected[r, c]));
                worst = Math.Max(worst, d);
                if (d > tolerance)
                {
                    if (differ < 3)
                        Problems.Add($"{what} ({c}, {r}): {actual[r, c]} not {expected[r, c]}");
                    differ++;
                }
            }
        Log.Add($"{what}: worst {worst:E3}, {differ} differ");
    }

    void Same<T>(string what, IEnumerable<T> expected, IEnumerable<T> actual)
    {
        var e = expected.ToList();
        var a = actual.ToList();
        bool ok = e.SequenceEqual(a);
        Log.Add($"{what}: {(ok ? "same" : "DIFFER")} ({a.Count} vs {e.Count})");
        if (!ok)
            Problems.Add($"{what}: [{string.Join(", ", a.Take(6))}] not [{string.Join(", ", e.Take(6))}]");
    }

    public List<string> Log = new();

    static double[,] ToDouble<T>(T[,] g, Func<T, double> f)
    {
        var d = new double[g.GetLength(0), g.GetLength(1)];
        for (int r = 0; r < g.GetLength(0); r++)
            for (int c = 0; c < g.GetLength(1); c++)
                d[r, c] = f(g[r, c]);
        return d;
    }

    static List<string> Cells(JsonNode? list) => list!.AsArray().Select(c => $"({(int)c![0]!}, {(int)c[1]!})").ToList();
    static List<string> Cells(bool[,]? grid)
    {
        var found = new List<(int, int)>();
        if (grid != null)
            for (int r = 0; r < grid.GetLength(0); r++)
                for (int c = 0; c < grid.GetLength(1); c++)
                    if (grid[r, c]) found.Add((c, r));
        return found.OrderBy(p => p).Select(p => $"({p.Item1}, {p.Item2})").ToList();
    }
    static List<string> Lakes_(JsonNode? lakes) => lakes!.AsArray().Select(l => string.Join(" ", Cells(l))).ToList();
    static List<string> Lakes_(List<List<(int X, int Y)>> lakes) => lakes.Select(l => string.Join(" ", l.Select(p => $"({p.X}, {p.Y})"))).ToList();
    static List<string> Features(JsonNode? f) => f!.AsArray().Select(x => $"{(int)x![0]!},{(int)x[1]!}:{(int)x[2]!}").ToList();
    static List<string> Features(IEnumerable<Feature> f) => f.Select(x => $"{x.X},{x.Y}:{x.Cells}").ToList();

    public List<Volcano> Volcanoes() =>
        Meta["volcanoes"]!.AsArray().Select(v => new Volcano((int)v![0]!, (int)v[1]!, (string)v[2]!, (string)v[3]!, (bool)v[4]!)).ToList();

    public List<Fjord> Fjords_() =>
        Meta["fjords"]!.AsArray().Select(f => new Fjord((int)f![0]!, (int)f[1]!,
            f[2]!.AsArray().Select(c => ((int)c![0]!, (int)c[1]!)).ToList())).ToList();

    /// <summary>Runs every stage; the problems found are in Problems, the measures in Log.</summary>
    public void Run()
    {
        // Dry lands.
        var h = Load("eroded");
        var badland = Landforms.ShapeDryLands(h, Load("rainguess"), SeaLevel, Cell, LandformRules_, Seed);
        Same("dried", Load("dried"), h, 1e-12);
        Same("badland", Load("badland"), badland, 1e-12);

        // Lake kinds.
        // The water is shaped before the shallow lakes silt up, and kept (silting leaves its surface and drainage right).
        h = Load("fjorded");
        var made = Water.ShapeWater(h, SeaLevel);
        Erosion.SiltLakes(h, made, ErosionRules_.SiltedDepth);
        Same("silted", Load("silted"), h, 0);
        var temperature = Load("temperature");
        var rainfall = Load("rainfall");
        var volcanoes = Volcanoes();
        double reach = Lakes.MineralReach / Cell;
        Water.AddFlow(made, rainfall, temperature, Lakes);
        Water.BalanceLakes(made, h, temperature, Lakes, volcanoes, reach);
        var balanced = Meta["balanced"]!;
        Same("balanced lakes", Lakes_(balanced["lakes"]), Lakes_(made.Lakes));
        Same("lake kinds", balanced["kinds"]!.AsArray().Select(k => (string)k!), made.Kinds!);
        Same("dried beds", Cells(balanced["dried"]), Cells(made.Dried));
        Same("salt flats", Cells(balanced["salt_flats"]), Cells(made.SaltFlats));
        Same("balanced flow", Load("balanced_flow"), made.Flow!, 1e-12);

        // Deltas.
        var (built, again) = Deltas.Add(h, made, temperature, rainfall, Cell, SeaLevel, CoastRules_, Lakes, volcanoes, reach, Seed);
        Same("deltaed", Load("deltaed"), h, 1e-12);
        Same("deltas", Meta["deltas"]!.AsArray().Select(d => $"{(int)d![0]!},{(int)d[1]!}:{(int)d[2]!} " +
                 string.Join("|", d[3]!.AsArray().Select(p => string.Join(" ", Cells(p))))),
             built.Select(d => $"{d.X},{d.Y}:{d.Cells} " + string.Join("|", d.Channels.Select(p => string.Join(" ", p.Select(c => $"({c.X}, {c.Y})"))))));
        var deltaWater = Meta["delta_water"]!;
        Same("delta lakes", Lakes_(deltaWater["lakes"]), Lakes_(again.Lakes));
        Same("delta lake kinds", deltaWater["kinds"]!.AsArray().Select(k => (string)k!), again.Kinds ?? new List<string>());
        Same("channels", Cells(deltaWater["channels"]), Cells(again.Channels));
        Same("delta flow", Load("delta_flow"), again.Flow!, 1e-12);

        // Biomes, landforms, coasts, geology: on the generator's land after the deltas.
        h = Load("deltaed");
        var biomes = Climate.BiomeMap(temperature, rainfall, again, h, SeaLevel, Climate_.PeakHeightMetres, Cell, BiomeRules_);
        Same("biomes", Load("biomes"), ToDouble(biomes, v => v), 0);
        var forms = Landforms.Find(h, again, rainfall, Load("badland"), Cell, SeaLevel, LandformRules_);
        Same("landforms", Load("landforms"), ToDouble(forms.Kind, v => v), 0);
        Same("mesas", Features(Meta["mesas"]), Features(forms.Mesas));
        Same("canyons", Features(Meta["canyons"]), Features(forms.Canyons));
        var shores = Coasts.Shape(h, again, temperature, volcanoes, Cell, SeaLevel, CoastRules_, Seed, Fjords_());
        Same("coasts", Load("coasts"), ToDouble(shores.Kind, v => v), 0);
        Same("bays", Features(Meta["bays"]), Features(shores.Bays));
        Same("capes", Features(Meta["capes"]), Features(shores.Capes));
        Same("harbours", Features(Meta["harbours"]), Features(shores.Harbours));
        Same("atolls", Features(Meta["atolls"]), Features(shores.Atolls));
        var faults = Load("faults");
        var faultGrid = new bool[faults.GetLength(0), faults.GetLength(1)];
        for (int r = 0; r < faults.GetLength(0); r++)
            for (int c = 0; c < faults.GetLength(1); c++)
                faultGrid[r, c] = faults[r, c] != 0;
        var rocks = Geology.Find(h, again, rainfall, biomes, BiomeRules_, Cell, faultGrid, volcanoes, shores, SeaLevel,
                                 Climate_.PeakHeightMetres, GeologyRules_, Seed, (double)Meta["area"]!);
        Same("mines", Meta["mines"]!.AsArray().Select(s => $"{(int)s![0]!},{(int)s[1]!} {(string)s[2]!}"), rocks.Mines.Select(s => $"{s.X},{s.Y} {s.Kind}"));
        Same("caves", Meta["caves"]!.AsArray().Select(s => $"{(int)s![0]!},{(int)s[1]!} {(string)s[2]!}"), rocks.Caves.Select(s => $"{s.X},{s.Y} {s.Kind}"));

        // Step 63: the races' homelands, and the settlements (on the map itself: these worlds are no finer than the
        // history's grid).
        double area = (double)Meta["area"]!;
        var homes = Races.FindHomelands(h, again, rainfall, biomes, BiomeRules_, Cell, faultGrid, volcanoes, shores, SeaLevel,
                                        Climate_.PeakHeightMetres, GeologyRules_, RaceRules_, Seed, area);
        Same("homelands", Meta["homelands"]!.AsArray().Select(s => $"{(int)s![0]!},{(int)s[1]!} {(string)s[2]!}"), homes.Select(s => $"{s.X},{s.Y} {s.Kind}"));
        var settled = Settlements.Build(h, again, temperature, biomes, BiomeRules_, SeaLevel, Climate_.PeakHeightMetres,
                                        SettlementRules_, Seed, area, Lakes.RiverFlow);
        Same("site scores", Load("scores"), settled.Scores, 0);
        Same("settlements", Meta["settlements"]!.AsArray().Select(t => string.Join(" ", t!.AsArray().Select(v => Json(v!.GetValue<double>())))),
             settled.Settlements.Select(t => $"{t.X} {t.Y} {Json(t.Score)} {t.Land} {Json(t.Food)} {t.Capacity} {t.Population}"));
        Same("owners", Load("owner"), ToDouble(settled.Owner, v => v), 0);

        // Step 63b: the peoples, from the generator's first factions (drawn with its own dice), and the regions.
        var starters = Meta["starters"]!.AsArray()
            .Select(s => new Starter((string)s![0]!, (int)s[1]!, (int)s[2]!, (int)s[3]!)).ToList();
        var folk = Peoples.Build(h, again, settled, SeaLevel, CultureRules_.Cultures, Lakes.RiverFlow, Lakes.MinLakeSize, Seed, starters);
        (Folk, LastHeights, LastWater, LastBiomes) = (folk, h, again, biomes);
        Same("homes", Meta["homes"]!.AsArray().Select(v => (int)v!), folk.Homes);
        Same("people of", Meta["people_of"]!.AsArray().Select(v => (int)v!), folk.PeopleOf);
        Same("culture of", Load("culture_of"), ToDouble(folk.CultureOf, v => v), 0);
        Same("settlement factions", Meta["settlement_factions"]!.AsArray().Select(v => v == null ? -1 : (int)v),
             settled.Settlements.Select(t => t.Culture ?? -1));
        // A river's size is its flow, which NumPy's own e^x (runoff) can leave a last digit apart: compared to 12 digits.
        Same("places", Meta["places"]!.AsArray().Select(p => $"{(string)p![0]!} {(int)p[1]!},{(int)p[2]!} {(int)p[3]!} {Near(p[4]!.GetValue<double>())}"),
             folk.Places.Select(p => $"{p.Kind} {p.X},{p.Y} {p.Culture} {Near(p.Size)}"));

        // Step 63c: the deposits (their sizes are the generator's dice), each people's extra settlements, the factions
        // and the route network; then the regions, found on the land as the peoples hold it after the extras.
        var sizes = Meta["deposit_sizes"]!.AsArray().Select(d => d![2]!.GetValue<double>()).ToList();
        var deposits = Factions.PlaceDeposits(h, again, SeaLevel, FactionRules_, Seed, sizes);
        Same("deposit places", Meta["deposit_sizes"]!.AsArray().Select(d => $"{(int)d![0]!},{(int)d[1]!}"), deposits.Select(d => $"{d.X},{d.Y}"));
        var likes = new Tastes(CultureRules_.Cultures, SettlementRules_, FactionRules_, biomes, BiomeRules_, h, again, SeaLevel, settled);
        var extras = likes.FoundExtras(folk, deposits, Seed);
        likes.Recount(Seed, folk);
        Same("extras", Meta["extras"]!.AsArray().Select(v => (int)v!), extras);
        Same("settlements after", Meta["settlements_after"]!.AsArray().Select(t => string.Join(" ",
                 t!.AsArray().Select(v => v == null ? "-" : Json(v.GetValue<double>())))),
             settled.Settlements.Select(t => $"{t.X} {t.Y} {Json(t.Score)} {t.Land} {Json(t.Food)} {t.Capacity} {t.Population} {(t.Culture is int c ? c.ToString() : "-")}"));
        Same("owners after", Load("owner_after"), ToDouble(settled.Owner, v => v), 0);
        Same("culture of after", Load("culture_of_after"), ToDouble(folk.CultureOf, v => v), 0);
        var powers = Factions.Build(h, again, settled, folk, SeaLevel, FactionRules_, RaceRules_, deposits);
        (Powers_, LastSettled) = (powers, settled);
        string Numbers(JsonNode? o) => string.Join(" ", o!.AsObject().OrderBy(p => p.Key, StringComparer.Ordinal)
                                                          .Select(p => p.Key + "=" + Json(p.Value!.GetValue<double>())));
        string Mine<TK>(IEnumerable<KeyValuePair<TK, double>> d) => string.Join(" ", d.Select(p => (p.Key!.ToString()!, p.Value))
                                                          .OrderBy(p => p.Item1, StringComparer.Ordinal).Select(p => p.Item1 + "=" + Json(p.Value)));
        Same("factions", Meta["factions"]!.AsArray().Select(f => string.Join(" | ", (string)f!["name"]!, (string)f["path"]!,
                 Numbers(f["traits"]), Numbers(f["shares"]), (string?)f["capital"]?.ToJsonString() ?? "-", (int)f["land"]!, (int)f["population"]!,
                 Json(f["supply"]!.GetValue<double>()), Json(f["need"]!.GetValue<double>()), Numbers(f["border"]), Numbers(f["opinions"]),
                 (int)f["people"]!, (string)f["key"]!)),
             powers.Factions.Select(f => string.Join(" | ", f.Name, f.Path, Mine(f.Traits), Mine(f.LandShares), f.Capital, f.Land, f.Population,
                 Json(f.MetalSupply), Json(f.MetalNeed), Mine(f.Border.Select(b => new KeyValuePair<int, double>(b.Key, b.Value))),
                 Mine(f.Opinions), f.People, f.SettingsName)));
        Same("deposits", Meta["deposits"]!.AsArray().Select(d => $"{(int)d![0]!},{(int)d[1]!} {Json(d[2]!.GetValue<double>())} {(d[3] == null ? -1 : (int)d[3]!)}"),
             powers.Deposits.Select(d => $"{d.X},{d.Y} {Json(d.Metal)} {d.Owner}"));
        Same("waiting", Meta["waiting"]!.AsArray().Select(w => $"{(string)w![0]!} {(int)w[1]!}"), powers.Waiting.Select(w => $"{w.Key} {w.People}"));
        var (_, travel) = Routes.TravelCosts(again, settled, Lakes.RiverFlow);
        var routes = Routes.Build(settled.Settlements, travel);
        Routes_ = routes;
        Same("routes", Meta["routes"]!.AsArray().Select(r => $"{(int)r![0]!}-{(int)r[1]!} {Json(r[2]!.GetValue<double>())} " +
                 string.Join(" ", Cells(r[3]))),
             routes.Select(r => $"{r.A}-{r.B} {Json(r.Cost)} " + string.Join(" ", r.Cells.Select(c => $"({c.X}, {c.Y})"))));

        var found = Regions.Find(h, again, biomes, BiomeRules_, folk.PeopleGrid(), SeaLevel, Climate_.PeakHeightMetres, RegionRules_);
        Same("regions", Meta["regions"]!.AsArray().Select(r => $"{(string)r![0]!} {(int)r[1]!} {(int)r[2]!},{(int)r[3]!} {(r[4] == null ? -1 : (int)r[4]!)} {(bool)r[5]!}"),
             found.Select(r => $"{r.Kind} {r.Cells} {r.X},{r.Y} {r.People} {r.Nearest}"));
    }

    /// <summary>A number to 12 significant digits.</summary>
    static string Near(double v) => v.ToString("G12", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>A number written in full, to compare with the generator's.</summary>
    static string Json(double v) => v.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
}
