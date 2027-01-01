// ---------------------------------------------------------------------------------------------
// The image side of the compatibility layer: bitmap sources the game can crop, key, copy pixels
// from and draw. On the desktop these are WPF's BitmapSource / CroppedBitmap / WriteableBitmap;
// here they wrap Android bitmaps, created lazily the first time a sprite is actually drawn (the
// sprite sheets themselves are only ever sampled, never drawn, so they cost no bitmap memory).
// ---------------------------------------------------------------------------------------------
using System.Runtime.InteropServices;
using Android.Graphics;

namespace System.Windows.Media.Imaging
{
    using System.Windows;
    using System.Windows.Media;

    /// <summary>The pixel layouts the game asks for; every buffer in this port is 32 bit ARGB.</summary>
    public readonly struct PixelFormat : IEquatable<PixelFormat>
    {
        internal PixelFormat(string name) { Name = name; }
        internal string Name { get; }
        public bool Equals(PixelFormat other) => Name == other.Name;
        public override bool Equals(object? obj) => obj is PixelFormat other && Equals(other);
        public override int GetHashCode() => Name.GetHashCode();
        public static bool operator ==(PixelFormat a, PixelFormat b) => a.Equals(b);
        public static bool operator !=(PixelFormat a, PixelFormat b) => !a.Equals(b);
        public override string ToString() => Name;
    }

    public static class PixelFormats
    {
        public static readonly PixelFormat Bgra32 = new("Bgra32");
        public static readonly PixelFormat Pbgra32 = new("Pbgra32");
        public static readonly PixelFormat Bgr32 = new("Bgr32");
    }

    /// <summary>A colour table; the game never uses indexed images, so this is only a placeholder.</summary>
    public sealed class BitmapPalette
    {
        public BitmapPalette(IList<Color> colors) { Colors = colors; }
        public IList<Color> Colors { get; }
    }

    public enum BitmapCacheOption { Default, OnDemand, OnLoad, None }

    [Flags]
    public enum BitmapCreateOptions { None = 0, PreservePixelFormat = 1 }
}

namespace System.Windows.Media.Imaging
{
    using System.Windows;
    using System.Windows.Media;

    /// <summary>A 32 bit image held as an ARGB integer buffer (0xAARRGGBB per pixel).</summary>
    public class BitmapSource : ImageSource
    {
        private Bitmap? _bitmap;

        protected int W, H;

        protected BitmapSource() { }
        protected BitmapSource(int width, int height)
        {
            W = width;
            H = height;
        }

        public override int PixelWidth => W;
        public override int PixelHeight => H;

        public PixelFormat Format => PixelFormats.Bgra32;

        /// <summary>The pixels of this image, row by row (only the plain buffer sources keep one).</summary>
        internal virtual int[]? Buffer => null;

        /// <summary>Builds a bitmap from an integer pixel buffer (the atlas keys its sprites this way).</summary>
        public static BitmapSource Create(int pixelWidth, int pixelHeight, double dpiX, double dpiY,
            PixelFormat pixelFormat, BitmapPalette? palette, int[] pixels, int stride)
            => new BufferBitmapSource(pixelWidth, pixelHeight, pixels);

        /// <summary>Copies the image into <paramref name="pixels"/> (WPF semantics: stride is in bytes).</summary>
        public virtual void CopyPixels(int[] pixels, int stride, int offset)
        {
            int[]? source = Buffer;
            if (source == null) return;
            int width = PixelWidth, height = PixelHeight;
            int intsPerRow = Math.Max(1, stride / 4);
            if (intsPerRow == width && offset == 0)
            {
                Array.Copy(source, 0, pixels, 0, Math.Min(source.Length, width * height));
                return;
            }
            int copy = Math.Min(width, intsPerRow);
            for (int y = 0; y < height; y++)
            {
                int destination = offset + y * intsPerRow;
                if (destination + copy > pixels.Length) break;
                Array.Copy(source, y * width, pixels, destination, copy);
            }
        }

