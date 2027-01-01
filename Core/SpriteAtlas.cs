using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GoldFever.Core;

/// <summary>A single sprite cropped out of one of the four sprite sheets.</summary>
public sealed class Sprite
{
    public required string Name { get; init; }
    public required int Sheet { get; init; }
    public required Int32Rect Rect { get; init; }
    public required BitmapSource Bitmap { get; init; }
    /// <summary>Normalised pivot inside the sprite (keeps character frames steady).</summary>
    public required double AnchorX { get; init; }
    public required double AnchorY { get; init; }

    public int PixelW => Rect.Width;
    public int PixelH => Rect.Height;
    public double Aspect => Rect.Width / (double)Rect.Height;
    /// <summary>Pivot measured from the sprite's left/top edge, in sprite pixels.</summary>
    public double PivotX => AnchorX * Rect.Width;
    public double PivotY => AnchorY * Rect.Height;
}

/// <summary>
/// Loads the sprite sheets from the assets folder and cuts every sprite listed in
/// <see cref="AtlasData.Regions"/> out of them. Regions are loose rectangles; the real
/// (tight) bounds are found by scanning pixels so dark-background padding never shows up.
/// The fifteen numbered strips are joined by the two loose decoration pictures, which are read as
/// sheets 16 and 17.
/// </summary>
public static class SpriteAtlas
{
    /// <summary>How far a pixel may sit from the sheet's flat background colour and still be keyed out.</summary>
    private const int Tolerance = 30;

    /// <summary>
    /// The tight key (see <see cref="KeysTight"/>) cuts the sheet's flat background only where it
    /// sits that close to the background colour — a couple of levels, which is all the JPEG noise
    /// the sheets carry — so the art's own near-black linework keeps its pixels.
    /// </summary>
    private const int TightTolerance = 6;

    /// <summary>
    /// Background at least this many pixels thick is cut away; anything thinner is one of the thin
    /// background-coloured joints the buildings are drawn with, and is filled back in, so no sky
    /// shows through a wall, a roof or a window.
    /// </summary>
    private const int TightSlitRadius = 2;

    private static readonly Dictionary<string, Sprite> Sprites = new();
    private static readonly List<BitmapSource> Sheets = new();
    private static readonly int[][] _pixels = new int[SheetCountMax + 1][];
    private static readonly int[] _widths = new int[SheetCountMax + 1];
    private static readonly int[] _heights = new int[SheetCountMax + 1];
    private static readonly int[] _backgrounds = new int[SheetCountMax + 1];

    public const int SheetCountMax = 17;

    /// <summary>
    /// The file a sheet's art lives in: Sheet1..15 are the numbered strips, while the two loose
    /// decoration pictures — the hitched horses and the covered wagon — are sheets 16 and 17.
    /// </summary>
    private static string SheetFile(int sheet) => sheet switch
    {
        16 => "Horses.jpeg",
        17 => "Wagon.jpeg",
        _ => $"Sheet{sheet}.jpeg",
    };

    public static bool IsLoaded => Sprites.Count > 0;
    public static int SheetCount => Sheets.Count;
    /// <summary>Folder the artwork was loaded from (also where loose images such as the icon live).</summary>
    public static string AssetsDir { get; private set; } = string.Empty;

