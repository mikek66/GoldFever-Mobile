using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GoldFever.Core;
using GoldFever.World;

namespace GoldFever.Rendering;

/// <summary>
/// Fog-of-war minimap: paints the explored part of the mine (and the miner marker) into a small
/// bitmap the HUD shows in the corner. Tiles the lantern has not charted stay dark.
/// </summary>
public sealed class Minimap
{
    public const double PixelsPerTile = 1.2;
    public static readonly int PixelW = (int)Math.Ceiling(MineWorld.W * PixelsPerTile); // 216
    public static readonly int PixelH = (int)Math.Ceiling(MineWorld.H * PixelsPerTile); // 653

    /// <summary>
    /// Tallest the map is drawn in the HUD (the height of the corner card it has always filled).
    /// The mine is far taller than that, so the whole map is scaled down by <see cref="DisplayScale"/>
    /// instead of growing past the card and over the action buttons on a small window.
    /// </summary>
    public const double DisplayMaxHeight = 336;

    /// <summary>How much the map bitmap is shrunk to fit the HUD card (1 = drawn 1:1).</summary>
    public static readonly double DisplayScale = Math.Min(1.0, DisplayMaxHeight / PixelH);

    /// <summary>On-screen size of the map in the HUD card: the whole mine, at its own aspect ratio.</summary>
    public static readonly double DisplayW = PixelW * DisplayScale;
    public static readonly double DisplayH = PixelH * DisplayScale;

    private const int MarkerCore = 5;                    // map pixels

    private static readonly int UnexploredColor = Rgb(13, 15, 19);
    private static readonly int SkyColor = Rgb(52, 76, 106);
    private static readonly int CaveColor = Rgb(46, 52, 58);
    private static readonly int WaterColor = Rgb(62, 132, 204);
    private static readonly int LadderColor = Rgb(222, 178, 96);
    private static readonly int GrassColor = Rgb(86, 148, 82);
    private static readonly int BridgeColor = Rgb(176, 132, 80);
    private static readonly int MarkerEdgeColor = Rgb(18, 20, 24);
    private static readonly int MarkerColor = Rgb(255, 236, 150);

    private readonly int[] _pixels = new int[PixelW * PixelH];
    private readonly int[] _cellColor = new int[MineWorld.W * MineWorld.H];

    private MineWorld? _world;
    private int _revision = -1;
    private Int32Rect _marker;

    /// <summary>The bitmap the HUD shows; a 1:1 pixel copy of the map at <see cref="PixelsPerTile"/>.</summary>
    public WriteableBitmap Bitmap { get; }

    public Minimap()
    {
        Bitmap = new WriteableBitmap(PixelW, PixelH, 96, 96, PixelFormats.Bgra32, null);
        Array.Fill(_pixels, UnexploredColor);
        Flush(new Int32Rect(0, 0, PixelW, PixelH));
    }

    /// <summary>Brings the bitmap up to date: repaints changed tiles and moves the miner marker.</summary>
    public void Sync(MineWorld world, double minerX, double minerCenterY)
    {
        if (!ReferenceEquals(_world, world))
        {
            _world = world;
            Array.Clear(_cellColor);
            _marker = default;
            _revision = -1;
        }

        Int32Rect dirty = default;
        bool tilesChanged = false;
        if (_revision != world.Revision)
        {
            _revision = world.Revision;
            dirty = RedrawTiles(world);      // only the cells whose colour actually changed
            tilesChanged = true;
        }

        Int32Rect marker = MarkerRect(minerX, minerCenterY);
        bool moved = marker.X != _marker.X || marker.Y != _marker.Y;
        if (moved)
        {
            Int32Rect old = Inflate(_marker);
            RestoreArea(old);                // erase the old marker from the tile colours
            _marker = marker;
            dirty = Union(dirty, old);
        }
        if (moved || tilesChanged)
        {
            PaintMarker(_marker);
            dirty = Union(dirty, Inflate(_marker));
            Flush(dirty);
        }
    }

    // ------------------------------------------------------------------ tiles

    /// <summary>
    /// Repaints the cells whose colour has changed and returns the pixel bounds it touched, so the
    /// upload after a dig is that patch of the map rather than its whole 216 x 653 face.
    /// </summary>
    private Int32Rect RedrawTiles(MineWorld world)
    {
        int minX = int.MaxValue, minY = int.MaxValue, maxX = -1, maxY = -1;
        for (int y = 0; y < MineWorld.H; y++)
        {
            int py0 = (int)Math.Floor(y * PixelsPerTile);
            int py1 = (int)Math.Floor((y + 1) * PixelsPerTile);
            int cellRow = y * MineWorld.W;
            for (int x = 0; x < MineWorld.W; x++)
            {
                int index = cellRow + x;
                int color = MapColor(world, x, y);
                if (_cellColor[index] == color) continue;
                _cellColor[index] = color;
                int px0 = (int)Math.Floor(x * PixelsPerTile);
                int px1 = (int)Math.Floor((x + 1) * PixelsPerTile);
                for (int py = py0; py < py1; py++)
                {
                    int row = py * PixelW;
                    for (int px = px0; px < px1; px++) _pixels[row + px] = color;
                }
                if (px0 < minX) minX = px0;
                if (py0 < minY) minY = py0;
                if (px1 > maxX) maxX = px1;
                if (py1 > maxY) maxY = py1;
            }
        }
        if (maxX < 0 || maxY < 0) return default;
        int x1 = Math.Min(PixelW, maxX), y1 = Math.Min(PixelH, maxY);
        return new Int32Rect(minX, minY, Math.Max(0, x1 - minX), Math.Max(0, y1 - minY));
    }

