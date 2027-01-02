using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using GoldFever.Core;
using GoldFever.Gameplay;
using GoldFever.Input;

namespace GoldFever.Rendering;

/// <summary>
/// The game surface: the camera, the viewport and the on-screen joystick. On the desktop this was a
/// WPF <c>FrameworkElement</c>; here the same partial class is driven by the Android view, which
/// hands it a canvas and the touch positions. All the painting lives in the other partials
/// (sky, props, entities, buildings, elevators, post fx, world art) and is shared verbatim.
/// </summary>
public sealed partial class WorldView
{
    // The stick ignores a wobble around its centre and then stretches the rest of the travel back
    // over 0..1, so a resting thumb reads as a clean stop while the ring's limit still means full
    // speed. Sideways gets the wider band: a thumb naturally rolls a little left and right while it
    // holds the stick up or down, and that wobble should not steer the miner.
    private const double JoystickDeadZoneX = 0.30;
    private const double JoystickDeadZoneY = 0.22;

    /// <summary>One dp: the HUD and the joystick scale their sizes with the screen density.</summary>
    public static double UiScale { get; set; } = 1;

    private readonly Game _game;
    private readonly Stopwatch _clock = Stopwatch.StartNew();

    private Point _joyPointer;
    private bool _joyDragging;
    private bool _leftHanded;

    public WorldView(Game game)
    {
        _game = game;
        _joyPointer = JoystickCenter;
    }

    /// <summary>Collects the on-screen controls; set by the host.</summary>
    public TouchInput? Input { get; set; }

    /// <summary>
    /// True while the thumb controls are laid out for a left-handed player: the stick moves to the
    /// bottom-right corner, and the host mirrors its DIG / JUMP / USE cluster to the bottom-left so
    /// the pick stays under the thumb that is not steering. The stick is let go of as it moves,
    /// because its rest position has just left the finger that was holding it.
    /// </summary>
    public bool LeftHanded
    {
        get => _leftHanded;
        set
        {
            if (_leftHanded == value) return;
            _leftHanded = value;
            JoystickUp();
        }
    }

    public double Zoom { get; private set; } = 1;
    public double ViewW { get; private set; }
    public double ViewH { get; private set; }

    /// <summary>Size of the drawable area in pixels (the phone's screen, or the window).</summary>
    public double ActualWidth { get; private set; }
    public double ActualHeight { get; private set; }

    public double ElapsedSeconds => _clock.Elapsed.TotalSeconds;

    /// <summary>
    /// The visible world is a fixed number of tiles tall, exactly like the desktop window: the zoom
    /// is derived from the screen height, so a phone and a monitor show the miner at the same size
    /// in tiles and the mine scrolls the same way on both.
    /// </summary>
    public void SetViewport(double width, double height)
    {
        ActualWidth = Math.Max(1, width);
        ActualHeight = Math.Max(1, height);
        UpdateViewport();
        _joyPointer = JoystickCenter;
    }

    private void UpdateViewport()
    {
        double h = Math.Max(1, ActualHeight);
        double w = Math.Max(1, ActualWidth);
        Zoom = h / (C.VisibleTilesY * C.TS);
        ViewW = w / Zoom;
        ViewH = h / Zoom;
        _game.ViewW = ViewW;
        _game.ViewH = ViewH;
    }

    /// <summary>Turns a screen (pixel) position into world pixels, for aiming and taps.</summary>
    public (double x, double y) ScreenToWorld(Point p)
        => (_game.CamX + (p.X - ActualWidth * 0.5) / Zoom, _game.CamY + (p.Y - ActualHeight * 0.5) / Zoom);

    /// <summary>Paints the world; the host calls this from the Android view's OnDraw.</summary>
    public void Draw(DrawingContext dc)
    {
        if (ActualWidth < 4 || ActualHeight < 4) return;
        OnRender(dc);
    }

    // ------------------------------------------------------------------ the joystick

    private double JoystickRadius => 62 * UiScale;

    /// <summary>
    /// Centre of the thumbstick: bottom-left, but clear of the screen edges — the bottom strip and
    /// the left edge belong to the system's gesture navigation, so the stick sits inside them. A
    /// left-handed player gets the same spot mirrored into the bottom-right corner, the same
    /// clearances in from the right edge.
    /// </summary>
    public Point JoystickCenter
    {
        get
        {
            double x = JoystickRadius + 56 * UiScale;
            double y = Math.Max(JoystickRadius + 56 * UiScale, ActualHeight - JoystickRadius - 58 * UiScale);
            return new Point(_leftHanded ? ActualWidth - x : x, y);
        }
    }

    public bool JoystickDragging => _joyDragging;

    /// <summary>Knob position in screen pixels, clamped to the ring.</summary>
    public Point JoystickKnobScreen
    {
        get
        {
            Point center = JoystickCenter;
            double x = C.Clamp(_joyPointer.X, center.X - JoystickRadius, center.X + JoystickRadius);
            double y = C.Clamp(_joyPointer.Y, center.Y - JoystickRadius, center.Y + JoystickRadius);
            return new Point(x, y);
        }
    }

    /// <summary>True when a touch at this screen position belongs to the joystick.</summary>
    public bool JoystickHitArea(double x, double y)
    {
        Point center = JoystickCenter;
        double dx = x - center.X, dy = y - center.Y;
        double reach = JoystickRadius + 40 * UiScale;
        return dx * dx + dy * dy <= reach * reach;
    }

    public void JoystickDown(double x, double y)
    {
        _joyDragging = true;
        UpdateJoystick(new Point(x, y));
    }

    public void JoystickMove(double x, double y)
    {
        if (_joyDragging) UpdateJoystick(new Point(x, y));
    }

    public void JoystickUp()
    {
        _joyDragging = false;
        _joyPointer = JoystickCenter;
        if (Input == null) return;
        Input.VJoyActive = false;
        Input.VJoyX = 0;
        Input.VJoyY = 0;
    }

    private void UpdateJoystick(Point p)
    {
        _joyPointer = p;
        if (Input == null) return;
        Point center = JoystickCenter;
        Vector delta = p - center;
        // full speed is reached a little before the ring's edge, so a thumb never has to be dragged
        // right out to the rim just to walk at a decent pace
        double travel = JoystickRadius * 0.72;
        // the stick reads like the keyboard's S / Down arrow when it is pushed down the screen:
        // InputState.MoveY is positive downwards, which is what climbing down a ladder, crawling
        // and swinging the pickaxe at the floor all key off
        Input.VJoyX = StickAxis(delta.X / travel, JoystickDeadZoneX);
        Input.VJoyY = StickAxis(delta.Y / travel, JoystickDeadZoneY);
        Input.VJoyActive = Input.VJoyX != 0 || Input.VJoyY != 0;
    }

    /// <summary>
    /// Turns a raw stick offset into a speed fraction: a push inside the dead band reads as a clean
    /// zero, and whatever is left of the travel is stretched back over the full 0..1, so the rim is
    /// still full speed but the first part of the push only creeps.
    /// </summary>
    private static double StickAxis(double raw, double deadZone)
    {
        double magnitude = Math.Abs(raw);
        if (magnitude <= deadZone) return 0;
        double pushed = C.Clamp((magnitude - deadZone) / (1 - deadZone), 0, 1);
        return raw < 0 ? -pushed : pushed;
    }
}
