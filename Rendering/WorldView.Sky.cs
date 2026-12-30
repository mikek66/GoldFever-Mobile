using System.Windows;
using System.Windows.Media;
using GoldFever.Core;
using GoldFever.World;

namespace GoldFever.Rendering;

public sealed partial class WorldView
{
    /// <summary>The four silhouettes behind the camp, in the order they are painted.</summary>
    private enum RidgeKind { Far, Foothills, PrairieBack, PrairieFront }

    // A gradient the sky keeps between frames: rebuilt only when the colour it was built for changes.
    private LinearGradientBrush? _skyBrush;
    private long _skyKey;
    private RadialGradientBrush? _sunGlow, _moonGlow;
    private int _moonGlowAlpha = -1;

    // Ridge silhouettes are the same world-wide curves every frame, so each is built once and the
    // canvas clips it; only the fill follows the light, and that is cached per lighting step.
    private static readonly Dictionary<(RidgeKind, double), StreamGeometry> RidgeGeometries = new();
    private static readonly Dictionary<(RidgeKind, int), LinearGradientBrush> RidgeBrushes = new();

    private void DrawSky(DrawingContext dc, double viewLeft, double viewTop, double time)
    {
        double horizon = C.SurfaceRow * C.TS;
        if (viewTop > horizon) return;

        (Color skyTop, Color hor, double night) = SkyPalette(_game.ClockMinutes);

        // The gradient is anchored to the world, so only its two colours ever change. Quantising the
        // clock to the minute (the night factor with it) keeps it to a rebuild a second or so instead
        // of one every frame, and a minute of the day cycle is far below one colour level.
        long skyKey = ((long)Math.Round(_game.ClockMinutes) << 32) | (uint)Math.Round(night * 4096.0);
        if (_skyBrush == null || skyKey != _skyKey)
        {
            _skyKey = skyKey;
            LinearGradientBrush sky = new()
            {
                MappingMode = BrushMappingMode.Absolute,
                StartPoint = new Point(0, horizon - 11 * C.TS),
                EndPoint = new Point(0, horizon + 2),
            };
            sky.GradientStops.Add(new GradientStop(skyTop, 0));
            sky.GradientStops.Add(new GradientStop(hor, 1));
            sky.Freeze();
            _skyBrush = sky;
        }
        double bandTop = viewTop - 8;
        dc.DrawRectangle(_skyBrush, null, new Rect(viewLeft - 8, bandTop, ViewW + 16, horizon - bandTop + 6));

        if (night > 0.05)
        {
            EnsureStars();
            byte a = (byte)(210 * night);
            SolidColorBrush starBrush = C.Brush(255, 252, 235, a);
            foreach (Point p in _stars!)
            {
                double tw = 0.65 + 0.35 * Math.Sin(time * 1.6 + p.X * 0.05);
                dc.DrawRectangle(starBrush, null, new Rect(p.X, p.Y, 2.1 * tw + 0.6, 2.1 * tw + 0.6));
            }
        }

        double dayT = (_game.ClockMinutes - 6 * 60) / (12 * 60);
        DrawCelestial(dc, true, dayT, horizon, night);
        DrawCelestial(dc, false, dayT - 1.0, horizon, night);

        DrawBackdrop(dc, horizon, night);
    }

    // ------------------------------------------------------------------ backdrop

