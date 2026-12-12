// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using WardensReckoning.World;

namespace WardensReckoning.Maker;

/// <summary>
/// The made world as the generator's export writes it (game step 64a, library Review 65 K4): world.json and the grids
/// as grey PNG pictures, so the game reads a made world exactly as it reads an exported one (ExportedWorld, and Sim's
/// Game from its "continue"). The world is written at year 0, before the history's start: the rulers, beliefs and the
/// rest the history sets up before its first year are Sim's HistoryStart.Begin. Every key is described in the
/// generator's docs/export-format.md. Decimals are rounded to 6 places as the export rounds them, except the grids of
/// decimals in "continue" (written exactly, as base64 of their 8-byte numbers).
/// </summary>
public static class WorldFile
{
    public const string Format = "the-north-world";
    public const int Version = 2;
    public const int ContinueVersion = 1;
    /// <summary>How many names of each kind the world keeps for each people, for what the history names.</summary>
    public const int GameNames = 100;
    /// <summary>The settings modules the history reads, and the world file each is in.</summary>
    public static readonly (string Module, string File)[] Modules =
    {
        ("attunement", "attunement.json"), ("chokepoints", "chokepoints.json"), ("chronicle", "chronicle.json"),
        ("death", "death.json"), ("factions", "factions.json"), ("happenings", "happenings.json"), ("history", "history.json"),
        ("leaders", "leaders.json"), ("learning", "learning.json"), ("migration", "migration.json"),
        ("settlement", "settlements.json"), ("splits", "splits.json"), ("threats", "threats.json"), ("trade", "trade.json"),
        ("war", "war.json"),
    };

    /// <summary>The grids: name, bits a pixel, and what a number means (as the export's "grids").</summary>
    public static readonly (string Name, int Bits, string Meaning)[] Grids =
    {
        ("height", 16, "value / 65535 is the height, from 0 to 1 (the sea is below sea_level)"),
        ("water", 8, "0 land, 1 sea, 2 lake, 3 river"),
        ("biomes", 8, "0 none (the sea), else 1 + the biome's place in the list \"biomes\""),
        ("factions", 16, "0 no one, else 1 + the index of the faction holding the land, in \"factions\""),
        ("farms", 16, "0 none, else 1 + the index of the settlement farming the cell, in \"settlements\""),
        ("lakes", 8, "0 none, 1 fresh lake, 2 salt lake, 3 mineral lake, 4 salt flat (dry)"),
        ("coasts", 8, "0 none, 1 beach, 2 cliff, 3 tidal flat, 4 reef"),
        ("landforms", 8, "0 none, 1 canyon, 2 gorge, 3 inland cliff, 4 mesa, 5 badlands"),
    };

    /// <summary>Writes the world into `folder` (made if missing): world.json and the grids.</summary>
    public static void Write(MadeWorld made, long historySeed, string folder)
    {
        Directory.CreateDirectory(folder);
        var data = Data(made, historySeed);
        File.WriteAllText(Path.Combine(folder, "world.json"), data.ToJsonString());
        foreach (var (name, values) in GridValues(made))
        {
            var (_, bits, _) = Grids.First(g => g.Name == name);
            World.Grid.Write(Path.Combine(folder, name + ".png"), values, made.Size, made.Size, bits);
        }
    }

    // --- Numbers as the export writes them ------------------------------------

    /// <summary>`value` rounded to 6 places as Python's round(value, 6) does: from the number's exact value, a half to
    /// the even.</summary>
    public static double Round6(double value)
    {
        if (!double.IsFinite(value) || value == 0)
            return value;
        long bits = BitConverter.DoubleToInt64Bits(value);
        bool negative = bits < 0;
        int exponent = (int)((bits >> 52) & 0x7FF);
        long mantissa = bits & 0xFFFFFFFFFFFFFL;
        if (exponent == 0)
            exponent++;
        else
            mantissa |= 1L << 52;
        exponent -= 1075;                                   // value = mantissa × 2^exponent
        if (exponent >= 0)
            return value;                                   // a whole number: nothing after the point
        // The exact value is mantissa × 5^(-exponent) / 10^(-exponent); in millionths: that / 10^(-exponent - 6).
        var numerator = new BigInteger(mantissa) * BigInteger.Pow(5, -exponent);
        int shift = -exponent - 6;
        BigInteger millionths;
        if (shift <= 0)
            millionths = numerator * BigInteger.Pow(10, -shift);
        else
        {
            var divisor = BigInteger.Pow(10, shift);
            millionths = BigInteger.DivRem(numerator, divisor, out var left);
            int half = (left * 2).CompareTo(divisor);
            if (half > 0 || (half == 0 && !millionths.IsEven))
                millionths += 1;
        }
        double rounded = double.Parse(millionths.ToString() + "e-6", System.Globalization.CultureInfo.InvariantCulture);
        return negative ? -rounded : rounded;
    }