        /// <summary>Copies one rectangle of the image out (used by crops).</summary>
        public virtual void CopyPixels(Int32Rect sourceRect, int[] pixels, int stride, int offset)
        {
            int[]? source = Buffer;
            if (source == null) return;
            int intsPerRow = Math.Max(1, stride / 4);
            int copy = Math.Min(sourceRect.Width, intsPerRow);
            for (int y = 0; y < sourceRect.Height; y++)
            {
                int sourceY = sourceRect.Y + y, destination = offset + y * intsPerRow;
                if (sourceY < 0 || sourceY >= PixelHeight || destination + copy > pixels.Length) break;
                Array.Copy(source, sourceY * PixelWidth + sourceRect.X, pixels, destination, copy);
            }
        }

        /// <summary>Makes the Android bitmap from a pixel buffer. Subclasses override for other layouts.</summary>
        internal override Bitmap Materialize()
        {
            if (_bitmap != null) return _bitmap;
            int[]? source = Buffer;
            if (source == null) throw new InvalidOperationException("Image source has no pixel buffer to draw.");
            _bitmap = CreateBitmapFrom(source!, PixelWidth, PixelHeight);
            return _bitmap;
        }

        internal static Bitmap CreateBitmapFrom(int[] pixels, int width, int height)
        {
            Bitmap? bitmap = Bitmap.CreateBitmap(pixels, 0, width, width, height, Bitmap.Config.Argb8888!);
            if (bitmap == null) throw new InvalidOperationException("Android refused to create the bitmap.");
            return bitmap;
        }
    }

    /// <summary>A bitmap over a plain integer buffer - the sprite crops, keyed sprites and glyphs.</summary>
    internal sealed class BufferBitmapSource : BitmapSource
    {
        private readonly int[] _pixels;

        public BufferBitmapSource(int width, int height, int[] pixels) : base(width, height)
        {
            _pixels = pixels;
        }

        internal override int[]? Buffer => _pixels;
    }
}


namespace System.Windows.Media.Imaging
{
    using System.Windows;
    using System.Windows.Media;

    /// <summary>
    /// A rectangle cut out of another image (sheet crops, ladder sections, wave tiles). Like every
    /// other source the Android bitmap is cut once and kept: a crop that is drawn every frame - the
    /// water plate under a flooded cell, the wave on a pool, a ladder rung - must not cut itself a
    /// fresh bitmap per draw. That churn is what starved the frame loop: each new bitmap is a native
    /// allocation and a fresh GPU texture, so a view full of water or ladders spent the whole frame
    /// cutting and uploading them instead of painting, the frame grew past the simulation's time
    /// step, and the whole game crawled.
    /// </summary>
    public sealed class CroppedBitmap : BitmapSource
    {
        private readonly BitmapSource _source;
        private readonly Int32Rect _rect;
        private Bitmap? _bitmap;

        public CroppedBitmap(BitmapSource source, Int32Rect sourceRect)
            : base(Math.Max(1, sourceRect.Width), Math.Max(1, sourceRect.Height))
        {
            _source = source;
            _rect = sourceRect;
        }

        public override void CopyPixels(int[] pixels, int stride, int offset)
            => _source.CopyPixels(new Int32Rect(_rect.X, _rect.Y, PixelWidth, PixelHeight), pixels, stride, offset);

        public override void CopyPixels(Int32Rect sourceRect, int[] pixels, int stride, int offset)
            => _source.CopyPixels(new Int32Rect(_rect.X + sourceRect.X, _rect.Y + sourceRect.Y,
                sourceRect.Width, sourceRect.Height), pixels, stride, offset);

