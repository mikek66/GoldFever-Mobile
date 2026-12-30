using System.Windows;
using System.Windows.Media;
using GoldFever.Core;
using GoldFever.Gameplay;

namespace GoldFever.Rendering;

public sealed partial class WorldView
{
    private const double MaxDark = 0.955;   // darkness of the lantern overlay once well underground
    private const double FadeTiles = 2.0;   // tiles the rim keeps darkening over before it is fully black

    // The lantern's two gradients, the vignette and the joystick knob are pooled: each is built with
    // its stops once and then moved onto the miner or the thumb with RadialGradientBrush.MoveTo, so a
    // frame writes a matrix into an existing shader instead of allocating new native ones.
    private RadialGradientBrush? _lanternDarkness, _lanternWarm, _vignette, _knob;
    private long _lanternDarknessKey;
    private int _lanternWarmAlpha = -1;
    private double _vignetteW, _vignetteH;

    private static readonly Brush JoyFill = C.Brush(255, 255, 255, 0x16);
    private static readonly Brush JoyFillDown = C.Brush(255, 255, 255, 0x2A);
    private static readonly Pen JoyRingPen = new(C.Brush(255, 255, 255, 0x40), 1.6);
    private static readonly Pen JoyInnerPen = new(C.Brush(255, 255, 255, 0x22), 1.2);
    private static readonly Pen JoyKnobPen = new(C.Brush(255, 255, 255, 0x66), 1.4);

    private void DrawLighting(DrawingContext dc, double offX, double offY, double zoom, double time)
    {
        Game game = _game;
        double W = ActualWidth, H = ActualHeight;
        double depthTiles = Math.Max(0, game.FeetRow - C.SurfaceRow);
        double deep = C.Smooth01((depthTiles - 0.2) / 3.0);
        double dark = deep * MaxDark;
        if (dark <= 0.01) return;

        double sx = game.Miner.X * zoom + offX;
        double sy = game.Miner.CenterY * zoom + offY;
        double fuelFactor = game.Fuel <= 0 ? 0.42 : (game.Fuel < 10 ? 0.55 + 0.45 * (game.Fuel / 10) : 1.0);
        double flicker = 1 + Math.Sin(time * 7.3) * 0.018 + Math.Sin(time * 12.9 + 1.3) * 0.014;
        double radius = game.LightRadius * C.TS * zoom * fuelFactor * flicker;

        // the lantern pool itself is unchanged out to its rim, but instead of stopping dead there the
        // darkness keeps deepening over a couple of tiles until the rock beyond is black and gone
        double outer = radius + FadeTiles * C.TS * zoom;

        // The stops depend on the depth and on where the pool's rim sits inside the fade-out; both are
        // quantised (the flicker is a flicker, not a colour change) so the gradient is rebuilt only as
        // the miner goes deeper, while its circle is written into the pooled brush every frame.
        int ratio = (int)Math.Round(radius / outer * 64.0);
        long key = ((long)Math.Round(deep * 64.0) << 32) | (uint)ratio;
        if (_lanternDarkness == null || key != _lanternDarknessKey)
        {
            _lanternDarknessKey = key;
            _lanternDarkness = BuildLanternDarkness(dark, deep, ratio / 64.0);
        }
        _lanternDarkness.MoveTo(new Point(sx, sy), outer, outer);
        dc.DrawRectangle(_lanternDarkness, null, new Rect(0, 0, W, H));

        double warmR = radius * 0.95;
        int warmAlpha = (int)Math.Round(44 * dark * fuelFactor);
        if (_lanternWarm == null || warmAlpha != _lanternWarmAlpha)
        {
            _lanternWarmAlpha = warmAlpha;
            _lanternWarm = BuildLanternWarm(warmAlpha);
        }
        _lanternWarm.MoveTo(new Point(sx, sy), warmR, warmR);
        dc.DrawRectangle(_lanternWarm, null, new Rect(0, 0, W, H));
    }

    /// <summary>The darkness outside the lantern: clear at the miner, black beyond the fade-out.</summary>
    private static RadialGradientBrush BuildLanternDarkness(double dark, double deep, double poolRatio)
    {
        RadialGradientBrush b = new() { MappingMode = BrushMappingMode.Absolute };
        b.GradientStops.Add(new GradientStop(Color.FromArgb(0, 8, 10, 15), 0.0));
        b.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(58 * dark), 8, 10, 15), 0.6 * poolRatio));
        b.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(236 * dark), 8, 10, 15), poolRatio));
        b.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(255 * deep), 8, 10, 15), 1.0));
        b.Freeze();
        return b;
    }

    /// <summary>The warm pool the lantern throws over the lit part of the mine.</summary>
    private static RadialGradientBrush BuildLanternWarm(int alpha)
    {
        RadialGradientBrush b = new() { MappingMode = BrushMappingMode.Absolute };
        b.GradientStops.Add(new GradientStop(Color.FromArgb((byte)Math.Clamp(alpha, 0, 255), 255, 190, 110), 0));
        b.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 190, 110), 1));
        b.Freeze();
        return b;
    }

    private void DrawPostFx(DrawingContext dc, double W, double H)
    {
        Game game = _game;

        // the vignette only depends on the size of the screen, so it is built once per resize
        if (_vignette == null || W != _vignetteW || H != _vignetteH)
        {
            _vignetteW = W;
            _vignetteH = H;
            RadialGradientBrush v = new()
            {
                MappingMode = BrushMappingMode.Absolute,
                Center = new Point(W * 0.5, H * 0.5),
                GradientOrigin = new Point(W * 0.5, H * 0.5),
                RadiusX = W * 0.78,
                RadiusY = H * 0.88,
            };
            v.GradientStops.Add(new GradientStop(Color.FromArgb(0, 0, 0, 0), 0.55));
            v.GradientStops.Add(new GradientStop(Color.FromArgb(96, 0, 0, 0), 1));
            v.Freeze();
            _vignette = v;
        }
        dc.DrawRectangle(_vignette, null, new Rect(0, 0, W, H));

        if (game.HurtFlash > 0.01)
            dc.DrawRectangle(C.Brush(196, 40, 40, (byte)(110 * game.HurtFlash)), null, new Rect(0, 0, W, H));
        if (game.Fade > 0.001)
            dc.DrawRectangle(C.Brush(6, 7, 9, (byte)(255 * C.Clamp(game.Fade, 0, 1))), null, new Rect(0, 0, W, H));

        if (game.Screen == ScreenState.Playing) DrawVirtualJoystick(dc);
    }

    private void DrawVirtualJoystick(DrawingContext dc)
    {
        Point c = JoystickCenter;
        double reach = JoystickRadius;
        dc.DrawEllipse(JoystickDragging ? JoyFillDown : JoyFill, JoyRingPen, c, reach, reach);
        dc.DrawEllipse(null, JoyInnerPen, c, reach * 0.55, reach * 0.55);
        Point knob = JoystickKnobScreen;
        if (_knob == null)
        {
            _knob = new RadialGradientBrush { MappingMode = BrushMappingMode.Absolute };
            _knob.GradientStops.Add(new GradientStop(Color.FromArgb(240, 255, 214, 120), 0));
            _knob.GradientStops.Add(new GradientStop(Color.FromArgb(225, 220, 150, 24), 1));
            _knob.Freeze();
        }
        _knob.MoveTo(new Point(knob.X - 6, knob.Y - 8), 30, 30);
        dc.DrawEllipse(_knob, JoyKnobPen, knob, 22, 22);
    }
}
