// ---------------------------------------------------------------------------------------------
// Gold Fever for Android - "mini WPF" compatibility layer.
//
// The desktop game is a WPF application: its world view, its tile painter and its HUD are written
// against a small slice of System.Windows / System.Windows.Media (Point, Rect, Color, brushes,
// gradients, geometries and DrawingContext). Android does not ship those namespaces, so this file
// defines exactly that slice, backed by Android.Graphics. The game's drawing code therefore
// compiles and runs unchanged on the phone - every sprite, gradient and lighting pass is the same
// code that paints the desktop window.
//
// Only the members the game actually uses are implemented; anything WPF-specific that would have
// no meaning on a phone (layout, dependency properties, Freezables) is a harmless no-op.
// ---------------------------------------------------------------------------------------------
using Android.Graphics;

namespace System.Windows
{
    /// <summary>A point in 2D space.</summary>
    public struct Point
    {
        public double X;
        public double Y;

        public Point(double x, double y) { X = x; Y = y; }

        public static Vector operator -(Point a, Point b) => new(a.X - b.X, a.Y - b.Y);
        public static Point operator +(Point a, Point b) => new(a.X + b.X, a.Y + b.Y);
        public override string ToString() => $"({X:0.##}, {Y:0.##})";
    }

    /// <summary>A displacement; <see cref="Length"/> is used by the joystick maths.</summary>
    public struct Vector
    {
        public double X;
        public double Y;

        public Vector(double x, double y) { X = x; Y = y; }
        public double Length => Math.Sqrt(X * X + Y * Y);
    }

    /// <summary>An axis aligned rectangle (WPF's left/top/width/height form).</summary>
    public struct Rect
    {
        public double X { get; set; }
        public double Y { get; set; }
        public double Width { get; set; }
        public double Height { get; set; }

        public Rect(double x, double y, double width, double height)
        {
            X = x; Y = y; Width = width; Height = height;
        }

        public double Left => X;
        public double Top => Y;
        public double Right => X + Width;
        public double Bottom => Y + Height;

        public override string ToString() => $"{X:0.#},{Y:0.#} {Width:0.#}x{Height:0.#}";
    }

    public struct Size
    {
        public double Width { get; set; }
        public double Height { get; set; }
        public Size(double w, double h) { Width = w; Height = h; }
    }

    /// <summary>An integer rectangle - used by the atlas for sprite bounds and crops.</summary>
    public struct Int32Rect
    {
        public int X { get; set; }
        public int Y { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }

        public Int32Rect(int x, int y, int width, int height)
        {
            X = x; Y = y; Width = width; Height = height;
        }
    }
}

namespace System.Windows.Media
{
    using System.Windows;

    /// <summary>A colour with the same member names as WPF's Color (alpha, red, green, blue bytes).</summary>
    public struct Color
    {
        public byte A { get; set; }
        public byte R { get; set; }
        public byte G { get; set; }
        public byte B { get; set; }

        public static Color FromRgb(byte r, byte g, byte b) => new() { A = 255, R = r, G = g, B = b };
        public static Color FromArgb(byte a, byte r, byte g, byte b) => new() { A = a, R = r, G = g, B = b };

        /// <summary>The colour as the packed ARGB integer Android's paints and bitmaps use.</summary>
        public int ToArgb() => (A << 24) | (R << 16) | (G << 8) | B;

        public static Color FromArgb(int argb) => new()
        {
            A = (byte)((argb >> 24) & 255),
            R = (byte)((argb >> 16) & 255),
            G = (byte)((argb >> 8) & 255),
            B = (byte)(argb & 255),
        };

        public override string ToString() => $"#{A:X2}{R:X2}{G:X2}{B:X2}";
    }

    /// <summary>The handful of named colours the layer needs.</summary>
    public static class Colors
    {
        public static readonly Color Transparent = Color.FromArgb(0, 0, 0, 0);
        public static readonly Color Black = Color.FromRgb(0, 0, 0);
        public static readonly Color White = Color.FromRgb(255, 255, 255);
    }

