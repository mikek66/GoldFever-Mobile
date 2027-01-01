using System.Windows;
using System.Windows.Media;
using GoldFever.Core;
using GoldFever.World;

namespace GoldFever.Rendering;

public sealed partial class WorldView
{
    private void DrawShelter(DrawingContext dc, double cx, double ground, double time)
    {
        int tier = Math.Clamp(_game.ShelterTier, 0, Gear.MaxShelterTier);
        Sprite s = SpriteAtlas.Get("shelter" + tier);
        double w = 9.8 * C.TS;              // same footprint on the surface for every level
        double h = w / s.Aspect;
        double bottom = ground + 12;
        dc.DrawImage(s.Bitmap, new Rect(cx - w * 0.5, bottom - h, w, h));

        // warm light spilling out of the shelter
        double flick = 0.85 + 0.15 * Math.Sin(time * 9.3);
        Glow(dc, cx, ground - h * 0.42, 2.9 * C.TS, Color.FromRgb(255, 184, 100), (byte)(72 * flick));

        Label(dc, "SHELTER", cx, bottom - h - 14, 0.34);
    }

    private void DrawStore(DrawingContext dc, double cx, double ground, double time)
    {
        // the trading post itself: the storefront from Sheet15, drawn at the shelter's footprint
        // (its own porch, crates, barrel and hitching rail are part of the art now)
        Sprite s = SpriteAtlas.Get("bld_store");
        double w = 8.6 * C.TS;
        double h = w / s.Aspect;
        double bottom = ground + 12;
        dc.DrawImage(s.Bitmap, new Rect(cx - w * 0.5, bottom - h, w, h));

        // the light in the shop windows and the lantern beside the door
        double flick = 0.85 + 0.15 * Math.Sin(time * 8.1 + 1);
        Glow(dc, cx, bottom - h * 0.4, 3.0 * C.TS, Color.FromRgb(255, 190, 96), (byte)(80 * flick));
        Glow(dc, cx, ground - 0.4 * C.TS, 2.4 * C.TS, Color.FromRgb(255, 186, 100), 40);

        Label(dc, "STORE", cx, bottom - h - 14, 0.34);
    }

    /// <summary>
    /// One of the two homesteads Sheet15 carries. They are scenery only — the miner can never use
    /// them — so they stand out along the claim with no label, just the warm light in their windows.
    /// </summary>
    private void DrawHomestead(DrawingContext dc, double cx, double ground, string sprite, double widthTiles)
    {
        Sprite s = SpriteAtlas.Get(sprite);
        double w = widthTiles * C.TS;
        double h = w / s.Aspect;
        double bottom = ground + 12;
        dc.DrawImage(s.Bitmap, new Rect(cx - w * 0.5, bottom - h, w, h));
        Glow(dc, cx, bottom - h * 0.38, 2.5 * C.TS, Color.FromRgb(255, 186, 100), 34);
    }

    private void DrawMine(DrawingContext dc, double cx, double ground)
    {
        ImgFit(dc, "wood_gate", cx, ground + 10, 4.5 * C.TS, 4.6 * C.TS);
        double railH = 1.5 * C.TS;
        double railW = railH * 148.0 / 54.0;
        ImgFit(dc, "rails", cx + 2.4 * C.TS + railW * 0.5, ground + 10, railW, railH);
        ImgFit(dc, "crate", cx - 2.6 * C.TS, ground + 8, 1.3 * C.TS, 1.3 * C.TS);

        Label(dc, "MINE", cx, ground + 12 - 4.6 * C.TS - 18, 0.34);
    }
}
