// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using System.Text.Json.Nodes;
using WardensReckoning.Colony;
using ColonyState = WardensReckoning.Colony.Colony;

namespace WardensReckoning.Tests;

/// <summary>
/// Step 29a (library Review 46, Daily Life §14.4): command. Colonists under command drop what they do and stand
/// until sent somewhere; a right-click sends them, spread over free tiles; hunger, thirst or fatigue at the command
/// limit (85) ends command, with a notice; release sends them back to their schedule. Saved.
/// </summary>
public class CommandTests
{
    static readonly Content Real = TestContent.EverySecond;              // thinking every second: see TestContent
    static readonly Moment Nine = new(Calendar.TickOf(301, 1, 1, 9, 0));  // a Work hour

    /// <summary>A colony on the test ground with `people` colonists in a row from (20.5, 20.5), and the founders'
    /// carts at (1.5, 1.5) with timber and rations.</summary>
    static (ColonyState Colony, Work Work, List<Worker> People) Camp(int people = 3)
    {
        var colony = new ColonyState(42, Nine, Real);
        colony.Lay(Ground.Test(Real));
        var carts = colony.Stocks.Open("Carts", Holder.Store, 1.5, 1.5);
        carts.Accepts.UnionWith(new[] { "timber", "ration" });
        colony.Stocks.Arrive(colony.Ids.Next<OperationId>(), colony.Now.Tick, carts.Id, "timber", 20);
        colony.Stocks.Arrive(colony.Ids.Next<OperationId>(), colony.Now.Tick, carts.Id, "ration", 20);
        var work = colony.Work!;
        var list = new List<Worker>();
        foreach (string name in new[] { "Ada", "Bram", "Cael" }.Take(people))
            list.Add(work.AddWorker(name, 20.5 + list.Count, 20.5));
        return (colony, work, list);
    }

    static (int, int) Tile(Worker w) => Ground.TileOf(w.X, w.Y);

    // Runs a tick at a time until `done`, at most two hours.
    static void RunUntil(ColonyState colony, Func<bool> done)
    {
        for (int i = 0; i < 2 * Calendar.TicksPerHour; i++)
        {
            if (done())
                return;
            colony.Run(1);
        }
        throw new Xunit.Sdk.XunitException("not done in two hours");
    }

    [Fact]
    public void Under_command_a_colonist_drops_their_job_and_stands_doing_nothing_for_themselves()
    {
        var (colony, work, people) = Camp(1);
        var ada = people[0];
        var road = work.Plan("road", 22, 20).Project!;
        RunUntil(colony, () => ada.Job != null && work.JobOf(ada.Job.Value)!.Step == Step.Working);
        colony.RunMinutes(1);
        var job = work.JobOf(ada.Job!.Value)!;
        int left = job.Left;
        Assert.Null(work.TakeCommand(ada.Id));
        Assert.Equal(colony.Now.Tick, ada.CommandSince);
        Assert.Null(ada.Job);                                              // the job went back...
        Assert.Null(job.Worker);
        Assert.Equal(left, job.Left);                                      // ...with its progress kept
        Assert.Equal("under command", work.Doing(ada.Id));
        Assert.StartsWith("Under command (since 09:", Inspect.Status(work, ada));
        // Hungry, they still do nothing for themselves; their needs keep rising; they do not move.
        ada.Needs[Real.Hunger.Name].Level = 70;
        var where = (ada.X, ada.Y);
        colony.RunMinutes(30);
        Assert.Equal(where, (ada.X, ada.Y));
        Assert.Null(ada.Personal);
        Assert.Null(ada.Job);
        Assert.True(ada.Needs[Real.Hunger.Name].Level > 70);
        Assert.NotNull(ada.CommandSince);
        Assert.NotNull(work.Project(road.Id));                             // nobody else built it either
    }

