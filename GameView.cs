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

    /// <summary>
    /// The simulation and the renderer are both built for 60 Hz, so the loop paces itself to that: on
    /// a panel that refreshes faster (120 Hz phones are common) it drops the vsyncs that fall inside
    /// the current frame instead of doing twice the work for nothing. The pacing is done in
    /// <see cref="OnVsync"/>, never by skipping a draw inside <see cref="OnDraw"/>.
    /// </summary>
    private const long FramePeriodNanos = 16_666_667;   // one 60 Hz frame
    private const long SkipToleranceNanos = 1_000_000;   // 1 ms: a 60 Hz panel is never skipped

    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly Choreographer.IFrameCallback _frameTicker;
    private double _lastFrame;
    private long _nextFrameNanos;
    private Choreographer? _choreographer;
    private bool _framePending;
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
        _frameTicker = new FrameTicker(this);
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
        ScheduleFrame();
    }

    public void Resume()
    {
        _running = true;
        _clock.Restart();
        _lastFrame = 0;
        _nextFrameNanos = 0;
        ScheduleFrame();
        Invalidate();
    }

    public void Pause() => _running = false;

    // ------------------------------------------------------------------ the frame loop

    /// <summary>
    /// One display vsync. The 60 Hz pacing lives here rather than in <see cref="OnDraw"/> on purpose:
    /// a vsync that falls inside the current frame is dropped *without* invalidating the view. An
    /// invalidated view re-records its whole display list, and a draw that skipped its work would
    /// record an empty one — the framework would then show the bare background for that frame, which
    /// is exactly the flash a limiter inside OnDraw produces. Leaving the invalidation out keeps the
    /// last painted frame on the screen until the next one is due.
    /// </summary>
    private void OnVsync(long frameTimeNanos)
    {
        _framePending = false;
        if (!_running) return;

        if (_nextFrameNanos != 0 && frameTimeNanos + SkipToleranceNanos < _nextFrameNanos)
        {
            ScheduleFrame();                       // still inside the current 60 Hz frame
            return;
        }

        _nextFrameNanos += FramePeriodNanos;
        if (_nextFrameNanos <= frameTimeNanos) _nextFrameNanos = frameTimeNanos + FramePeriodNanos;

        Invalidate();                              // paints in this same vsync's traversal
        ScheduleFrame();
    }

    /// <summary>Asks the choreographer for the next vsync, at most one outstanding.</summary>
    private void ScheduleFrame()
    {
        if (_framePending || !_running || !IsAttachedToWindow) return;
        _framePending = true;
        (_choreographer ??= Choreographer.Instance!).PostFrameCallback(_frameTicker);
    }

    /// <summary>Hands Android's vsync callback to the view.</summary>
    private sealed class FrameTicker : Java.Lang.Object, Choreographer.IFrameCallback
    {
        private readonly GameView _view;
        public FrameTicker(GameView view) => _view = view;
        public void DoFrame(long frameTimeNanos) => _view.OnVsync(frameTimeNanos);
    }

    protected override void OnAttachedToWindow()
    {
        base.OnAttachedToWindow();
        ScheduleFrame();
    }

    protected override void OnDetachedFromWindow()
    {
        _framePending = false;
        _choreographer?.RemoveFrameCallback(_frameTicker);
        base.OnDetachedFromWindow();
    }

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

        // no re-post here: the choreographer tick in OnVsync asks for the next frame, and it is the
        // one place that decides whether the next vsync is worth painting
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
