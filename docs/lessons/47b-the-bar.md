# Lesson 47b: the bar along the bottom

From the art desk's proposal (adopted 6 December 2026), with the maintainer's change: the colonists sit behind one
button, because more will join later and a button each would push the bar off the screen.

The bar is now two rows, 48 pixels high at 100%:

- **Above:** Pause, the six speeds, **Build B**, **Waiting J**, **Colony ▾** (Schedules, Work, Squads), **World M**,
  **Trees**, and **Colonists (3) ▾**.
- **Below:** the date and time, the keys (Space, 1–6), and the newest news (or "Paused: …" when an alert paused the
  game).

## A button that opens a list: `MenuButton`

```csharp
var colonyMenu = MenuOnBar(row, "Colony ▾", "Schedules, work and squads");
colonyMenu.GetPopup().AddItem("Schedules   Alt+S", 0);
colonyMenu.GetPopup().IdPressed += id => ToggleManage(id switch { 0 => Manage.Schedules, 1 => Manage.Work, _ => Manage.Squads });
```

A `MenuButton` opens its `PopupMenu` when pressed. Each item has a number (its *id*); `IdPressed` says which was
chosen. `▾` is the small ▾ triangle, written as its Unicode number so the source file stays plain.

## A list made as it opens: the Colonists

```csharp
colonistsMenu.AboutToPopup += FillColonists;
```

`AboutToPopup` fires just before the list shows, and `FillColonists` makes it again then, so a colonist who joined a
moment ago is in it. Each line is their name and what they are doing. Someone under command gets a pennant (⚑) in
front, and the button counts them: "Colonists (3) ⚑1 ▾". The pennant is a shape as well as a colour, so it reads for
everyone.

Choosing one picks them, as their button did before. Tab still goes to the next colonist.

## One small trap

The command panel (bottom left) is made *before* the bar, and it asked the Colonists button for its count straight
away, when there was no button yet: a `NullReferenceException`. `ShowColonistCount` now returns when the button
doesn't exist yet:

```csharp
if (colonistsMenu == null)
    return;
```

## Exercise

1. Add a fourth item to the Colony menu: `"World   M"`, with id 3, opening the world map. (`IdPressed` gets 3; add a
   case for it.) Is it useful there as well as on the bar?
2. In `FillColonists`, show only the name, without what they're doing. Which do you prefer?
