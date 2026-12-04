// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using System.Globalization;
using Godot;
using WardensReckoning.Colony;

namespace WardensReckoning.UI;

/// <summary>
/// How fast the colony really runs at the fast speeds (step 39, library Review 53: ×10 and ×20 are measured on the
/// maintainer's PC and in the cloud, in the densest view and at the founding colony). With a colony founded or loaded,
/// `-- --speed-bench [file]` plays it at ×5, ×10 and ×20, each first where the game opened (the camp, 32 px a tile)
/// and then in the densest forest view (16 px a tile, as the drawing bench). Each runs 3 real seconds to settle, then
/// 10 measured: the ticks run against the real time give the speed reached. Vsync stays as the player has it, since
/// this is how the game is played. The table goes to the console and to `file` (bench-speed.md if none is given);
/// then the game quits. It plays the colony on, so don't save it afterwards if you want it as it was.
/// </summary>
public partial class ColonyScreen
{
    /// <summary>Runs the speed measurement (Main calls it for `-- --speed-bench`).</summary>
    public async void SpeedBench(string file)
    {
        var port = view!.GetViewport();
        for (int i = 0; i < 10; i++)                     // the map's frame gets its size
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        var size = port.GetVisibleRect().Size;
        var camp = camera!.Position;
        var began = Colony.Now;
        var (cx, cy, trees) = DensestView(Colony.Ground!, (int)Math.Ceiling(size.X / 16), (int)Math.Ceiling(size.Y / 16));
        var rows = new List<string>();
        foreach (var (where, at, pixels) in new[] { ("the camp", camp, 32f), ("densest view", new Vector2(cx, cy), 16f) })
            foreach (var speed in new[] { Speed.X5, Speed.X10, Speed.X20 })
            {
                camera.Look(at, pixels);
                SetSpeed(speed);
                ulong settle = Time.GetTicksMsec() + 3000;
                while (Time.GetTicksMsec() < settle)
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                long firstTick = Colony.Now.Tick;
                ulong start = Time.GetTicksUsec(), last = start;
                var frames = new List<double>();
                while (Time.GetTicksUsec() - start < 10_000_000)
                {
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    ulong now = Time.GetTicksUsec();
                    frames.Add((now - last) / 1000.0);
                    last = now;
                }
                double seconds = (last - start) / 1_000_000.0;
                double reached = (Colony.Now.Tick - firstTick) / (seconds * WardensReckoning.Colony.Calendar.TicksPerRealSecond);
                double average = frames.Average();
                rows.Add(string.Create(CultureInfo.InvariantCulture,
                    $"| {where} | {pixels:0} | {(int)speed}x | {reached:0.0}x | {100 * reached / (int)speed:0}% | {average:0.00} | {frames.Max():0.00} | {1000 / average:0} |"));
                GD.Print("speed-bench: " + rows[^1]);
            }
        SetSpeed(Speed.Paused);

        var window = DisplayServer.WindowGetSize();
        string table = string.Join("\n", new[]
        {
            "# Colony speed benchmark (step 39)",
            "",
            "- When: " + DateTime.Now.ToString("dd-MM-yyyy HH:mm", CultureInfo.InvariantCulture),
            "- Graphics: " + RenderingServer.GetVideoAdapterName() + " (" + RenderingServer.GetVideoAdapterVendor() + "), "
                + RenderingServer.GetCurrentRenderingDriverName() + ", Godot " + Engine.GetVersionInfo()["string"],
            "- Processor: " + OS.GetProcessorName() + ", " + OS.GetProcessorCount() + " logical processors",
            "- Window " + window.X + " × " + window.Y + "; vsync " + DisplayServer.WindowGetVsyncMode() + "; "
                + Colony.Work!.Workers.Count() + " colonists; the colony played on from " + began + " to " + Colony.Now,
            "- Densest view: centred on (" + cx.ToString("0.#", CultureInfo.InvariantCulture) + ", "
                + cy.ToString("0.#", CultureInfo.InvariantCulture) + "), " + trees + " tree tiles in it",
            "- Each row: 3 real seconds to settle, then 10 measured. Reached: game seconds run a real second, over 24.",
            "",
            "| Where | Px a tile | Asked | Reached | Of asked | Frame ms | Slowest frame ms | Frames a second |",
            "|---|---:|---:|---:|---:|---:|---:|---:|",
        }.Concat(rows)) + "\n";
        GD.Print(table);
        try
        {
            File.WriteAllText(file, table);
            GD.Print("speed-bench: written to " + Path.GetFullPath(file));
        }
        catch (Exception e)
        {
            GD.PrintErr("speed-bench: could not write " + file + ": " + e.Message);
        }
        GetTree().Quit();
    }
}