    public enum BrushMappingMode { Absolute, RelativeToBoundingBox }
    public enum TileMode { None, Tile, FlipX, FlipY, FlipXY }
    public enum Stretch { None, Fill, Uniform, UniformToFill }
    public enum GradientSpreadMethod { Pad, Reflect, Repeat }

    /// <summary>One colour stop of a gradient brush.</summary>
    public sealed class GradientStop
    {
        public Color Color { get; set; }
        public double Offset { get; set; }

        public GradientStop() { }
        public GradientStop(Color color, double offset) { Color = color; Offset = offset; }
    }

    /// <summary>
    /// Base of every brush. A brush owns the Android <see cref="Paint"/> it is drawn with, created
    /// the first time it is used and reused afterwards, so brushes can be created freely (the game
    /// makes several per frame for glows and particles) without churning paints.
    /// </summary>
    public abstract class Brush
    {
        public double Opacity { get; set; } = 1.0;

        /// <summary>WPF freezes brushes for cross-thread use; nothing here is shared across threads.</summary>
        public void Freeze() { }

        /// <summary>The fill paint for this brush (alpha is applied by the caller).</summary>
        internal abstract Paint GetFillPaint();

        /// <summary>
        /// Applies the brush's own alpha multiplied by the opacity the context is drawing under.
        /// Android's <c>Paint.Alpha</c> replaces the colour's alpha channel, so a half-transparent
        /// brush has to hand its own alpha in here rather than letting the caller write 255.
        /// </summary>
        internal virtual void ApplyAlpha(Paint paint, float opacity)
            => paint.Alpha = (int)Math.Clamp(255f * opacity, 0, 255);
    }

    /// <summary>
    /// Sets a plain ARGB colour on a paint. Android also has a wide-gamut <c>setColor(long)</c>
    /// overload that expects a packed ColorLong, so the ARGB write goes through <c>SetARGB</c>
    /// where the argument can never be mistaken for one.
    /// </summary>
    internal static class PaintColor
    {
        public static void Set(Paint paint, int argb)
            => paint.SetARGB((argb >> 24) & 255, (argb >> 16) & 255, (argb >> 8) & 255, argb & 255);
    }

    /// <summary>Reusable paints, keyed by colour (and stroke width for pens).</summary>
    internal static class PaintCache
    {
        /// <summary>
        /// Paints kept. A paint is a Java object with a global reference into the managed heap, so the
        /// debris of a long shift - every chip its own shade of brown - must not be allowed to leave
        /// tens of thousands of them behind: the table is dropped once it is this big.
        /// </summary>
        private const int Limit = 512;

        private static readonly Dictionary<long, Paint> Fills = new();
        private static readonly Dictionary<long, Paint> Strokes = new();

        public static Paint Fill(int argb)
        {
            long key = argb;
            if (Fills.TryGetValue(key, out Paint? cached)) return cached;
            if (Fills.Count >= Limit) Fills.Clear();
            Paint paint = new(PaintFlags.AntiAlias);
            paint.SetStyle(Paint.Style.Fill);
            PaintColor.Set(paint, argb);
            Fills[key] = paint;
            return paint;
        }

        public static Paint Stroke(int argb, double width)
        {
            int quantised = (int)Math.Round(Math.Clamp(width, 0.1, 400) * 20);
            long key = ((long)argb << 20) | (uint)quantised;
            if (Strokes.TryGetValue(key, out Paint? cached)) return cached;
            if (Strokes.Count >= Limit) Strokes.Clear();
            Paint paint = new(PaintFlags.AntiAlias);
            paint.SetStyle(Paint.Style.Stroke);
            PaintColor.Set(paint, argb);
            paint.StrokeWidth = (float)Math.Clamp(width, 0.1, 400);
            Strokes[key] = paint;
            return paint;
        }
    }

    public sealed class SolidColorBrush : Brush
    {
        public Color Color { get; set; }

        public SolidColorBrush() { Color = Colors.White; }
        public SolidColorBrush(Color color) { Color = color; }

        internal override Paint GetFillPaint() => PaintCache.Fill(Color.ToArgb());

        internal override void ApplyAlpha(Paint paint, float opacity)
            => paint.Alpha = (int)Math.Clamp(Color.A * opacity, 0, 255);
    }