    public static void Load(string assetsDir)
    {
        if (Sprites.Count > 0) return;
        AssetsDir = assetsDir;

        for (int i = 1; i <= SheetCountMax; i++)
        {
            string path = Path.Combine(assetsDir, SheetFile(i));
            if (!File.Exists(path))
            {
                if (i <= 4) throw new FileNotFoundException($"Sprite sheet missing: {path}");
                Sheets.Add(Sheets[0]); // placeholder keeps sheet indices stable for optional sheets
                _pixels[i] = _pixels[1];
                _widths[i] = -1;
                continue;
            }

            BitmapImage bmp = new();
            using (FileStream fs = File.OpenRead(path))
            {
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.CreateOptions = BitmapCreateOptions.PreservePixelFormat;
                bmp.StreamSource = fs;
                bmp.EndInit();
            }
            bmp.Freeze();
            BitmapSource bgra = bmp.Format == PixelFormats.Bgra32
                ? bmp
                : new FormatConvertedBitmap(bmp, PixelFormats.Bgra32, null, 0);
            bgra.Freeze();
            Sheets.Add(bgra);

            int w = bgra.PixelWidth, h = bgra.PixelHeight;
            _widths[i] = w;
            _heights[i] = h;
            int[] px = new int[w * h];
            bgra.CopyPixels(px, w * 4, 0);
            _pixels[i] = px;
            _backgrounds[i] = px[0];
        }

        foreach (string raw in AtlasData.Regions.Split('\n'))
        {
            string line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#')) continue;
            string[] parts = line.Split(':');
            string name = parts[0];
            int sheet = int.Parse(parts[1]);
            string[] rc = parts[2].Split(',');
            int x0 = int.Parse(rc[0]), y0 = int.Parse(rc[1]), x1 = int.Parse(rc[2]), y1 = int.Parse(rc[3]);

            // optional pivot: the point of the sprite that is pinned to the miner's position
            bool hasPivot = false;
            int pivotX = 0, pivotY = 0;
            if (parts.Length > 3)
            {
                string[] pv = parts[3].Split(',');
                hasPivot = pv.Length >= 2 && int.TryParse(pv[0], out pivotX) && int.TryParse(pv[1], out pivotY);
            }

            int[] px = _pixels[sheet];
            int W = _widths[sheet], H = _heights[sheet];
            if (W <= 0) continue; // optional sheet not present
            int bg = _backgrounds[sheet];
            int bgR = (bg >> 16) & 255, bgG = (bg >> 8) & 255, bgB = bg & 255;

            // the buildings and the two decoration pictures are keyed tighter than the rest of the
            // art, and their hairline background slivers are filled back in (see TightTolerance);
            // everything else keeps the plain key
            bool tight = KeysTight(name);
            int tolerance = tight ? TightTolerance : Tolerance;

            int minX = int.MaxValue, minY = int.MaxValue, maxX = -1, maxY = -1;
            int loX = Math.Max(0, x0), hiX = Math.Min(W, x1);
            int loY = Math.Max(0, y0), hiY = Math.Min(H, y1);
            for (int y = loY; y < hiY; y++)
            {
                int row = y * W;
                for (int x = loX; x < hiX; x++)
                {
                    if (IsContent(px[row + x], bgR, bgG, bgB, tolerance))
                    {
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                    }
                }
            }
            if (maxX < 0) continue;

            Int32Rect rect = new(minX, minY, maxX - minX + 1, maxY - minY + 1);

            double anchorX = 0.5, anchorY = 1.0;
            if (hasPivot)
            {
                // the pivot comes from the art data: the ground contact point under the body. It may
                // sit below a tucking frame's art (a mid-air pose), so it is not clamped to the box.
                anchorX = (pivotX - rect.X) / (double)rect.Width;
                anchorY = (pivotY - rect.Y) / (double)rect.Height;
            }
            else if (name.StartsWith('m') && name.Length > 1 && char.IsDigit(name[1]))
            {
                // fallback for character frames without a pivot: anchor on the head (top band)
                int band = Math.Max(3, (int)(rect.Height * 0.26));
                double sum = 0; int cnt = 0;
                for (int y = minY; y <= minY + band; y++)
                    for (int x = minX; x <= maxX; x++)
                        if (IsContent(px[y * W + x], bgR, bgG, bgB, tolerance)) { sum += x; cnt++; }
                if (cnt > 0) anchorX = (sum / cnt - minX) / rect.Width;
                anchorY = 1.0;
            }

            Sprites[name] = new Sprite
            {
                Name = name,
                Sheet = sheet,
                Rect = rect,
                Bitmap = BuildKeyed(sheet, rect, tolerance, tight ? TightSlitRadius : 0),
                AnchorX = anchorX,
                AnchorY = anchorY,
            };
        }

        // A phone heap is far smaller than a desktop one. The sheets' pixel buffers are only needed
        // to cut the sprites out (and by sheet three, which the gold HUD font samples when it is
        // first drawn), so every other sheet's pixels are dropped as soon as the atlas is built.
        for (int i = 2; i <= SheetCountMax; i++)
            if (i != 3) _pixels[i] = Array.Empty<int>();
        _pixels[1] = Array.Empty<int>();
        for (int i = 0; i < Sheets.Count; i++)
            if (i != 2 && Sheets[i] is BitmapImage image) image.DropPixels();
    }

    /// <summary>
    /// True for the sprites that carry their own near-black linework and are keyed tight so it
    /// survives: the buildings on the surface — the homesteads and the trading post of sheet 15 and
    /// the nine shelter tiers of sheet 8, whose joints, shingle shadows and window glass are painted
    /// in the sheet's flat background colour — and the two loose decoration pictures of sheets 16
    /// and 17, whose outlines are dark enough that the plain key would eat them away.
    /// </summary>
    private static bool KeysTight(string name)
        => name.StartsWith("bld_") || name.StartsWith("shelter") || name.StartsWith("deco_");

