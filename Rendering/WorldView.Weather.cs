using System.Windows;
using System.Windows.Media;
using GoldFever.Core;
using GoldFever.Gameplay;
using GoldFever.World;

namespace GoldFever.Rendering;

/// <summary>
/// The weather drawn over the claim: the cloud deck and the grey veil it lays over the sky, the rain
/// streaking past and falling down every open shaft, the drops bursting on the grass, and the flash
/// of a lightning bolt. What the sky is doing comes from the game
/// (<see cref="Game.Rain"/>, <see cref="Game.Cloud"/>, <see cref="Game.Night"/>); when it does it
/// comes from the clock alone (see <see cref="Weather"/>).
/// </summary>
public sealed partial class WorldView
{
    /// <summary>Rain streaks drawn across the sky at full storm.</summary>
    private const int MaxRainDrops = 260;

    /// <summary>Lean of a falling drop: pixels sideways per pixel down (the wind is from the east).</summary>
    private const double RainSlant = -0.30;

    /// <summary>Clouds in the deck across the whole claim.</summary>
    private const int CloudCount = 30;

    /// <summary>Width of one cloud in tiles: its puffs are spread over this and a little beyond.</summary>
    private const double CloudWidthTiles = 8.0;

    /// <summary>Tiles down a shaft that rain is drawn falling into the mine.</summary>
    private const int RainShaftTiles = 9;

    private readonly Dictionary<long, LinearGradientBrush> _skyVeils = new();
    private readonly Dictionary<int, Pen> _rainPens = new();

    // ------------------------------------------------------------------ clouds, sky veil

    /// <summary>
    /// Laid over the sky the ordinary pass has just painted: a grey veil that takes the blue out of
    /// it (hiding the stars, the sun and the moon behind the cloud) and the puffs of the cloud deck
    /// itself, drifting east with the wind. The veil thins out towards the horizon, so the ridges
    /// along the skyline keep their own colours under it.
    /// </summary>
    private void DrawWeatherSky(DrawingContext dc, double viewLeft, double viewTop, double time)
    {
        Game game = _game;
        double horizon = C.SurfaceRow * C.TS;
        if (viewTop > horizon) return;

        double cloud = game.Cloud;
        if (cloud <= 0.02) return;

        double night = game.Night;
        dc.DrawRectangle(SkyVeil(cloud, night, horizon), null,
            new Rect(viewLeft - 8, viewTop - 8, ViewW + 16, horizon - viewTop + 8));

        DrawCloudDeck(dc, viewLeft, horizon, time, cloud, night);
    }

    /// <summary>
    /// The veil a cloud deck lays over the sky, kept per tint and per opacity step: it only changes
    /// as the weather rolls in or clears, so on a settled sky a frame allocates nothing for it.
    /// </summary>
    private LinearGradientBrush SkyVeil(double cloud, double night, double horizon)
    {
        if (_skyVeils.Count > 96) _skyVeils.Clear();
        // overcast hides the sun by day and greys the stars by night, and by day it dims the sky
        // rather more than by night, where it is only a shade lighter than the dark behind it
        Color tint = Mix(Color.FromRgb(116, 128, 148), Color.FromRgb(15, 19, 29), night);
        int top = (int)Math.Round(cloud * (58 + 92 * (1 - night)) / 8.0) * 8;
        int low = (int)Math.Round(top * 0.32 / 8.0) * 8;
        byte a = (byte)Math.Clamp(top, 0, 255);
        byte l = (byte)Math.Clamp(low, 0, 255);
        long key = ((long)tint.R << 40) | ((long)tint.G << 32) | ((long)tint.B << 24)
                 | ((long)a << 12) | l;
        if (_skyVeils.TryGetValue(key, out LinearGradientBrush? known)) return known;

        LinearGradientBrush b = new()
        {
            MappingMode = BrushMappingMode.Absolute,
            StartPoint = new Point(0, horizon - 13 * C.TS),
            EndPoint = new Point(0, horizon + 2),
        };
        b.GradientStops.Add(new GradientStop(Color.FromArgb(a, tint.R, tint.G, tint.B), 0));
        b.GradientStops.Add(new GradientStop(Color.FromArgb((byte)((a + l) * 0.55), tint.R, tint.G, tint.B), 0.55));
        b.GradientStops.Add(new GradientStop(Color.FromArgb(l, tint.R, tint.G, tint.B), 1));
        b.Freeze();
        _skyVeils[key] = b;
        return b;
    }

    // ------------------------------------------------------------------ clouds