    [Fact]
    public void Released_a_colonist_goes_back_to_their_schedule_at_once()
    {
        var (colony, work, people) = Camp(1);
        var ada = people[0];
        work.TakeCommand(ada.Id);
        var road = work.Plan("road", 22, 20).Project!;
        colony.RunMinutes(5);
        Assert.Null(ada.Job);                                              // under command: the road waits
        work.Release(ada.Id);
        Assert.Null(ada.CommandSince);
        colony.Run(2);
        Assert.NotNull(ada.Job);                                           // back to work on the next tick
        colony.RunMinutes(60);
        Assert.Null(work.Project(road.Id));
    }

    [Fact]
    public void Several_sent_together_spread_over_free_tiles_and_one_not_under_command_is_left_alone()
    {
        var (colony, work, people) = Camp(3);
        work.TakeCommand(people[0].Id);
        work.TakeCommand(people[1].Id);
        var cael = people[2];
        Assert.Null(work.Send(people.Select(p => p.Id), 26, 24));
        Assert.Null(cael.CommandTo);
        colony.RunMinutes(5);
        Assert.Equal((26, 24), Tile(people[0]));                          // the first by number on the tile clicked
        Assert.NotEqual(Tile(people[0]), Tile(people[1]));                // the other beside it
        var (bx, by) = Tile(people[1]);
        Assert.True(Math.Max(Math.Abs(bx - 26), Math.Abs(by - 24)) == 1);
        Assert.Null(people[0].CommandTo);                                 // there: they stand
        Assert.NotNull(people[0].CommandSince);                           // still under command
        Assert.Null(cael.CommandSince);                                    // Cael went about her day
        // Sent again to the same tile, one already there keeps it: the other takes a free one.
        Assert.Null(work.Send(new[] { people[1].Id }, 26, 24));
        Assert.NotEqual((26.5, 24.5), people[1].CommandTo);
    }

    [Fact]
    public void A_tile_nobody_can_reach_is_refused_and_nobody_moves()
    {
        var (colony, work, people) = Camp(2);
        // A ring of walls round (35, 35): nothing inside can be reached.
        var ground = colony.Ground!;
        for (int i = 30; i <= 40; i++)
            foreach (var (x, y) in new[] { (i, 30), (i, 40), (30, i), (40, i) })
                ground.AddPiece("wall", true, x, y);
        foreach (var p in people)
            work.TakeCommand(p.Id);
        Assert.Equal("Can't reach that.", work.Send(people.Select(p => p.Id), 35, 35));
        Assert.All(people, p => Assert.Null(p.CommandTo));
        // Next to the ring, they spread outside it, never inside.
        Assert.Null(work.Send(people.Select(p => p.Id), 29, 35));
        colony.RunMinutes(5);
        Assert.All(people, p => Assert.True(Tile(p).Item1 < 30 || Tile(p).Item1 > 40 || Tile(p).Item2 < 30 || Tile(p).Item2 > 40));
    }

    [Fact]
    public void One_left_without_a_tile_keeps_theirs_and_nobody_is_sent_onto_it()
    {
        var (colony, work, people) = Camp(3);
        // A pocket of two tiles, (10, 30) and (11, 30), walled all round.
        var ground = colony.Ground!;
        for (int x = 9; x <= 12; x++)
            for (int y = 29; y <= 31; y++)
                if (y != 30 || x == 9 || x == 12)
                    ground.AddPiece("wall", true, x, y);
        var (ada, bram, cael) = (people[0], people[1], people[2]);
        foreach (var (w, at) in new[] { (ada, 10.3), (bram, 10.7), (cael, 11.5) })
        {
            work.TakeCommand(w.Id);
            (w.X, w.Y) = (at, 30.5);                                       // Ada and Bram share (10, 30)
        }
        // Three for two tiles: whoever gets none stays, and keeps their tile. Here that leaves no room for anyone:
        // Cael keeps (11, 30), then Bram (10, 30)... so nobody moves.
        Assert.Equal("No room there.", work.Send(people.Select(p => p.Id), 10, 30));
        Assert.All(people, p => Assert.Null(p.CommandTo));
        // Two of them, Cael's tile kept: Ada takes nothing from Cael.
        var said = work.Send(new[] { ada.Id, cael.Id }, 11, 30);
        var tiles = people.Select(p => Ground.TileOf(p.CommandTo?.X ?? p.X, p.CommandTo?.Y ?? p.Y)).ToList();
        Assert.True(people.Where(p => p.CommandTo != null).All(p => tiles.Count(t => t == Ground.TileOf(p.CommandTo!.Value.X, p.CommandTo.Value.Y)) == 1),
                    "a tile given to someone is nobody else's: " + said + " " + string.Join(" ", tiles));
    }

