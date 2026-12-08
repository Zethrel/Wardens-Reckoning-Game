// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using Godot;

namespace WardensReckoning.UI;

/// <summary>
/// The world map's markers (adopted by the maintainer on 7 December 2026: the art desk's map markers, revision 2's
/// 16-pixel pictures with version 1's 32- and 64-pixel ones; `assets/markers/<size>/`): your colony (M1), your parties
/// (M2), where they head (M3), the cell being picked (M5) and the founding sites (M6), plus the routes (M4), which
/// are drawn as lines, not pictures.
///
/// The pictures are drawn at their own size on screen, one picture pixel to one screen pixel, never stretched: a
/// 16-pixel picture stays 16 pixels however far the map is zoomed. Zooming in far enough switches to the 32- and then
/// the 64-pixel pictures (`BucketFor`). So everything here is in **screen pixels**; MapView turns map cells into
/// screen pixels before it asks for a marker.
///
/// Each picture stands on its anchor: the middle of its bottom row (the picture grows upward from the point it
/// marks), except the picking brackets (M5), whose anchor is their middle.
/// </summary>
public static class MapMarkers
{
    /// <summary>The three sizes of picture, in pixels.</summary>
    public static readonly int[] Sizes = { 16, 32, 64 };

    // The art desk's first rule (MARKER_NOTES.md): 16 px up to 4 screen pixels a map cell, 32 px up to 16, then 64.
    const float To32 = 4, To64 = 16;
    // Near a boundary the size only changes once the zoom is a tenth past it, so a small scroll back and forth doesn't
    // make the markers flicker between two sizes (hysteresis).
    const float Margin = 1.1f;

    /// <summary>The picture size for `pixelsPerCell` (how many screen pixels one map cell is), given the size used
    /// until now.</summary>
    public static int BucketFor(float pixelsPerCell, int current)
    {
        int plain = pixelsPerCell < To32 ? 16 : pixelsPerCell < To64 ? 32 : 64;
        if (plain == current)
            return current;
        // Only change when clearly past the boundary between the current size and the new one.
        return current switch
        {
            16 when pixelsPerCell < To32 * Margin => 16,
            32 when plain == 16 && pixelsPerCell > To32 / Margin => 32,
            32 when plain == 64 && pixelsPerCell < To64 * Margin => 32,
            64 when pixelsPerCell > To64 / Margin => 64,
            _ => plain,
        };
    }

    static readonly Dictionary<string, Texture2D?> pictures = new();

    /// <summary>The picture `name` (e.g. "M1_colony_normal") at `size` pixels, loaded once and kept; null if the file
    /// is missing (the caller then draws nothing, rather than stop the map).</summary>
    public static Texture2D? Picture(string name, int size)
    {
        string file = "res://assets/markers/" + size + "/" + name + ".png";
        if (!pictures.TryGetValue(file, out var picture))
        {
            picture = ResourceLoader.Exists(file) ? GD.Load<Texture2D>(file) : null;
            if (picture == null)
                GD.PushWarning("Map marker missing: " + file);
            pictures[file] = picture;
        }
        return picture;
    }

    /// <summary>Draws picture `name` at `size` on `layer` with its anchor at screen point `at` (the layer already
    /// draws in screen pixels). `middleAnchor`: the anchor is the picture's middle (the M5 brackets), not its foot.
    /// `faded`: drawn at half strength (a camp a party left, step 50).</summary>
    public static void Draw(CanvasItem layer, string name, int size, Vector2 at, bool middleAnchor = false, bool faded = false)
    {
        if (Picture(name, size) is not Texture2D picture)
            return;
        // The anchor (manifest.json): [size/2, size-1] for a foot, [size/2, size/2] for a middle. Rounded to whole
        // pixels, so each picture pixel lands on one screen pixel.
        var anchor = new Vector2(size / 2, middleAnchor ? size / 2 : size - 1);
        var corner = new Vector2(Mathf.Round(at.X), Mathf.Round(at.Y)) - anchor;
        layer.DrawTexture(picture, corner, faded ? new Color(1, 1, 1, Faded) : null);
    }

    /// <summary>How strongly a faded marker is drawn (step 50: a left camp): half.</summary>
    public const float Faded = 0.5f;

    /// <summary>The screen box a foot-anchored marker of `size` covers when its anchor is at `at`, grown to at least
    /// 24 pixels (the art desk's smallest target for a click).</summary>
    public static Rect2 Box(int size, Vector2 at)
    {
        float side = Math.Max(size, 24);
        return new Rect2(at.X - side / 2, at.Y + 1 - side, side, side);
    }

    // ---- Founding site numbers (M6) -----------------------------------------------------------------------------

    // The art desk's 3 by 5 pixel digits (source/digits_3x5.json), for the 16-pixel tags: no font needed.
    static readonly string[][] Digits =
    {
        new[] { "111", "101", "101", "101", "111" }, new[] { "010", "110", "010", "010", "111" },
        new[] { "111", "001", "111", "100", "111" }, new[] { "111", "001", "111", "001", "111" },
        new[] { "101", "101", "111", "001", "001" }, new[] { "111", "100", "111", "001", "111" },
        new[] { "111", "100", "111", "101", "111" }, new[] { "111", "001", "010", "010", "010" },
        new[] { "111", "101", "111", "101", "111" }, new[] { "111", "101", "111", "001", "111" },
    };

