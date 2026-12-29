using System.Windows;
using System.Windows.Media;
using GoldFever.Core;
using GoldFever.World;

namespace GoldFever.Rendering;

public sealed partial class WorldView
{
    private void DrawSky(DrawingContext dc, double viewLeft, double viewTop, double time)
    {
        double horizon = C.SurfaceRow * C.TS;
        if (viewTop > horizon) return;

        (Color skyTop, Color hor, double night) = SkyPalette(_game.ClockMinutes);
        LinearGradientBrush sky = new()
        {
            MappingMode = BrushMappingMode.Absolute,
            StartPoint = new Point(0, horizon - 11 * C.TS),
            EndPoint = new Point(0, horizon + 2),
        };
        sky.GradientStops.Add(new GradientStop(skyTop, 0));
        sky.GradientStops.Add(new GradientStop(hor, 1));
        sky.Freeze();
        double bandTop = viewTop - 8;
        dc.DrawRectangle(sky, null, new Rect(viewLeft - 8, bandTop, ViewW + 16, horizon - bandTop + 6));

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

        DrawBackdrop(dc, viewLeft, horizon, night);
    }

    // ------------------------------------------------------------------ backdrop

    /// <summary>
    /// The landscape behind the camp: a high hazy range on the skyline, a darker foothill ridge in
    /// front of it, and a rolling prairie band along the horizon that the shelter and store sit on.
    /// Every layer is filled down to the ground line, so the layers behind never show through.
    /// </summary>
    private void DrawBackdrop(DrawingContext dc, double viewLeft, double horizon, double night)
    {
        double feet = horizon + 4;
        // the world itself stays fully lit after dark in this game, so the backdrop only dims halfway
        // into its night colours; that keeps the prairie in the same family as the grass it sits behind
        double dim = night * 0.5;

        // far range: sharp-crested peaks high on the skyline, fading into haze at their feet
        DrawRidge(dc, viewLeft, horizon, 11, x => 3.4 + 4.0 * Ridged(x, 0.0053, 1.1, 0.0117, 0.4, 0.0263, 2.3),
            RidgeBrush(Mix(Color.FromRgb(44, 52, 72), Color.FromRgb(15, 20, 32), dim),
                Mix(Color.FromRgb(78, 92, 118), Color.FromRgb(26, 34, 48), dim), horizon - 6.3 * C.TS, feet));

        // foothills: lower and darker, rolling down to the plain
        DrawRidge(dc, viewLeft, horizon, 13, x => 1.5 + 2.6 * Ridged(x, 0.0071, 2.6, 0.0158, 0.9, 0.0331, 1.7),
            RidgeBrush(Mix(Color.FromRgb(32, 38, 54), Color.FromRgb(12, 16, 26), dim),
                Mix(Color.FromRgb(48, 58, 78), Color.FromRgb(18, 24, 36), dim), horizon - 4.0 * C.TS, feet));

        // prairie: two rolling grass bands along the horizon, the nearer one a shade deeper
        DrawRidge(dc, viewLeft, horizon, 16, x => 1.7 + 0.42 * Math.Sin(x * 0.0014 + 0.2) + 0.14 * Math.Sin(x * 0.0039 + 1.4),
            RidgeBrush(Mix(Color.FromRgb(132, 128, 78), Color.FromRgb(30, 38, 44), dim),
                Mix(Color.FromRgb(98, 100, 60), Color.FromRgb(22, 28, 36), dim), horizon - 2.3 * C.TS, horizon));

        DrawRidge(dc, viewLeft, horizon, 16, x => 1.15 + 0.36 * Math.Sin(x * 0.0017 + 0.6) + 0.12 * Math.Sin(x * 0.0046 + 2.1),
            RidgeBrush(Mix(Color.FromRgb(100, 102, 60), Color.FromRgb(22, 28, 36), dim),
                Mix(Color.FromRgb(70, 78, 44), Color.FromRgb(15, 20, 28), dim), horizon - 1.65 * C.TS, horizon));
    }

    /// <summary>Three octaves of sharp-crested waves (0..1): the profile of a rocky ridge.</summary>
    private static double Ridged(double x, double f1, double p1, double f2, double p2, double f3, double p3)
        => 0.60 * (1 - Math.Abs(Math.Sin(x * f1 + p1)))
         + 0.27 * (1 - Math.Abs(Math.Sin(x * f2 + p2)))
         + 0.13 * (1 - Math.Abs(Math.Sin(x * f3 + p3)));

    /// <summary>Fills a ridge silhouette (heights in tiles above the horizon) down to the ground line.</summary>
    private void DrawRidge(DrawingContext dc, double viewLeft, double horizon, double step, Func<double, double> height, Brush fill)
    {
        double x0 = viewLeft - 24, x1 = viewLeft + ViewW + 48;
        StreamGeometry geo = new();
        using (StreamGeometryContext g = geo.Open())
        {
            g.BeginFigure(new Point(x0, horizon + 6), true, true);
            for (double x = x0; x <= x1; x += step)
                g.LineTo(new Point(x, horizon - height(x) * C.TS), true, true);
            g.LineTo(new Point(x1, horizon + 6), true, true);
        }
        geo.Freeze();
        dc.DrawGeometry(fill, null, geo);
    }

    private static LinearGradientBrush RidgeBrush(Color top, Color bottom, double topY, double bottomY)
    {
        LinearGradientBrush b = new()
        {
            MappingMode = BrushMappingMode.Absolute,
            StartPoint = new Point(0, topY),
            EndPoint = new Point(0, bottomY),
        };
        b.GradientStops.Add(new GradientStop(top, 0));
        b.GradientStops.Add(new GradientStop(bottom, 1));
        b.Freeze();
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
        RadialGradientBrush glow = new()
        {
            MappingMode = BrushMappingMode.Absolute,
            Center = new Point(x, y),
            GradientOrigin = new Point(x, y),
            RadiusX = r * (daylight ? 5.5 : 4),
            RadiusY = r * (daylight ? 5.5 : 4),
        };
        if (daylight)
        {
            glow.GradientStops.Add(new GradientStop(Color.FromArgb(150, 255, 196, 120), 0));
            glow.GradientStops.Add(new GradientStop(Color.FromArgb(45, 255, 170, 96), 0.45));
            glow.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 150, 90), 1));
            glow.Freeze();
            dc.DrawEllipse(glow, null, new Point(x, y), r * 5.5, r * 5.5);
            dc.DrawEllipse(C.Brush(255, 232, 190), null, new Point(x, y), r, r);
        }
        else if (night > 0.05)
        {
            glow.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(90 * night), 190, 214, 255), 0));
            glow.GradientStops.Add(new GradientStop(Color.FromArgb(0, 190, 214, 255), 1));
            glow.Freeze();
            dc.DrawEllipse(glow, null, new Point(x, y), r * 4, r * 4);
            dc.DrawEllipse(C.Brush(226, 236, 255, (byte)(245 * night)), null, new Point(x, y), r, r);
        }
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
