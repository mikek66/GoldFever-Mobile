// ---------------------------------------------------------------------------------------------
// The drawing side of the compatibility layer: geometries, text and the DrawingContext, backed by
// an Android Canvas. This is what lets the desktop renderer (world view, sky, lighting, post fx,
// world art) draw on the phone without a single change to its painting code.
// ---------------------------------------------------------------------------------------------
using System.Globalization;
using Android.Graphics;
using Path = Android.Graphics.Path;

namespace System.Windows.Media
{
    using System.Windows;

    /// <summary>A shape that can be filled, stroked or used as a clip.</summary>
    public abstract class Geometry
    {
        public void Freeze() { }
        internal abstract void Build(Path path);
    }

    public sealed class RectangleGeometry : Geometry
    {
        public RectangleGeometry() { }
        public RectangleGeometry(Rect rect) { Rect = rect; }
        public Rect Rect { get; set; }

        internal override void Build(Path path)
            => path.AddRect((float)Rect.X, (float)Rect.Y, (float)Rect.Right, (float)Rect.Bottom, Path.Direction.Cw!);
    }

    /// <summary>A polygon built figure by figure (the sky's mountain ridges are drawn with these).</summary>
    public sealed class StreamGeometry : Geometry
    {
        internal readonly List<Figure> Figures = new();

        internal sealed class Figure
        {
            public bool Closed;
            public readonly List<(double x, double y)> Points = new();
        }

        public StreamGeometryContext Open() => new(this);

        internal override void Build(Path path)
        {
            foreach (Figure figure in Figures)
            {
                if (figure.Points.Count == 0) continue;
                path.MoveTo((float)figure.Points[0].x, (float)figure.Points[0].y);
                for (int i = 1; i < figure.Points.Count; i++)
                    path.LineTo((float)figure.Points[i].x, (float)figure.Points[i].y);
                if (figure.Closed) path.Close();
            }
        }
    }

    /// <summary>The writer handed out by <see cref="StreamGeometry.Open"/>.</summary>
    public sealed class StreamGeometryContext : IDisposable
    {
        private readonly StreamGeometry _geometry;
        private StreamGeometry.Figure? _current;

        internal StreamGeometryContext(StreamGeometry geometry) { _geometry = geometry; }

        public void BeginFigure(Point startPoint, bool isFilled, bool isClosed)
        {
            _current = new StreamGeometry.Figure { Closed = isClosed };
            _current.Points.Add((startPoint.X, startPoint.Y));
            _geometry.Figures.Add(_current);
        }

        public void LineTo(Point point, bool isStroked, bool isSmoothJoin) => _current?.Points.Add((point.X, point.Y));

        public void Close()
        {
            if (_current != null) _current.Closed = true;
        }

        public void Dispose() { }
    }
}

namespace System.Windows.Media
{
    // ------------------------------------------------------------------ text

    /// <summary>A font family name; the layer maps it onto one of Android's system faces.</summary>
    public sealed class FontFamily
    {
        public FontFamily() { Source = "sans-serif"; }
        public FontFamily(string familyName) { Source = familyName; }
        public string Source { get; }
    }

    public readonly struct FontStyle
    {
        internal FontStyle(bool italic) { Italic = italic; }
        internal bool Italic { get; }
        public static FontStyle Normal => new(false);
    }

    public readonly struct FontWeight
    {
        internal FontWeight(int weight) { Weight = weight; }
        internal int Weight { get; }
        public static FontWeight Normal => new(400);
        public static FontWeight SemiBold => new(600);
        public static FontWeight Bold => new(700);
    }

    public readonly struct FontStretch
    {
        internal FontStretch(int value) { Value = value; }
        internal int Value { get; }
        public static FontStretch Normal => new(5);
    }

    public static class FontStyles
    {
        public static FontStyle Normal => FontStyle.Normal;
    }

    public static class FontWeights
    {
        public static FontWeight Normal => FontWeight.Normal;
        public static FontWeight SemiBold => FontWeight.SemiBold;
        public static FontWeight Bold => FontWeight.Bold;
    }

    public static class FontStretches
    {
        public static FontStretch Normal => FontStretch.Normal;
    }

    /// <summary>A font face: family, weight and slant folded into an Android typeface.</summary>
    public sealed class Typeface
    {
        private Android.Graphics.Typeface? _native;

        public Typeface(FontFamily fontFamily, FontStyle style, FontWeight weight, FontStretch stretch)
        {
            Family = fontFamily;
            IsBold = weight.Weight >= 600;
            IsItalic = style.Italic;
        }

        public FontFamily Family { get; }
        internal bool IsBold { get; }
        internal bool IsItalic { get; }

        internal Android.Graphics.Typeface Native
        {
            get
            {
                if (_native != null) return _native;
                Android.Graphics.TypefaceStyle style =
                    IsBold && IsItalic ? Android.Graphics.TypefaceStyle.BoldItalic :
                    IsBold ? Android.Graphics.TypefaceStyle.Bold :
                    IsItalic ? Android.Graphics.TypefaceStyle.Italic :
                    Android.Graphics.TypefaceStyle.Normal;
                _native = Android.Graphics.Typeface.Create("sans-serif-medium", style)
                          ?? Android.Graphics.Typeface.Default!;
                return _native;
            }
        }
    }

