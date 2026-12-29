using GoldFever.Core;
using GoldFever.World;
using System.Windows.Media;

namespace GoldFever.Rendering;

public sealed partial class WorldView
{
    internal static (Color top, Color hor, double night) SkyPalette(double minutes)
    {
        double h = (minutes / 60.0) % 24.0;
        (double t, Color top, Color hor)[] keys =
        {
            (0.0, Color.FromRgb(8, 12, 24), Color.FromRgb(20, 28, 48)),
            (4.6, Color.FromRgb(8, 12, 24), Color.FromRgb(20, 28, 48)),
            (6.2, Color.FromRgb(36, 44, 78), Color.FromRgb(190, 110, 62)),
            (8.0, Color.FromRgb(28, 52, 78), Color.FromRgb(78, 118, 150)),
            (15.5, Color.FromRgb(28, 52, 78), Color.FromRgb(78, 118, 150)),
            (17.6, Color.FromRgb(42, 34, 56), Color.FromRgb(182, 90, 50)),
            (19.4, Color.FromRgb(12, 16, 32), Color.FromRgb(26, 34, 56)),
            (24.0, Color.FromRgb(8, 12, 24), Color.FromRgb(20, 28, 48)),
        };
        for (int i = 0; i < keys.Length - 1; i++)
        {
            if (h >= keys[i].t && h <= keys[i + 1].t)
            {
                double f = (h - keys[i].t) / Math.Max(0.001, keys[i + 1].t - keys[i].t);
                Color top = Mix(keys[i].top, keys[i + 1].top, f);
                Color hor = Mix(keys[i].hor, keys[i + 1].hor, f);
                double night = h < 4.6 ? 1 : h < 6.6 ? 1 - (h - 4.6) / 2.0
                    : h < 18.2 ? 0 : h < 20.4 ? (h - 18.2) / 2.2 : 1;
                return (top, hor, C.Clamp(night, 0, 1));
            }
        }
        return (Color.FromRgb(28, 52, 78), Color.FromRgb(78, 118, 150), 0);
    }

    private static Color Mix(Color a, Color b, double f)
    {
        f = C.Clamp(f, 0, 1);
        return Color.FromRgb((byte)C.Lerp(a.R, b.R, f), (byte)C.Lerp(a.G, b.G, f), (byte)C.Lerp(a.B, b.B, f));
    }
}
