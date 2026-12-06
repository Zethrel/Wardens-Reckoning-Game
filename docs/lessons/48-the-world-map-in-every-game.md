# Lesson 48: the world map in every game

Step 48 builds library Review 59 (adopted 6 December 2026): the world map is on the colony's bar in every game, and
"Show the whole world" is a setting you can turn on and off.

## What the colony knows (`src/Colony/WorldKnowledge.cs`)

A colony keeps what it knows of the world in a `WorldKnowledge`: whether the whole world is shown, and the factions
and towns it has discovered (none yet: discovering comes with expeditions). `Whole` used to be fixed when the colony
was founded:

```csharp
public bool Whole { get; }
```

A property with only `get` can be set in the constructor and never again. Now it has `set` too:

```csharp
public bool Whole { get; set; }
```

so the settings can change it. What was discovered is kept in `Factions` and `Towns` either way, so turning the
whole world off goes back to exactly what the colony found. A new test in `HiddenWorldTests` turns it on, saves,
turns it off, saves again, and checks a discovered faction is still known.

## Passing "how to read it, how to change it" (`WholeWorldChoice`)

The settings panel doesn't know whether it was opened from the world map, from a colony, or from the main menu. So
whoever opens it hands it a small record:

```csharp
public sealed record WholeWorldChoice(Func<bool> Get, Action<bool> Set);
```

`Func<bool>` is "a method that takes nothing and gives back a bool"; `Action<bool>` is "a method that takes a bool
and gives nothing back". The colony fills them like this:

```csharp
new WholeWorldChoice(() => Colony.Knowledge.Whole, on => { Colony.Knowledge.Whole = on; ... })
```

`() => ...` and `on => ...` are *lambdas*: small methods written in place. The panel just calls `whole.Get()` and
`whole.Set(true)`, without knowing what they touch. From the main menu there's no game, so it's given `null`, and the
row changes the choice for new games instead (`Settings.ShowWholeWorld`).

## Asking once (`SettingsPanel.WholeWorldRow`)

Turning it on in a game opens a `ConfirmationDialog`, a small Godot window with OK and Cancel, saying the warning
from Review 59. **Show it** sets the game's choice; **Cancel** puts the check box back without telling anyone:

```csharp
box!.SetPressedNoSignal(false);
```

`SetPressedNoSignal` changes the box without firing its `Toggled` event, so cancelling doesn't count as turning it off.

## The colony's world map (`MapScreen`, `MapView`)

From a colony the map now shows a brass square where the colony is (`MapView.Home`) and no founding sites
(`MapView.Sites = false`): you can't found a second colony from there. With the world hidden it shows only the land,
and the book (B) holds the colony's own founders and what they told, made by `ColonyScreen.FoundersTold`.

On the world map before founding, the screen is made again when the settings close if the choice changed
(`Main.ShowWorld`), with the same `FoundingSeed`, so the founders stay the same people.

## Exercise

1. In `MapView.DrawTowns`, draw the colony's square in `Ledger.Parchment` instead of `Ledger.Brass`. Which is easier to
   find on the map? Put back the one you like.
2. In `SettingsPanel.WholeWorldRow`, change `OkButtonText = "Show it"` to your own words, run the game, and turn the
   whole world on from a colony's Esc menu.