    /// <summary>
    /// A run of text with a size and a brush. WPF measures it with <see cref="Width"/> /
    /// <see cref="Height"/> before drawing; Android's paint does the same job directly. The paint
    /// itself comes from <see cref="TextPaint"/>, because a phone HUD makes several of these every
    /// frame and a fresh native paint each time is memory that never comes back.
    /// </summary>
    public sealed class FormattedText
    {
        private readonly Paint _paint;
        private readonly double _width;
        private readonly double _height;
        private readonly double _baseline;

        public FormattedText(string text, CultureInfo culture, FlowDirection flowDirection,
            Typeface typeface, double emSize, Brush foreground, double pixelsPerDip)
        {
            Text = text;
            Foreground = foreground;
            int argb = foreground is SolidColorBrush solid ? solid.Color.ToArgb() : Colors.White.ToArgb();
            (_paint, _height, _baseline) = TextPaint.For(typeface, emSize, argb);
            _width = _paint.MeasureText(text);
        }

        public string Text { get; }
        public Brush Foreground { get; }
        public double Width => _width;
        public double Height => _height;

        internal Paint Paint => _paint;
        /// <summary>Distance from the top of the line down to the baseline.</summary>
        internal double BaselineOffset => _baseline;
    }

    /// <summary>
    /// The paints text is drawn with, kept by face, size and colour. A run of text used to build a
    /// fresh Android <c>Paint</c> - and a fresh font-metrics object - every single time one was made,
    /// and the HUD makes several per frame because the clock, the purse and the depth all change. That
    /// is native memory which only goes back when the Java heap is collected, and a game this small
    /// never fills that heap: over a long shift the paints piled up into hundreds of megabytes, the
    /// process swelled, and the frames crawled while the system paged the game in and out. A run of
    /// text is now a string measured on a paint that is already there.
    /// </summary>
    internal static class TextPaint
    {
        /// <summary>Paints kept; a phone HUD and its cards use a few dozen distinct styles.</summary>
        private const int Limit = 256;

        private static readonly Dictionary<(Typeface Face, int Size, int Colour), (Paint Paint, double Height, double Baseline)> Pool = new();

        public static (Paint Paint, double Height, double Baseline) For(Typeface face, double emSize, int argb)
        {
            // sizes are quantised the way the pens are: a size that is a hair different is a rounding
            // step, not another style, and it must not mint another paint
            (Typeface Face, int Size, int Colour) key = (face, (int)Math.Round(emSize * 4.0), argb);
            if (Pool.TryGetValue(key, out var known)) return known;
            if (Pool.Count >= Limit) Pool.Clear();

            Paint paint = new(PaintFlags.AntiAlias | PaintFlags.SubpixelText);
            paint.SetTypeface(face.Native);
            paint.TextSize = (float)emSize;
            PaintColor.Set(paint, argb);
            Paint.FontMetrics metrics = paint.GetFontMetrics()!;
            var made = (paint, Math.Max(1, metrics.Descent - metrics.Ascent), (double)-metrics.Ascent);
            Pool[key] = made;
            return made;
        }
    }
}


namespace System.Windows.Media
{
    using System.Windows;

    /// <summary>
    /// The drawing surface the game paints into: a thin adapter over an Android
    /// <see cref="Canvas"/>. Coordinates are in the canvas's current space, so the renderer's
    /// camera transform, fractions of a pixel and gradients behave exactly as they do on Windows.
    /// </summary>
    public sealed class DrawingContext
    {
        private readonly Canvas _canvas;
        private readonly List<float> _alphaStack = new();
        private readonly RectF _scratch = new();
        private float _alpha = 1f;

        /// <summary>
        /// The paint bitmaps are drawn with. One for the whole game: a context is made afresh every
        /// frame, and a paint per frame is native memory the collector only takes back when the Java
        /// heap fills - which, in a game this small, is never.
        /// </summary>
        private static readonly Paint ImagePaint = CreateImagePaint();

        private static Paint CreateImagePaint()
        {
            Paint paint = new(PaintFlags.FilterBitmap);
            paint.SetStyle(Paint.Style.Fill);
            return paint;
        }

        internal DrawingContext(Canvas canvas)
        {
            _canvas = canvas;
            DrawPass.Generation++;          // one context is one frame: gradients may move once per frame
        }

        // ------------------------------------------------------------------ shapes

        public void DrawRectangle(Brush? brush, Pen? pen, Rect rect)
        {
            if (rect.Width <= 0 || rect.Height <= 0) return;
            float left = (float)rect.X, top = (float)rect.Y, right = (float)rect.Right, bottom = (float)rect.Bottom;
            if (brush != null)
            {
                Paint paint = brush.GetFillPaint();                brush.ApplyAlpha(paint, _alpha);
                _canvas.DrawRect(left, top, right, bottom, paint);
            }
            if (pen != null)
            {
                Paint paint = pen.GetStrokePaint();                pen.ApplyAlpha(paint, _alpha);
                _canvas.DrawRect(left, top, right, bottom, paint);
            }
        }

