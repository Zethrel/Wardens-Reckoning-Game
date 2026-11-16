# Lesson 26e: the Schedules and Work panels

Until now, a colonist's schedule and the kinds of work they may do could only
be changed in code or in the tests. Step 26e adds two panels to the colony
screen, laid out after ChatGPT's mockups:

- **Schedules** (Alt+S or the bar's button): who follows which template, and
  an editor for the templates' 24 hours;
- **Work** (Alt+W): which kinds of work each colonist may do.

## The colony's own templates (`src/Colony/Schedules.cs`)

The templates in `content/schedules.json` belong to the game: "Standard Day" is
protected and can only be copied. A copy belongs to the colony and is kept in
its save. `Work.Schedules` lists both: the content's first, then the colony's.

A new template gets the id `colony_` and the lowest free number:

```csharp
int n = 1;
while (ScheduleOf("colony_" + n) != null)
    n++;
```

Python's `while schedule_of(f"colony_{n}") is not None: n += 1`. Because the
number comes from what exists, not from dice, the same clicks always give the
same ids.

Every change is checked before it is made. A refusal is an `ArgumentException`
with the reason in the player's words ("Late Shift is in use by 2 colonists."),
and the panel shows that message instead of changing anything:

```csharp
try
{
    work.EditSchedule(source.Id, draftName, draftHours);
}
catch (ArgumentException e)
{
    Status(e.Message, true);
}
```

`try ... catch` is Python's `try ... except`. After a change, everyone whose
hours changed thinks again on the next tick (`Urge`), so a new block takes
effect at once; work they put down keeps its progress (Review 32).

The save file's version went from 23 to 24: the templates are saved under
`"schedules"` in `"work"`, and are read before the colonists, since a colonist
may follow one. Older saves are refused, as the project decided until 1.0.

### Two checks added after review

An enum in C# is a number with names on it, and nothing stops code from
writing `(Block)99`: a "block" with no name. So `CheckSchedule` refuses any
hour that isn't one of the five, with `Enum.IsDefined(b)`, and reading a save
does the same (`Enum.TryParse` alone accepts the text `"99"`).

A template's id is written one way only: `colony_` and a whole number from 1
with no leading zero (`Work.IsColonyScheduleId`). Otherwise `colony_7` and
`colony_07` could both be in a save, two names for what the game treats as one
number. The check parses the digits and writes them back: if the result isn't
the same text, the id is refused. In Python that is
`str(int(digits)) == digits`.

## The panels (`src/UI/ColonyScreen.Manage.cs`)

A panel is built from Godot's containers: a `VBoxContainer` stacks things, an
`HBoxContainer` lines them up, and a `GridContainer` with `Columns = 26` wraps
its children into rows of 26 (name, template, 24 hours). Rather than updating
pieces of it, the panel is thrown away and built again after every change
(`ShowManage`): simple, and quick enough for a few colonists.

The template editor keeps a *draft*: a copy of the hours being painted. Only
Apply hands it to the colony. `DraftChanged` compares the draft with what is
saved:

```csharp
saved.Name != draftName || !saved.Hours.SequenceEqual(draftHours)
```

`SequenceEqual` compares two lists item by item (Python's `list(a) == list(b)`).
While there are changes, closing or switching away is refused, so nothing is
lost by accident.
Clicking the template already open does nothing, for the same reason.

Typing a name is the one change that doesn't rebuild the panel: rebuilding
would take the cursor out of the box after every letter. Instead the name box's
`TextChanged` updates the Apply and Discard buttons and the "Unsaved changes"
note in place. Those are made further down in the method, so they are declared
first as `Button? apply = null` and filled in later; the `!` in `apply!` tells
C# "this is set by the time this runs".

Painting by sweeping: pressing the mouse on an hour sets `painting`, and every
hour the mouse then enters is painted too, until the button is let go
(`FollowManage` notices that each frame).

## Exercise

1. Make a template "Night Owl" from Standard Day, paint 22:00 to 06:00 as Work,
   apply it, and give it to one colonist. Watch what they do at 23:00.
2. Try to delete it while they follow it. What does the panel say? Where in
   `Schedules.cs` is that sentence made?
3. In `ColonyScreen.Manage.cs`, change Meals' colour in `BlockColour` to the
   same as Work's. Can you still tell the blocks apart? Why?
4. Forbid Haul for everyone with the column button, and run the colony for an
   hour. What happens to goods that need carrying, and what does Waiting say?
