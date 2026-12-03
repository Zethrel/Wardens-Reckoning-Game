# Lesson 33: the starting season

From library Review 50 (adopted 3 December 2026): the player picks the season the colony starts in. Some players
want a winter start as a test of how well they know the game, as in Dwarf Fortress and RimWorld. It also makes
winter quick to check.

## When a colony begins: `Founding.Start` in `src/Colony/Founding.cs`

```csharp
public static Moment Start(int season)
{
    if (season is < 0 or >= 4)
        throw new ArgumentOutOfRangeException(nameof(season), season, "a season is 0 (spring) to 3 (winter)");
    return new Moment(Calendar.TickOf(1, 1 + season * Calendar.MonthsPerSeason, 1, 8, 0));
}
```

- Seasons are numbered as `Calendar.SeasonNames`: 0 spring, 1 summer, 2 autumn, 3 winter.
- Each season is 3 months (`Calendar.MonthsPerSeason`), so its first month is `1 + season * 3`: 1, 4, 7, 10.
- `Calendar.TickOf(year, month, day, hour, minute)` turns a date into the game's clock, the seconds since the very
  beginning.
- `season is < 0 or >= 4` is a C# *pattern*, the same as `season < 0 or season >= 4` in Python. Nothing outside 0
  to 3 gets through: it throws.

Nothing else had to change. Freezing water (in a cold biome, in months 10 to 12) and how long food keeps both ask
the clock what month and season it is, so a colony that starts in month 10 freezes and keeps food as winter from the
first day.

## The choice: `MapScreen.OpenSite`

```csharp
var season = new OptionButton();
foreach (string name in Calendar.SeasonNames)
    season.AddItem(name);
season.Selected = 0;
```

An `OptionButton` is Godot's drop-down list. Its items are numbered in the order they are added, so the item number
is the season number, and `season.Selected` goes straight to `main.FoundColony(world, site, season.Selected)`.

The offer also says "Its water freezes in winter." when the site's biome is one of `needs.json`'s cold biomes, so
you know before founding whether a winter start will bring ice. `main.Content` reads the content once and keeps it.

For testing: `-- --found <site> --season 3` founds a colony in winter without the menu.

## Exercise

1. Make the game start in autumn by default: which number goes in `season.Selected`?
2. Change the start from 08:00 to 06:00. Run `dotnet test`: which test notices?
3. In `content/needs.json`, take the site's biome out of the cold biomes (or add one), and look at the founding offer:
   the freezing line should come and go.

Run `dotnet test` after each change.