        internal override Bitmap Materialize()
        {
            if (_bitmap != null) return _bitmap;
            Bitmap full = _source.Materialize();
            int x = Math.Clamp(_rect.X, 0, Math.Max(0, full.Width - 1));
            int y = Math.Clamp(_rect.Y, 0, Math.Max(0, full.Height - 1));
            int width = Math.Max(1, Math.Min(PixelWidth, full.Width - x));
            int height = Math.Max(1, Math.Min(PixelHeight, full.Height - y));
            Bitmap? cropped = Bitmap.CreateBitmap(full, x, y, width, height);
            if (cropped == null) return full;   // a refused crop is simply retried next time
            _bitmap = cropped;
            return cropped;
        }
    }

    /// <summary>A pass-through for a format conversion; everything here is already Bgra32.</summary>
    public sealed class FormatConvertedBitmap : BitmapSource
    {
        private readonly BitmapSource _source;

        public FormatConvertedBitmap(BitmapSource source, PixelFormat destinationFormat,
            BitmapPalette? destinationPalette, double alphaThreshold)
            : base(source.PixelWidth, source.PixelHeight)
        {
            _source = source;
        }

        public override void CopyPixels(int[] pixels, int stride, int offset)
            => _source.CopyPixels(pixels, stride, offset);

        internal override Bitmap Materialize() => _source.Materialize();
    }

    /// <summary>A JPEG decoded from a stream on first use - the fifteen sprite sheets.</summary>
    public sealed class BitmapImage : BitmapSource
    {
        private int[]? _pixels;

        public Stream? StreamSource { get; set; }
        public Uri? UriSource { get; set; }
        public BitmapCacheOption CacheOption { get; set; } = BitmapCacheOption.OnLoad;
        public BitmapCreateOptions CreateOptions { get; set; } = BitmapCreateOptions.None;
        public int DecodePixelWidth { get; set; }
        public int DecodePixelHeight { get; set; }

        public void BeginInit() { }

        /// <summary>Decodes the stream right away, like CacheOption.OnLoad does on the desktop.</summary>
        public void EndInit()
        {
            byte[] bytes;
            if (StreamSource != null)
            {
                using MemoryStream buffer = new();
                StreamSource.CopyTo(buffer);
                bytes = buffer.ToArray();
            }
            else if (UriSource != null)
            {
                bytes = File.ReadAllBytes(UriSource.LocalPath);
            }
            else
            {
                throw new InvalidOperationException("BitmapImage has neither a stream nor a URI.");
            }

            BitmapFactory.Options options = new()
            {
                InPreferredConfig = Bitmap.Config.Argb8888,
                InScaled = false,
                InDither = false,
            };
            using Bitmap? decoded = BitmapFactory.DecodeByteArray(bytes, 0, bytes.Length, options);
            if (decoded == null) throw new InvalidOperationException("The image could not be decoded.");

            W = decoded.Width;
            H = decoded.Height;
            _pixels = new int[W * H];
            decoded.GetPixels(_pixels, 0, W, 0, 0, W, H);
        }

        internal override int[]? Buffer => _pixels;

        /// <summary>Releases the decoded pixels of a sheet that has already been cut up.</summary>
        internal void DropPixels() => _pixels = null;
    }
}


namespace System.Windows.Media.Imaging
{
    using System.Windows;

    /// <summary>
    /// A bitmap the game paints into pixel by pixel - the fog-of-war minimap. The pixels live in an
    /// unmanaged buffer so WPF's Lock / BackBuffer / Unlock pattern works unchanged. The Android
    /// bitmap is created once and the changed rectangle is written straight into it, so following a
    /// moving marker costs a few hundred pixels of upload instead of a fresh 216 x 653 bitmap (and a
    /// quarter of a megabyte of managed pixels) every time the map moves.
    /// </summary>
    public sealed class WriteableBitmap : BitmapSource
    {
        private readonly IntPtr _buffer;
        private readonly int _width, _height;
        private Bitmap? _bitmap;
        private int[]? _scratch;
        private bool _dirty = true;
        private Int32Rect _dirtyRect;   // the region still waiting to be uploaded, in bitmap pixels

