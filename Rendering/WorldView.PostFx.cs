using System.Windows;
using System.Windows.Media;
using GoldFever.Core;
using GoldFever.Gameplay;

namespace GoldFever.Rendering;

public sealed partial class WorldView
{
    private const double MaxDark = 0.955;   // darkness of the lantern overlay once well underground
    private const double FadeTiles = 2.0;   // tiles the rim keeps darkening over before it is fully black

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
        RadialGradientBrush b = new()
        {
            MappingMode = BrushMappingMode.Absolute,
            Center = new Point(sx, sy),
            GradientOrigin = new Point(sx, sy),
            RadiusX = outer,
            RadiusY = outer,
        };
        b.GradientStops.Add(new GradientStop(Color.FromArgb(0, 8, 10, 15), 0.0));
        b.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(58 * dark), 8, 10, 15), 0.6 * radius / outer));
        b.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(236 * dark), 8, 10, 15), radius / outer));
        b.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(255 * deep), 8, 10, 15), 1.0));
        b.Freeze();
        dc.DrawRectangle(b, null, new Rect(0, 0, W, H));

        double warmR = radius * 0.95;
        RadialGradientBrush warm = new()
        {
            MappingMode = BrushMappingMode.Absolute,
            Center = new Point(sx, sy),
            GradientOrigin = new Point(sx, sy),
            RadiusX = warmR,
            RadiusY = warmR,
        };
        warm.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(44 * dark * fuelFactor), 255, 190, 110), 0));
        warm.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 190, 110), 1));
        warm.Freeze();
        dc.DrawRectangle(warm, null, new Rect(0, 0, W, H));
    }

    private void DrawPostFx(DrawingContext dc, double W, double H)
    {
        Game game = _game;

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
        dc.DrawRectangle(v, null, new Rect(0, 0, W, H));

        if (game.HurtFlash > 0.01)
            dc.DrawRectangle(C.Brush(196, 40, 40, (byte)(110 * game.HurtFlash)), null, new Rect(0, 0, W, H));
        if (game.Fade > 0.001)
            dc.DrawRectangle(C.Brush(6, 7, 9, (byte)(255 * C.Clamp(game.Fade, 0, 1))), null, new Rect(0, 0, W, H));

        if (game.Screen == ScreenState.Playing) DrawVirtualJoystick(dc);
    }

    private void DrawVirtualJoystick(DrawingContext dc)
    {
        Point c = JoystickCenter;
        dc.DrawEllipse(C.Brush(255, 255, 255, JoystickDragging ? (byte)0x2A : (byte)0x16), new Pen(C.Brush(255, 255, 255, 0x40), 1.6), c, JoystickRadius, JoystickRadius);
        dc.DrawEllipse(null, new Pen(C.Brush(255, 255, 255, 0x22), 1.2), c, JoystickRadius * 0.55, JoystickRadius * 0.55);
        Point knob = JoystickKnobScreen;
        RadialGradientBrush kb = new()
        {
            MappingMode = BrushMappingMode.Absolute,
            Center = new Point(knob.X - 6, knob.Y - 8),
            GradientOrigin = new Point(knob.X - 6, knob.Y - 8),
            RadiusX = 30,
            RadiusY = 30,
        };
        kb.GradientStops.Add(new GradientStop(Color.FromArgb(240, 255, 214, 120), 0));
        kb.GradientStops.Add(new GradientStop(Color.FromArgb(225, 220, 150, 24), 1));
        kb.Freeze();
        dc.DrawEllipse(kb, new Pen(C.Brush(255, 255, 255, 0x66), 1.4), knob, 22, 22);
    }
}
