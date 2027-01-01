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

    /// <summary>
    /// Longest frame the host hands to the game. The game slices whatever it is given into 60 Hz
    /// steps of its own (see <see cref="GoldFeverGame.Update"/>), so this only has to stop a whole
    /// backgrounded minute from being replayed at once: it is deliberately several frames long, so a
    /// frame that ran long loses no game time at all.
    /// </summary>
    private const double MaxFrameSeconds = 0.25;

    /// <summary>A frame this long has missed a vsync at 60 Hz; worth a log line when it keeps happening.</summary>
    private const double SlowFrameMs = 34;

    /// <summary>How often the slow-frame count is reported, in seconds of wall time.</summary>
    private const double FrameReportSeconds = 5;

    /// <summary>A frame this long is a crawl, not a hitch: its breakdown is worth a line of its own.</summary>
    private const double CrawlFrameMs = 100;

    /// <summary>Most crawl-frame breakdowns logged in one session, so a bad minute cannot flood the log.</summary>
    private const int CrawlReportLimit = 40;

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
    private int _slowFrames;
    private int _crawlReports;
    private int _lastGen0;
    private int _lastGen2;
    private int _frameCount;
    private int _lastRevision;
    private double _frameMsSum;
    private double _worstFrameMs;
    private double _worstUpdateMs;
    private double _worstDrawMs;
    private double _lastFrameReport;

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
        _lastFrameReport = 0;
        _slowFrames = 0;
        _frameCount = 0;
        _frameMsSum = 0;
        _worstFrameMs = 0;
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
        public void DoFrame(long frameTimeNanos)
            => _view.Guarded("frame", () => _view.OnVsync(frameTimeNanos));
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

    /// <summary>Back gesture: pause first, leave the app from the title screen.</summary>
    public bool HandleBack()
    {
        if (_game == null) return false;
        if (_game.Game.Screen == GoldFever.Gameplay.ScreenState.MainMenu) return false;
        Guarded("back", _game.Back);
        Invalidate();
        return true;
    }

    protected override void OnSizeChanged(int w, int h, int oldw, int oldh)
    {
        base.OnSizeChanged(w, h, oldw, oldh);
        Guarded("start", StartGame);
        if (_game != null) Guarded("resize", () => _game.Resize(w, h));
    }

    protected override void OnDraw(Android.Graphics.Canvas canvas)
    {
        base.OnDraw(canvas);
        Guarded("frame", () => DrawFrame(canvas));
    }

    private void DrawFrame(Android.Graphics.Canvas canvas)
    {
        long frameStart = Stopwatch.GetTimestamp();

        GoldFeverGame? game = _game;
        if (game == null)
        {
            if (Width > 0 && Height > 0) Guarded("start", StartGame);
            if (_game == null) return;
            game = _game;
        }

        long updateStart = 0, drawStart = 0;
        double updateMs = 0, drawMs = 0;

        if (_running)
        {
            double now = _clock.Elapsed.TotalSeconds;
            // the whole real gap goes to the game - it slices it itself, so a long frame keeps time
            double dt = Math.Min(MaxFrameSeconds, Math.Max(0, now - _lastFrame));
            _lastFrame = now;
            updateStart = Stopwatch.GetTimestamp();
            try
            {
                game.Update(dt);
            }
            catch (Exception ex)
            {
                if (_drawErrors++ < 8) Log.Error(LogTag, "update failed: " + ex);
            }
            updateMs = (Stopwatch.GetTimestamp() - updateStart) * 1000.0 / Stopwatch.Frequency;
        }

        drawStart = Stopwatch.GetTimestamp();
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
        drawMs = (Stopwatch.GetTimestamp() - drawStart) * 1000.0 / Stopwatch.Frequency;

        if (_firstFrameDrawn && _drawErrors == 0 && !_loggedFirstFrame)
        {
            _loggedFirstFrame = true;
            Log.Info(LogTag, $"first frame painted at {Width}x{Height}");
        }

        // a frame this long is what makes the whole game feel slow: say so, once every few seconds,
        // so a device that starts missing vsyncs can be diagnosed from the log alone
        ReportFrameTime((Stopwatch.GetTimestamp() - frameStart) * 1000.0 / Stopwatch.Frequency, updateMs, drawMs);

        // no re-post here: the choreographer tick in OnVsync asks for the next frame, and it is the
        // one place that decides whether the next vsync is worth painting
    }

    /// <summary>
    /// Runs one piece of the loop, reporting whatever it throws instead of letting it escape into
    /// Java. An exception that crosses back into a Java callback arrives as a JavaProxyThrowable and
    /// takes the whole process down: the shift is lost, the game restarts at the title card and
    /// nothing says why. A stray bug in a touch, a frame or a screen should cost that one frame, not
    /// the session — this is the guard that keeps the mine open.
    /// </summary>
    private void Guarded(string what, Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            if (_drawErrors++ < 24) Log.Error(LogTag, what + " failed: " + ex);
        }
    }

    /// <summary>
    /// Keeps a running picture of the frame rate and logs it every few seconds: how many frames were
    /// painted, their average and worst, and how many overran a vsync. A slow-motion episode then
    /// leaves a timeline in the log instead of having to be caught live, and a healthy session says
    /// so in one line every five seconds.
    ///
    /// A frame that takes a tenth of a second also logs where its time went - the simulation, the
    /// painting, and the state of the managed heap - because that is the frame that makes the game
    /// crawl and the three answers look nothing alike.
    /// </summary>
    private void ReportFrameTime(double frameMs, double updateMs, double drawMs)
    {
        _frameCount++;
        _frameMsSum += frameMs;
        if (frameMs > _worstFrameMs)
        {
            _worstFrameMs = frameMs;
            _worstUpdateMs = updateMs;
            _worstDrawMs = drawMs;
        }
        if (frameMs > SlowFrameMs) _slowFrames++;

        if (frameMs > CrawlFrameMs && _crawlReports < CrawlReportLimit)
        {
            _crawlReports++;
            int gen0 = GC.CollectionCount(0), gen2 = GC.CollectionCount(2);
            long heap = GC.GetTotalMemory(false);
            Log.Warn(LogTag,
                $"frame {frameMs:0} ms (update {updateMs:0} ms, draw {drawMs:0} ms), managed heap "
                + $"{heap / 1048576.0:0.0} MB, collections +{gen0 - _lastGen0} gen0 +{gen2 - _lastGen2} gen2"
                + StateLine());
            _lastGen0 = gen0;
            _lastGen2 = gen2;
        }

        double now = _clock.Elapsed.TotalSeconds;
        double window = now - _lastFrameReport;
        if (window < FrameReportSeconds) return;

        double average = _frameMsSum / Math.Max(1, _frameCount);
        double fps = _frameCount / Math.Max(0.001, window);
        string line = $"{_frameCount} frames in {window:0.0} s ({fps:0} fps), avg {average:0.0} ms, "
                    + $"worst {_worstFrameMs:0} ms (update {_worstUpdateMs:0}, draw {_worstDrawMs:0}), "
                    + $"{_slowFrames} over {SlowFrameMs:0} ms";
        if (_slowFrames > 0) Log.Warn(LogTag, line);
        else Log.Info(LogTag, line);

        _lastFrameReport = now;
        _frameCount = 0;
        _frameMsSum = 0;
        _worstFrameMs = 0;
        _worstUpdateMs = 0;
        _worstDrawMs = 0;
        _slowFrames = 0;
        _lastGen0 = GC.CollectionCount(0);
        _lastGen2 = GC.CollectionCount(2);
    }

    /// <summary>
    /// What the mine looks like this frame, for a crawl-frame line: the screen, the depth and how many
    /// things are alive. A list that has run away - particles, dropped loot, falling boulders - and a
    /// world that keeps changing every frame look nothing alike here.
    /// </summary>
    private string StateLine()
    {
        GoldFeverGame? game = _game;
        if (game == null || game.Game.World == null) return "";
        Gameplay.Game g = game.Game;
        int revision = g.World.Revision;
        int revisionDelta = revision - _lastRevision;
        _lastRevision = revision;
        return $", {g.Screen} at {g.DepthFeet} ft, particles {g.Particles.Count}, loot {g.Drops.Count}, "
             + $"boulders {g.Boulders.Count}, tnt {g.Tnts.Count}, lifts {g.Elevators.Count}, "
             + $"tiles changed {revisionDelta}";
    }

    // ------------------------------------------------------------------ touch

    public override bool OnTouchEvent(MotionEvent? e)
    {
        if (e == null || _game == null) return true;
        Guarded("touch", () => DispatchTouch(e));
        return true;
    }

    private void DispatchTouch(MotionEvent e)
    {
        GoldFeverGame? game = _game;
        if (game == null) return;

        switch (e.ActionMasked)
        {
            case MotionEventActions.Down:
            case MotionEventActions.PointerDown:
            {
                int index = e.ActionIndex;
                game.TouchDown(e.GetPointerId(index), e.GetX(index), e.GetY(index));
                break;
            }
            case MotionEventActions.Move:
            {
                for (int i = 0; i < e.PointerCount; i++)
                    game.TouchMove(e.GetPointerId(i), e.GetX(i), e.GetY(i));
                break;
            }
            case MotionEventActions.Up:
            case MotionEventActions.PointerUp:
            {
                int index = e.ActionIndex;
                game.TouchUp(e.GetPointerId(index), e.GetX(index), e.GetY(index));
                break;
            }
            case MotionEventActions.Cancel:
            {
                for (int i = 0; i < e.PointerCount; i++)
                    game.TouchUp(e.GetPointerId(i), -1000, -1000);
                break;
            }
        }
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
