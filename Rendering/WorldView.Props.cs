using System.Windows;
using System.Windows.Media;
using GoldFever.Core;

namespace GoldFever.Rendering;

public sealed partial class WorldView
{
    private static void ImgFit(DrawingContext dc, string name, double cx, double bottomY, double maxW, double maxH)
    {
        Sprite s = SpriteAtlas.Get(name);
        double h = maxH;
        double w = h * s.Aspect;
        if (w > maxW) { w = maxW; h = w / s.Aspect; }
        dc.DrawImage(s.Bitmap, new Rect(cx - w * 0.5, bottomY - h, w, h));
    }

    private void Label(DrawingContext dc, string text, double cx, double baselineY, double scale)
    {
        double w = GameFont.Measure(text, scale);
        double h = 57 * scale;
        Rect bg = new(cx - w * 0.5 - 9, baselineY - h - 6, w + 18, h + 13);
        dc.DrawRoundedRectangle(C.Brush(12, 14, 18, 176), new Pen(C.Brush(255, 210, 120, 80), 1), bg, 6, 6);
        GameFont.Draw(dc, text, cx - w * 0.5, baselineY - 1, scale, 3);
    }

    /// <summary>
    /// The glows the scene throws (the camp fire, the lamps, torches, pumps, the lift car) are all
    /// the same few stops with a different colour and alpha, so each distinct glow is built once and
    /// kept: every frame then only moves the pooled brush onto its light with MoveTo, which costs a
    /// matrix write instead of a new native radial shader per light per frame.
    /// </summary>
    private readonly Dictionary<long, RadialGradientBrush> _glowBrushes = new();

    private void Glow(DrawingContext dc, double cx, double cy, double radius, Color color, byte alpha)
    {
        alpha = (byte)Math.Min(252, (alpha + 2) & ~3);       // whole steps of 4/255: a flicker, not a repaint
        long key = ((long)color.R << 24) | ((long)color.G << 16) | ((long)color.B << 8) | alpha;
        if (!_glowBrushes.TryGetValue(key, out RadialGradientBrush? b))
        {
            if (_glowBrushes.Count > 96) _glowBrushes.Clear();
            b = new RadialGradientBrush { MappingMode = BrushMappingMode.Absolute };
            b.GradientStops.Add(new GradientStop(Color.FromArgb(alpha, color.R, color.G, color.B), 0));
            b.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(alpha / 3), color.R, color.G, color.B), 0.5));
            b.GradientStops.Add(new GradientStop(Color.FromArgb(0, color.R, color.G, color.B), 1));
            b.Freeze();
            _glowBrushes[key] = b;
        }
        b.MoveTo(new Point(cx, cy), radius, radius);
        dc.DrawRectangle(b, null, new Rect(cx - radius, cy - radius, radius * 2, radius * 2));
    }

    /// <summary>
    /// Everything that stands on the turf: the Sheet14 set-pieces that dress the claim like a
    /// working mine camp, the two Sheet15 homesteads, and then the camp itself — shelter, trading
    /// post and mine head.
    /// </summary>
    private void DrawProps(DrawingContext dc, double viewLeft, double viewTop, double time)
    {
        double ground = C.SurfaceRow * C.TS;
        if (viewTop > ground + C.TS) return;
        double viewRight = viewLeft + ViewW;
        double shX = (C.ShelterCol + 0.5) * C.TS;
        double stX = (C.StoreCol + 0.5) * C.TS;
        double mineX = (C.ShaftXL + 1) * C.TS;

        // The set-pieces of Sheet14, laid out along the grass either side of the camp: firewood and
        // the barrow by the shelter, the supply dump past the mine road, the working yard between
        // the two homesteads, and the gear of the far claim beyond them. Every piece is used once;
        // the heights are in tiles so the pieces keep their sizes in proportion to one another.
        (double col, string sprite, double h)[] setPieces =
        {
            (2.2, "set_logpile", 1.7), (5.4, "set_woodpile", 1.7), (18.6, "set_wheelbarrow", 1.7),
            (30.7, "set_workbench", 1.9),
            (42.0, "set_crate", 1.3), (44.8, "set_crates2", 1.7), (48.0, "set_barrels", 1.6),
            (61.5, "set_barrel_side", 1.5), (64.6, "set_barrel", 1.5), (68.0, "set_crates_big", 2.1),
            (72.0, "set_hoist", 3.4), (76.0, "set_toolrack", 2.3), (80.5, "set_hitching", 1.9),
            (85.0, "set_campfire", 2.0), (89.0, "set_cookpot", 2.8),
            (110.0, "set_lantern_post", 3.2), (117.0, "set_lantern", 1.5), (120.0, "set_bucket", 1.1),
            (127.0, "set_spool", 1.9), (140.0, "set_winch", 4.4), (154.0, "set_ladder", 3.2),
            (164.0, "set_rails", 1.3),
        };
        foreach ((double col, string sprite, double h) in setPieces)
        {
            double cx = col * C.TS;
            if (cx + 280 < viewLeft || cx - 280 > viewRight) continue;
            ImgFit(dc, sprite, cx, ground + 10, 6.4 * C.TS, h * C.TS);

            // the camp fire throws the same warm, flickering light as the camp's own lamps
            if (sprite == "set_campfire")
            {
                double fire = 0.8 + 0.2 * Math.Sin(time * 11.3);
                Glow(dc, cx, ground - 0.55 * C.TS, 2.3 * C.TS, Color.FromRgb(255, 168, 78), (byte)(72 * fire));
            }
        }

        // the two homesteads of Sheet15 are scenery only: no label and no door to knock on
        DrawHomestead(dc, (C.HomesteadACol + 0.5) * C.TS, ground, "bld_shed", 7.8);
        DrawHomestead(dc, (C.HomesteadBCol + 0.5) * C.TS, ground, "bld_cabin", 8.2);

        DrawShelter(dc, shX, ground, time);
        DrawStore(dc, stX, ground, time);
        DrawMine(dc, mineX, ground, time);
    }
}
