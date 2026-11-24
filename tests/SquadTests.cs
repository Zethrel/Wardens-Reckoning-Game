// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using System.Text.Json.Nodes;
using WardensReckoning.Colony;
using ColonyState = WardensReckoning.Colony.Colony;

namespace WardensReckoning.Tests;

/// <summary>
/// Step 29c (library Review 46 C8; the maintainer, 24-11-2026): squads. Named by the player, a colonist in one at
/// most (added to another, they move over); only a roster: membership never changes command; per squad Command and
/// Release; saved.
/// </summary>
public class SquadTests
{
    static readonly Content Real = TestContent.EverySecond;
    static readonly Moment Nine = new(Calendar.TickOf(301, 1, 1, 9, 0));

    static (ColonyState Colony, Work Work, List<Worker> People) Camp(int people = 3)
    {
        var colony = new ColonyState(42, Nine, Real);
        colony.Lay(Ground.Test(Real));
        var work = colony.Work!;
        var list = new List<Worker>();
        foreach (string name in new[] { "Ada", "Bram", "Cael", "Dagny" }.Take(people))
            list.Add(work.AddWorker(name, 20.5 + list.Count, 20.5));
        return (colony, work, list);
    }

    [Fact]
    public void Squads_are_numbered_from_one_and_their_names_follow_the_rules()
    {
        var (_, work, _) = Camp();
        var north = work.AddSquad("  North watch ");
        Assert.Equal((1, "North watch"), (north.Number, north.Name));
        Assert.Equal(2, work.AddSquad("Foragers").Number);
        Assert.Throws<ArgumentException>(() => work.AddSquad("north WATCH"));          // taken, in any case
        Assert.Throws<ArgumentException>(() => work.AddSquad(" "));
        Assert.Throws<ArgumentException>(() => work.AddSquad(new string('x', Work.SquadNameLength + 1)));
        work.RemoveSquad(1);
        Assert.Equal(1, work.AddSquad("Builders").Number);                             // the lowest free number
        work.RenameSquad(1, "Crafters");
        Assert.Throws<ArgumentException>(() => work.RenameSquad(1, "Foragers"));
        Assert.Equal(new[] { "Crafters", "Foragers" }, work.Squads.Select(s => s.Name));
    }

    [Fact]
    public void A_colonist_added_to_another_squad_moves_over()
    {
        var (_, work, people) = Camp();
        var north = work.AddSquad("North watch");
        var foragers = work.AddSquad("Foragers");
        Assert.Null(work.AddToSquad(north.Number, people[0].Id));
        Assert.Null(work.AddToSquad(north.Number, people[1].Id));
        Assert.Same(north, work.AddToSquad(foragers.Number, people[0].Id));            // moved, from North watch
        Assert.Equal(new[] { people[1].Id }, north.Members);
        Assert.Equal(new[] { people[0].Id }, foragers.Members);
        Assert.Same(foragers, work.SquadOf(people[0].Id));
        Assert.Null(work.AddToSquad(foragers.Number, people[0].Id));                   // already there: nothing
        Assert.Throws<ArgumentException>(() => work.AddToSquad(9, people[2].Id));
    }

    [Fact]
    public void A_squad_takes_command_and_releases_but_membership_never_changes_command()
    {
        var (colony, work, people) = Camp(3);
        var north = work.AddSquad("North watch");
        foreach (var p in people.Take(2))
            work.AddToSquad(north.Number, p.Id);
        people[1].Needs[Real.Hunger.Name].Level = 90;
        Assert.Equal(new[] { "Bram is too hungry to take orders." }, work.CommandSquad(north.Number));
        Assert.NotNull(people[0].CommandSince);
        Assert.Null(people[2].CommandSince);                                            // not in it
        work.TakeCommand(people[2].Id);
        work.AddToSquad(north.Number, people[2].Id);
        work.RemoveFromSquad(north.Number, people[0].Id);
        Assert.NotNull(people[0].CommandSince);                                         // removed: still under command
        work.ReleaseSquad(north.Number);
        Assert.Null(people[2].CommandSince);                                            // a member: released
        Assert.NotNull(people[0].CommandSince);                                         // no longer one: not
        work.AddToSquad(north.Number, people[0].Id);
        work.RemoveSquad(north.Number);
        Assert.NotNull(people[0].CommandSince);                                         // deleted: still under command
        Assert.Null(work.SquadOf(people[0].Id));
    }

    [Fact]
    public void Squads_are_saved_and_a_bad_one_is_refused()
    {
        var (colony, work, people) = Camp(4);
        var north = work.AddSquad("North watch");
        work.AddToSquad(north.Number, people[3].Id);
        work.AddToSquad(north.Number, people[0].Id);
        work.AddSquad("Empty");
        var text = ColonySave.Text(colony);
        var loaded = ColonySave.Read(text, Real);
        Assert.Equal(text, ColonySave.Text(loaded));
        Assert.Equal(new[] { people[0].Id, people[3].Id }, loaded.Work!.SquadOf(1)!.Members);

        void Refused(Action<JsonArray> change)
        {
            var save = ColonySave.Write(colony);
            change(save["work"]!["squads"]!.AsArray());
            Assert.Throws<ColonySaveException>(() => ColonySave.Read(save.ToJsonString(), Real));
        }
        Refused(s => s[1]!["number"] = 1);                                              // a number twice
        Refused(s => s[1]!["number"] = 0);
        Refused(s => s[1]!["name"] = "north watch");                                    // a name twice
        Refused(s => s[1]!["name"] = " Empty");                                         // not as the game writes it
        Refused(s => s[1]!["name"] = "");
        Refused(s => s[1]!["members"] = new JsonArray(people[0].Id.Value));             // in two squads
        Refused(s => s[1]!["members"] = new JsonArray(999));                            // no such colonist
    }
}