    static JsonNode N(double value) => JsonValue.Create(Round6(value))!;
    static JsonNode? N(int? value) => value == null ? null : JsonValue.Create(value.Value);
    static JsonNode? N(string? value) => value == null ? null : JsonValue.Create(value);
    static JsonArray Cell(int x, int y) => new() { x, y };
    static JsonArray Colour((int R, int G, int B) c) => new() { c.R, c.G, c.B };

    static JsonObject Numbers<TK>(IEnumerable<KeyValuePair<TK, double>> values) where TK : notnull
    {
        var o = new JsonObject();
        foreach (var (key, value) in values)
            o[key.ToString()!] = N(value);
        return o;
    }

    /// <summary>A grid of decimals exactly: base64 of its 8-byte little-endian numbers, row after row.</summary>
    public static string Exact(double[,] grid)
    {
        var bytes = new byte[grid.Length * 8];
        int i = 0;
        foreach (double v in grid)
            BitConverter.TryWriteBytes(bytes.AsSpan(8 * i++), v);
        return Convert.ToBase64String(bytes);
    }

    /// <summary>A grid of holders as runs row after row: [holder, count, holder, count, ...], -1 for no one.</summary>
    public static JsonArray Runs(int[,] grid)
    {
        var packed = new List<int>();
        foreach (int value in grid)
        {
            if (packed.Count > 0 && packed[^2] == value)
                packed[^1]++;
            else
            {
                packed.Add(value);
                packed.Add(1);
            }
        }
        return new JsonArray(packed.Select(v => (JsonNode?)v).ToArray());
    }

    static int[,] Map<T>(T[,] grid, Func<T, int> f)
    {
        var result = new int[grid.GetLength(0), grid.GetLength(1)];
        Coasts.Each(grid.GetLength(0), grid.GetLength(1), (r, c) => result[r, c] = f(grid[r, c]));
        return result;
    }

    // --- The grids ------------------------------------------------------------

    /// <summary>Every grid's numbers, row after row, on the map's cells.</summary>
    public static Dictionary<string, int[]> GridValues(MadeWorld made)
    {
        int size = made.Size;
        var water = made.Water;
        var lakes = water.LakeCells();
        var lakeKind = new int[size, size];
        for (int n = 0; n < water.Lakes.Count; n++)
        {
            int kind = water.KindOf(n) switch { "salt" => 2, "mineral" => 3, _ => 1 };
            foreach (var (x, y) in water.Lakes[n])
                lakeKind[y, x] = kind;
        }
        var (holders, farms) = MapHolders(made);
        int[] Flat(Func<int, int, int> f)
        {
            var values = new int[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    values[y * size + x] = f(x, y);
            return values;
        }
        return new Dictionary<string, int[]>
        {
            ["height"] = Flat((x, y) => (int)Math.Round(Math.Clamp(made.Heights[y, x], 0.0, 1.0) * 65535, MidpointRounding.ToEven)),
            ["water"] = Flat((x, y) => water.Ocean[y, x] ? 1 : lakes[y, x] ? 2 : water.Flow![y, x] >= made.Rules.Lakes.RiverFlow ? 3 : 0),
            ["biomes"] = Flat((x, y) => made.Biomes[y, x] < 0 ? 0 : made.Biomes[y, x] + 1),
            ["factions"] = Flat((x, y) => holders[y, x] + 1),
            ["farms"] = Flat((x, y) => farms[y, x] + 1),
            ["lakes"] = Flat((x, y) => lakeKind[y, x] != 0 ? lakeKind[y, x] : (water.SaltFlats?[y, x] ?? false) ? 4 : 0),
            ["coasts"] = Flat((x, y) => made.Coasts.Kind[y, x]),
            ["landforms"] = Flat((x, y) => made.Landforms.Kind[y, x]),
        };
    }

    /// <summary>Who holds each map cell, and which settlement farms it (-1: none). On a map no finer than the history's
    /// grid these are the history's own; on a finer one, for now, each region's (step 64b puts them on the map with
    /// bent borders, as the generator's coarse.FineView does).</summary>
    static (int[,] Holders, int[,] Farms) MapHolders(MadeWorld made)
    {
        int f = made.Land.Factor, size = made.Size;
        var holders = new int[size, size];
        var farms = new int[size, size];
        int rows = made.Folk.CultureOf.GetLength(0), columns = made.Folk.CultureOf.GetLength(1);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int ry = Math.Min(y / f, rows - 1), rx = Math.Min(x / f, columns - 1);
                holders[y, x] = made.Folk.CultureOf[ry, rx];
                farms[y, x] = made.Settled.Owner[ry, rx];
            }
        return (holders, farms);
    }

