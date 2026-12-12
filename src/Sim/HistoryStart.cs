// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using System.Text.Json.Nodes;

namespace WardensReckoning.Sim;

/// <summary>
/// Year 0 of a world the game made itself (game step 64a, library Review 65): what the generator's history.run_years
/// sets up before its first year, on a world written at year 0 (Maker.WorldFile). Every faction gets its government,
/// its people's values and prejudices, and a first ruler (leaders.start_rulers); the threats there at the start rise
/// (threats.start); every faction its belief about the god of death (death.start_beliefs), its first learned paths
/// (learning.start) and its people's nature (migration.start_natures); every town is fed by the people holding it
/// (tastes.Feeding). The dice are the game's own (Review 65 K3), so the rulers and threats differ from the generator's.
/// </summary>
public static class HistoryStart
{
    /// <summary>Sets up year 0. Call it once, on a world the game made, before its first year.</summary>
    public static void Begin(Game game)
    {
        var settings = game.World.Data["continue"]!["settings"]!;
        var leaders = settings["leaders"]!;
        var factionSettings = settings["factions"]!;
        var pathNames = factionSettings["PATHS"]!.AsObject().Select(p => p.Key).ToList();
        double opinionDefault = (double?)factionSettings["PATH_OPINION_DEFAULT"] ?? 0.0;

        // The rulers (leaders.start_rulers): government, values, grievance, prejudices, and a first ruler.
        for (int i = 0; i < game.Factions.Count; i++)
        {
            var faction = game.Factions[i];
            string key = faction.Lineage ?? faction.Name;
            faction.Values = new Dictionary<string, double>(faction.Traits);
            faction.Government = (string?)leaders["STARTING_GOVERNMENTS"]?[key] ?? (string)leaders["DEFAULT_GOVERNMENT"]!;
            faction.Grievance = 0.0;
            faction.Prejudice = pathNames.ToDictionary(p => p, p => PathOpinion(game, faction.Path, p, opinionDefault));
            if (faction.People <= 0)
                continue;
            string method = game.Settings.Governments[faction.Government].Succession;
            var ruler = Rulers.NewRuler(game, method, i, null, 0);
            faction.Ruler = ruler;
            faction.RulerCount = 1;
            game.Record(new GameEvent(0, "ruler", "first_ruler", string.Format("{0} rules the {1} ({2}, age {3}{4})",
                ruler.Name, faction.Name, faction.Government, ruler.Age, Rulers.Describe(game, ruler, faction)), new[] { i },
                new Dictionary<string, string>
                {
                    ["ruler"] = ruler.Name, ["faction"] = faction.Name, ["government"] = faction.Government,
                    ["age"] = ruler.Age.ToString(System.Globalization.CultureInfo.InvariantCulture),
                }));
        }

        // The threats there at year 0 (threats.start).
        int atStart = (int?)settings["threats"]?["THREATS_AT_START"] ?? 0;
        if (game.Settings.ThreatKinds.Count > 0)
            for (int k = 0; k < atStart; k++)
                Threats.Rise(game, game.DiceFor("threats").Random, 0);

        // Beliefs (death.start_beliefs), learned paths (learning.start), food (tastes.Feeding), natures
        // (migration.start_natures).
        var death = settings["death"]!;
        foreach (var faction in game.Factions)
            faction.Belief = (string?)death["BELIEFS"]?[faction.Lineage ?? faction.Name] ?? (string)death["DEFAULT_BELIEF"]!;
        Learning.Begin(game);
        Feeding.Refresh(game);
        if (settings["migration"] != null)
        {
            var starts = factionSettings["FACTIONS"]!.AsObject();
            foreach (var faction in game.Factions.Where(f => f.Nature.Count == 0))
            {
                var start = starts[faction.Lineage ?? faction.Name] ?? factionSettings["DEFAULT_FACTION"]!;
                faction.Nature = new[] { "planning", "risk", "greed" }.ToDictionary(t => t, t => (double)start[t]!);
            }
        }
    }

    /// <summary>What path `mine` thinks of path `theirs` (PATH_OPINIONS), the default if the table does not say.</summary>
    static double PathOpinion(Game game, string? mine, string theirs, double fallback) =>
        mine != null && game.Settings.PathOpinions.TryGetValue(mine, out var row) && row.TryGetValue(theirs, out double value)
            ? value : fallback;
}