    [Fact]
    public void A_need_at_the_command_limit_ends_command_with_a_notice_and_they_see_to_it()
    {
        Assert.Equal(85, Real.CommandLimit);
        var (colony, work, people) = Camp(1);
        var ada = people[0];
        work.TakeCommand(ada.Id);
        ada.Needs[Real.Hunger.Name].Level = 84.95;                         // 6 an hour: past 85 within the minute
        colony.RunMinutes(2);
        Assert.Null(ada.CommandSince);
        Assert.Equal("hunger", ada.LeftCommand);
        Assert.Contains(Inspect.Alerts(colony), a => a.Key == "left command:" + ada.Id.Value && a.Text == "Ada left command: too hungry");
        Assert.Equal(PersonalKind.Eat, ada.Personal?.Kind);              // off to eat
        RunUntil(colony, () => ada.LeftCommand == null);
        Assert.True(ada.Needs[Real.Hunger.Name].Level < 85);
        Assert.DoesNotContain(Inspect.Alerts(colony), a => a.Key.StartsWith("left command:"));
    }

    [Fact]
    public void Command_is_refused_at_the_limit_or_collapsed_and_hygiene_does_not_count()
    {
        var (colony, work, people) = Camp(3);
        people[0].Needs[Real.Thirst.Name].Level = 85;
        Assert.Equal("Ada is too thirsty to take orders.", work.TakeCommand(people[0].Id));
        Assert.Null(people[0].CommandSince);
        people[1].Needs[Real.Hygiene.Name].Level = 99;
        Assert.Null(work.TakeCommand(people[1].Id));                       // hygiene never ends command
        colony.RunMinutes(10);
        Assert.NotNull(people[1].CommandSince);
        people[2].Needs[Real.Fatigue.Name].Level = 100;
        colony.RunMinutes(1);
        Assert.NotNull(people[2].Collapsed);
        Assert.Equal("Cael has collapsed.", work.TakeCommand(people[2].Id));
    }

    [Fact]
    public void Release_all_releases_everyone_and_a_sleeper_taken_under_command_wakes()
    {
        var (colony, work, people) = Camp(3);
        people[2].Asleep = true;
        foreach (var p in people)
            Assert.Null(work.TakeCommand(p.Id));
        Assert.False(people[2].Asleep);
        Assert.Equal(3, work.UnderCommand.Count());
        work.ReleaseAll();
        Assert.Empty(work.UnderCommand);
    }