    // --- world.json -------------------------------------------------------------

    /// <summary>world.json at year 0, before the history's start.</summary>
    public static JsonObject Data(MadeWorld made, long historySeed)
    {
        var rules = made.Rules;
        var folk = made.Folk;
        var powers = made.Powers;
        var places = made.Settled.Settlements;
        var biomeNames = rules.Biomes.Biomes.Select(b => b.Name).ToList();
        var data = new JsonObject
        {
            ["format"] = Format,
            ["version"] = Version,
            ["seed"] = made.Seed,
            ["history_seed"] = historySeed,
            ["world"] = made.WorldSize,
            ["size"] = made.Size,
            ["years"] = 0,
            ["sea_level"] = made.SeaLevel,
            ["peak_metres"] = rules.Climate.PeakHeightMetres,
            ["grids"] = new JsonObject(Grids.Select(g => KeyValuePair.Create(g.Name,
                (JsonNode?)new JsonObject { ["file"] = g.Name + ".png", ["bits"] = g.Bits, ["meaning"] = g.Meaning }))),
            ["biomes"] = new JsonArray(biomeNames.Select(n => (JsonNode?)n).ToArray()),
            ["peoples"] = new JsonArray(rules.Cultures.Cultures.Select((c, i) => (JsonNode?)new JsonObject
            {
                ["index"] = i, ["name"] = c.Name, ["colour"] = Colour(c.Colour), ["homeland"] = c.Homeland, ["home"] = N(HomeOf(folk, i)),
            }).ToArray()),
            ["factions"] = new JsonArray(powers.Factions.Select(f => (JsonNode?)FactionData(f)).ToArray()),
            ["settlements"] = new JsonArray(places.Select((p, i) => (JsonNode?)new JsonObject
            {
                ["x"] = p.X, ["y"] = p.Y, ["score"] = N(p.Score), ["land"] = p.Land, ["food"] = N(p.Food), ["capacity"] = p.Capacity,
                ["population"] = p.Population, ["ruined"] = p.Ruined, ["peak"] = p.Population, ["name"] = p.Name,
                ["culture"] = N(p.Culture), ["origin"] = N(p.Culture), ["conquered_in"] = null, ["founded_from"] = null, ["index"] = i,
            }).ToArray()),
            ["routes"] = new JsonArray(made.Routes.Select(r => (JsonNode?)new JsonObject
            {
                ["a"] = r.A, ["b"] = r.B, ["cost"] = N(r.Cost),
                ["cells"] = new JsonArray(r.Cells.Select(c => (JsonNode?)Cell(c.X, c.Y)).ToArray()),
            }).ToArray()),
            ["mines"] = new JsonArray(powers.Deposits.Select(d => (JsonNode?)new JsonObject
            {
                ["x"] = d.X, ["y"] = d.Y, ["metal"] = N(d.Metal), ["owner"] = N(d.Owner < 0 ? null : d.Owner), ["name"] = d.Name,
                ["first"] = N(d.First),
            }).ToArray()),
            ["volcanoes"] = new JsonArray(made.Shape.Volcanoes.Select(v => (JsonNode?)new JsonObject
            {
                ["x"] = v.X, ["y"] = v.Y, ["kind"] = v.Kind, ["origin"] = v.Origin, ["active"] = v.Active,
            }).ToArray()),
            ["coasts"] = new JsonObject
            {
                ["bays"] = Features(made.Coasts.Bays), ["capes"] = Features(made.Coasts.Capes),
                ["harbours"] = Features(made.Coasts.Harbours), ["atolls"] = Features(made.Coasts.Atolls),
                ["fjords"] = new JsonArray(made.Fjords.Select(f => (JsonNode?)new JsonObject { ["x"] = f.X, ["y"] = f.Y, ["cells"] = f.Cells.Count }).ToArray()),
                ["deltas"] = new JsonArray(made.Deltas.Select(d => (JsonNode?)new JsonObject
                {
                    ["x"] = d.X, ["y"] = d.Y, ["cells"] = d.Cells,
                    ["channels"] = new JsonArray(d.Channels.Select(p => (JsonNode?)new JsonArray(p.Select(c => (JsonNode?)Cell(c.X, c.Y)).ToArray())).ToArray()),
                }).ToArray()),
            },
            ["landforms"] = new JsonObject { ["mesas"] = Features(made.Landforms.Mesas), ["canyons"] = Features(made.Landforms.Canyons) },
            ["places"] = new JsonArray(folk.Places.Select(p => (JsonNode?)Place(p)).ToArray()),
            ["wars"] = new JsonArray(),
            ["alliances"] = new JsonArray(),
            ["rituals"] = new JsonArray(),
            ["threats"] = new JsonArray(),
            ["paths"] = rules.Factions.Paths.DeepClone(),
            ["attunement"] = Attuning(rules) ? new JsonObject { ["patch"] = PatchSize(made), ["marks"] = new JsonArray(), ["rifts"] = new JsonArray() } : null,
            ["events"] = new JsonArray(),
            ["population"] = new JsonArray(powers.Factions.Select(f => (JsonNode?)new JsonArray(f.Population)).ToArray()),
            ["history"] = Record(made),
            ["geology"] = new JsonObject
            {
                ["mines"] = Sites(made.Geology.Mines), ["caves"] = Sites(made.Geology.Caves),
            },
            ["races"] = new JsonObject
            {
                ["races"] = RaceTable(rules),
                ["homelands"] = new JsonArray(made.Homelands.Select(h => (JsonNode?)new JsonObject { ["x"] = h.X, ["y"] = h.Y, ["kind"] = h.Kind }).ToArray()),
            },
            ["faction_races"] = new JsonArray(powers.Factions.Select(f => (JsonNode?)RaceKey(f, rules)).ToArray()),
            ["labels"] = new JsonArray(),
            ["history_factor"] = made.Land.Factor,
            ["metres_per_cell"] = 1_000_000 * made.Across / made.Size,
            ["founding_sites"] = new JsonArray(),
            ["pictures"] = Pictures(rules),
        };
        if (Learning(rules))
            data["learned_paths"] = new JsonArray(powers.Factions.Select(f => (JsonNode?)new JsonObject
            {
                ["faction"] = f.Index, ["learned"] = new JsonArray(), ["hybrids"] = new JsonArray(),
            }).ToArray());
        data["continue"] = Continuation(made);
        return data;
    }

