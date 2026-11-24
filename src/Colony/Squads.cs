// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
namespace WardensReckoning.Colony;

/// <summary>
/// A squad (step 29c, library Review 46 C8): a name the player chose and the colonists in it. A colonist is in at
/// most one squad. A squad is only a roster: being in one changes nothing a colonist does by themselves. The player
/// uses it to put several under command at once, to release them, or to select them on the map.
/// </summary>
public sealed class Squad
{
    internal readonly SortedSet<long> members = new();

    public Squad(int number, string name)
    {
        Number = number;
        Name = name;
    }

    /// <summary>The squad's number: 1, 2, 3... (the lowest free when it was made). Never changes.</summary>
    public int Number { get; }

    /// <summary>The name the player gave it.</summary>
    public string Name { get; internal set; }

    /// <summary>Its colonists, in the order of their numbers.</summary>
    public IReadOnlyList<ColonistId> Members => members.Select(m => new ColonistId(m)).ToList();
}

/// <summary>
/// The colony's squads (step 29c). Every change goes through these methods, which check it; a refusal throws an
/// ArgumentException in the player's words, and changes nothing. Squads change nobody's command: being added to or
/// removed from a squad, or a squad being deleted, leaves each colonist under command or not as they were (the
/// maintainer, 24-11-2026). Only CommandSquad and ReleaseSquad change command.
/// </summary>
public sealed partial class Work
{
    /// <summary>The longest a squad's name may be.</summary>
    public const int SquadNameLength = 32;

    readonly SortedDictionary<int, Squad> squads = new();

    /// <summary>The squads, by number.</summary>
    public IReadOnlyList<Squad> Squads => squads.Values.ToList();

    /// <summary>A squad by its number, or null.</summary>
    public Squad? SquadOf(int number) => squads.GetValueOrDefault(number);

    /// <summary>The squad a colonist is in, or null.</summary>
    public Squad? SquadOf(ColonistId id) => squads.Values.FirstOrDefault(s => s.members.Contains(id.Value));

    /// <summary>A new squad, empty, named `name`, with the lowest number not in use.</summary>
    public Squad AddSquad(string name)
    {
        name = CheckSquadName(name, null);
        int n = 1;
        while (squads.ContainsKey(n))
            n++;
        var squad = new Squad(n, name);
        squads[n] = squad;
        return squad;
    }

    /// <summary>Renames a squad.</summary>
    public void RenameSquad(int number, string name)
    {
        var squad = Existing(number);
        squad.Name = CheckSquadName(name, number);
    }

    /// <summary>Deletes a squad. Its colonists are in no squad then; their command stays as it was.</summary>
    public void RemoveSquad(int number)
    {
        Existing(number);
        squads.Remove(number);
    }

    /// <summary>
    /// Puts a colonist in a squad. One in another squad is moved over (the maintainer, 24-11-2026): the return is
    /// that other squad, or null. Already in this one: nothing changes.
    /// </summary>
    public Squad? AddToSquad(int number, ColonistId id)
    {
        var squad = Existing(number);
        if (!workers.ContainsKey(id.Value))
            throw new ArgumentException("There is no colonist " + id.Value + ".");
        var from = SquadOf(id);
        if (from == squad)
            return null;
        from?.members.Remove(id.Value);
        squad.members.Add(id.Value);
        return from;
    }

    /// <summary>Takes a colonist out of a squad (nothing if they are not in it). Their command stays as it was.</summary>
    public void RemoveFromSquad(int number, ColonistId id) => Existing(number).members.Remove(id.Value);

    /// <summary>Puts a squad's members under command (Command.cs): those not under command yet. Returns the refusals,
    /// in the player's words (a collapsed member, one too hungry...); the others are under command.</summary>
    public List<string> CommandSquad(int number) =>
        Existing(number).Members.Where(id => workers[id.Value].CommandSince == null)
                        .Select(TakeCommand).OfType<string>().ToList();

    /// <summary>Releases the squad's members who are under command.</summary>
    public void ReleaseSquad(int number)
    {
        foreach (var id in Existing(number).Members)
            Release(id);
    }

    /// <summary>A squad from a save (ColonySave checks it first).</summary>
    internal void PutSquad(Squad squad) => squads[squad.Number] = squad;

    Squad Existing(int number) =>
        squads.GetValueOrDefault(number) ?? throw new ArgumentException("There is no squad " + number + ".");

    // The name trimmed, if it may be used for squad `number` (null: a new one): not empty, not too long, not another
    // squad's (in any case).
    internal string CheckSquadName(string name, int? number)
    {
        name = name.Trim();
        if (name.Length == 0)
            throw new ArgumentException("A squad needs a name.");
        if (name.Length > SquadNameLength)
            throw new ArgumentException("A squad's name can be at most " + SquadNameLength + " letters long.");
        if (squads.Values.Any(s => s.Number != number && string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException("There is already a squad called " + name + ".");
        return name;
    }
}
