// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using Godot;

namespace WardensReckoning.UI;

/// <summary>
/// The camera over the map: the mouse wheel zooms towards the mouse, the right or middle mouse button
/// drags the map, and W, A, S, D or the arrow keys move it.
/// </summary>
public partial class MapCamera : Camera2D
{
    readonly int mapSize;
    const float ZoomStep = 1.15f;     // each turn of the wheel
    const float KeySpeed = 600f;      // screen pixels a second

    public MapCamera() : this(0) { }

    public MapCamera(int mapSize) => this.mapSize = mapSize;

    // Whether the player has zoomed or moved the map yet: until then, the whole map is kept in view as the
    // room for it changes (the window resized, the book opened or closed).
    bool touched;

    /// <summary>Where to start (step 44c2b: the colony's world map opens close over the colony), or null: the whole
    /// map in view.</summary>
    public (Vector2 At, float Zoom)? Start { get; init; }

    public override void _Ready()
    {
        if (Start is var (at, zoom))
            Look(at, zoom);
        else
            Fit();
        GetViewport().SizeChanged += () => { if (!touched) Fit(); };
    }

    /// <summary>Puts the middle of the screen over map point `at`, at `zoom` screen pixels a map unit (the colony
    /// screen starts on the founders' carts).</summary>
    public void Look(Vector2 at, float zoom)
    {
        touched = true;
        zoom = Math.Clamp(zoom, Smallest, Largest);
        Zoom = new Vector2(zoom, zoom);
        Position = at;
        Keep();
    }

    // The whole map in view, in the middle.
    void Fit()
    {
        var screen = GetViewportRect().Size;
        float fit = Math.Max(0.01f, Math.Min(screen.X, screen.Y) / Math.Max(1, mapSize));
        Zoom = new Vector2(fit, fit);
        Position = new Vector2(mapSize / 2f, mapSize / 2f);
    }

    float Smallest => Math.Min(GetViewportRect().Size.X, GetViewportRect().Size.Y) / Math.Max(1, mapSize) / 2;
    const float Largest = 96f;        // one map cell 96 screen pixels wide (step 59b, was 40: the maintainer wanted bigger cells)

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton button && button.Pressed)
        {
            if (button.ButtonIndex == MouseButton.WheelUp)
            {
                touched = true;
                ZoomAt(ZoomStep, button.Position);
            }
            else if (button.ButtonIndex == MouseButton.WheelDown)
            {
                touched = true;
                ZoomAt(1 / ZoomStep, button.Position);
            }
        }
        else if (@event is InputEventMouseMotion motion
                 && (motion.ButtonMask & (MouseButtonMask.Right | MouseButtonMask.Middle)) != 0)
        {
            touched = true;
            Position -= motion.Relative / Zoom;
            Keep();
        }
    }

    // Zooms by `factor`, keeping the map point under the mouse where it is on screen.
    void ZoomAt(float factor, Vector2 mouse)
    {
        var before = GetGlobalMousePosition();
        float zoom = Math.Clamp(Zoom.X * factor, Smallest, Largest);
        Zoom = new Vector2(zoom, zoom);
        ForceUpdateScroll();
        Position += before - GetGlobalMousePosition();
        Keep();
    }

    /// <summary>Whether the arrow keys move the map (the colony screen turns this off while building, when they move
    /// the cursor instead).</summary>
    public bool ArrowsMove { get; set; } = true;

    public override void _Process(double delta)
    {
        // While a text box has the keys (the book's search), letters and arrows are typing, not moving the map. The
        // map sits in its own viewport, so the focus is looked for in the window's.
        if (GetTree().Root.GuiGetFocusOwner() is LineEdit)
            return;
        // The arrows move the map unless they have other work: moving the build cursor (ArrowsMove false), or
        // moving between buttons that have the focus. W, A, S and D always move it.
        var move = ArrowsMove && GetTree().Root.GuiGetFocusOwner() is not BaseButton
            ? Input.GetVector("ui_left", "ui_right", "ui_up", "ui_down") : Vector2.Zero;
        // Not with Alt held: Alt+S and Alt+W open the colony's panels (step 26e).
        if (!Input.IsKeyPressed(Key.Alt))
        {
            if (Input.IsKeyPressed(Key.A)) move.X -= 1;
            if (Input.IsKeyPressed(Key.D)) move.X += 1;
            if (Input.IsKeyPressed(Key.W)) move.Y -= 1;
            if (Input.IsKeyPressed(Key.S)) move.Y += 1;
        }
        if (move != Vector2.Zero)
        {
            touched = true;
            Position += move.LimitLength(1) * KeySpeed * (float)delta / Zoom;
            Keep();
        }
    }

    // Keeps the middle of the screen over the map.
    void Keep() => Position = new Vector2(Math.Clamp(Position.X, 0, mapSize), Math.Clamp(Position.Y, 0, mapSize));
}