    /// <summary>The settlement a people's first faction started at, or null.</summary>
    static int? HomeOf(PeopleMap folk, int people)
    {
        for (int faction = 0; faction < folk.PeopleOf.Count; faction++)
            if (folk.PeopleOf[faction] == people && folk.Homes[faction] >= 0)
                return folk.Homes[faction];
        return null;
    }

    static JsonArray Features(IEnumerable<Feature> found) =>
        new(found.Select(f => (JsonNode?)new JsonObject { ["x"] = f.X, ["y"] = f.Y, ["cells"] = f.Cells }).ToArray());

    static JsonArray Sites(IEnumerable<Site> found) =>
        new(found.Select(s => (JsonNode?)new JsonObject { ["x"] = s.X, ["y"] = s.Y, ["kind"] = s.Kind }).ToArray());

    static JsonObject Place(NamedPlace p) => new()
    {
        ["kind"] = p.Kind, ["name"] = p.Name, ["x"] = p.X, ["y"] = p.Y, ["culture"] = p.Culture, ["size"] = N(p.Size),
        ["since"] = p.Since, ["gone"] = N(p.Gone), ["note"] = p.Note,
    };

    /// <summary>A faction as the export lists it, before the history's start: no ruler, government, belief or
    /// prejudices yet (HistoryStart.Begin gives them).</summary>
    static JsonObject FactionData(Faction f) => new()
    {
        ["index"] = f.Index, ["name"] = f.Name, ["colour"] = Colour(f.Colour), ["path"] = f.Path, ["traits"] = Numbers(f.Traits),
        ["capital"] = N(f.Capital < 0 ? null : f.Capital), ["land"] = f.Land, ["population"] = f.Population,
        ["land_shares"] = Numbers(f.LandShares), ["metal_supply"] = N(f.MetalSupply), ["metal_need"] = N(f.MetalNeed),
        ["border"] = new JsonObject(f.Border.Select(b => KeyValuePair.Create(b.Key.ToString(), (JsonNode?)b.Value))),
        ["opinions"] = Numbers(f.Opinions), ["values"] = new JsonObject(), ["ruler"] = null, ["government"] = "",
        ["grievance"] = 0.0, ["rulers"] = 0, ["revolutions"] = 0, ["path_changes"] = 0, ["belief"] = f.Belief, ["people"] = f.People,
        ["parent"] = null, ["founded"] = 0, ["split_pending"] = false, ["hold"] = 1.0, ["prejudice"] = new JsonObject(),
        ["settings_name"] = f.SettingsName, ["nature"] = new JsonObject(), ["cult"] = null, ["lineage"] = f.Lineage,
        ["learned"] = new JsonArray(), ["hindered"] = new JsonObject(),
    };