        public void DrawRoundedRectangle(Brush? brush, Pen? pen, Rect rect, double radiusX, double radiusY)
        {
            if (rect.Width <= 0 || rect.Height <= 0) return;
            _scratch.Set((float)rect.X, (float)rect.Y, (float)rect.Right, (float)rect.Bottom);
            float rx = (float)Math.Max(0, Math.Min(radiusX, rect.Width * 0.5));
            float ry = (float)Math.Max(0, Math.Min(radiusY, rect.Height * 0.5));
            if (brush != null)
            {
                Paint paint = brush.GetFillPaint();                brush.ApplyAlpha(paint, _alpha);
                _canvas.DrawRoundRect(_scratch, rx, ry, paint);
            }
            if (pen != null)
            {
                Paint paint = pen.GetStrokePaint();                pen.ApplyAlpha(paint, _alpha);
                _canvas.DrawRoundRect(_scratch, rx, ry, paint);
            }
        }

        public void DrawEllipse(Brush? brush, Pen? pen, Point center, double radiusX, double radiusY)
        {
            if (radiusX <= 0 || radiusY <= 0) return;
            _scratch.Set((float)(center.X - radiusX), (float)(center.Y - radiusY),
                (float)(center.X + radiusX), (float)(center.Y + radiusY));
            if (brush != null)
            {
                Paint paint = brush.GetFillPaint();                brush.ApplyAlpha(paint, _alpha);
                _canvas.DrawOval(_scratch, paint);
            }
            if (pen != null)
            {
                Paint paint = pen.GetStrokePaint();                pen.ApplyAlpha(paint, _alpha);
                _canvas.DrawOval(_scratch, paint);
            }
        }

        public void DrawLine(Pen? pen, Point point0, Point point1)
        {
            if (pen == null) return;
            Paint paint = pen.GetStrokePaint();            pen.ApplyAlpha(paint, _alpha);
            _canvas.DrawLine((float)point0.X, (float)point0.Y, (float)point1.X, (float)point1.Y, paint);
        }

        public void DrawGeometry(Brush? brush, Pen? pen, Geometry geometry)
        {
            using Path path = new();
            geometry.Build(path);
            if (brush != null)
            {
                Paint paint = brush.GetFillPaint();                brush.ApplyAlpha(paint, _alpha);
                _canvas.DrawPath(path, paint);
            }
            if (pen != null)
            {
                Paint paint = pen.GetStrokePaint();                pen.ApplyAlpha(paint, _alpha);
                _canvas.DrawPath(path, paint);
            }
        }

        // ------------------------------------------------------------------ images & text

        public void DrawImage(ImageSource? image, Rect rect)
        {
            if (image == null || rect.Width <= 0 || rect.Height <= 0) return;
            Bitmap bitmap = image.Materialize();
            _scratch.Set((float)rect.X, (float)rect.Y, (float)rect.Right, (float)rect.Bottom);
            ImagePaint.Alpha = AlphaByte();
            _canvas.DrawBitmap(bitmap, null, _scratch, ImagePaint);
        }

        public void DrawText(FormattedText text, Point origin)
        {
            Paint paint = text.Paint;            text.Foreground.ApplyAlpha(paint, _alpha);
            _canvas.DrawText(text.Text, (float)origin.X, (float)(origin.Y + text.BaselineOffset), paint);
        }

        // ------------------------------------------------------------------ state

        public void PushTransform(Transform transform)
        {
            _canvas.Save();
            _alphaStack.Add(_alpha);
            transform.Apply(_canvas);
        }

        public void PushClip(Geometry clipGeometry)
        {
            _canvas.Save();
            _alphaStack.Add(_alpha);
            using Path path = new();
            clipGeometry.Build(path);
            _canvas.ClipPath(path);
        }

        public void PushClip(Rect clipRect)
        {
            _canvas.Save();
            _alphaStack.Add(_alpha);
            _canvas.ClipRect((float)clipRect.X, (float)clipRect.Y, (float)clipRect.Right, (float)clipRect.Bottom);
        }

        /// <summary>
        /// Group opacity. Every paint the context hands out carries the multiplied alpha, so a
        /// translucent pass (the deep-water texture, the fading smoke of a blast) needs no extra
        /// layer - which is a lot cheaper than an offscreen buffer on a phone.
        /// </summary>
        public void PushOpacity(double opacity)
        {
            _canvas.Save();
            _alphaStack.Add(_alpha);
            _alpha *= (float)Math.Clamp(opacity, 0, 1);
        }

        public void Pop()
        {
            if (_alphaStack.Count == 0) return;
            _alpha = _alphaStack[^1];
            _alphaStack.RemoveAt(_alphaStack.Count - 1);
            _canvas.Restore();
        }

        private int AlphaByte() => (int)Math.Clamp(_alpha * 255f, 0, 255);
    }
}