    /// <summary>
    /// The landscape behind the camp: a high hazy range on the skyline, a darker foothill ridge in
    /// front of it, and a rolling prairie band along the horizon that the shelter and store sit on.
    /// Every layer is filled down to the ground line, so the layers behind never show through.
    /// </summary>
    private void DrawBackdrop(DrawingContext dc, double horizon, double night)
    {
        double feet = horizon + 4;
        // the world itself stays fully lit after dark in this game, so the backdrop only dims halfway
        // into its night colours; that keeps the prairie in the same family as the grass it sits behind
        double dim = night * 0.5;

        // far range: sharp-crested peaks high on the skyline, fading into haze at their feet
        DrawRidge(dc, RidgeKind.Far, horizon, RidgeBrush(RidgeKind.Far, dim,
            Color.FromRgb(44, 52, 72), Color.FromRgb(15, 20, 32),
            Color.FromRgb(78, 92, 118), Color.FromRgb(26, 34, 48),
            horizon - 6.3 * C.TS, feet));

        // foothills: lower and darker, rolling down to the plain
        DrawRidge(dc, RidgeKind.Foothills, horizon, RidgeBrush(RidgeKind.Foothills, dim,
            Color.FromRgb(32, 38, 54), Color.FromRgb(12, 16, 26),
            Color.FromRgb(48, 58, 78), Color.FromRgb(18, 24, 36),
            horizon - 4.0 * C.TS, feet));

        // prairie: two rolling grass bands along the horizon, the nearer one a shade deeper
        DrawRidge(dc, RidgeKind.PrairieBack, horizon, RidgeBrush(RidgeKind.PrairieBack, dim,
            Color.FromRgb(132, 128, 78), Color.FromRgb(30, 38, 44),
            Color.FromRgb(98, 100, 60), Color.FromRgb(22, 28, 36),
            horizon - 2.3 * C.TS, horizon));

        DrawRidge(dc, RidgeKind.PrairieFront, horizon, RidgeBrush(RidgeKind.PrairieFront, dim,
            Color.FromRgb(100, 102, 60), Color.FromRgb(22, 28, 36),
            Color.FromRgb(70, 78, 44), Color.FromRgb(15, 20, 28),
            horizon - 1.65 * C.TS, horizon));
    }

    /// <summary>Three octaves of sharp-crested waves (0..1): the profile of a rocky ridge.</summary>
    private static double Ridged(double x, double f1, double p1, double f2, double p2, double f3, double p3)
        => 0.60 * (1 - Math.Abs(Math.Sin(x * f1 + p1)))
         + 0.27 * (1 - Math.Abs(Math.Sin(x * f2 + p2)))
         + 0.13 * (1 - Math.Abs(Math.Sin(x * f3 + p3)));

    /// <summary>Height of one ridge at <paramref name="x"/>, in tiles above the horizon.</summary>
    private static double RidgeHeight(RidgeKind kind, double x) => kind switch
    {
        RidgeKind.Far => 3.4 + 4.0 * Ridged(x, 0.0053, 1.1, 0.0117, 0.4, 0.0263, 2.3),
        RidgeKind.Foothills => 1.5 + 2.6 * Ridged(x, 0.0071, 2.6, 0.0158, 0.9, 0.0331, 1.7),
        RidgeKind.PrairieBack => 1.7 + 0.42 * Math.Sin(x * 0.0014 + 0.2) + 0.14 * Math.Sin(x * 0.0039 + 1.4),
        _ => 1.15 + 0.36 * Math.Sin(x * 0.0017 + 0.6) + 0.12 * Math.Sin(x * 0.0046 + 2.1),
    };

    /// <summary>Sample spacing of one ridge's outline, in world pixels.</summary>
    private static double RidgeStep(RidgeKind kind) => kind switch
    {
        RidgeKind.Far => 11,
        RidgeKind.Foothills => 13,
        _ => 16,
    };

    /// <summary>
    /// A ridge silhouette, built once for the whole width of the world: the visible part is the same
    /// curve however the camera moves and the clock runs, and the canvas clips away the rest, so
    /// neither walking nor dusk ever rebuilds a point of it.
    /// </summary>
    private static StreamGeometry RidgeGeometry(RidgeKind kind, double horizon)
    {
        if (RidgeGeometries.TryGetValue((kind, horizon), out StreamGeometry? known)) return known;

        double x0 = -48, x1 = MineWorld.W * C.TS + 48;
        double step = RidgeStep(kind);
        StreamGeometry geo = new();
        using (StreamGeometryContext g = geo.Open())
        {
            g.BeginFigure(new Point(x0, horizon + 6), true, true);
            for (double x = x0; x <= x1; x += step)
                g.LineTo(new Point(x, horizon - RidgeHeight(kind, x) * C.TS), true, true);
            g.LineTo(new Point(x1, horizon + 6), true, true);
        }
        geo.Freeze();
        RidgeGeometries[(kind, horizon)] = geo;
        return geo;
    }

    /// <summary>Fills a ridge silhouette (heights in tiles above the horizon) down to the ground line.</summary>
    private static void DrawRidge(DrawingContext dc, RidgeKind kind, double horizon, Brush fill)
        => dc.DrawGeometry(fill, null, RidgeGeometry(kind, horizon));