    /// <summary>A faction's race key: its lineage's race in the factions' rules, else its people's name.</summary>
    public static string? RaceKey(Faction f, WorldRules rules)
    {
        var race = f.Lineage == null ? null : rules.Factions.Find(f.Lineage)?.Race;
        if (!string.IsNullOrEmpty(race))
            return race;
        return f.People >= 0 && f.People < rules.Cultures.Cultures.Count ? rules.Cultures.Cultures[f.People].Name : null;
    }

    static JsonObject RaceTable(WorldRules rules)
    {
        var table = JsonNode.Parse(File.ReadAllText(Path.Combine(rules.Folder, "races.json")))!["races"]!.AsArray();
        var o = new JsonObject();
        foreach (var node in table)
        {
            var race = node!.DeepClone().AsObject();
            string name = (string)race["name"]!;
            race.Remove("name");
            o[name] = race;
        }
        return o;
    }

    static JsonObject Pictures(WorldRules rules)
    {
        var settlement = Module(rules, "settlement");
        return new JsonObject
        {
            ["terrain"] = "terrain.png", ["sprites"] = "sprites",
            ["settlement_sizes"] = new JsonArray(settlement["SETTLEMENT_SIZES"]!.AsArray()
                .Select(s => (JsonNode?)new JsonArray(s![0]!.DeepClone(), s[1]!.DeepClone())).ToArray()),
            ["ruin_dim"] = settlement["RUIN_DIM"]!.DeepClone(),
        };
    }

    /// <summary>A settings module as the history reads it: its world file's values, by their names in capitals.</summary>
    public static JsonObject Module(WorldRules rules, string module)
    {
        string file = Modules.First(m => m.Module == module).File;
        var o = new JsonObject();
        foreach (var (key, value) in JsonNode.Parse(File.ReadAllText(Path.Combine(rules.Folder, file)))!.AsObject())
            if (key != "about")
                o[key.ToUpperInvariant()] = value?.DeepClone();
        return o;
    }

    static bool Attuning(WorldRules rules) => File.Exists(Path.Combine(rules.Folder, "attunement.json"));
    static bool Learning(WorldRules rules) => (bool?)Module(rules, "learning")["PATHS_AS_SKILLS"] ?? false;

    /// <summary>How many cells of the history's grid an attunement patch is wide.</summary>
    static int PatchSize(MadeWorld made)
    {
        int rows = made.Settled.Owner.GetLength(0), columns = made.Settled.Owner.GetLength(1);
        return Math.Max(1, (int)Math.Round(Attunement.Patch * Math.Max(rows, columns) / 256.0, MidpointRounding.ToEven));
    }

    /// <summary>The history's record at year 0: each town's people and holder, each faction (its changes come with its
    /// start), and the borders in full.</summary>
    static JsonObject Record(MadeWorld made)
    {
        var holders = made.Folk.CultureOf;
        return new JsonObject
        {
            ["towns"] = new JsonArray(made.Settled.Settlements.Select(p => (JsonNode?)new JsonObject
            {
                ["from"] = 0, ["name"] = p.Name, ["people"] = new JsonArray(p.Population),
                ["owners"] = new JsonArray(new JsonArray(0, N(p.Culture))), ["ruins"] = new JsonArray(),
            }).ToArray()),
            ["factions"] = new JsonArray(made.Powers.Factions.Select(f => (JsonNode?)new JsonObject
            {
                ["from"] = 0, ["name"] = f.Name, ["colour"] = Colour(f.Colour), ["lineage"] = f.Lineage,
                ["changes"] = new JsonArray(new JsonArray(0, new JsonObject
                {
                    ["path"] = f.Path, ["ruler"] = null, ["belief"] = f.Belief, ["government"] = "", ["capital"] = N(f.Capital < 0 ? null : f.Capital),
                })),
            }).ToArray()),
            ["borders"] = new JsonObject
            {
                ["columns"] = holders.GetLength(1), ["rows"] = holders.GetLength(0),
                ["snapshots"] = new JsonArray(new JsonArray(0, new JsonObject { ["full"] = Runs(holders) })),
            },
        };
    }