    /// <summary>
    /// The clouds themselves: a row of soft overlapping puffs drifting east across the whole width
    /// of the claim, so one slides out of view as the next comes in. Thicker weather only deepens
    /// their colour and their weight — the shape of the deck is fixed by the hash, not by the
    /// forecast. Each puff is a pooled radial glow (<see cref="Glow"/>), so a moving cloud writes a
    /// matrix into a shader that is already built instead of making one a frame.
    /// </summary>
    private void DrawCloudDeck(DrawingContext dc, double viewLeft, double horizon, double time,
        double cloud, double night)
    {
        Color lit = Mix(Color.FromRgb(212, 218, 228), Color.FromRgb(52, 58, 72), night);
        Color shade = Mix(Color.FromRgb(148, 158, 176), Color.FromRgb(30, 36, 48), night);
        byte litAlpha = (byte)Math.Clamp(150 * cloud, 0, 255);
        byte shadeAlpha = (byte)Math.Clamp(78 * cloud, 0, 255);

        double worldW = MineWorld.W * C.TS;
        double right = viewLeft + ViewW + 4 * C.TS;
        double drift = time * 22.0;

        for (int i = 0; i < CloudCount; i++)
        {
            double span = CloudWidthTiles * C.TS;
            double x = (Hash01(i, 3) * worldW + drift) % worldW;
            if (x + span * 2 < viewLeft || x - span * 2 > right) continue;

            double y = horizon - (3.4 + Hash01(i, 7) * 8.2) * C.TS;
            int puffs = 3 + (int)(Hash01(i, 11) * 3);
            double size = (1.7 + Hash01(i, 13) * 1.6) * (0.55 + 0.45 * cloud) * C.TS;
            for (int p = 0; p < puffs; p++)
            {
                double px = x + (p - (puffs - 1) * 0.5) * size * 0.8
                          + (Hash01(i * 31 + p, 19) - 0.5) * size * 0.5;
                double py = y + (Hash01(i * 37 + p, 23) - 0.5) * size * 0.45;
                double r = size * (0.8 + Hash01(i * 41 + p, 29) * 0.5);
                Glow(dc, px, py, r, p % 2 == 0 ? lit : shade, p % 2 == 0 ? litAlpha : shadeAlpha);
            }
        }
    }

    // ------------------------------------------------------------------ rain

    /// <summary>
    /// The rain in world space, drawn over the scene: the streaks falling through the open sky down
    /// to the ground line, the same streaks carried on down every shaft that is open to the sky, and
    /// the drops bursting on the grass. Nothing is drawn once the view is below the surface, so the
    /// mine itself stays dry and dark.
    /// </summary>
    private void DrawWeather(DrawingContext dc, double viewLeft, double viewTop, double time)
    {
        Game game = _game;
        double rain = game.Rain;
        if (rain <= 0.03) return;

        MineWorld? world = game.World;
        if (world == null) return;

        double horizon = C.SurfaceRow * C.TS;
        double bottom = viewTop + ViewH;

        // the sky rain: the streaks run a little past the ground line, where they strike
        double skyBottom = Math.Min(bottom, horizon + 0.4 * C.TS);
        if (viewTop < skyBottom)
        {
            Pen pen = RainPen((byte)Math.Clamp(200 * rain, 20, 200), 1.6);
            double span = skyBottom - viewTop + 40;
            int count = (int)(MaxRainDrops * rain * (0.4 + 0.6 * rain));
            for (int i = 0; i < count; i++)
            {
                double h1 = Hash01(i, 41), h2 = Hash01(i, 43);
                double x = viewLeft - 40 + h1 * (ViewW + 80);
                double speed = 820 + h2 * 540;
                double y = viewTop - 40 + ((h2 * span + time * speed) % span);
                double len = 15 + h1 * 13;
                dc.DrawLine(pen, new Point(x, y), new Point(x + RainSlant * len, y + len));
            }
        }

        DrawShaftRain(dc, world, viewLeft, viewTop, horizon, bottom, time, rain);
        DrawSplashes(dc, world, viewLeft, viewTop, horizon, bottom, time, rain);
    }