    /// <summary>
    /// A ridge's own vertical gradient: its day and night colours mixed by <paramref name="dim"/>.
    /// The light only moves with the clock, so the brush is kept per 1/512 step of it and reused —
    /// on a frame where the light has not moved, filling all four ridges allocates nothing.
    /// </summary>
    private static LinearGradientBrush RidgeBrush(RidgeKind kind, double dim,
        Color topDay, Color topNight, Color bottomDay, Color bottomNight, double topY, double bottomY)
    {
        int step = (int)Math.Round(dim * 512.0);
        if (RidgeBrushes.TryGetValue((kind, step), out LinearGradientBrush? known)) return known;

        LinearGradientBrush b = new()
        {
            MappingMode = BrushMappingMode.Absolute,
            StartPoint = new Point(0, topY),
            EndPoint = new Point(0, bottomY),
        };
        b.GradientStops.Add(new GradientStop(Mix(topDay, topNight, dim), 0));
        b.GradientStops.Add(new GradientStop(Mix(bottomDay, bottomNight, dim), 1));
        b.Freeze();
        RidgeBrushes[(kind, step)] = b;
        return b;
    }

    private void DrawCelestial(DrawingContext dc, bool daylight, double dayT, double horizon, double night)
    {
        if (dayT < -0.05 || dayT > 1.05) return;
        double arc = Math.Sin(C.Clamp(dayT, 0, 1) * Math.PI);
        // the sun and moon rise 8 tiles in from the near edge and set 8 tiles short of the far one,
        // so they cross the whole width of the sky however wide the world is
        double x = 8 * C.TS + C.Clamp(dayT, 0, 1) * ((C.WorldW - 16) * C.TS);
        double y = horizon - 1.2 * C.TS - arc * 8.5 * C.TS;
        double r = daylight ? 30 : 24;
        if (daylight)
        {
            // one sun halo for the whole shift: only its circle moves, so the shader is built once
            double halo = r * 5.5;
            _sunGlow ??= BuildSunGlow();
            _sunGlow.MoveTo(new Point(x, y), halo, halo);
            dc.DrawEllipse(_sunGlow, null, new Point(x, y), halo, halo);
            dc.DrawEllipse(C.Brush(255, 232, 190), null, new Point(x, y), r, r);
        }
        else if (night > 0.05)
        {
            // the moon's halo dims with the night in whole alpha steps, so it is rebuilt 90 times a
            // dusk at most instead of once a frame
            int alpha = (int)Math.Round(90 * night);
            if (_moonGlow == null || alpha != _moonGlowAlpha)
            {
                _moonGlowAlpha = alpha;
                _moonGlow = BuildMoonGlow(alpha);
            }
            double halo = r * 4;
            _moonGlow.MoveTo(new Point(x, y), halo, halo);
            dc.DrawEllipse(_moonGlow, null, new Point(x, y), halo, halo);
            dc.DrawEllipse(C.Brush(226, 236, 255, (byte)(245 * night)), null, new Point(x, y), r, r);
        }
    }

    private static RadialGradientBrush BuildSunGlow()
    {
        RadialGradientBrush g = new() { MappingMode = BrushMappingMode.Absolute };
        g.GradientStops.Add(new GradientStop(Color.FromArgb(150, 255, 196, 120), 0));
        g.GradientStops.Add(new GradientStop(Color.FromArgb(45, 255, 170, 96), 0.45));
        g.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 150, 90), 1));
        g.Freeze();
        return g;
    }

    private static RadialGradientBrush BuildMoonGlow(int alpha)
    {
        RadialGradientBrush g = new() { MappingMode = BrushMappingMode.Absolute };
        g.GradientStops.Add(new GradientStop(Color.FromArgb((byte)Math.Clamp(alpha, 0, 255), 190, 214, 255), 0));
        g.GradientStops.Add(new GradientStop(Color.FromArgb(0, 190, 214, 255), 1));
        g.Freeze();
        return g;
    }

    private void EnsureStars()
    {
        if (_stars != null) return;
        Random rng = new(4242);
        _stars = new Point[130];
        for (int i = 0; i < _stars.Length; i++)
            _stars[i] = new Point(rng.NextDouble() * MineWorld.W * C.TS,
                rng.NextDouble() * (C.SurfaceRow - 1) * C.TS);
    }
}
