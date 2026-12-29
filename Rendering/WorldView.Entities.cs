using System.Globalization;
using System.Windows;
using System.Windows.Media;
using GoldFever.Core;
using GoldFever.Gameplay;
using GoldFever.World;

namespace GoldFever.Rendering;

public sealed partial class WorldView
{
    private static readonly Typeface UiFace =
        new(new FontFamily("Segoe UI, Bahnschrift"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

    private void DrawEntities(DrawingContext dc, double time)
    {
        Game game = _game;

        foreach (DroppedItem d in game.Drops)
        {
            ItemInfo info = Items.Get(d.Kind);
            Sprite s = DropSprite(info, d.Variant);
            double h = C.TS * 0.92;
            double w = h * s.Aspect;
            double bob = d.Settled ? Math.Sin(d.Age * 3.2 + d.X * 0.05) * 1.6 : 0;
            Glow(dc, d.X, d.Y - h * 0.4, h * 1.05, Color.FromRgb(info.Tint.r, info.Tint.g, info.Tint.b), 42);
            dc.DrawImage(s.Bitmap, new Rect(d.X - w * 0.5, d.Y - h + bob, w, h));
        }

        foreach (PlacedTnt t in game.Tnts)
        {
            Sprite s = SpriteAtlas.Get("tnt_stick");
            double h = C.TS * 1.05;
            double w = h * s.Aspect;
            double blink = t.Fuse < 0.8 && Math.Sin(t.Age * 38) > 0 ? 1 : 0;
            Glow(dc, t.X, t.Y - h * 0.5, h * 1.25, Color.FromRgb(255, 150, 80), (byte)(46 + 100 * blink));
            dc.DrawImage(s.Bitmap, new Rect(t.X - w * 0.5, t.Y - h, w, h));
            dc.DrawEllipse(C.Brush(255, 226, 140), null, new Point(t.X + w * 0.18, t.Y - h + 3), 2.2 + blink * 1.6, 2.2 + blink * 1.6);
        }

        foreach (FallingBoulder fb in game.Boulders)
        {
            Sprite s = SpriteAtlas.Get(Tiles.SpriteName(fb.Type, fb.Variant, 0));
            double h = C.TS * 1.1;
            double w = h * s.Aspect;
            dc.PushTransform(new RotateTransform(fb.Angle * 57.2958, fb.X, fb.Y - h * 0.5));
            dc.DrawImage(s.Bitmap, new Rect(fb.X - w * 0.5, fb.Y - h, w, h));
            dc.Pop();
        }

        foreach (PlacedPump pump in game.Pumps)
        {
            Sprite s = SpriteAtlas.Get("handpump");
            double h = C.TS * 1.5;
            double w = h * s.Aspect;
            double pulse = 0.5 + 0.5 * Math.Sin(pump.Age * 4.0);
            Glow(dc, pump.X, pump.Y - h * 0.5, C.TS * 1.25, Color.FromRgb(140, 200, 235), (byte)(24 + 24 * pulse));
            dc.DrawImage(s.Bitmap, new Rect(pump.X - w * 0.5, pump.Y - h + 2, w, h));
        }

        DrawMiner(dc);

        foreach (Particle p in game.Particles)
        {
            double f = C.Clamp(p.Life / p.MaxLife, 0, 1);
            byte a = (byte)(255 * Math.Min(1, f * 1.7));
            switch (p.Kind)
            {
                case 2:
                    double pr = p.Size * (1.6 - f * 0.6);
                    dc.DrawEllipse(C.Brush(p.R, p.G, p.B, (byte)(96 * f)), null, new Point(p.X, p.Y), pr, pr);
                    break;
                case 1:
                    double sr = p.Size * f + 0.8;
                    dc.DrawEllipse(C.Brush(p.R, p.G, p.B, a), null, new Point(p.X, p.Y), sr, sr);
                    break;
                case 3:
                    dc.DrawEllipse(C.Brush(p.R, p.G, p.B, (byte)(210 * f)), null, new Point(p.X, p.Y), p.Size, p.Size);
                    break;
                default:
                    dc.DrawRectangle(C.Brush(p.R, p.G, p.B, a), null,
                        new Rect(p.X - p.Size * 0.5, p.Y - p.Size * 0.5, p.Size, p.Size));
                    break;
            }
        }

        foreach (ExplosionFx ex in game.Explosions) DrawExplosion(dc, ex);

        foreach (FloatText ft in game.Floaters)
        {
            double a = C.Clamp(ft.Life / 0.55, 0, 1);
            FormattedText text = new(ft.Text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, UiFace, 15,
                C.Brush(ft.Color.R, ft.Color.G, ft.Color.B, (byte)(255 * a)), 1.0);
            dc.DrawText(text, new Point(ft.X - text.Width * 0.5, ft.Y));
        }

        DrawBuildWheel(dc);
    }

    /// <summary>
    /// Sprite of a dropped piece of loot. The ancient key never got art of its own, so anything the
    /// atlas does not know falls back to the artifact rock tile instead of throwing out of the
    /// render loop.
    /// </summary>
    private static Sprite DropSprite(ItemInfo info, int variant)
    {
        string name = info.Sprites[Math.Clamp(variant, 0, info.Sprites.Length - 1)];
        if (!SpriteAtlas.Has(name)) name = info.Icon;
        if (!SpriteAtlas.Has(name)) name = "gemtile4";
        return SpriteAtlas.Get(name);
    }

    /// <summary>Hold-to-build wheel: owned placeables plus a cancel slot, drawn above the miner.</summary>
    private void DrawBuildWheel(DrawingContext dc)
    {
        if (!_game.BuildWheelOpen) return;
        IReadOnlyList<ItemKind> items = _game.WheelItems;
        int count = _game.WheelSlotCount; // items + 1 cancel slot
        double size = Game.WheelSlotSize;

        (double fx, double fy) = _game.WheelSlotCenter(0, count);
        (double lx, _) = _game.WheelSlotCenter(count - 1, count);
        const double pad = 10;
        Rect panel = new(fx - size * 0.5 - pad, fy - size * 0.5 - pad,
            lx - fx + size + pad * 2, size + pad * 2);
        dc.DrawRoundedRectangle(C.Brush(12, 14, 18, 216), new Pen(C.Brush(255, 255, 255, 0x36), 1.2), panel, 14, 14);

        for (int i = 0; i < count; i++)
        {
            (double cx, double cy) = _game.WheelSlotCenter(i, count);
            bool selected = i == _game.BuildWheelIndex;
            bool cancel = i == items.Count;
            double s = selected ? size * 1.05 : size;
            Rect box = new(cx - s * 0.5, cy - s * 0.5, s, s);
            Brush bg = cancel ? C.Brush(64, 22, 26, 235) : C.Brush(26, 30, 36, 235);
            Brush border = selected ? C.Brush(245, 179, 1) : C.Brush(255, 255, 255, 0x46);
            dc.DrawRoundedRectangle(bg, new Pen(border, selected ? 2.6 : 1.2), box, 9, 9);

            if (cancel)
            {
                Pen x = new(C.Brush(235, 87, 87), 3);
                dc.DrawLine(x, new Point(cx - 9, cy - 9), new Point(cx + 9, cy + 9));
                dc.DrawLine(x, new Point(cx + 9, cy - 9), new Point(cx - 9, cy + 9));
                continue;
            }

            ItemInfo info = Items.Get(items[i]);
            Sprite sp = SpriteAtlas.Get(info.Icon);
            double ih = s * 0.6, iw = ih * sp.Aspect;
            if (iw > s * 0.72) { iw = s * 0.72; ih = iw / sp.Aspect; }
            dc.DrawImage(sp.Bitmap, new Rect(cx - iw * 0.5, cy - ih * 0.5 - 2.5, iw, ih));
            int n = _game.Pack.Count(info.Kind);
            if (n > 1)
            {
                FormattedText cnt = new(n.ToString(), CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    UiFace, 10, C.Brush(255, 236, 176), 1.0);
                dc.DrawText(cnt, new Point(cx + s * 0.5 - 12 - cnt.Width, cy + s * 0.5 - 15));
            }
        }

        FormattedText cap = new(_game.WheelCaption, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            UiFace, 12.5, C.Brush(C.Text), 1.0);
        double capY = panel.Bottom + 7;
        Rect capBg = new(_game.Miner.X - cap.Width * 0.5 - 9, capY - 2.5, cap.Width + 18, cap.Height + 5);
        dc.DrawRoundedRectangle(C.Brush(12, 14, 18, 205), null, capBg, 6, 6);
        dc.DrawText(cap, new Point(_game.Miner.X - cap.Width * 0.5, capY));
    }

    private void DrawExplosion(DrawingContext dc, ExplosionFx ex)
    {
        double t = C.Clamp(ex.Age / ExplosionFx.Duration, 0, 1);
        double radiusPx = (ex.Radius + 1.1) * C.TS;
        double grow = C.Smooth01(Math.Min(1, t * 2.2));
        double size = radiusPx * (0.55 + 0.62 * grow);

        string frame = t < 0.16 ? "exp0" : t < 0.32 ? "exp1" : t < 0.48 ? "exp2" : t < 0.62 ? "exp3"
            : t < 0.76 ? "smoke0" : t < 0.9 ? "smoke1" : "smoke2";
        Sprite s = SpriteAtlas.Get(frame);
        double opacity = t < 0.62 ? 1.0 : C.Clamp((1 - t) / 0.38 * 1.25, 0, 1);
        double h = size;
        double w = h * s.Aspect;
        dc.PushOpacity(opacity);
        dc.DrawImage(s.Bitmap, new Rect(ex.X - w * 0.5, ex.Y - h * 0.5, w, h));
        dc.Pop();

        if (t < 0.22)
        {
            double f = 1 - t / 0.22;
            dc.DrawEllipse(C.Brush(255, 246, 220, (byte)(210 * f)), null,
                new Point(ex.X, ex.Y), radiusPx * 0.75 * f, radiusPx * 0.75 * f);
        }
    }

    // the miner is painted by WorldArt, so the debug inspector's magnifying glass can show him too
    private void DrawMiner(DrawingContext dc) => WorldArt.DrawMiner(dc, _game);
}