        public WriteableBitmap(int pixelWidth, int pixelHeight, double dpiX, double dpiY,
            PixelFormat pixelFormat, BitmapPalette? palette)
            : base(pixelWidth, pixelHeight)
        {
            _width = pixelWidth;
            _height = pixelHeight;
            _dirtyRect = new Int32Rect(0, 0, pixelWidth, pixelHeight);
            _buffer = Marshal.AllocHGlobal(pixelWidth * pixelHeight * 4);
            for (int i = 0; i < pixelWidth * pixelHeight; i++) Marshal.WriteInt32(_buffer, i * 4, 0);
        }

        /// <summary>Start of the pixel buffer (0xAARRGGBB per pixel, row by row).</summary>
        public IntPtr BackBuffer => _buffer;

        public void Lock() { }
        public void Unlock() { }

        /// <summary>
        /// Notes that a rectangle of the buffer changed. Rects accumulate until the next draw, which
        /// uploads their union, so a map that repaints two small areas still uploads one block.
        /// </summary>
        public void AddDirtyRect(Int32Rect dirtyRect)
        {
            if (dirtyRect.Width <= 0 || dirtyRect.Height <= 0) return;
            if (!_dirty)
            {
                _dirty = true;
                _dirtyRect = dirtyRect;
                return;
            }
            int x0 = Math.Min(_dirtyRect.X, dirtyRect.X), y0 = Math.Min(_dirtyRect.Y, dirtyRect.Y);
            int x1 = Math.Max(_dirtyRect.X + _dirtyRect.Width, dirtyRect.X + dirtyRect.Width);
            int y1 = Math.Max(_dirtyRect.Y + _dirtyRect.Height, dirtyRect.Y + dirtyRect.Height);
            _dirtyRect = new Int32Rect(x0, y0, x1 - x0, y1 - y0);
        }

        internal override Bitmap Materialize()
        {
            // a mutable bitmap, created once: every later update writes into it with SetPixels
            Bitmap bitmap = _bitmap ??= Bitmap.CreateBitmap(_width, _height, Bitmap.Config.Argb8888!)
                ?? throw new InvalidOperationException("Android refused to create the bitmap.");
            if (!_dirty) return bitmap;

            int x = Math.Clamp(_dirtyRect.X, 0, Math.Max(0, _width - 1));
            int y = Math.Clamp(_dirtyRect.Y, 0, Math.Max(0, _height - 1));
            int w = Math.Max(1, Math.Min(_dirtyRect.Width, _width - x));
            int h = Math.Max(1, Math.Min(_dirtyRect.Height, _height - y));

            // one reusable row buffer: the changed rows are copied out of the unmanaged buffer and
            // handed to the bitmap in a single SetPixels call
            int count = w * h;
            int[] scratch = _scratch ??= new int[count];
            if (scratch.Length < count) scratch = _scratch = new int[count];
            for (int row = 0; row < h; row++)
            {
                IntPtr source = IntPtr.Add(_buffer, ((y + row) * _width + x) * 4);
                Marshal.Copy(source, scratch, row * w, w);
            }
            bitmap.SetPixels(scratch, 0, w, x, y, w, h);

            _dirty = false;
            _dirtyRect = default;
            return bitmap;
        }

        internal override int[]? Buffer => null;
    }
}


namespace System.Windows.Media
{
    using Android.Graphics;

    /// <summary>
    /// Anything that can be drawn into a rectangle (WPF keeps this in System.Windows.Media; the
    /// bitmap flavours live in System.Windows.Media.Imaging).
    /// </summary>
    public abstract class ImageSource
    {
        public abstract int PixelWidth { get; }
        public abstract int PixelHeight { get; }

        public void Freeze() { }

        /// <summary>The Android bitmap this source draws with (created once and cached).</summary>
        internal abstract Bitmap Materialize();
    }
}