    /// <summary>
    /// The art pack is delivered as JPEG sheets with a flat dark background. This crops a rect and
    /// turns background-coloured pixels transparent so props blend into the sky and cave. Passing a
    /// slit radius switches on the tight key the buildings and the decoration pictures use:
    /// background only goes if it is that many pixels thick, so the flat colour the art uses for a
    /// joint between two boards, a shadow line under a shingle or the glass in a window stays painted
    /// instead of becoming a hole.
    /// </summary>
    public static BitmapSource BuildKeyed(int sheet, Int32Rect rect, int tolerance = Tolerance, int slitRadius = 0)
    {
        int[] src = _pixels[sheet];
        int W = _widths[sheet];
        int w = rect.Width, h = rect.Height;
        int bg = _backgrounds[sheet];
        int bgR = (bg >> 16) & 255, bgG = (bg >> 8) & 255, bgB = bg & 255;
        int[] buf = new int[w * h];
        for (int y = 0; y < h; y++)
            Array.Copy(src, (rect.Y + y) * W + rect.X, buf, y * w, w);

        bool[] open = new bool[buf.Length];
        for (int i = 0; i < buf.Length; i++) open[i] = !IsContent(buf[i], bgR, bgG, bgB, tolerance);
        if (slitRadius > 0)
        {
            // keep only what survives an opening of the slit radius: background that reaches around the
            // sprite stays, a hairline gap inside it is eroded away and (because the dilation cannot
            // grow it back) stays painted as well
            for (int i = 0; i < slitRadius; i++) open = Morph(open, w, h, shrink: true);
            for (int i = 0; i < slitRadius; i++) open = Morph(open, w, h, shrink: false);

            // the crop hugs the art, so background left along its outermost rows and columns is the
            // sprite's outline: that is always cut, so the building keeps the crisp edge it had
            int ring = Math.Min(slitRadius, Math.Min(w, h) / 2);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    if ((x < ring || y < ring || x >= w - ring || y >= h - ring)
                        && !IsContent(buf[y * w + x], bgR, bgG, bgB, tolerance))
                        open[y * w + x] = true;
        }

        for (int i = 0; i < buf.Length; i++)
            if (open[i])
                buf[i] = 0;

        BitmapSource bmp = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, buf, w * 4);
        bmp.Freeze();
        return bmp;
    }

    /// <summary>
    /// One square 3x3 morphological step over a mask: erosion when <paramref name="shrink"/> is set,
    /// dilation otherwise. Done as a horizontal then a vertical 1x3 pass, and everything outside the
    /// mask counts as background (so the sprite's outline is not grown at the crop's edge).
    /// </summary>
    private static bool[] Morph(bool[] src, int w, int h, bool shrink)
    {
        bool[] rows = new bool[src.Length];
        for (int y = 0; y < h; y++)
        {
            int row = y * w;
            for (int x = 0; x < w; x++)
            {
                bool left = x > 0 && src[row + x - 1];
                bool mid = src[row + x];
                bool right = x < w - 1 && src[row + x + 1];
                rows[row + x] = shrink ? left && mid && right : left || mid || right;
            }
        }

        bool[] dst = new bool[src.Length];
        for (int y = 0; y < h; y++)
        {
            int row = y * w;
            for (int x = 0; x < w; x++)
            {
                bool up = y > 0 && rows[row - w + x];
                bool mid = rows[row + x];
                bool down = y < h - 1 && rows[row + w + x];
                dst[row + x] = shrink ? up && mid && down : up || mid || down;
            }
        }
        return dst;
    }

    private static bool IsContent(int p, int bgR, int bgG, int bgB, int tolerance = Tolerance)
    {
        int dr = Math.Abs(((p >> 16) & 255) - bgR);
        int dg = Math.Abs(((p >> 8) & 255) - bgG);
        int db = Math.Abs((p & 255) - bgB);
        return dr > tolerance || dg > tolerance || db > tolerance;
    }

    public static Sprite Get(string name)
    {
        if (!Sprites.TryGetValue(name, out Sprite? s))
            throw new KeyNotFoundException($"Sprite '{name}' is not defined in the atlas.");
        return s;
    }

    public static bool Has(string name) => Sprites.ContainsKey(name);
    public static IEnumerable<Sprite> All => Sprites.Values;
    public static BitmapSource SheetImage(int sheet) => Sheets[sheet - 1];
}
