using System.Windows;
using System.Windows.Media;
using GoldFever.Core;

namespace GoldFever.Rendering;

public sealed partial class WorldView
{
    private static Rect ImgFit(DrawingContext dc, string name, double cx, double bottomY, double maxW, double maxH)
    {
        Sprite s = SpriteAtlas.Get(name);
        double h = maxH;
        double w = h * s.Aspect;
        if (w > maxW) { w = maxW; h = w / s.Aspect; }
        Rect box = new(cx - w * 0.5, bottomY - h, w, h);
        dc.DrawImage(s.Bitmap, box);
        return box;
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
    /// working mine camp, the hitched horses and the covered wagon of the two loose decoration
    /// sheets, the two Sheet15 homesteads, and then the camp itself — shelter, trading post and
    /// mine head.
    /// </summary>
    private void DrawProps(DrawingContext dc, double viewLeft, double viewTop, double time)
    {
        double ground = C.SurfaceRow * C.TS;
        if (viewTop > ground + C.TS) return;
        double viewRight = viewLeft + ViewW;
        double shX = (C.ShelterCol + 0.5) * C.TS;
        double stX = (C.StoreCol + 0.5) * C.TS;
        double mineX = (C.ShaftXL + 1) * C.TS;

        // The set-pieces of Sheet14, laid out along the grass either side of the camp: the covered
        // wagon stands on its own at the far left of the claim, then firewood and the barrow by the
        // shelter, the supply dump past the mine road, the working yard between the two homesteads,
        // and the gear of the far claim beyond them. Every piece is used once; the heights are in
        // tiles so the pieces keep their sizes in proportion to one another. The columns follow the
        // camp's own (see C.ShelterCol and the rest): the whole scene stands ten tiles in from the
        // west edge of the claim, which is the stretch the wagon has to itself.
        // The other loose decoration picture, the hitched horses, stands by the far homestead,
        // where the lamp post is next door.
        (double col, string sprite, double h)[] setPieces =
        {
            (4.0, "deco_wagon", 3.3),
            (12.2, "set_logpile", 1.7), (15.4, "set_woodpile", 1.7), (28.6, "set_wheelbarrow", 1.7),
            (40.7, "set_workbench", 1.9),
            (52.0, "set_crate", 1.3), (54.8, "set_crates2", 1.7), (58.0, "set_barrels", 1.6),
            (71.5, "set_barrel_side", 1.5), (74.6, "set_barrel", 1.5), (78.0, "set_crates_big", 2.1),
            (82.0, "set_hoist", 3.4), (86.0, "set_toolrack", 2.3), (90.5, "set_hitching", 1.9),
            (95.0, "set_campfire", 2.0), (99.0, "set_cookpot", 2.8),
            (115.0, "deco_horses", 2.7), (120.0, "set_lantern_post", 3.2), (127.0, "set_lantern", 1.5),
            (130.0, "set_bucket", 1.1), (137.0, "set_spool", 1.9),
            (150.0, "set_winch", 4.4), (164.0, "set_ladder", 3.2), (174.0, "set_rails", 1.3),
        };
        foreach ((double col, string sprite, double h) in setPieces)
        {
            double cx = col * C.TS;
            if (cx + 280 < viewLeft || cx - 280 > viewRight) continue;
            // a decoration sheet an older install has not unpacked yet is left out rather than
            // throwing the whole frame away
            if (!SpriteAtlas.Has(sprite)) continue;
            Rect box = ImgFit(dc, sprite, cx, ground + 10, 6.4 * C.TS, h * C.TS);

            // the camp fire throws the same warm, flickering light as the camp's own lamps
            if (sprite == "set_campfire")
            {
                double fire = 0.8 + 0.2 * Math.Sin(time * 11.3);
                Glow(dc, cx, ground - 0.55 * C.TS, 2.3 * C.TS, Color.FromRgb(255, 168, 78), (byte)(72 * fire));
            }

            // the lantern hung off the wagon's tailgate: its spot in the picture, as fractions of
            // the sprite box, so the light stays on the flame whatever size the wagon is drawn at
            if (sprite == "deco_wagon")
            {
                double flame = 0.82 + 0.18 * Math.Sin(time * 7.7 + 0.6);
                Glow(dc, box.X + box.Width * 0.046, box.Y + box.Height * 0.658, 1.9 * C.TS,
                    Color.FromRgb(255, 186, 96), (byte)(64 * flame));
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