    private static int MapColor(MineWorld world, int x, int y)
    {
        if (!world.Explored[x, y]) return UnexploredColor;
        Cell cell = world.Cells[x, y];
        switch (cell.Type)
        {
            case TileType.Air: return y < C.SurfaceRow ? SkyColor : CaveColor;
            case TileType.Water: return WaterColor;
            case TileType.Ladder: return LadderColor;
            case TileType.Grass: return GrassColor;
            case TileType.Bridge: return BridgeColor;
            case TileType.Ore:
            case TileType.Gem:
            case TileType.Artifact:
                (byte r, byte g, byte b) tint = Items.Get(cell.Ore).Tint;
                return Rgb(tint.r, tint.g, tint.b);
            default:
                (byte dr, byte dg, byte db) = Tiles.DebrisColor(cell.Type);
                return Rgb(dr, dg, db);
        }
    }

    // ------------------------------------------------------------------ miner marker

    private static Int32Rect MarkerRect(double minerX, double minerCenterY)
    {
        int cx = (int)Math.Round(minerX / C.TS * PixelsPerTile);
        int cy = (int)Math.Round(minerCenterY / C.TS * PixelsPerTile);
        int x = Math.Clamp(cx - MarkerCore / 2, 0, PixelW - MarkerCore);
        int y = Math.Clamp(cy - MarkerCore / 2, 0, PixelH - MarkerCore);
        return new Int32Rect(x, y, MarkerCore, MarkerCore);
    }

    private static Int32Rect Inflate(Int32Rect r)
    {
        if (r.Width <= 0 || r.Height <= 0) return default;
        int x0 = Math.Max(0, r.X - 1), y0 = Math.Max(0, r.Y - 1);
        int x1 = Math.Min(PixelW, r.X + r.Width + 1), y1 = Math.Min(PixelH, r.Y + r.Height + 1);
        return new Int32Rect(x0, y0, x1 - x0, y1 - y0);
    }

    private void PaintMarker(Int32Rect core)
    {
        FillArea(Inflate(core), MarkerEdgeColor);
        FillArea(core, MarkerColor);
    }

    private void FillArea(Int32Rect r, int color)
    {
        for (int y = r.Y; y < r.Y + r.Height; y++)
        {
            int row = y * PixelW;
            for (int x = r.X; x < r.X + r.Width; x++) _pixels[row + x] = color;
        }
    }

    /// <summary>Repaints a pixel rectangle from the per-tile colours (used to erase the old marker).</summary>
    private void RestoreArea(Int32Rect r)
    {
        for (int y = r.Y; y < r.Y + r.Height; y++)
        {
            int row = y * PixelW;
            int cellRow = Math.Min(MineWorld.H - 1, (int)(y / PixelsPerTile)) * MineWorld.W;
            for (int x = r.X; x < r.X + r.Width; x++)
            {
                int cellCol = Math.Min(MineWorld.W - 1, (int)(x / PixelsPerTile));
                _pixels[row + x] = _cellColor[cellRow + cellCol];
            }
        }
    }

    // ------------------------------------------------------------------ bitmap plumbing

    /// <summary>
    /// Hands the changed rectangle to the bitmap: only those rows are copied out of the pixel buffer
    /// and only that patch is marked for upload, so following the marker costs a few dozen pixels
    /// instead of the whole 216 x 653 map.
    /// </summary>
    private void Flush(Int32Rect dirty)
    {
        if (dirty.Width <= 0 || dirty.Height <= 0) return;
        Bitmap.Lock();
        try
        {
            for (int y = dirty.Y; y < dirty.Y + dirty.Height; y++)
                Marshal.Copy(_pixels, y * PixelW + dirty.X,
                    IntPtr.Add(Bitmap.BackBuffer, (y * PixelW + dirty.X) * 4), dirty.Width);
            Bitmap.AddDirtyRect(dirty);
        }
        finally
        {
            Bitmap.Unlock();
        }
    }

    /// <summary>The smallest rectangle holding both (clamped to the map); an empty rect is the identity.</summary>
    private static Int32Rect Union(Int32Rect a, Int32Rect b)
    {
        if (a.Width <= 0 || a.Height <= 0) return b;
        if (b.Width <= 0 || b.Height <= 0) return a;
        int x0 = Math.Max(0, Math.Min(a.X, b.X));
        int y0 = Math.Max(0, Math.Min(a.Y, b.Y));
        int x1 = Math.Min(PixelW, Math.Max(a.X + a.Width, b.X + b.Width));
        int y1 = Math.Min(PixelH, Math.Max(a.Y + a.Height, b.Y + b.Height));
        return new Int32Rect(x0, y0, Math.Max(0, x1 - x0), Math.Max(0, y1 - y0));
    }

    private static int Rgb(byte r, byte g, byte b) => unchecked((int)0xFF000000) | (r << 16) | (g << 8) | b;
}
