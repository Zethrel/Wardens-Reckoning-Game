# Lesson 56: music

Library Review 64 decided how the game's sound works; this step plays its music: the twelve tracks in
`assets/music/`. Ambience (step 57) and work sounds (step 58) follow when they are recorded.

The music code was first written as a test, outside the steps; this step reviewed it, moved the choosing of tracks
into plain .NET with tests, and added the volumes.

## Choosing a track (`src/Colony/Soundtrack.cs`)

`Soundtrack.Tracks` lists the tracks by number, each with its title and its file. `Eligible` says which may play next:

```csharp
if (hour >= dawn && hour < dusk)
{
    int own = season == 0 ? Morning : 4 + season;   // summer 5, autumn 6, winter 7
    return new[] { Morning, 1, 2, own, own };
}
```

By day that is the three day tracks and the season's own track **twice**: listing a track twice makes it twice as
likely when one is picked at random, the simplest kind of weighting. (In spring the season's own is A Bright Morning,
which then counts three times.)

`Pick` takes those, drops the ones whose file is missing, and drops the track that played last if another may play:

```csharp
var there = eligible.Where(available).ToArray();
var others = there.Where(t => t != last).ToArray();
var from = others.Length > 0 ? others : there;
return from[dice.Next(from.Length)];
```

`available` is a `Func<int, bool>`: a function given as a value, as Python passes a function to `filter`. The game
passes "is this track's file loaded"; the tests pass `_ => true` (every track) or `t => t == 2` (only track 2).

The dice are the music's own, seeded from the colony's seed. The game's rule is that the same save and the same
decisions always play out the same, so nothing the music does may take a number from the game's dice.

## Playing it (`src/UI/SessionMusic.cs`)

`Main.ShowColony` makes one `SessionMusic` when a colony is opened and keeps it while the screen changes between home,
a site and the world map, so a track is not cut off by moving about. Each frame (`_Process`), it:

1. measures the real time since the last frame, in seconds (`Time.GetTicksUsec`, the computer's clock, not the game's);
2. if the game is not paused, counts the gap down, starts the next track when it is over, or fades to a new one if the
   player's focus changed (`ColonyScreen.MusicFocus`: the colony, or a party out);
3. moves each of its two players' volume a little toward where it should be: that is the fade.

Volume in sound is measured in decibels, which go by ratios: `20 * Math.Log10(gain)` turns a share (1 is full, 0.5
half) into decibels (0 dB full, about -6 dB half). Paused, the music plays at 35 % (`PausedGain`).

## Volumes (`Settings.ApplyVolumes`)

Godot mixes sound in **buses**. `default_bus_layout.tres` adds a Music bus beside the Master bus. Settings has a Master
volume and a Music volume; each sets its bus's volume, so a fade in `SessionMusic` and the player's volume never fight.

## The test menu (`ColonyScreen.Music.cs`)

Only in debug builds (Review 64 H12), and only when the game runs from the editor or with `--music-test`: a "Music
test" menu on the bar to play any track, try the combat loop (which holds play at ×1 while it plays, as combat will),
pretend a caravan arrived (Room by the Fire), or skip the quiet gap.

## Exercise

1. In `src/Colony/Soundtrack.cs`, change `ShortestGap = 180, LongestGap = 300` to `ShortestGap = 20, LongestGap = 30`.
2. Run the tests: `dotnet test`. One fails: `Gaps_are_three_to_five_minutes` checks the rule. Read its message.
3. Build and run the game with `--music-test` and listen: the tracks now come every half minute or so. Put the values
   back, and the test passes again.