    // --- "continue" ---------------------------------------------------------------

    /// <summary>What the game's history needs to run on from year 0 (see the export format's "Going on from the end").</summary>
    static JsonObject Continuation(MadeWorld made)
    {
        var rules = made.Rules;
        var land = made.Land;
        var settled = made.Settled;
        var powers = made.Powers;
        var places = settled.Settlements;
        var factions = powers.Factions;
        int rows = settled.Owner.GetLength(0), columns = settled.Owner.GetLength(1);
        var settings = new JsonObject();
        foreach (var (module, _) in Modules.OrderBy(m => m.Module, StringComparer.Ordinal))
            settings[module] = Module(rules, module);
        var sizes = settings["settlement"]!["SETTLEMENT_SIZES"]!.AsArray().Select(s => s![0]!.GetValue<int>()).ToList();
        var relations = rules.Factions.Relations.Select(r => r.Lowest).ToList();
        var cells = Tastes.CellsOf(settled.Owner, places.Count);
        var yields = cells.Select(c => Yields(c, land.Biomes, rules, rows * columns, settings["trade"]!.AsObject())).ToList();
        var lakes = land.Water.LakeCells();
        var going = new JsonObject
        {
            ["version"] = ContinueVersion,
            ["settings"] = settings,
            ["towns"] = new JsonArray(places.Select((p, i) => (JsonNode?)new JsonObject
            {
                ["people"] = (double)p.Population, ["size"] = BandOf(p.Population, sizes), ["low_years"] = 0, ["hungry"] = 0,
                ["yields"] = Numbers(yields[i].OrderBy(g => g.Key, StringComparer.Ordinal)),
                ["near"] = new JsonArray(made.NearPlaces.Where(n => n.Value[p.Y, p.X]).Select(n => n.Key)
                                             .OrderBy(k => k, StringComparer.Ordinal).Select(k => (JsonNode?)k).ToArray()),
                ["fed_as"] = null,
            }).ToArray()),
            ["memory"] = new JsonArray(Pairs(factions).Select(p => (JsonNode?)new JsonArray(p.A, p.B, 0.0)).ToArray()),
            ["words"] = new JsonArray(Pairs(factions).Select(p => (JsonNode?)new JsonArray(p.A, p.B,
                BandOf(factions[p.A].Opinions.GetValueOrDefault(p.B), relations))).ToArray()),
            ["history_columns"] = columns,
            ["mines"] = new JsonArray(powers.Deposits.Select(d => (JsonNode?)new JsonObject
            {
                ["land_town"] = N(settled.Owner[d.Y, d.X] < 0 ? null : settled.Owner[d.Y, d.X]), ["x"] = d.X, ["y"] = d.Y,
            }).ToArray()),
            ["factions"] = new JsonArray(factions.Select(_ => (JsonNode?)new JsonObject
            {
                ["skills"] = new JsonObject(), ["held"] = null,      // learned at the start: HistoryStart.Begin
            }).ToArray()),
            ["grid"] = new JsonObject
            {
                ["columns"] = columns, ["rows"] = rows, ["owner"] = Runs(settled.Owner), ["ocean"] = Runs(Map(land.Water.Ocean, b => b ? 1 : 0)),
            },
            ["drift_targets"] = new JsonObject(),
            ["land"] = new JsonObject
            {
                ["biome"] = Runs(land.Biomes),
                ["lake"] = Runs(Map(lakes, b => b ? 1 : 0)),
                ["kinds"] = Runs(LandKinds(made)),
            },
            ["migration"] = Migration(made),
            ["marks"] = Attuning(rules) ? Marks(made) : null,
            ["underworld"] = new JsonObject { ["hidden"] = new JsonArray(), ["lasting"] = new JsonObject() },
            ["threats"] = new JsonObject { ["given"] = new JsonObject(), ["spoiled"] = new JsonObject(), ["threats"] = new JsonArray() },
            ["happenings"] = new JsonObject
            {
                ["eras"] = new JsonArray(), ["frontier"] = new JsonObject(), ["last"] = new JsonObject(), ["lasting"] = new JsonObject(),
                ["next_outbreak"] = 0, ["outbreaks"] = new JsonObject(),
            },
            ["chokepoints"] = new JsonObject
            {
                ["contracts"] = new JsonArray(),
                ["counts"] = new JsonObject { ["betrayals"] = 0, ["contracts"] = 0, ["sabotage"] = 0, ["secrets"] = 0 },
                ["debased"] = new JsonObject(), ["embargoes"] = new JsonArray(), ["leaks"] = new JsonArray(), ["sabotaged"] = new JsonObject(),
                ["short"] = new JsonObject(), ["smuggled"] = 0.0,
            },
            ["suspicion"] = new JsonObject { ["bought"] = new JsonArray() },
            ["waiting"] = new JsonArray(powers.Waiting.Select(w => (JsonNode?)new JsonArray(w.Key, w.People)).ToArray()),
            ["newcomers"] = new JsonObject { ["founders"] = new JsonArray(), ["given"] = new JsonObject() },
            ["names"] = Names(made),
        };
        return going;
    }

