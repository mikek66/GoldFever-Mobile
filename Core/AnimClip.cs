namespace GoldFever.Core;

/// <summary>One frame of an animation clip: the sprite plus the point that is pinned to the miner.</summary>
public sealed class AnimFrame
{
    public required Sprite Sprite { get; init; }

    /// <summary>Pivot inside the sprite in sprite pixels (from its left / top edge).</summary>
    public double PivotX => Sprite.PivotX;
    public double PivotY => Sprite.PivotY;
}

/// <summary>
/// A run of character frames that are played in order. All frames of a clip are drawn at one
/// scale, derived from the figure's own height, and placed by their pivot, so a cycle reads as the
/// same miner moving rather than a series of differently sized poses. The frames themselves come
/// straight from the sheets in the order the artist laid them out.
/// </summary>
public sealed class AnimClip
{
    public required string Name { get; init; }
    public required AnimFrame[] Frames { get; init; }
    /// <summary>World pixels per sprite pixel - one figure size for the whole cycle.</summary>
    public required double Scale { get; init; }
    /// <summary>Frames per second while the clip is looping.</summary>
    public double Fps { get; init; } = 10;
    /// <summary>Where in the clip the pickaxe lands (0..1), used to time the hit.</summary>
    public double HitAt { get; init; } = 1 - C.SwingHitRemaining;

    public int Count => Frames.Length;
    public AnimFrame this[int index] => Frames[Math.Clamp(index, 0, Frames.Length - 1)];

    /// <summary>Frame at a normalised phase of a one-shot play (0 = first frame, 1 = last).</summary>
    public AnimFrame AtPhase(double phase)
        => Frames[Math.Clamp((int)(Math.Clamp(phase, 0, 0.9999) * Frames.Length), 0, Frames.Length - 1)];

    /// <summary>Frame of a looping cycle at time <paramref name="t"/>.</summary>
    public AnimFrame AtTime(double t)
    {
        int i = (int)(t * Fps) % Frames.Length;
        if (i < 0) i += Frames.Length;
        return Frames[i];
    }

    /// <summary>
    /// Builds a clip from sprite names. <paramref name="bodyPx"/> is the figure height (helmet to
    /// boots) the clip should be drawn at in world pixels; the scale is measured off the first
    /// frame so every clip of a figure type comes out the same size.
    /// Returns null when the sheet is not there, so the caller can fall back.
    /// </summary>
    public static AnimClip? Build(string name, string[] frameNames, double bodyPx, double fps, double hitAt = 1 - C.SwingHitRemaining)
    {
        if (frameNames.Length == 0) return null;
        var frames = new AnimFrame[frameNames.Length];
        for (int i = 0; i < frameNames.Length; i++)
        {
            if (!SpriteAtlas.Has(frameNames[i])) return null;
            frames[i] = new AnimFrame { Sprite = SpriteAtlas.Get(frameNames[i]) };
        }

        int bodyHeight = FigureHeight(frames[0].Sprite);
        double scale = bodyPx / Math.Max(1, bodyHeight);
        return new AnimClip { Name = name, Frames = frames, Scale = scale, Fps = fps, HitAt = hitAt };
    }

    /// <summary>
    /// Height of the figure itself in sprite pixels: from the first row that is properly wide (the
    /// helmet) down to the last row of art. Raised pickaxes are thin, so they do not count and a
    /// mid-swing frame does not shrink the whole clip.
    /// </summary>
    public static int FigureHeight(Sprite sprite)
    {
        int w = sprite.PixelW, h = sprite.PixelH;
        int[] px = new int[w * h];
        sprite.Bitmap.CopyPixels(px, w * 4, 0);
        int thick = Math.Max(12, (int)(w * 0.28));
        int top = 0;
        for (int y = 0; y < h; y++)
        {
            int run = 0, best = 0;
            for (int x = 0; x < w; x++)
            {
                if ((uint)px[y * w + x] >> 24 < 128) { run = 0; continue; }
                run++;
                if (run > best) best = run;
            }
            if (best >= thick) { top = y; break; }
        }
        int bottom = h - 1;
        for (int y = h - 1; y >= 0; y--)
        {
            bool any = false;
            for (int x = 0; x < w && !any; x++)
                if ((uint)px[y * w + x] >> 24 >= 128) any = true;
            if (any) { bottom = y; break; }
        }
        return Math.Max(1, bottom - top + 1);
    }
}