    /// <summary>A stroked outline: a brush plus a width.</summary>
    public sealed class Pen
    {
        public Brush Brush { get; set; }
        public double Thickness { get; set; } = 1.0;

        public Pen() { Brush = new SolidColorBrush(Colors.Black); }
        public Pen(Brush brush, double thickness) { Brush = brush; Thickness = thickness; }

        public void Freeze() { }

        /// <summary>The stroke paint this pen draws with (alpha applied by the caller).</summary>
        internal Paint GetStrokePaint()
        {
            int argb = Brush is SolidColorBrush solid ? solid.Color.ToArgb() : Colors.White.ToArgb();
            return PaintCache.Stroke(argb, Thickness);
        }

        /// <summary>Applies the outline's own alpha multiplied by the drawing opacity.</summary>
        internal void ApplyAlpha(Paint paint, float opacity)
        {
            int baseAlpha = Brush is SolidColorBrush solid ? solid.Color.A : 255;
            paint.Alpha = (int)Math.Clamp(baseAlpha * opacity, 0, 255);
        }
    }

    /// <summary>Static brush table, mirroring the small part of WPF's Brushes the code may use.</summary>
    public static class Brushes
    {
        public static readonly SolidColorBrush Transparent = new(Colors.Transparent);
        public static readonly SolidColorBrush Black = new(Colors.Black);
        public static readonly SolidColorBrush White = new(Colors.White);
    }
}

namespace System.Windows.Media
{
    using System.Windows;

    /// <summary>Linear gradient, painted in drawing coordinates (the sky and the ridges).</summary>
    public sealed class LinearGradientBrush : Brush
    {
        public BrushMappingMode MappingMode { get; set; } = BrushMappingMode.RelativeToBoundingBox;
        public GradientSpreadMethod SpreadMethod { get; set; } = GradientSpreadMethod.Pad;
        public Point StartPoint { get; set; }
        public Point EndPoint { get; set; } = new(0, 1);
        public List<GradientStop> GradientStops { get; } = new();

        private Paint? _paint;

        internal override Paint GetFillPaint()
        {
            if (_paint != null) return _paint;
            Paint paint = new(PaintFlags.AntiAlias);
            paint.SetStyle(Paint.Style.Fill);
            if (GradientStops.Count == 0)
            {
                PaintColor.Set(paint, 0);
                return _paint = paint;
            }
            int count = GradientStops.Count;
            int[] colors = new int[count];
            float[] positions = new float[count];
            for (int i = 0; i < count; i++)
            {
                colors[i] = GradientStops[i].Color.ToArgb();
                positions[i] = (float)Math.Clamp(GradientStops[i].Offset, 0, 1);
            }
            Array.Sort(positions, colors);            // Android needs ascending offsets
            if (positions[count - 1] <= 0) positions[count - 1] = 1e-4f;
            LinearGradient shader = new(
                (float)StartPoint.X, (float)StartPoint.Y,
                (float)EndPoint.X, (float)EndPoint.Y,
                colors, positions, Shader.TileMode.Clamp!);
            paint.SetShader(shader);
            return _paint = paint;
        }
    }

    /// <summary>
    /// The frame counter behind <see cref="RadialGradientBrush"/>: one drawing context is one pass,
    /// and a gradient may only be moved once per pass.
    /// </summary>
    internal static class DrawPass
    {
        public static int Generation;
    }

    /// <summary>
    /// Radial gradient (the lantern pool, glows and the title vignette). The native shader is built
    /// once at the origin with a unit radius and is then placed by a local matrix, so moving a light
    /// or pulsing a glow writes a matrix into the existing shader instead of allocating a fresh
    /// native <c>RadialGradient</c> — see <see cref="MoveTo"/>.
    /// </summary>
    public sealed class RadialGradientBrush : Brush
    {
        public BrushMappingMode MappingMode { get; set; } = BrushMappingMode.RelativeToBoundingBox;
        public GradientSpreadMethod SpreadMethod { get; set; } = GradientSpreadMethod.Pad;
        public Point Center { get; set; } = new(0.5, 0.5);
        public Point GradientOrigin { get; set; } = new(0.5, 0.5);
        public double RadiusX { get; set; } = 0.5;
        public double RadiusY { get; set; } = 0.5;
        public List<GradientStop> GradientStops { get; } = new();