    /// <summary>Writes founding site `number` on the blank tag of size `size` whose anchor is at `at`: on a 16-pixel
    /// tag in the 3 by 5 digits (one pixel apart, centred, the top at row 5; up to 99), on a larger one in the game's
    /// font (14 or 28 pixels, centred a little above the middle).</summary>
    public static void DrawNumber(CanvasItem layer, int number, int size, Vector2 at)
    {
        var corner = new Vector2(Mathf.Round(at.X), Mathf.Round(at.Y)) - new Vector2(size / 2, size - 1);
        string text = number.ToString();
        if (size == 16)
        {
            if (number < 0 || number > 99)
                return;                                 // doesn't fit the small tag; the list on the right names it
            int width = text.Length * 4 - 1;
            float left = corner.X + (16 - width) / 2;
            for (int d = 0; d < text.Length; d++)
            {
                var glyph = Digits[text[d] - '0'];
                for (int row = 0; row < 5; row++)
                    for (int col = 0; col < 3; col++)
                        if (glyph[row][col] == '1')
                            layer.DrawRect(new Rect2(left + d * 4 + col, corner.Y + 5 + row, 1, 1), Ledger.Ink);
            }
            return;
        }
        var font = ThemeDB.FallbackFont;
        int fontSize = size == 32 ? 14 : 28;
        var measured = font.GetStringSize(text, HorizontalAlignment.Left, -1, fontSize);
        // DrawString's point is the left end of the text's baseline: put the text's middle at 48 % of the height.
        var baseline = new Vector2(corner.X + (size - measured.X) / 2,
                                   corner.Y + size * 0.48f - measured.Y / 2 + font.GetAscent(fontSize));
        layer.DrawString(font, new Vector2(Mathf.Round(baseline.X), Mathf.Round(baseline.Y)), text, HorizontalAlignment.Left,
                         -1, fontSize, Ledger.Ink);
    }

    // ---- Routes (M4) ------------------------------------------------------------------------------------------------

    /// <summary>The route's line widths at a picture size (line_spec.json, screen pixels): casing and core for a way
    /// ahead, casing and core for the picking preview, and the preview's dash and gap.</summary>
    public static (int Outer, int Inner, int PreviewOuter, int PreviewInner, int Dash, int Gap) Line(int size) => size switch
    {
        16 => (3, 1, 2, 1, 4, 3),
        32 => (5, 3, 3, 1, 7, 4),
        _ => (7, 5, 4, 2, 12, 6),
    };

    /// <summary>Draws a way ahead through screen points `points`: a dark casing with a brass core, both solid.</summary>
    public static void DrawAhead(CanvasItem layer, Vector2[] points, int size)
    {
        if (points.Length < 2)
            return;
        var line = Line(size);
        layer.DrawPolyline(points, Ledger.Ink, line.Outer);
        layer.DrawPolyline(points, Ledger.Brass, line.Inner);
    }

    /// <summary>Draws the picking preview through screen points `points`: a narrower dark casing, unbroken, with a
    /// faded core in dashes. The dashes run on along the whole way, not starting again at each cell.</summary>
    public static void DrawPreview(CanvasItem layer, Vector2[] points, int size)
    {
        if (points.Length < 2)
            return;
        var line = Line(size);
        layer.DrawPolyline(points, Ledger.Ink, line.PreviewOuter);
        float period = line.Dash + line.Gap;
        float travelled = 0;                            // how far along the whole way the current segment starts
        for (int i = 1; i < points.Length; i++)
        {
            var from = points[i - 1];
            var to = points[i];
            float length = from.DistanceTo(to);
            // Each dash that overlaps this segment, cut to the segment.
            float start = MathF.Floor(travelled / period) * period;
            for (float dash = start; dash < travelled + length; dash += period)
            {
                float a = Math.Max(dash, travelled) - travelled, b = Math.Min(dash + line.Dash, travelled + length) - travelled;
                if (b > a && length > 0)
                    layer.DrawLine(from.Lerp(to, a / length), from.Lerp(to, b / length), Ledger.Faded, line.PreviewInner);
            }
            travelled += length;
        }
    }

    /// <summary>
    /// `points` with the part inside `box` cut off its start: the way then starts at the edge of the marker it leaves
    /// from, instead of running under it (the maintainer's review note of 7 December 2026: the 16-pixel ownership plate
    /// looked like part of the route). The first point is where the way leaves the box; the rest are kept.
    /// </summary>
    public static Vector2[] FromEdge(Vector2[] points, Rect2 box)
    {
        int i = 0;
        while (i < points.Length - 1 && box.HasPoint(points[i + 1]))
            i++;
        if (i >= points.Length - 1)
            return Array.Empty<Vector2>();              // the whole way is under the marker
        if (!box.HasPoint(points[i]))
            return points[i..];
        // Step out along the segment until outside the box (binary search on the segment).
        Vector2 inside = points[i], outside = points[i + 1];
        for (int step = 0; step < 16; step++)
        {
            var middle = (inside + outside) / 2;
            if (box.HasPoint(middle))
                inside = middle;
            else
                outside = middle;
        }
        return new[] { outside }.Concat(points[(i + 1)..]).ToArray();
    }
}
