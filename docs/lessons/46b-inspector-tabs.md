# Lesson 46b: the inspector in tabs

The maintainer's decision of 6 December 2026: the colonist card was a wall of text, so it now has three tabs. **Now**
shows what they're doing, their needs, where they are and what they carry. **Skills** gives one short line per skill.
**Past** shows a founder's home and what they told. U turns to the next tab.

## The tabs: an enum, `src/UI/ColonyScreen.cs`

```csharp
enum CardTab { Now, Skills, Past }
CardTab cardTab = CardTab.Now;
```

An `enum` is a fixed set of named values, like Python's `class CardTab(Enum)`. The buttons are made in a loop over
`Enum.GetValues<CardTab>()`, one per value, and pressing one sets `cardTab` and draws the card again.

`ShowCard` then draws only the chosen tab:

```csharp
switch (cardTab)
{
    case CardTab.Skills: ShowSkills(card); break;
    case CardTab.Past: ShowPast(card); break;
    default: ShowNow(card); break;
}
```

The Past tab only exists for a founder: its button is hidden for anyone else, and a card showing Past switches back
to Now when you pick someone without a past.

## One short line a skill: `Inspect.ShortSkill` in `src/Colony/Inspect.cs`

```csharp
var m = Regex.Match(text, @"^(?<rank>[^,]+), works at (?<pace>\d+)% of the usual pace(?:; (?<feel>enjoys|dislikes) it)?(?<rest>.*)$");
```

A *regular expression* finds the parts in "Novice, works at 70% of the usual pace; enjoys it". `(?<rank>...)` names a
part, as Python's `(?P<rank>...)` does. The result is "Novice · 70% · enjoys". Anything that doesn't fit the pattern
is kept as it is, so a new kind of line is never lost. The full words are in the line's tooltip.

It lives in `src/Colony` (no Godot), so `InspectorTabsTests` can check it on every real skill line.

## Exercise

1. Change the order of the enum to `{ Skills, Now, Past }`. Build: which tab is first, and which one opens? Why?
   (`cardTab` starts as `CardTab.Now`, wherever it stands.) Put it back.
2. In `ShortSkill`, show the pace as "70% pace". Run `dotnet test tests --filter InspectorTabs`: what fails? Change
   the test's expected values to match your new wording.
