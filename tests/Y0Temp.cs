// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using WardensReckoning.Sim;
using WardensReckoning.World;
namespace WardensReckoning.Tests;
public class Y0Temp
{
    [Fact]
    public void Runs_from_year_zero()
    {
        var world = ExportedWorld.Read("/tmp/claude-0/y0/out/world-19/h5/export");
        var game = new Game(world, 5);
        var w = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 0; i < 300; i++)
            YearCore.RunYear(game);
        File.WriteAllText("/tmp/claude-0/y0/result.txt",
            $"year {game.Year} towns {game.Towns.Count} alive {game.Towns.Count(t => !t.Ruined)} people {game.Towns.Sum(t => t.People):F0} factions {game.Factions.Count} events {game.Events.Count} seconds {w.Elapsed.TotalSeconds:F1}");
    }
}