        private Paint? _paint;
        private RadialGradient? _shader;
        private Matrix? _matrix;
        private int _placedIn = -1;

        internal override Paint GetFillPaint()
        {
            if (_paint == null)
            {
                _paint = new Paint(PaintFlags.AntiAlias);
                _paint.SetStyle(Paint.Style.Fill);
            }
            if (GradientStops.Count == 0)
            {
                _shader = null;
                PaintColor.Set(_paint, 0);
                return _paint;
            }

            // A shader's local matrix is shared by every draw op it has already been recorded into, so
            // a pooled brush that is moved and drawn again inside the same pass gets a fresh shader
            // instead of dragging the earlier draw along with it. Between passes the previous frame's
            // display list is gone, so the same shader is simply moved again — no new native object.
            if (_shader == null || _placedIn == DrawPass.Generation) _shader = BuildShader();
            _placedIn = DrawPass.Generation;
            ApplyPlacement();
            _paint.SetShader(_shader);
            return _paint;
        }

        /// <summary>The unit circle at the origin: every use of this brush is that circle scaled onto its own centre and radii.</summary>
        private RadialGradient BuildShader()
        {
            int count = GradientStops.Count;
            int[] colors = new int[count];
            float[] positions = new float[count];
            for (int i = 0; i < count; i++)
            {
                colors[i] = GradientStops[i].Color.ToArgb();
                positions[i] = (float)Math.Clamp(GradientStops[i].Offset, 0, 1);
            }
            Array.Sort(positions, colors);
            if (positions[count - 1] <= 0) positions[count - 1] = 1e-4f;
            return new RadialGradient(0f, 0f, 1f, colors, positions, Shader.TileMode.Clamp!);
        }

        /// <summary>
        /// Moves and resizes an already-built radial gradient: the same shader, a new local matrix.
        /// WPF allows an elliptical radius and Android a circular one, so the matrix scales the unit
        /// circle by (RadiusX, RadiusY) and translates it onto the centre. Call it every frame on a
        /// pooled brush instead of building a new brush: no native shader, no managed garbage. The
        /// matrix is written when the brush is next drawn (see <see cref="GetFillPaint"/>).
        /// </summary>
        public void MoveTo(Point center, double radiusX, double radiusY)
        {
            Center = center;
            GradientOrigin = center;
            RadiusX = radiusX;
            RadiusY = radiusY;
        }

        private void ApplyPlacement()
        {
            float rx = (float)Math.Max(0.01, RadiusX), ry = (float)Math.Max(0.01, RadiusY);
            Matrix m = _matrix ??= new Matrix();
            m.Reset();
            m.SetScale(rx, ry);
            m.PostTranslate((float)Center.X, (float)Center.Y);
            _shader!.SetLocalMatrix(m);
        }
    }
}


namespace System.Windows.Media
{
    using System.Windows;

    /// <summary>A bitmap stretched (and mirrored) over a shape - the deep-water texture.</summary>
    public sealed class ImageBrush : Brush
    {
        public ImageSource? ImageSource { get; set; }
        public TileMode TileMode { get; set; } = TileMode.None;
        public Stretch Stretch { get; set; } = Stretch.Fill;
        public BrushMappingMode ViewportUnits { get; set; } = BrushMappingMode.RelativeToBoundingBox;
        public Rect Viewport { get; set; } = new(0, 0, 1, 1);
        public Rect Viewbox { get; set; } = new(0, 0, 1, 1);

        private Paint? _paint;
        private ImageSource? _builtFor;

        public ImageBrush() { }
        public ImageBrush(ImageSource source) { ImageSource = source; }