    /// <summary>
    /// The rain that falls down a shaft. Every column that is open to the sky (see
    /// <see cref="Weather.OpenToSky"/>) gets its own curtain of streaks from the mouth down to the
    /// first rock under it, so the storm can be seen pouring into the mine — and the player can see
    /// the hole in the claim that is filling it.
    /// </summary>
    private void DrawShaftRain(DrawingContext dc, MineWorld world, double viewLeft, double viewTop,
        double horizon, double bottom, double time, double rain)
    {
        if (bottom <= horizon) return;

        int x0 = Math.Max(0, (int)Math.Floor(viewLeft / C.TS));
        int x1 = Math.Min(MineWorld.W - 1, (int)Math.Floor((viewLeft + ViewW) / C.TS));
        Pen pen = RainPen((byte)Math.Clamp(190 * rain, 16, 190), 1.4);
        double top = Math.Max(horizon, viewTop);

        for (int x = x0; x <= x1; x++)
        {
            if (!Weather.OpenToSky(world, x)) continue;

            int open = 0;
            while (open < RainShaftTiles && C.SurfaceRow + open < MineWorld.H)
            {
                TileType t = world.Cells[x, C.SurfaceRow + open].Type;
                if (Tiles.IsSolid(t) || t == TileType.Bridge) break;
                open++;
            }

            double floor = Math.Min(horizon + open * C.TS, bottom);
            double span = floor - top;
            if (span <= 4) continue;

            int drops = (int)Math.Ceiling(span / 26.0);
            for (int i = 0; i < drops; i++)
            {
                double h = Hash01(x * 131 + i, 47);
                double speed = 900 + h * 420;
                double y = top + ((h * span + time * speed) % span);
                double len = 16 + h * 12;
                double px = (x + 0.2 + 0.6 * Hash01(x * 37 + i, 53)) * C.TS;
                dc.DrawLine(pen, new Point(px, y), new Point(px + RainSlant * len, y + len));
            }
        }
    }

    /// <summary>
    /// The drops bursting on the grass: a little ring that swells and fades, a few dozen of them
    /// scattered along the ground line. Only on solid ground — a drop that lands in an open shaft
    /// goes down the hole instead.
    /// </summary>
    private void DrawSplashes(DrawingContext dc, MineWorld world, double viewLeft, double viewTop,
        double horizon, double bottom, double time, double rain)
    {
        if (horizon + C.TS < viewTop || horizon > bottom) return;

        int x0 = Math.Max(0, (int)Math.Floor(viewLeft / C.TS) - 1);
        int x1 = Math.Min(MineWorld.W - 1, (int)Math.Floor((viewLeft + ViewW) / C.TS) + 1);
        int width = x1 - x0 + 1;
        if (width <= 0) return;

        int count = (int)(30 * rain);
        for (int i = 0; i < count; i++)
        {
            int x = x0 + (int)(Hash01(i, 67) * width);
            if (x > x1) continue;
            TileType t = world.Cells[x, C.SurfaceRow].Type;
            if (!Tiles.IsSolid(t) && t != TileType.Bridge) continue;

            double phase = (time * 2.6 + Hash01(i, 61)) % 1.0;
            double r = 1.5 + phase * 3.8;
            byte alpha = (byte)Math.Clamp(150 * rain * (1 - phase), 0, 255);
            alpha = (byte)((alpha + 15) & ~15);            // whole steps, so the brushes stay pooled
            if (alpha == 0) continue;
            Point at = new((x + Hash01(i, 71)) * C.TS, horizon + 2.5);
            dc.DrawEllipse(C.Brush(206, 222, 238, alpha), null, at, r, r * 0.45);
        }
    }

    /// <summary>
    /// The lightning flash, drawn over the whole screen after the lighting pass: a bolt lights the
    /// claim up for a moment and fades away again, so a storm throws blue-white flashes across the
    /// dark of the sky and the ground below it.
    /// </summary>
    private void DrawWeatherOverlay(DrawingContext dc, double W, double H)
    {
        double flash = _game.Lightning;
        if (flash <= 0.01) return;
        byte alpha = (byte)Math.Clamp(160 * flash * flash, 0, 255);
        if (alpha == 0) return;
        dc.DrawRectangle(C.Brush(214, 228, 255, alpha), null, new Rect(0, 0, W, H));
    }

    // ------------------------------------------------------------------ pooling & hashing

    /// <summary>
    /// A rain pen for one opacity, kept: the streaks of a whole frame share one pen, and the
    /// opacities are quantised so a passing shower reuses the same few of them.
    /// </summary>
    private Pen RainPen(byte alpha, double width)
    {
        alpha = (byte)((alpha + 15) & ~15);
        int key = (alpha << 12) | (int)Math.Round(width * 20);
        if (_rainPens.TryGetValue(key, out Pen? known)) return known;
        if (_rainPens.Count > 64) _rainPens.Clear();
        Pen pen = new(C.Brush(198, 216, 234, alpha), width);
        pen.Freeze();
        _rainPens[key] = pen;
        return pen;
    }

    /// <summary>A stable 0..1 value from two integers: where a cloud, a drop or a splash sits.</summary>
    private static double Hash01(int a, int b)
    {
        unchecked
        {
            uint h = ((uint)a * 2654435761u) ^ ((uint)b * 2246822519u) ^ 0x9E3779B9u;
            h ^= h >> 15;
            h *= 2246822519u;
            h ^= h >> 13;
            h *= 3266489917u;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / 16777216.0;
        }
    }
}