    static IEnumerable<(int A, int B)> Pairs(List<Faction> factions) =>
        from a in factions from b in factions where a.Index != b.Index select (a.Index, b.Index);

    /// <summary>The last band whose lowest value `value` reaches (0 below the first).</summary>
    public static int BandOf(double value, IReadOnlyList<double> lows)
    {
        int band = 0;
        for (int i = 0; i < lows.Count; i++)
            if (value >= lows[i])
                band = i;
        return band;
    }

    static int BandOf(int value, IReadOnlyList<int> lows) => BandOf((double)value, lows.Select(l => (double)l).ToList());

    /// <summary>What these cells of land grow of every land good in an ordinary year (the generator's trade.yields_of).</summary>
    static Dictionary<string, double> Yields(List<(int X, int Y)> cells, int[,] biomes, WorldRules rules, int mapCells, JsonObject trade)
    {
        const double UnitsPerCell = 0.05;
        double share = Settlements.ReferenceSize * Settlements.ReferenceSize / (double)mapCells;
        var goods = trade["GOODS"]!.AsObject();
        var grown = new Dictionary<string, double>();
        var byBiome = new Dictionary<string, List<(string Good, double Yield)>>();
        foreach (var (x, y) in cells)
        {
            if (biomes[y, x] < 0)
                continue;
            string biome = rules.Biomes.Biomes[biomes[y, x]].Name;
            if (!byBiome.TryGetValue(biome, out var list))
                byBiome[biome] = list = goods.Select(g => (g.Key, (double?)g.Value!["biomes"]?[biome] ?? 0.0))
                                             .Where(g => g.Item2 != 0).ToList();
            foreach (var (good, yield) in list)
                grown[good] = grown.GetValueOrDefault(good) + yield * UnitsPerCell * share;
        }
        return grown;
    }

    /// <summary>Each region of land's kind: 1, + 2 on the coast, + 4 by a river, + 8 in the highlands; 0 for the sea.</summary>
    static int[,] LandKinds(MadeWorld made)
    {
        var land = made.Land;
        var parts = made.Settled.Parts;
        double sea = made.SeaLevel;
        return Map2(land.Heights, (r, c) => land.Water.Ocean[r, c] ? 0
            : 1 + (parts["coast"][r, c] > 0 ? 2 : 0) + (parts["fresh_water"][r, c] > 0 ? 4 : 0)
                + ((land.Heights[r, c] - sea) / (1.0 - sea) >= Factions.Highland ? 8 : 0));
    }

    static int[,] Map2(double[,] like, Func<int, int, int> f)
    {
        var result = new int[like.GetLength(0), like.GetLength(1)];
        Coasts.Each(like.GetLength(0), like.GetLength(1), (r, c) => result[r, c] = f(r, c));
        return result;
    }

