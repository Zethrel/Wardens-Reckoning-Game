# Lesson 42: the colony joins the world's years

From library Review 56 (adopted 5 December 2026). Until now a colony lived on its own "Year 1", and the world only
moved when you ran years on the map. Now the colony lives in the world's time: founded in a world whose history ends
in year 300, its first year is 301, and every time the colony reaches a new year, the world runs the year just lived.
Nothing passes between them yet: the world doesn't know the colony is there.

## Showing the world's year: `Moment.Shown` in `src/Colony/Calendar.cs`

```csharp
public string Shown(int yearsBefore) => Date(yearsBefore) + ", " + Clock[..5];

string Date(int yearsBefore) =>
    Ordinal(DayOfMonth) + " of " + Calendar.MonthNames[Month - 1] + ", Year " + (Year + yearsBefore).ToString(...);
```

The colony's clock is unchanged: a tick still counts seconds from the colony's own Year 1. Only what is *shown*
gets the world's years added. That keeps every rule that uses dates (seasons, schedules, spoilage) exactly as it
was. `Clock[..5]` is a slice, like Python's `clock[:5]`: "08:00:05" becomes "08:00".

## The world beside the colony: `src/Colony/Colony.cs`

```csharp
public Game? World { get; private set; }
public int YearsBefore { get; private set; }

public void Join(Game? game, int worldYear) { ... World = game; YearsBefore = worldYear; }
```

`Game` is the history's game from `src/Sim`: every faction, town and war, stepped a year at a time by
`YearCore.RunYear`. `{ get; private set; }` means anyone can read it, but only `Colony` itself can change it.

The world turns in `Run`, which moves the colony on one tick at a time:

```csharp
Now = Now.After(1);
if (World != null && Now.Tick % Calendar.TicksPerYear == 0)
    YearCore.RunYear(World);
```

`%` is the remainder, as in Python. A tick that divides evenly by the ticks in a year is midnight on the first day
of a year. At that moment the world runs the year that just ended: at the start of 302, it runs 301. One world year
took 25 to 47 ms in the cloud, so it's a short pause once every 336 game days.

`Join` checks that the two agree: the world's last year must be the colony's year minus one. If a save says
otherwise, it's refused rather than played on wrong.

## Saving the world inside the colony: `ColonySave` and `SaveFile`

A colony save (now version 34) gets a new part:

```json
"world": { "years_before": 300, "game": { ...everything a game save holds... } }
```

`SaveFile` used to write a game straight into a file. It's now split in two: `ToJson(game)` builds the JSON, and
`Write(path, game)` puts it in a file. Reading is split the same way (`FromJson`). The colony save uses the JSON
halves, so the world sits inside the colony's save, under its checksum and backup. For world 7 the save grows from 19 KB to 3.4 MB (colony saves are written indented), and writing it takes about 91 ms in the cloud.

Like a game save, the world's part names the export it came from, by its full path, and doesn't copy it. If the
export has moved or been deleted, the colony is refused: "its world could not be read: the world this game was
played on is no longer at ...".

Older colony saves (version 33) are refused, as at every version change before release 1.0.

## Looking at the world: "World map"

With "Show the whole world" on, the in-game menu (Esc) has "World map". It opens the map screen with a `back`
action: `MapScreen(main, world, game, "", true, back)`. When `back` isn't null, the screen is look-only. Play,
Next year and founding are gone, there's a Back button, and Esc goes back. It sits on canvas layer 20, above the
menu's layer 10, and runs while the colony is paused (`ProcessMode = Always`).

## Exercise

1. In `WorldYearsTests.cs`, find `The_world_runs_the_year_just_lived_at_midnight_on_new_years_day_and_not_before`.
   Change `colony.Run(59);` to `colony.Run(60);` and run `dotnet test tests --filter WorldYears`. Which line fails,
   and why? (The 60th second *is* midnight.) Put it back.
2. In `Calendar.cs`, change `Clock[..5]` to `Clock`. Build and found a colony: the bar is unchanged (it already
   shows seconds), but which tests fail? Read one message. Put it back.
3. Found a colony with "Show the whole world" on, then press Esc and open "World map". Read the year on the year
   bar. After the colony's first new year, look again: the slider goes one year further.
