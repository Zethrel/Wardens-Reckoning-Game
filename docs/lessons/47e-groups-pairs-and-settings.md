# Lesson 47e: groups, pairs, and the settings in rows

Step 47e finishes the art desk's proposal (adopted 6 December 2026) with four smaller changes.

## The build panel in groups (`ColonyScreen.Build.cs`)

The panel now lists its tools under four headings: **CONTAINERS**, **BUILDINGS**, **ZONES** and **ORDERS**. A
heading is a label in small brass capitals (`Ledger.Heading`), not a button, so the arrow keys skip it and go from
the last button of one group to the first of the next.

Which pieces are containers is not a list somebody keeps: a piece that holds something is one. That's a new property
on `PieceKind` (in `src/Colony/Content.cs`):

```csharp
public bool IsContainer => HoldsLitres > 0;
```

`=>` here makes a property that is worked out each time it's asked, from `HoldsLitres` (how many litres the piece
holds, from `content/construction.json`). Today that is the barrel, the crate and the wash basin. A new piece in the
content that holds litres turns up under Containers by itself.

`Tools()` then goes through the pieces twice, once for the containers and once for the rest:

```csharp
foreach (var (id, piece) in pieces.Where(p => p.Value.IsContainer))
    yield return new Tool(id, piece.Name, PieceShape(id, piece), "Containers");
```

`yield return` hands out one tool at a time, in order; the panel takes them as they come and puts a heading wherever
the group changes.

## Each waiting reason with its own Go to (`ColonyScreen.WaitingList`)

Before, the waiting list (J) wrote the reasons as lines and then, separately, a column of "Go to" buttons under them.
With several things waiting you had to count down to find the right button. Now each thing that waits is a little
box of its own in the command area: its name and place, the reason in faded words, and its own **Go to** under it,
then a line to the next one.

They're made again only when what they say changes (the *signature*, a string made of every place and reason), so a
button is never replaced under the mouse while you press it.

## The settings in rows (`SettingsPanel.cs`)

The settings were a column of labels and sliders with long sentences. Now they're laid out as the art desk's mockup
shows: the name on the left, the control on the right, a slider's value after it, and **Done** in filled brass at the
bottom right (× and Esc close it too). The long explanations moved into tooltips: hover over a setting's name.

The rows line up because they're in a `GridContainer` with three columns:

```csharp
grid = new GridContainer { Columns = 3 };
```

A GridContainer puts its children in order, left to right, and starts a new row every three. So each row adds exactly
three things: the name, the control, and the value (or an empty `Control` as a placeholder, for the check boxes).
Three small methods do that: `Row`, `Slider` (a row with a value that follows the slider) and `OnOff` (a check box
that says **On** or **Off** in words, not with the box alone).

"Done" is filled brass through a new helper, `Ledger.Chosen(button)`, which the founding offer's "Found a colony here"
now uses too: one place says what "the chosen action" looks like.

## The rumours book (`BookPanel.cs`, `MapScreen.RumourLines`)

In the hidden world the book holds only the founders' rumours. They used to be one block of text with bullets. Now
the book gets them as records, one a founder:

```csharp
public sealed record Rumours(string Name, string From, IReadOnlyList<string> Said);
```

and lays each out as the founding offer does: the name, where they came from in faded words, and each report in
quotation marks. The reminder that rumours may be out of date or wrong stays above them, in the warning colour, while
the founders scroll under it.

The world map's note (for example why a year can't be shown) was the last orange word left; it now uses
`Ledger.Warning`, the light beige of the art desk's warning.

## A stray "!" (`Founders.Sentence`)

The rumours book showed one report as *"A hoard lies untouched in ruins in the north-west of the world!, so a drunk at
an inn told me."* The bandits' lies in `content/rumours.json` end with "!", and the teller's words were wrapped around
them. Now the "!" stays only when the claim ends the sentence:

```csharp
if (said.EndsWith('!') && !claim.Certainty.EndsWith("{0}"))
    said = said[..^1];
```

`said[..^1]` is the text without its last character (`^1` counts from the end). A test in `FoundersTests` holds both
cases.

## The small house stuttered (step 47e2, `Work.Check` in `Build.cs`)

Dragging the small house over the map made the game stutter. Each time the mouse reached another tile, every piece
of the house was checked, and the check asked how far each colonist would have to *walk* to it, only to see whether
anyone could get there at all. Working out a walk is a search over the whole ground, and a new tile means new
searches: about 200 ms a tile on a 256 by 256 ground, measured in the cloud.

Whether a way exists at all is already known from the *areas* (lesson 22): `Ground.CanReach` answers it by looking
up two numbers, with the same answer. Now the check asks that instead, and the same measurement gives about 0.1 ms
a tile.

## Placing it stuttered too (step 47e3, `Work.NoneCanReach`)

Outside the editor, dragging was smooth (the editor's debugger had added its own share), but clicking to place the
house still hitched. Planning the house checked each piece again, and then `Supply` asked, for each of its twenty
new pieces, whether any colonist could walk there, by working out a way to each: about 670 ms in one click,
measured in the cloud.

Those questions now go through one small method, used by the placing checks, felling and `Supply`:

```csharp
bool NoneCanReach(double x, double y)
```

It asks the areas, as 47e2 did, so placing the house takes under a millisecond. The ways themselves are still
worked out, but later, one at a time, when a colonist first sets off to a new piece (about 40 ms each in the cloud,
spread over minutes of play).

## Exercise

1. In `SettingsPanel._Ready`, change `Columns = 3` to `Columns = 2`. What happens to the rows, and why? Put it back.
2. In `Content.cs`, change `IsContainer` to `HoldsFood`. Which pieces move between Containers and Buildings? Run
   `dotnet test`: which test tells you, and what does it say? Put it back.