        internal override Paint GetFillPaint()
        {
            if (_paint != null && ReferenceEquals(_builtFor, ImageSource)) return _paint;
            Paint paint = new(PaintFlags.FilterBitmap);
            paint.SetStyle(Paint.Style.Fill);
            ImageSource? source = ImageSource;
            if (source == null)
            {
                PaintColor.Set(paint, 0);
                _builtFor = null;
                return _paint = paint;
            }

            Bitmap bitmap = source.Materialize();
            Shader.TileMode mode = (TileMode switch
            {
                TileMode.Tile => Shader.TileMode.Repeat,
                TileMode.FlipX or TileMode.FlipY or TileMode.FlipXY => Shader.TileMode.Mirror,
                _ => Shader.TileMode.Clamp,
            })!;
            BitmapShader shader = new(bitmap, mode, mode);
            if (ViewportUnits == BrushMappingMode.Absolute && Viewport.Width > 0.5 && Viewport.Height > 0.5)
            {
                // the viewport is one tile: scale the bitmap onto it and start the pattern there
                using Matrix mapping = new();
                mapping.SetScale((float)(Viewport.Width / Math.Max(1, bitmap.Width)),
                                 (float)(Viewport.Height / Math.Max(1, bitmap.Height)));
                mapping.PostTranslate((float)Viewport.X, (float)Viewport.Y);
                shader.SetLocalMatrix(mapping);
            }
            paint.SetShader(shader);
            _builtFor = source;
            return _paint = paint;
        }
    }
}


namespace System.Windows.Media
{
    using System.Windows;

    public abstract class Transform
    {
        public void Freeze() { }
        internal abstract void Apply(Canvas canvas);
    }

    public sealed class MatrixTransform : Transform
    {
        public MatrixTransform() { }
        public MatrixTransform(double m11, double m12, double m21, double m22, double offsetX, double offsetY)
        {
            M11 = m11; M12 = m12; M21 = m21; M22 = m22; OffsetX = offsetX; OffsetY = offsetY;
        }

        public double M11 { get; set; } = 1;
        public double M12 { get; set; }
        public double M21 { get; set; }
        public double M22 { get; set; } = 1;
        public double OffsetX { get; set; }
        public double OffsetY { get; set; }

        internal override void Apply(Canvas canvas)
        {
            using Matrix matrix = new();
            // Android stores columns: [scaleX, skewX, transX, skewY, scaleY, transY, 0, 0, 1]
            matrix.SetValues(new[]
            {
                (float)M11, (float)M21, (float)OffsetX,
                (float)M12, (float)M22, (float)OffsetY,
                0f, 0f, 1f,
            });
            canvas.Concat(matrix);
        }
    }

    public sealed class TranslateTransform : Transform
    {
        public TranslateTransform() { }
        public TranslateTransform(double x, double y) { X = x; Y = y; }
        public double X { get; set; }
        public double Y { get; set; }
        internal override void Apply(Canvas canvas) => canvas.Translate((float)X, (float)Y);
    }

    public sealed class RotateTransform : Transform
    {
        public RotateTransform() { }
        public RotateTransform(double angle, double centerX, double centerY)
        {
            Angle = angle; CenterX = centerX; CenterY = centerY;
        }

        public double Angle { get; set; }
        public double CenterX { get; set; }
        public double CenterY { get; set; }
        internal override void Apply(Canvas canvas) => canvas.Rotate((float)Angle, (float)CenterX, (float)CenterY);
    }

    public sealed class ScaleTransform : Transform
    {
        public ScaleTransform() { }
        public ScaleTransform(double scaleX, double scaleY, double centerX, double centerY)
        {
            ScaleX = scaleX; ScaleY = scaleY; CenterX = centerX; CenterY = centerY;
        }

        public double ScaleX { get; set; } = 1;
        public double ScaleY { get; set; } = 1;
        public double CenterX { get; set; }
        public double CenterY { get; set; }
        internal override void Apply(Canvas canvas)
            => canvas.Scale((float)ScaleX, (float)ScaleY, (float)CenterX, (float)CenterY);
    }

    public sealed class TransformGroup : Transform
    {
        public List<Transform> Children { get; } = new();
        internal override void Apply(Canvas canvas)
        {
            foreach (Transform transform in Children) transform.Apply(canvas);
        }
    }

    /// <summary>Text flow direction (the game only ever draws left to right).</summary>
    public enum FlowDirection { LeftToRight, RightToLeft }
}