    [Fact]
    public void A_save_under_command_goes_on_the_same_and_a_bad_one_is_refused()
    {
        ColonyState Make()
        {
            var (colony, work, people) = Camp(3);
            work.Plan("road", 22, 20);
            colony.RunMinutes(3);
            work.TakeCommand(people[0].Id);
            work.TakeCommand(people[1].Id);
            work.Send(new[] { people[0].Id, people[1].Id }, 10, 30);
            colony.RunMinutes(1);                                           // on the way
            return colony;
        }
        var straight = Make();
        var halves = Make();
        var text = ColonySave.Text(halves);
        Assert.Contains("\"command\":{\"since\":", text.Replace(" ", "").Replace("\n", "").Replace("\r", ""));
        var loaded = ColonySave.Read(text, Real);
        Assert.Equal(text, ColonySave.Text(loaded));
        for (int i = 0; i < 90; i++)
        {
            straight.RunMinutes(1);
            loaded.RunMinutes(1);
        }
        Assert.Equal(ColonySave.Fingerprint(straight), ColonySave.Fingerprint(loaded));

        void Refused(Action<JsonObject> change)
        {
            var save = ColonySave.Write(halves);
            change(save);
            Assert.Throws<ColonySaveException>(() => ColonySave.Read(save.ToJsonString(), Real));
        }
        JsonObject First(JsonObject s) => s["work"]!["workers"]![0]!.AsObject();
        Refused(s => First(s)["command"]!["since"] = halves.Now.Tick + 1);              // after now
        Refused(s => First(s)["command"]!["to"] = new JsonArray(1));                     // not [x, y]
        Refused(s => First(s)["command"] = "yes");
        Refused(s => First(s)["stopped"] = true);                                        // stopped and under command
        Refused(s => First(s)["left_command"] = "hygiene");                              // not hunger, thirst or fatigue
    }

    [Fact]
    public void A_dragged_box_selects_those_whose_feet_are_inside_it_whichever_corner_it_began_at()
    {
        var (colony, _, people) = Camp(3);                                  // feet at x 20.5, 21.5, 22.5; y 20.5
        Assert.Equal(new[] { people[0].Id, people[1].Id }, Inspect.WorkersIn(colony, 20, 20, 22, 21));
        Assert.Equal(new[] { people[0].Id, people[1].Id }, Inspect.WorkersIn(colony, 22, 21, 20, 20));
        Assert.Empty(Inspect.WorkersIn(colony, 20, 21, 23, 22));            // below their feet: nobody
    }

    // ---- Directed work (step 29b) ----------------------------------------------------------------------------------

    [Fact]
    public void A_colonist_sent_to_a_building_takes_it_from_whoever_had_it_and_does_it_first()
    {
        var (colony, work, people) = Camp(2);
        var (ada, bram) = (people[0], people[1]);
        var road = work.Plan("road", 24, 20).Project!;
        RunUntil(colony, () => work.JobsAt(24, 20).Any(j => j.Worker != null));
        var job = work.JobsAt(24, 20)[0];
        var holder = job.Worker == ada.Id ? ada : bram;
        var sent = holder == ada ? bram : ada;
        sent.Needs[Real.Hunger.Name].Level = 70;                          // urgent, but under the limit
        Assert.Null(work.Direct(sent.Id, 24, 20));
        Assert.Equal(sent.Id, job.Worker);
        Assert.True(sent.Directed);
        Assert.Null(holder.Job);                                          // the other chooses again
        Assert.EndsWith(", as you ordered", work.Doing(sent.Id));
        // Until it is done, the job stays theirs, and no meal comes first.
        RunUntil(colony, () =>
        {
            if (work.Project(road.Id) == null)
                return true;
            Assert.Equal(sent.Id, job.Worker);
            Assert.Null(sent.Personal);
            return false;
        });
        Assert.False(sent.Directed);                                      // done: they choose as usual
        colony.Run(10);
        Assert.Equal(PersonalKind.Eat, sent.Personal?.Kind);              // now the hunger
    }

    [Fact]
    public void Under_command_a_colonist_sent_to_work_does_it_and_stands_where_they_finished()
    {
        var (colony, work, people) = Camp(1);
        var ada = people[0];
        work.TakeCommand(ada.Id);
        var road = work.Plan("road", 24, 20).Project!;
        colony.Run(5);
        Assert.Null(ada.Job);                                             // under command: not taken by themselves
        Assert.Null(work.Direct(ada.Id, 24, 20));
        Assert.EndsWith(", as you ordered (under command)", work.Doing(ada.Id));
        RunUntil(colony, () => work.Project(road.Id) == null);
        var where = (ada.X, ada.Y);
        colony.RunMinutes(10);
        Assert.NotNull(ada.CommandSince);                                 // still under command
        Assert.Equal(where, (ada.X, ada.Y));                              // standing where they finished
        Assert.Null(ada.Job);
    }

