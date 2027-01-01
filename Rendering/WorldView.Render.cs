using System.Windows;
using System.Windows.Media;
using GoldFever.Core;
using GoldFever.Gameplay;

namespace GoldFever.Rendering;

public sealed partial class WorldView
{
    private static readonly Brush CaveBrush = C.Brush(C.CaveBg);

    private Point[]? _stars;

    private void OnRender(DrawingContext dc)
    {
        double W = ActualWidth, H = ActualHeight;
        if (W < 4 || H < 4) return;
        UpdateViewport();

        Game game = _game;
        dc.DrawRectangle(CaveBrush, null, new Rect(0, 0, W, H));
        if (game.World == null) return;

        double zoom = Zoom;
        double time = ElapsedSeconds;
        double shakeX = 0, shakeY = 0;
        if (game.Shake > 0.001)
        {
            shakeX = Math.Sin(time * 61.0) * game.Shake * 9;
            shakeY = Math.Cos(time * 47.0) * game.Shake * 7;
        }

        double offX = W * 0.5 - game.CamX * zoom + shakeX;
        double offY = H * 0.5 - game.CamY * zoom + shakeY;
        double viewLeft = game.CamX - ViewW * 0.5;
        double viewTop = game.CamY - ViewH * 0.5;

        dc.PushTransform(new MatrixTransform(zoom, 0, 0, zoom, offX, offY));
        DrawSky(dc, viewLeft, viewTop, time);
        DrawWeatherSky(dc, viewLeft, viewTop, time);
        DrawElevatorShafts(dc, viewLeft, viewTop);
        DrawTiles(dc, viewLeft, viewTop, time);
        DrawProps(dc, viewLeft, viewTop, time);
        DrawElevators(dc, viewLeft, viewTop, time);
        DrawEntities(dc, time);
        DrawWeather(dc, viewLeft, viewTop, time);
        dc.Pop();

        DrawLighting(dc, offX, offY, zoom, time);
        DrawWeatherOverlay(dc, W, H);
        DrawPostFx(dc, W, H);
    }

    // ------------------------------------------------------------------ tiles

    // the tiles themselves are painted by WorldArt, so the debug inspector's magnifying glass can
    // draw exactly the same art at 1:1
    private void DrawTiles(DrawingContext dc, double viewLeft, double viewTop, double time)
        => WorldArt.DrawTiles(dc, _game, viewLeft, viewTop, ViewW, ViewH, time);
}
