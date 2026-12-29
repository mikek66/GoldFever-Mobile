using System.Windows;
using System.Windows.Media;
using GoldFever.Core;
using GoldFever.Gameplay;

namespace GoldFever.Rendering;

public sealed partial class WorldView
{
    private static readonly Brush ShaftBack = C.Brush(22, 18, 14, 214);
    private static readonly Brush ShaftMouthShade = C.Brush(0, 0, 0, 96);
    private static readonly Brush CarFloor = C.Brush(124, 98, 64);
    private static readonly Pen ShaftRail = MakePen(116, 92, 60, 2.6);
    private static readonly Pen ShaftTie = MakePen(86, 68, 46, 1.5);
    private static readonly Pen CarCablePen = MakePen(164, 140, 104, 1.8);
    private static readonly Pen CarFloorEdge = MakePen(54, 42, 28, 1.2);

    // ---- elevator geometry, in tiles ----
    private const double LiftCarSize = 2.6;     // the caged car rides inside the three tile shaft
    private const double HeadPostH = 3.0;       // head frame posts standing on the shaft mouth
    private const double PulleyH = 3.3;         // pulley block (sheave + ropes) hanging from the head beam

    private static Pen MakePen(byte r, byte g, byte b, double width)
    {
        Pen p = new(C.Brush(r, g, b), width);
        p.Freeze();
        return p;
    }

    /// <summary>Draws a sprite at a fixed width, bottom-anchored — for beams that span the shaft.</summary>
    private static void ImgWidth(DrawingContext dc, string name, double cx, double bottomY, double width)
    {
        Sprite s = SpriteAtlas.Get(name);
        double h = width / s.Aspect;
        dc.DrawImage(s.Bitmap, new Rect(cx - width * 0.5, bottomY - h, width, h));
    }

    /// <summary>
    /// Shafts of the player-placed elevators: a dark opening three tiles wide — wide enough for the
    /// lift car to ride up and down inside it — with guide rails, cross ties and the shadowed mouth
    /// the car rises into. Drawn behind the tiles so water in the shaft and anything built inside it
    /// still shows through.
    /// </summary>
    private void DrawElevatorShafts(DrawingContext dc, double viewLeft, double viewTop)
    {
        if (_game.Elevators.Count == 0) return;
        double viewRight = viewLeft + ViewW, viewBottom = viewTop + ViewH;
        foreach (PlacedElevator e in _game.Elevators)
        {
            double x0 = e.LeftX, x1 = e.RightX;
            double y0 = e.HeadY, y1 = e.BottomY;
            if (x1 < viewLeft || x0 > viewRight || y1 < viewTop || y0 > viewBottom) continue;

            dc.DrawRectangle(ShaftBack, null, new Rect(x0 + 1, y0, e.Width - 2, y1 - y0));
            // the shaft mouth sits in shadow: the car rises up into the dark
            dc.DrawRectangle(ShaftMouthShade, null, new Rect(x0 + 1, y0, e.Width - 2, C.TS * C.ElevatorHeadroomTiles));
            dc.DrawLine(ShaftRail, new Point(x0 + 6, y0), new Point(x0 + 6, y1));
            dc.DrawLine(ShaftRail, new Point(x1 - 6, y0), new Point(x1 - 6, y1));
            for (double ty = y0 + C.TS * 1.5; ty < y1 - 2; ty += C.TS * 2)
                dc.DrawLine(ShaftTie, new Point(x0 + 3, ty), new Point(x1 - 3, ty));
        }
    }

    /// <summary>
    /// Lift cars of the player-placed elevators: a timber head frame over the shaft mouth carrying
    /// the Sheet1 pulley block, the hoist ropes down to the caged car riding inside the shaft and the
    /// car floor at the height the miner stands on.
    /// </summary>
    private void DrawElevators(DrawingContext dc, double viewLeft, double viewTop, double time)
    {
        if (_game.Elevators.Count == 0) return;
        double viewRight = viewLeft + ViewW, viewBottom = viewTop + ViewH;
        foreach (PlacedElevator e in _game.Elevators)
        {
            double cx = e.X;
            double mouthY = e.HeadY;
            double carW = LiftCarSize * C.TS, carH = LiftCarSize * C.TS;
            if (cx + C.TS * 4 < viewLeft || cx - C.TS * 4 > viewRight
                || e.BottomY < viewTop - C.TS * 4 || mouthY - C.TS * 5 > viewBottom) continue;

            // warm lamp under the car
            double flick = 0.82 + 0.18 * Math.Sin(time * 6.0 + e.Col * 1.7);
            Glow(dc, cx, e.CarY - C.TS * 0.9, C.TS * 1.9, Color.FromRgb(255, 214, 130), (byte)(48 * flick));

            // head frame: two posts standing on the shaft mouth carrying the beam the pulley hangs from
            double beamY = mouthY - HeadPostH * C.TS;
            double postH = HeadPostH * C.TS + C.TS * 0.4;
            ImgFit(dc, "wood_post2", e.LeftX + 5, mouthY + C.TS * 0.4, 0.55 * C.TS, postH);
            ImgFit(dc, "wood_post2", e.RightX - 5, mouthY + C.TS * 0.4, 0.55 * C.TS, postH);
            ImgWidth(dc, "plat_plank", cx, beamY + 5, e.Width + 18);

            // the pulley sheave bolted under the beam, its ropes hanging down the shaft
            double pulleyH = PulleyH * C.TS;
            double pulleyW = pulleyH * SpriteAtlas.Get("pulley_rope").Aspect;
            ImgFit(dc, "pulley_rope", cx, beamY + 8 + pulleyH, pulleyW, pulleyH);

            // hoist ropes from the sheave down to the car once the car has dropped below them
            double ropeY = beamY + 8 + pulleyH;
            double cageTop = e.CarY + 5 - carH;
            if (cageTop > ropeY + 1)
            {
                double ropeX = pulleyW * 0.337;
                dc.DrawLine(CarCablePen, new Point(cx - ropeX, ropeY), new Point(cx - carW * 0.24, cageTop));
                dc.DrawLine(CarCablePen, new Point(cx + ropeX, ropeY), new Point(cx + carW * 0.24, cageTop));
            }

            // the caged car rides inside the shaft, its floor at the height the miner stands on
            ImgFit(dc, "cage", cx, e.CarY + 5, carW, carH);
            dc.DrawRectangle(CarFloor, CarFloorEdge, new Rect(cx - e.Width * 0.5 + 5, e.CarY - 2, e.Width - 10, 6));
        }
    }
}