    /// <summary>What founding a colony needs, on the history's grid (decimals exact).</summary>
    static JsonObject Migration(MadeWorld made)
    {
        var settled = made.Settled;
        var cost = new double[made.TravelKind.GetLength(0), made.TravelKind.GetLength(1)];
        Coasts.Each(cost.GetLength(0), cost.GetLength(1), (r, c) => cost[r, c] = made.TravelKind[r, c] switch
        {
            3 => Routes.SeaCost, 2 => Routes.LakeCost, 1 => Routes.RiverCost,
            _ => Routes.LandCost + Routes.SteepCost * (1.0 - settled.Parts["flat_land"][r, c]),
        });
        var townScores = new double[1, settled.Settlements.Count];
        for (int i = 0; i < settled.Settlements.Count; i++)
            townScores[0, i] = settled.Settlements[i].Score;
        return new JsonObject
        {
            ["scores"] = Exact(settled.Scores),
            ["parts"] = new JsonObject(Settlements.Parts.Select(p => KeyValuePair.Create(p, (JsonNode?)Exact(settled.Parts[p])))),
            ["heights"] = Exact(made.Land.Heights),
            ["sea_level"] = made.SeaLevel,
            ["costs"] = Exact(cost),
            ["near"] = new JsonObject(made.NearPlaces.OrderBy(n => n.Key, StringComparer.Ordinal)
                .Select(n => KeyValuePair.Create(n.Key, (JsonNode?)Runs(Map(n.Value, b => b ? 1 : 0))))),
            ["sites"] = null,
            ["own_sites"] = new JsonArray(),
            ["tastes"] = new JsonArray(made.TasteScores.OrderBy(t => t.Key.People).ThenBy(t => t.Key.Path ?? "None", StringComparer.Ordinal)
                .Select(t => (JsonNode?)new JsonArray(t.Key.People, N(t.Key.Path), Exact(t.Value))).ToArray()),
            ["rifts"] = Attuning(made.Rules) ? new JsonObject { ["size"] = PatchSize(made), ["severe"] = new JsonArray() } : null,
            ["town_scores"] = Exact(townScores),
        };
    }

    /// <summary>Attunement's patches at the start: which hold land, where their rivers run, each settlement's land.</summary>
    static JsonObject Marks(MadeWorld made)
    {
        var marks = Attunement.Build(made.Settled.Settlements.Count, made.Settled.Owner, made.Land.Water, made.Rules.Lakes.RiverFlow);
        return new JsonObject
        {
            ["size"] = marks.Size, ["columns"] = marks.Columns, ["rows"] = marks.Rows,
            ["land"] = new JsonArray(marks.Land.OrderBy(p => p).Select(p => (JsonNode?)Cell(p.Column, p.Row)).ToArray()),
            ["downstream"] = new JsonArray(marks.Downstream.OrderBy(d => d.Key).Select(d => (JsonNode?)new JsonArray(d.Key.Column, d.Key.Row, d.Value.Column, d.Value.Row)).ToArray()),
            ["lands"] = new JsonArray(marks.Lands.Select(l => (JsonNode?)new JsonArray(l.Select(p => (JsonNode?)new JsonArray(p.Patch.Column, p.Patch.Row, p.Cells)).ToArray())).ToArray()),
            ["mark"] = new JsonArray(), ["permanent"] = new JsonArray(), ["severe"] = new JsonArray(), ["rifts"] = new JsonArray(),
            ["harvest"] = new JsonArray(), ["preyed"] = new JsonArray(), ["uneasy"] = new JsonArray(), ["abandoned"] = new JsonArray(),
        };
    }

    /// <summary>GameNames new names of each kind for each people, for what the history names (the threats' from a namer
    /// of their own that shares the used names).</summary>
    static JsonObject Names(MadeWorld made)
    {
        var namer = made.Folk.Namer;
        var cultures = made.Rules.Cultures.Cultures;
        var names = new JsonObject();
        foreach (var kind in new[] { "person", "people", "settlement", "rift", "mine" })
            names[kind] = new JsonArray(Enumerable.Range(0, cultures.Count).Select(p =>
                (JsonNode?)new JsonArray(Enumerable.Range(0, GameNames).Select(_ => (JsonNode?)namer.Name(p, kind)).ToArray())).ToArray());
        var threats = new Namer(cultures, made.Seed, "threat names") { Used = namer.Used };
        names["threat"] = new JsonArray(Enumerable.Range(0, cultures.Count).Select(p =>
            (JsonNode?)new JsonArray(Enumerable.Range(0, GameNames).Select(_ => (JsonNode?)threats.Name(p, "threat")).ToArray())).ToArray());
        return names;
    }
}