    [Fact]
    public void Directed_work_is_refused_with_the_reason()
    {
        var (colony, work, people) = Camp(3);
        var (ada, bram, cael) = (people[0], people[1], people[2]);
        Assert.Equal("Nothing to do there yet.", work.Direct(ada.Id, 30, 30));
        work.Plan("road", 24, 20);
        work.Permit(ada.Id, Work.BuildWork, false);
        Assert.Equal("Ada may not do this work (the Work panel).", work.Direct(ada.Id, 24, 20));
        bram.Needs[Real.Fatigue.Name].Level = 86;
        Assert.Equal("Bram is too tired to take orders.", work.Direct(bram.Id, 24, 20));
        work.Stop(cael.Id);
        Assert.Equal("Cael is stopped.", work.Direct(cael.Id, 24, 20));
        work.Resume(cael.Id);
        // A ring of walls round the road: nobody can reach it.
        var ground = colony.Ground!;
        foreach (var (x, y) in new[] { (23, 19), (24, 19), (25, 19), (23, 20), (25, 20), (23, 21), (24, 21), (25, 21) })
            ground.AddPiece("wall", true, x, y);
        Assert.Equal("Cael can't reach it.", work.Direct(cael.Id, 24, 20));
        Assert.False(cael.Directed);
    }

    [Fact]
    public void At_the_command_limit_directed_work_is_put_down_and_command_ends_with_a_notice()
    {
        var (colony, work, people) = Camp(1);
        var ada = people[0];
        work.TakeCommand(ada.Id);
        work.Plan("road", 30, 20);                                        // a long one: ten metres away
        Assert.Null(work.Direct(ada.Id, 30, 20));
        ada.Needs[Real.Hunger.Name].Level = 84.95;
        colony.RunMinutes(2);
        Assert.False(ada.Directed);
        Assert.Null(ada.CommandSince);
        Assert.Equal("hunger", ada.LeftCommand);
        Assert.Equal(PersonalKind.Eat, ada.Personal?.Kind);
    }

    [Fact]
    public void Directed_work_is_saved_and_a_save_sending_someone_without_a_job_is_refused()
    {
        var (colony, work, people) = Camp(2);
        work.Plan("road", 24, 20);
        colony.Run(3);
        Assert.Null(work.Direct(people[1].Id, 24, 20));
        colony.Run(3);
        var text = ColonySave.Text(colony);
        var loaded = ColonySave.Read(text, Real);
        Assert.Equal(text, ColonySave.Text(loaded));
        Assert.True(loaded.Work!.Worker(people[1].Id).Directed);
        var save = ColonySave.Write(colony);
        var other = save["work"]!["workers"]![0]!.AsObject();
        other["job"] = null;
        other["directed"] = true;
        Assert.Throws<ColonySaveException>(() => ColonySave.Read(save.ToJsonString(), Real));
        // A haul given by the player: the game never does that, so a save saying so is refused.
        var hauling = ColonySave.Write(colony);
        var haul = hauling["work"]!["jobs"]!.AsArray().Select(j => j!.AsObject()).First(j => (string)j["kind"]! == "Build");
        haul["kind"] = "Haul";
        haul["good"] = "timber";
        haul["amount"] = 1;
        Assert.Throws<ColonySaveException>(() => ColonySave.Read(hauling.ToJsonString(), Real));
    }

    [Fact]
    public void The_command_limit_is_read_from_the_content()
    {
        var files = TestContent.Files();
        var n = JsonNode.Parse(files["needs.json"]!)!.AsObject();
        n["command_limit"] = 101;
        files["needs.json"] = n.ToJsonString();
        var e = Assert.Throws<ContentException>(() => Content.Read(files));
        Assert.Contains("needs.json.command_limit: should be at most 100", e.Message);
    }
}
