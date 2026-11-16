// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
namespace WardensReckoning.Colony;

/// <summary>
/// Schedule templates the player makes (step 26e; Daily Life §4: "reusable customisable schedule templates" of the
/// five blocks). The content's templates (content/schedules.json, "Standard Day") are protected: they can be copied,
/// not changed (the maintainer, 16-11-2026). A copy belongs to the colony and is kept in its save.
///
/// A change takes effect at once: everyone whose template changed, or who was given another, thinks again on the next
/// tick (as with any interruption: work put down keeps its progress, Review 32).
/// </summary>
public sealed partial class Work
{
    /// <summary>The longest a template's name may be.</summary>
    public const int ScheduleNameLength = 32;

    // The colony's own templates, by id ("colony_1", "colony_2"...).
    readonly SortedDictionary<string, Schedule> ownSchedules = new(StringComparer.Ordinal);

    /// <summary>Every template: the content's first (in their order), then the colony's (by number).</summary>
    public IReadOnlyList<Schedule> Schedules =>
        content.Schedules.Values.Concat(ownSchedules.Values.OrderBy(s => Number(s.Id))).ToList();

    /// <summary>The colony's own templates, for the save.</summary>
    public IReadOnlyCollection<Schedule> OwnSchedules => ownSchedules.Values;

    /// <summary>Whether a template is the content's, so it can't be changed or deleted, only copied.</summary>
    public bool Protected(string id) => content.Schedules.ContainsKey(id);

    /// <summary>A template by its id, the content's or the colony's; null if there is none.</summary>
    public Schedule? ScheduleOf(string id) =>
        content.Schedules.TryGetValue(id, out var given) ? given : ownSchedules.GetValueOrDefault(id);

    /// <summary>How many colonists follow a template.</summary>
    public int UsersOf(string id) => workers.Values.Count(w => w.Schedule == id);

    /// <summary>A template of the colony's from a save.</summary>
    internal void PutSchedule(Schedule schedule) => ownSchedules[schedule.Id] = schedule;

    /// <summary>
    /// A new template of the colony's, named `name`, with the 24 `hours`. Its id is "colony_" and the lowest number not
    /// in use. Refused (ArgumentException, in the player's words) if the name is empty, too long or already taken (in
    /// any case), or the hours are not 24.
    /// </summary>
    public Schedule AddSchedule(string name, IReadOnlyList<Block> hours)
    {
        name = CheckSchedule(name, hours, null);
        int n = 1;
        while (ScheduleOf("colony_" + n) != null)
            n++;
        var schedule = new Schedule("colony_" + n, name, hours.ToArray());
        ownSchedules[schedule.Id] = schedule;
        return schedule;
    }

    /// <summary>Changes a template of the colony's: its name and hours. Everyone following it thinks again on the
    /// next tick. Refused for a content template (protected) and as AddSchedule refuses.</summary>
    public void EditSchedule(string id, string name, IReadOnlyList<Block> hours)
    {
        if (Protected(id))
            throw new ArgumentException(content.Schedules[id].Name + " can't be changed; make a copy to change.");
        if (!ownSchedules.ContainsKey(id))
            throw new ArgumentException("There is no schedule \"" + id + "\".");
        name = CheckSchedule(name, hours, id);
        ownSchedules[id] = new Schedule(id, name, hours.ToArray());
        foreach (var w in workers.Values.Where(w => w.Schedule == id))
            Urge(w);
    }

    /// <summary>Deletes a template of the colony's that nobody follows. Refused for a content template and for one in
    /// use, with how many use it.</summary>
    public void RemoveSchedule(string id)
    {
        if (Protected(id))
            throw new ArgumentException(content.Schedules[id].Name + " can't be deleted.");
        if (!ownSchedules.TryGetValue(id, out var schedule))
            throw new ArgumentException("There is no schedule \"" + id + "\".");
        int users = UsersOf(id);
        if (users > 0)
            throw new ArgumentException(schedule.Name + " is in use by " + users + (users == 1 ? " colonist." : " colonists."));
        ownSchedules.Remove(id);
    }

    // The name trimmed, if it and the hours may be used for template `id` (null: a new one).
    string CheckSchedule(string name, IReadOnlyList<Block> hours, string? id)
    {
        name = name.Trim();
        if (name.Length == 0)
            throw new ArgumentException("A schedule needs a name.");
        if (name.Length > ScheduleNameLength)
            throw new ArgumentException("A schedule's name can be at most " + ScheduleNameLength + " letters long.");
        if (Schedules.Any(s => s.Id != id && string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException("There is already a schedule called " + name + ".");
        if (hours.Count != Calendar.HoursPerDay)
            throw new ArgumentException("A schedule has " + Calendar.HoursPerDay + " hours.");
        // An enum can hold any number, not only the five named blocks: (Block)99 is allowed by C#, so check.
        if (hours.Any(b => !Enum.IsDefined(b)))
            throw new ArgumentException("Every hour must be one of the five blocks: sleep, work, meals, recreation or flexible.");
        return name;
    }

    /// <summary>
    /// Whether `id` is written as the colony's own templates are: "colony_" and a whole number from 1 up, with no
    /// leading zero and nothing else ("colony_7", not "colony_07", "colony_0", "colony_x" or "colony_99999999999").
    /// One way to write each number, so two ids can never mean the same template.
    /// </summary>
    public static bool IsColonyScheduleId(string id)
    {
        const string prefix = "colony_";
        if (!id.StartsWith(prefix, StringComparison.Ordinal))
            return false;
        string digits = id[prefix.Length..];
        return int.TryParse(digits, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int n)
               && n > 0 && n.ToString(System.Globalization.CultureInfo.InvariantCulture) == digits;
    }

    // "colony_12" → 12, for ordering.
    static int Number(string id) => int.TryParse(id.AsSpan(id.LastIndexOf('_') + 1), out int n) ? n : int.MaxValue;
}
