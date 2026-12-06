# Lesson 46: choosing the window's size

The maintainer's decision of 6 December 2026: the window's size is a choice in Settings, from 1280 × 720 up to
2560 × 1440. Fullscreen uses the screen's own size. A bigger window shows more of the map; the text stays the same
size, and Interface size (75% to 200%) is still there to make it bigger.

## The setting: `src/UI/Settings.cs`

```csharp
public static readonly (int Width, int Height)[] WindowSizes = { (1280, 720), (1600, 900), (1920, 1080), (2560, 1440) };
public static (int Width, int Height) WindowSize { get; set; } = (1280, 720);
```

`(int Width, int Height)` is a *tuple* with named parts, like a small Python `NamedTuple`: `WindowSize.Width` reads
one part. It's saved in settings.cfg as text, "1600x900", and read back by looking it up in `WindowSizes`:

```csharp
WindowSize = WindowSizes.FirstOrDefault(s => s.Width + "x" + s.Height == size, WindowSizes[0]);
```

`FirstOrDefault(test, fallback)` gives the first that passes the test, or the fallback (the smallest) if none does,
so a damaged settings file can never give a strange size.

## Putting it into effect: `Settings.Apply`

```csharp
var usable = DisplayServer.ScreenGetUsableRect(DisplayServer.WindowGetCurrentScreen());
var size = new Vector2I(Math.Min(WindowSize.Width, usable.Size.X), Math.Min(WindowSize.Height, usable.Size.Y));
if (tree.Root.Size != size)
{
    tree.Root.Size = size;
    tree.Root.Position = usable.Position + (usable.Size - size) / 2;
}
```

- The *usable* part of the screen is what the taskbar leaves. A window bigger than that is made to fit.
- `tree.Root` is the game's own window. Setting its size resizes both the window and everything the game draws in it.
  (The first try set the window through `DisplayServer` directly: the window grew, but the game kept drawing at
  1280 × 720 inside it.)
- The new window is centred on the screen.

## Inside the editor (step 46c)

Started from the Godot editor, the game runs inside the editor's Game tab, and the editor decides its size. Resizing
it from the game did nothing visible and, worse, left Godot unsure where clicks landed (founding stopped working until
a restart). So `Apply` now leaves the size alone when `Engine.IsEmbeddedInEditor()` is true, and Settings greys the
choice out with the reason in its tooltip. Run the game on its own (the console exe with `--path .`) to use it.

## Exercise

1. Add 3840 × 2160 to `WindowSizes`. Build and open Settings: the new size is in the list. On a smaller screen,
   choosing it gives a window that fits the screen instead.
2. Set the window to 1920 × 1080 and Interface size to 150%. Then try 1280 × 720 with 100%. Which is easier to read?
