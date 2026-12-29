using System.Diagnostics;
using Android.Content;
using Android.Runtime;
using Android.Util;
using Android.Views;
using RectF = Android.Graphics.RectF;
using GoldFever.Core;
using GoldFever.Gameplay;
using GoldFever.Rendering;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GoldFever;

/// <summary>
/// The game surface: an Android view that owns the frame loop, feeds the touch screen into the game
/// and paints each frame through the mini-WPF drawing context. It is the phone's counterpart of the
/// desktop window — same simulation, same renderer, same art.
/// </summary>
public sealed class GameView : View
{
    private const string LogTag = "GoldFever";

    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private double _lastFrame;
    private GoldFeverGame? _game;
    private bool _running;
    private bool _started;
    private bool _firstFrameDrawn;
    private bool _loggedFirstFrame;
    private int _drawErrors;

    public GameView(Context context) : base(context)
    {
        Focusable = true;
        FocusableInTouchMode = true;
        SetWillNotDraw(false);
        KeepScreenOn = true;
        SetBackgroundColor(Android.Graphics.Color.Rgb(9, 11, 14));
    }

    /// <summary>Builds the game once the surface exists, so the first frame already has a viewport.</summary>
    private void StartGame()
    {
        if (_started) return;
        _started = true;
        Log.Info(LogTag, $"starting: view {Width}x{Height}, assets {AppStorage.AssetDir}");

        GoldFeverGame game = new();
        game.QuitRequested += () => ((Android.App.Activity?)Context)?.Finish();

        double density = Resources?.DisplayMetrics?.Density ?? 1.0;
        game.Start(density);
        game.Resize(Width, Height);
        _game = game;
        Log.Info(LogTag, $"game ready: {SpriteAtlas.SheetCount} sheets, density {density:0.##}");

        _lastFrame = _clock.Elapsed.TotalSeconds;
        _running = true;
    }

    public void Resume()
    {
        _running = true;
        _clock.Restart();
        _lastFrame = 0;
        Invalidate();
    }

    public void Pause() => _running = false;

    /// <summary>Android's back gesture: pause first, leave the app from the title screen.</summary>
    public bool HandleBack()
    {
        if (_game == null) return false;
        if (_game.Game.Screen == GoldFever.Gameplay.ScreenState.MainMenu) return false;
        _game.Back();
        Invalidate();
        return true;
    }

    protected override void OnSizeChanged(int w, int h, int oldw, int oldh)
    {
        base.OnSizeChanged(w, h, oldw, oldh);
        StartGame();
        _game?.Resize(w, h);
    }

    protected override void OnDraw(Android.Graphics.Canvas canvas)
    {
        base.OnDraw(canvas);

        GoldFeverGame? game = _game;
        if (game == null)
        {
            if (Width > 0 && Height > 0) StartGame();
            if (_game == null) return;
            game = _game;
        }

        if (_running)
        {
            double now = _clock.Elapsed.TotalSeconds;
            double dt = Math.Min(0.05, Math.Max(0, now - _lastFrame));
            _lastFrame = now;
            try
            {
                game.Update(dt);
            }
            catch (Exception ex)
            {
                if (_drawErrors++ < 8) Log.Error(LogTag, "update failed: " + ex);
            }
        }

        DrawingContext dc = new(canvas);
        try
        {
            game.Draw(dc);
            _firstFrameDrawn = true;
        }
        catch (Exception ex)
        {
            if (_drawErrors++ < 8) Log.Error(LogTag, "draw failed: " + ex);
        }

        if (_firstFrameDrawn && _drawErrors == 0 && !_loggedFirstFrame)
        {
            _loggedFirstFrame = true;
            Log.Info(LogTag, $"first frame painted at {Width}x{Height}");
        }

        // the loop is tied to the display: draw, then ask for the next frame
        PostInvalidateOnAnimation();
    }

    // ------------------------------------------------------------------ touch

    public override bool OnTouchEvent(MotionEvent? e)
    {
        if (e == null || _game == null) return true;

        switch (e.ActionMasked)
        {
            case MotionEventActions.Down:
            case MotionEventActions.PointerDown:
            {
                int index = e.ActionIndex;
                _game.TouchDown(e.GetPointerId(index), e.GetX(index), e.GetY(index));
                break;
            }
            case MotionEventActions.Move:
            {
                for (int i = 0; i < e.PointerCount; i++)
                    _game.TouchMove(e.GetPointerId(i), e.GetX(i), e.GetY(i));
                break;
            }
            case MotionEventActions.Up:
            case MotionEventActions.PointerUp:
            {
                int index = e.ActionIndex;
                _game.TouchUp(e.GetPointerId(index), e.GetX(index), e.GetY(index));
                break;
            }
            case MotionEventActions.Cancel:
            {
                for (int i = 0; i < e.PointerCount; i++)
                    _game.TouchUp(e.GetPointerId(i), -1000, -1000);
                break;
            }
        }
        return true;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _running = false;
            try { _game?.Audio?.Dispose(); } catch (Exception) { }
        }
        base.Dispose(disposing);
    }
}
