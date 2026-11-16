# Lesson A4: colonists as figures

Until now the colony drew each colonist as a circle. Step A4 draws them as
the Style I humans from the asset preview: small pictures standing on their
feet. This is still a trial, not adopted art; the circles come back when you
zoom far out.

## One loader for two screens

The preview and the colony both need the same pictures, so loading them moved
into one class, `src/UI/StyleIArt.cs`. Making one is a single line:

```csharp
figures = new StyleIArt(new[] { Appearance.Reference });
```

`new[] { ... }` is a C# array (Python's list). The list says which skins to
make: the colony only needs the art's own skin, the preview makes two.
Inside, the constructor loads every garment, reads each build's
`skin_shades.json`, and shifts the skin once per skin (`Appearance.Shift`,
lesson A3). Anything it can't read goes into `Missing`, and drawing just
leaves that picture out.

Drawing a figure is five pictures into one rectangle:

```csharp
foreach (var texture in Layers(build, outfit, skin))
    if (texture != null)
        canvas.DrawTextureRect(texture, rect, false, modulate ?? Colors.White);
```

`modulate ?? Colors.White` means "the tint given, or white if none was"
(Python: `modulate if modulate is not None else WHITE`). White leaves the
picture as it is; grey darkens it.

## Who looks like what

The colony has no appearance for its colonists yet: no build, no hair, no
clothes. Rather than add one to the simulation and the save files, the look
comes from something every colonist already has and keeps: their number.

```csharp
public static string StarterBuild(ColonistId id) => id.Value % 2 == 0 ? "male" : "female";
```

`%` is the remainder, as in Python. Odd numbers are drawn female, even
numbers male. The number is saved, so a colonist looks the same after a
reload, and any colony of two or more shows both builds. Everyone wears the
starter outfit (`StyleIArt.Starter`): the wrap, the rust trousers, the boots
and copper hair.

## Standing, lying, and being clicked

`DrawColonistBody` in `ColonyView.cs` draws the figure into a rectangle 1
tile wide and 1.5 high whose bottom edge sits on the colonist's position. The
colonists are still sorted with the trees by where their feet are (lesson
27b), so a crown in front covers them.

A collapsed colonist lies down:

```csharp
DrawSetTransform(at + new Vector2(0, -0.25f), -Mathf.Pi / 2, Vector2.One);
```

`DrawSetTransform` moves and turns everything drawn after it. `-Mathf.Pi / 2`
is a quarter turn (90 degrees, in radians) to the left, so the head points
left. The figure is drawn grey, and the transform is reset afterwards.

The ring under a picked colonist is a circle squashed to half its height
(the `0.5f` in `new Vector2(1, 0.5f)`), so it lies flat round the feet.

A circle could be clicked anywhere near its middle. A figure is tall, so a
click on the head has to count too. `Inspect.FigureBox` gives the box a figure
covers: standing, 1 wide and 1.5 tall on the feet; lying, 1.5 wide and 1 tall.
`Inspect.WorkerUnder` (in `src/Colony`, with tests) goes through the figures
from the one drawn last to the first and picks the first whose box covers the
point: the one drawn last is the one in front.

Two details came from Codex's review of this step:
- It uses where each colonist is *drawn*, not where the simulation has them.
  Between two ticks a walking colonist is drawn part of the way along
  (`DrawnAt`), so the two can differ by a fraction of a tile. `ColonyView`
  passes its own positions and drawing order in:

  ```csharp
  Inspect.WorkerUnder(c, x, y, w => { var at = DrawnAt(w); return (at.X, at.Y); }, order);
  ```

  `w => ...` is a small function written in place (Python's `lambda w: ...`).
- A collapsed colonist is picked, and faded under trees, by their lying box.

If no figure covers the point, the nearest feet within reach win, as before.

## Exercise

1. In `Appearance.StarterBuild`, swap `"male"` and `"female"`. Run the colony:
   who changed, and does a reloaded save still match?
2. Change `StyleIArt.Starter` to the short top and blue trousers
   (`"short_upper"`, `"runtime_blue_lower"`). Which colonists change?
3. In `DrawColonistBody`, change `-Mathf.Pi / 2` to `Mathf.Pi / 2`. Which way
   does a collapsed colonist lie now?
4. In `ColonyView.DrawEverything`, change `bool asFigures = pictures && ...`
   to `bool asFigures = false && ...`. What do you see, and what happens when
   you click a colonist's head? Why?

Put each change back afterwards.
