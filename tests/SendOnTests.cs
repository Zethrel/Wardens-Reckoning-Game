// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using WardensReckoning.Colony;
using WardensReckoning.Sim;
using WardensReckoning.World;

namespace WardensReckoning.Tests;

/// <summary>Step 49, library Review 61 X2 and X3: sending a party on without coming home first, and naming it.</summary>
public class SendOnTests
{
    static readonly Content Real = TestContent.Real;
    static string Fixture => Path.Combine(AppContext.BaseDirectory, "fixtures", "world-7");

    // As VisitTests: a colony of three on the test world; two set out two cells east, named `name`.
    static (Colony.Colony Colony, Expedition Expedition) Out(string? name = null)
    {
        var game = new Game(ExportedWorld.Read(Fixture), 1);
        var (colony, _) = TestContent.WaterInCarts(Founding.Found(7, new Moment(Calendar.TickOf(1, 1, 1, 9, 0)), Real, 24, 20));
        colony.Join(game, game.Year);
        var water = game.World.Grid("water");
        colony.Site = Enumerable.Range(44, 6).Select(x => (x, 55)).First(c => water[c.Item1, c.Item2] == 0);
        colony.WorldSize = game.World.Size;
        var (place, _) = colony.Work!.PlaceMeetingPlace(new Area(10, 3, 3, 3));
        var ids = colony.Work.Workers.Take(2).Select(w => w.Id).ToList();
        var (expedition, why) = colony.Work.PlanExpedition(ids, (colony.Site.Value.Item1 + 2, 55),
            new Dictionary<string, int> { ["ration"] = 20, ["water"] = 40 }, 3, true, place!.Id, name);
        Assert.True(expedition != null, why);
        return (colony, expedition!);
    }

    static void RunUntil(Colony.Colony colony, Func<bool> done, int hours)
    {
        for (int m = 0; m < hours * 60 && !done(); m++)
            colony.Run(Calendar.TicksPerMinute);
        Assert.True(done());
    }

    // A land cell a way by land reaches from `from`, two cells off, that is not home or `from`.
    static (int X, int Y) Elsewhere(Colony.Colony colony, (int X, int Y) from)
    {
        foreach (var (dx, dy) in new[] { (0, 2), (0, -2), (2, 0), (2, 2), (2, -2), (-2, 2), (-2, -2) })
        {
            var to = (from.X + dx, from.Y + dy);
            if (to != colony.Site && colony.Work!.FindWay(from, to) is { Count: > 1 })
                return to;
        }
        throw new InvalidOperationException("no cell to send on to");
    }

    [Fact]
    public void An_expedition_can_be_named_and_renamed_and_its_journal_follows()
    {
        var (colony, e) = Out("  The Long Walk ");
        Assert.Equal("The Long Walk", e.Name);
        RunUntil(colony, () => e.Stage == ExpeditionStage.There, 6 * 24);
        Assert.Contains(colony.Work!.Journal, j => j.Expedition == "The Long Walk" && j.Of == e.Id);
        Assert.NotNull(colony.Work.Rename(e.Id, new string('x', Work.NameLength + 1)));
        Assert.NotNull(colony.Work.Rename(e.Id, "  "));
        Assert.Null(colony.Work.Rename(e.Id, "Scouts"));
        Assert.Equal("Scouts", e.Name);
        Assert.All(colony.Work.Journal.Where(j => j.Of == e.Id), j => Assert.Equal("Scouts", j.Expedition));
        string text = ColonySave.Text(colony);
        Assert.Equal(text, ColonySave.Text(ColonySave.Read(text, Real)));
        // A name too long is refused at planning too; no name gives "Expedition N".
        var (_, other) = Out();
        Assert.StartsWith("Expedition ", other.Name);
    }

    [Fact]
    public void Sent_on_from_its_site_a_party_walks_on_to_the_new_cell_and_lives_there()
    {
        var (colony, e) = Out();
        RunUntil(colony, () => e.Stage == ExpeditionStage.There, 6 * 24);
        var first = e.Destination;
        var to = Elsewhere(colony, first);
        var (plan, why) = colony.Work!.SendOnPlan(e.Id, to);
        Assert.True(plan != null, why);
        Assert.True(plan!.OutDays > 0 && plan.HomeDays > plan.OutDays);
        Assert.Null(colony.Work.SendOn(e.Id, to));
        Assert.NotNull(colony.VisitOf(e.Id));                     // it walks off the site first (step 54)
        Assert.Equal(ColonySave.Text(colony), ColonySave.Text(ColonySave.Read(ColonySave.Text(colony), Real)));
        WalkingOff.Off(colony, e);
        Assert.Equal(ExpeditionStage.Away, e.Stage);
        Assert.Equal(to, e.Destination);
        Assert.Equal(2, colony.Work.Away.Count);
        Assert.Contains(colony.Work.Journal, j => j.Text == "was sent on to (" + to.X + ", " + to.Y + ").");
        // The way home is the way it came: through the first cell.
        Assert.Contains(first, e.Way);
        Assert.Equal(colony.Site, e.Way[0]);
        Assert.Equal(ColonySave.Text(colony), ColonySave.Text(ColonySave.Read(ColonySave.Text(colony), Real)));
        RunUntil(colony, () => e.Stage == ExpeditionStage.There, 6 * 24);
        Assert.Equal(to, colony.VisitOf(e.Id)!.Site);
        // Called back from there, it walks home the way it came and comes in.
        Assert.Null(colony.Work.CallBack(e.Id));
        RunUntil(colony, () => colony.Work.Expeditions.Count == 0, 8 * 24);
        Assert.Equal(3, colony.Work.Workers.Count);
    }

    [Fact]
    public void Sent_on_while_homeward_a_party_turns_out_again()
    {
        var (colony, e) = Out();
        RunUntil(colony, () => e.Stage == ExpeditionStage.There, 6 * 24);
        Assert.Null(colony.Work!.CallBack(e.Id));
        colony.Run(Calendar.TicksPerHour);
        var at = e.Cell!.Value;
        var to = Elsewhere(colony, e.Destination);
        Assert.Null(colony.Work.SendOn(e.Id, to));
        Assert.Equal(ExpeditionStage.Away, e.Stage);
        Assert.Equal(at, e.Cell);
        Assert.Equal(colony.Site, e.Way[0]);
        Assert.Equal(to, e.Way[^1]);
    }

    [Fact]
    public void Some_cells_cannot_be_sent_on_to()
    {
        var (colony, e) = Out();
        var work = colony.Work!;
        Assert.Contains("not out on the world map", work.SendOn(e.Id, (60, 55)));
        RunUntil(colony, () => e.Stage == ExpeditionStage.There, 6 * 24);
        Assert.Contains("there already", work.SendOn(e.Id, e.Destination));
        Assert.Contains("home", work.SendOn(e.Id, colony.Site!.Value));
        Assert.Contains("off the world", work.SendOn(e.Id, (-1, 0)));
        Assert.Equal(ExpeditionStage.There, e.Stage);
    }
}
