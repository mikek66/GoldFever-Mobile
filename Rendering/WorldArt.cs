using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GoldFever.Core;
using GoldFever.Gameplay;
using GoldFever.World;

namespace GoldFever.Rendering;

/// <summary>
/// Paints the tiles of the mine and the miner in world coordinates. The world view calls it at the
/// camera's zoom; the debug level inspector's magnifying glass calls it at 1:1, so a tile always
/// looks the same in both places no matter what scale it is drawn at.
/// </summary>
internal static class WorldArt
{
    private static BitmapSource? _ladderTop, _ladderMid, _ladderBot;

    // ------------------------------------------------------------------ tiles

    /// <summary>Draws every tile of the world that overlaps the given world-pixel rectangle.</summary>
    public static void DrawTiles(DrawingContext dc, Game game, double viewLeft, double viewTop,
        double viewW, double viewH, double time)
    {
        MineWorld world = game.World;
        int x0 = Math.Max(0, (int)Math.Floor(viewLeft / C.TS) - 1);
        int x1 = Math.Min(MineWorld.W - 1, (int)Math.Floor((viewLeft + viewW) / C.TS) + 1);
        int y0 = Math.Max(0, (int)Math.Floor(viewTop / C.TS) - 1);
        int y1 = Math.Min(MineWorld.H - 1, (int)Math.Floor((viewTop + viewH) / C.TS) + 1);

        for (int y = y0; y <= y1; y++)
        {
            double py = y * C.TS;
            for (int x = x0; x <= x1; x++)
            {
                Cell cell = world.Cells[x, y];
                TileType t = cell.Type;
                if (t == TileType.Air && cell.Water <= 0.001f) continue;
                double px = x * C.TS;

                if (t == TileType.Water || t == TileType.Air) { DrawWaterPlate(dc, cell, px, py); continue; }
                if (t == TileType.Ladder)
                {
                    // water runs through a ladder, so a rung can be standing in a flood: the plate goes
                    // down first — the same plate the pool beside it wears, so the sheet stays one
                    // colour across the column — and the rungs are drawn over it, faded so they read
                    // as something sunk under the water rather than floating on the surface
                    if (cell.Water > 0.001f)
                    {
                        DrawWaterPlate(dc, cell, px, py);
                        dc.PushOpacity(SubmergedLadderOpacity);
                        DrawLadder(dc, world, x, y, px, py);
                        dc.Pop();
                        continue;
                    }
                    DrawLadder(dc, world, x, y, px, py);
                    continue;
                }

                if (t == TileType.Bridge)
                {
                    // bridge planks wear the wooden girders from the right edge of Sheet4, drawn one
                    // per tile so a run of planks reads as a single continuous span across the gap
                    Sprite girder = ResolveTileSprite(world, x, y, cell);
                    double bw = C.TS * 1.08;
                    double bh = bw / girder.Aspect;
                    dc.DrawImage(girder.Bitmap, new Rect(px + C.TS * 0.5 - bw * 0.5, py - 2, bw, bh));
                    continue;
                }

                if (Tiles.IsBoulder(t))
                {
                    double wob = 0;
                    if (game.TryGetBoulderWiggle(x, y, out double remaining))
                    {
                        double amp = C.BoulderWiggleTime - remaining < 0.4 ? 3.0 : 1.8;
                        wob = Math.Sin(time * 46 + x * 1.7 + y) * amp;
                    }
                    Sprite rock = ResolveTileSprite(world, x, y, cell);
                    double h = C.TS * 1.14;
                    double w = h * rock.Aspect;
                    dc.DrawImage(rock.Bitmap, new Rect(px + C.TS * 0.5 - w * 0.5 + wob, py + C.TS - h + 2.5, w, h));
                    continue;
                }

                Sprite s = ResolveTileSprite(world, x, y, cell);
                double bleed = (t == TileType.Ore || t == TileType.Gem || t == TileType.Artifact)
                    ? 1.1
                    : (t == TileType.Timber ? 2.0 : 2.7);
                // roof rock that has started to give way trembles, harder the closer it is to letting go
                double sag = 0;
                if (game.TryGetCreak(x, y, out double creakLeft))
                    sag = Math.Sin(time * 54 + x * 2.1 + y * 0.9)
                        * (1.1 + 1.5 * (1 - C.Clamp(creakLeft / C.CaveInWarnTime, 0.0, 1.0)));
                dc.DrawImage(s.Bitmap, new Rect(px - bleed, py - bleed + sag, C.TS + bleed * 2, C.TS + bleed * 2));

                if (t == TileType.Artifact)
                {
                    DrawArtifactGlow(dc, px + C.TS * 0.5, py + C.TS * 0.5, time, x + y);
                    DrawArtifactItem(dc, cell, px, py);
                }
            }
        }

        // Second pass: the faint deep texture, laid down once for each shelf of water (the columns
        // under a surface wave that share the same top and bottom). One low-opacity pass and one
        // mirrored, world-aligned fill per shelf, so the caustics run on across the shelf instead of
        // restarting in every cell or drawing a line where two tiles meet.
        dc.PushOpacity(DeepWaterOpacity);
        for (int y = y0; y <= y1; y++)
        {
            for (int x = x0; x <= x1; x++)
            {
                if (!DeepTop(world, x, y)) continue;
                DeepColumn(world, x, y, out double top, out double bottom);
                if (bottom <= top + C.TS) continue;

                int end = x;
                while (end < x1 && DeepTop(world, end + 1, y))
                {
                    DeepColumn(world, end + 1, y, out double nextTop, out double nextBottom);
                    if (Math.Abs(nextTop - top) > 0.01 || Math.Abs(nextBottom - bottom) > 0.01) break;
                    end++;
                }

                Sprite deep0 = DeepSprite(world.Cells[x, y].Variant);
                double span = Math.Min(bottom - top, C.TS * 3);   // keep the texture from being stretched down a whole flooded shaft
                dc.DrawRectangle(DeepBrush(deep0, top, span), null,
                    new Rect(x * C.TS, top, (end - x + 1) * C.TS, bottom - top));
                x = end;
            }
        }
        dc.Pop();

        // Third pass: the waves on the cells open to the air, at full strength.
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                Cell cell = world.Cells[x, y];
                if (cell.Water <= 0.001f || Wet(world, x, y - 1)) continue;
                // a crest only rises into open air; under a rock ceiling it stops at the cell's top
                double headroom = Tiles.IsSolid(world.TypeAt(x, y - 1)) ? C.TS * (1 - C.Clamp(cell.Water, 0.0, 1.0)) : double.MaxValue;
                DrawWave(dc, cell, x * C.TS, y * C.TS, headroom);
            }
    }

    /// <summary>
    /// Floods a wet cell with the plain dark plate the sheet carries for this. The plate is laid
    /// down in the first pass, under every wave and deep tile, so a pool reads as one sheet of
    /// water instead of a patchwork of tile-sized boxes.
    /// </summary>
    private static void DrawWaterPlate(DrawingContext dc, Cell cell, double px, double py)
    {
        // a cell holds up to one tile of water and the water always sits at the bottom of it, so a
        // pool that is draining (or still filling) draws as a shallower sheet instead of a full tile
        double fill = C.Clamp(cell.Water, 0.0, 1.0);
        if (fill <= 0.001) return;
        double h = C.TS * fill;
        dc.DrawImage(WaterPlate(), new Rect(px, py + C.TS - h, C.TS, h));
    }

    /// <summary>
    /// Surface waves: the wave art is a block of water with the crest rising above its flat water
    /// line. The whole art is scaled to the depth of the water in the cell, so the block covers the
    /// water body and the crest rides on its surface — a deep cell shows a tall crest, a shallow
    /// sheet only a low ripple, and the last sliver of a draining cell leaves no crest behind. Only
    /// the middle tile-wide part of the art is used, so it meets the next wave edge to edge instead
    /// of overlapping it with its own light rim.
    /// </summary>
    private static void DrawWave(DrawingContext dc, Cell cell, double px, double py, double headroom)
    {
        double fill = C.Clamp(cell.Water, 0.0, 1.0);
        double h = C.TS * fill;
        double top = py + C.TS - h;
        Sprite wave = WaveSprite(cell.Variant);
        double crest = WaterCrestFraction(wave);
        double blockArt = Math.Max(1.0, wave.PixelH * (1 - crest));
        double scale = h / blockArt;   // the wave body is as deep as the water in the cell
        double crestH = wave.PixelH * crest * scale;
        double dy = top - crestH;
        double clipTop = top - Math.Min(crestH, headroom);
        double artH = Math.Max(0.01, (wave.PixelH - WaveFootTrim) * scale);
        // a rectangle clip, not a clipped path: the same rectangle, a canvas ClipRect instead of a
        // native Path built and thrown away for every wave cell of every frame
        dc.PushClip(new Rect(px - 1, clipTop, C.TS + 2, top - clipTop + h));
        dc.DrawImage(WaveTile(wave, blockArt), new Rect(px - 0.5, dy, C.TS + 1, artH));
        dc.Pop();
    }

    /// <summary>
    /// True when this wet cell is the first one under the wave of its column — the cell that lays
    /// down the deep texture for the whole column.
    /// </summary>
    private static bool DeepTop(MineWorld world, int x, int y)
        => world.Cells[x, y].Water > 0.001f && Wet(world, x, y - 1) && !Wet(world, x, y - 2);

    /// <summary>Top and bottom of the water in one column, running up behind the surface wave.</summary>
    private static void DeepColumn(MineWorld world, int x, int y, out double top, out double bottom)
    {
        int topRow = y;
        while (topRow > 0 && Wet(world, x, topRow - 1)) topRow--;
        top = topRow * C.TS + C.TS * (1 - C.Clamp(world.Cells[x, topRow].Water, 0.0, 1.0));
        bottom = top;
        for (int row = topRow; row < MineWorld.H && Wet(world, x, row); row++)
            bottom = row * C.TS + C.TS * C.Clamp(world.Cells[x, row].Water, 0.0, 1.0);
    }

    private static bool Wet(MineWorld world, int x, int y)
        => y >= 0 && y < MineWorld.H && world.Cells[x, y].Water > 0.001f;

    // ------------------------------------------------------------------ water helpers

    /// <summary>
    /// Opacity the decorative deep-water tiles keep over the plain plate. Low enough that their
    /// caustics and bubbles read as a hint of texture, and the plate keeps the pool one colour.
    /// </summary>
    private const double DeepWaterOpacity = 0.35;

    /// <summary>
    /// Opacity a ladder's rungs keep when the cell they stand in is holding water. Water runs through
    /// a ladder, so a flooded shaft is drawn as water with the rungs showing through it: faded enough
    /// that the plate behind them still reads as the same sheet the pool beside it wears.
    /// </summary>
    private const double SubmergedLadderOpacity = 0.45;

    /// <summary>
    /// Rows at the foot of a wave sprite that are its own dark contact edge. They are left out so
    /// the block fades into the plate instead of drawing a dark line along the bottom of the pool.
    /// </summary>
    private const int WaveFootTrim = 2;

    private static BitmapSource? _waterPlate;
    private static readonly Dictionary<string, double> WaterCrests = new();

    // The sprite lookups a frame would otherwise repeat for every water cell, ladder rung and bridge
    // plank: each sprite is resolved once from the atlas and then held by its index (variant) here,
    // so painting the mine no longer builds the sprite name strings the atlas is keyed by.
    private static readonly Sprite?[] DeepSprites = new Sprite?[5];
    private static readonly Sprite?[] WaveSprites = new Sprite?[6];
    private static Sprite? _ladderSprite;

    private static Sprite DeepSprite(byte variant)
        => DeepSprites[variant % 5] ??= SpriteAtlas.Get(Tiles.SpriteName(TileType.Water, variant, 0));

    private static Sprite WaveSprite(byte variant)
        => WaveSprites[variant % 6] ??= SpriteAtlas.Get(Tiles.WaterTopSprite(variant));

    /// <summary>
    /// The flat dark water plate the sheet now carries for backing the water tiles, cropped inside
    /// its soft edge so it can be stretched over a whole water body without its own rim drawing a
    /// seam between two cells.
    /// </summary>
    private static BitmapSource WaterPlate()
    {
        if (_waterPlate != null) return _waterPlate;
        Sprite plate = SpriteAtlas.Get(Tiles.WaterBodySprite());
        int ix = Math.Max(1, plate.PixelW / 8);
        int iy = Math.Max(1, plate.PixelH / 8);
        CroppedBitmap crop = new(plate.Bitmap,
            new Int32Rect(ix, iy, Math.Max(1, plate.PixelW - ix * 2), Math.Max(1, plate.PixelH - iy * 2)));
        crop.Freeze();
        _waterPlate = crop;
        return crop;
    }

    /// <summary>
    /// Part of a wave sprite that sits above its flat water line, as a fraction of the sprite's
    /// height. The water line is the first row the art fills from edge to edge: above it only the
    /// crest is painted, so the block below it can be stretched onto the water body on its own and
    /// the crest left to rise above the surface.
    /// </summary>
    private static double WaterCrestFraction(Sprite wave)
    {
        if (WaterCrests.TryGetValue(wave.Name, out double known)) return known;
        int w = wave.PixelW, h = wave.PixelH;
        int[] px = new int[w * h];
        wave.Bitmap.CopyPixels(px, w * 4, 0);
        int full = (int)Math.Ceiling(w * 0.9);
        double crest = 0;
        for (int y = 0; y < h; y++)
        {
            int opaque = 0;
            for (int x = 0; x < w; x++)
                if ((uint)px[y * w + x] >> 24 >= 128) opaque++;
            if (opaque < full) continue;
            crest = y / (double)h;
            break;
        }
        WaterCrests[wave.Name] = crest;
        return crest;
    }

    private static readonly Dictionary<string, BitmapSource> WaveTiles = new();
    private static readonly Dictionary<string, BitmapSource> DeepTextures = new();
    private static readonly Dictionary<(string, int, int), ImageBrush> DeepBrushes = new();

    /// <summary>
    /// Middle tile-wide part of a wave sprite (crest included), cut out so an edge of the tile can
    /// meet the next wave at the cell boundary without its light rim or an anti-aliased clip line.
    /// </summary>
    private static BitmapSource WaveTile(Sprite wave, double blockArt)
    {
        if (WaveTiles.TryGetValue(wave.Name, out BitmapSource? known)) return known;
        int w = Math.Clamp((int)Math.Round(blockArt), 1, wave.PixelW);
        int x0 = (wave.PixelW - w) / 2;
        int h = Math.Max(1, wave.PixelH - WaveFootTrim);
        CroppedBitmap crop = new(wave.Bitmap, new Int32Rect(x0, 0, w, h));
        crop.Freeze();
        WaveTiles[wave.Name] = crop;
        return crop;
    }

    /// <summary>
    /// A deep tile with its soft left and right rims cut away, so stretching it across a water
    /// column does not draw a light line down every tile boundary.
    /// </summary>
    private static BitmapSource DeepTexture(Sprite deep)
    {
        if (DeepTextures.TryGetValue(deep.Name, out BitmapSource? known)) return known;
        int inset = Math.Max(1, deep.PixelW / 24);
        CroppedBitmap crop = new(deep.Bitmap,
            new Int32Rect(inset, 0, Math.Max(1, deep.PixelW - inset * 2), deep.PixelH));
        crop.Freeze();
        DeepTextures[deep.Name] = crop;
        return crop;
    }

    /// <summary>
    /// The mirrored texture brush that stretches one deep-water tile across the shelf it belongs to.
    /// An ImageBrush owns an Android BitmapShader, so a settled pool keeps the brush it was drawn
    /// with (keyed by the sprite and the quarter-pixel shelf it covers) instead of building a fresh
    /// one for every shelf of every frame.
    /// </summary>
    private static ImageBrush DeepBrush(Sprite deep, double top, double span)
    {
        int topKey = (int)Math.Round(top * 4.0), spanKey = (int)Math.Round(span * 4.0);
        if (DeepBrushes.TryGetValue((deep.Name, topKey, spanKey), out ImageBrush? known)) return known;

        if (DeepBrushes.Count > 128) DeepBrushes.Clear();
        ImageBrush texture = new(DeepTexture(deep))
        {
            TileMode = TileMode.FlipXY,         // mirrored tiles join without a seam down the shelf
            Stretch = Stretch.Fill,
            ViewportUnits = BrushMappingMode.Absolute,
            Viewport = new Rect(0, topKey / 4.0, C.TS, spanKey / 4.0),
        };
        texture.Freeze();
        DeepBrushes[(deep.Name, topKey, spanKey)] = texture;
        return texture;
    }

    private static readonly Dictionary<byte, RadialGradientBrush> ArtifactGlows = new();

    private static void DrawArtifactGlow(DrawingContext dc, double cx, double cy, double time, int seed)
    {
        double pulse = 0.45 + 0.35 * Math.Sin(time * 3.2 + seed);
        // the glow's only variable is its alpha, so the brush is pooled by it and simply moved onto
        // the relic: a glowing artifact costs a matrix write a frame, not a native radial shader
        byte alpha = (byte)Math.Min(252, ((int)(150 * pulse) + 2) & ~3);
        if (!ArtifactGlows.TryGetValue(alpha, out RadialGradientBrush? glow))
        {
            glow = new RadialGradientBrush { MappingMode = BrushMappingMode.Absolute };
            glow.GradientStops.Add(new GradientStop(Color.FromArgb(alpha, 255, 214, 110), 0));
            glow.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 214, 110), 1));
            glow.Freeze();
            ArtifactGlows[alpha] = glow;
        }
        glow.MoveTo(new Point(cx, cy), C.TS * 0.95, C.TS * 0.95);
        dc.DrawRectangle(glow, null, new Rect(cx - C.TS, cy - C.TS, C.TS * 2, C.TS * 2));
    }

    private static Sprite ResolveTileSprite(MineWorld world, int x, int y, Cell cell)
    {
        Sprite? cached = world.RenderCache[x, y];
        if (cached != null) return cached;
        Sprite s = SpriteAtlas.Get(Tiles.SpriteName(cell.Type, cell.Variant, cell.Ore));
        world.RenderCache[x, y] = s;
        return s;
    }

    /// <summary>
    /// Artifact cells show the relic they hold: the treasure's own Sheet10 sprite sits in the middle
    /// of the gem-studded rock, so an epic treasure is recognisable before it is dug out. Relics
    /// without art of their own just keep the plain gem tile.
    /// </summary>
    private static void DrawArtifactItem(DrawingContext dc, Cell cell, double px, double py)
    {
        ItemInfo info = Items.Get(cell.Ore);
        if (!SpriteAtlas.Has(info.Icon)) return;
        Sprite s = SpriteAtlas.Get(info.Icon);
        double h = C.TS * 0.84;
        double w = h * s.Aspect;
        if (w > C.TS * 0.94) { w = C.TS * 0.94; h = w / s.Aspect; }
        dc.DrawImage(s.Bitmap, new Rect(px + C.TS * 0.5 - w * 0.5, py + C.TS * 0.5 - h * 0.5, w, h));
    }

    private static void DrawLadder(DrawingContext dc, MineWorld world, int x, int y, double px, double py)
    {
        Sprite ladder = _ladderSprite ??= SpriteAtlas.Get("ladder");
        if (_ladderTop == null)
        {
            _ladderTop = CropY(ladder.Bitmap, 0.0, 0.5);
            _ladderMid = CropY(ladder.Bitmap, 0.25, 0.5);
            _ladderBot = CropY(ladder.Bitmap, 0.5, 0.5);
        }
        bool above = world.TypeAt(x, y - 1) == TileType.Ladder;
        bool below = world.TypeAt(x, y + 1) == TileType.Ladder;
        BitmapSource bmp = !above ? _ladderTop! : (!below ? _ladderBot! : _ladderMid!);
        double w = C.TS * 0.82;
        dc.DrawImage(bmp, new Rect(px + C.TS * 0.5 - w * 0.5, py - 0.5, w, C.TS + 1));
    }

    private static BitmapSource CropY(BitmapSource src, double from, double frac)
    {
        int h = src.PixelHeight;
        int y0 = (int)(h * from);
        int hh = Math.Max(1, (int)(h * frac));
        if (y0 + hh > h) hh = h - y0;
        CroppedBitmap crop = new(src, new Int32Rect(0, y0, src.PixelWidth, hh));
        crop.Freeze();
        return crop;
    }

    // ------------------------------------------------------------------ the miner

    /// <summary>Drawn height of the standing figure (helmet to boot soles), in world pixels.</summary>
    internal const double MinerBodyPx = 1.80 * C.TS;
    /// <summary>Drawn height of the crawling / kneeling figure (helmet to floor).</summary>
    internal const double CrawlBodyPx = 1.08 * C.TS;

    private static AnimClip? _idle, _walk, _jump, _dig, _digOver, _crawl, _crawlDigHigh, _crawlDigLow, _ladder;

    /// <summary>
    /// Loads the miner clips once. Each clip is played in the order the sheet lays the frames out;
    /// a clip that is not in the assets folder falls back to the closest one that is.
    /// </summary>
    private static void BuildClips()
    {
        if (_idle != null) return;
        _idle = AnimClip.Build("idle", Names("m5_idle", 6), MinerBodyPx, 4.5)!;
        _walk = AnimClip.Build("walk", Names("m5_walk", 8), MinerBodyPx, 14)!;
        _jump = AnimClip.Build("jump", Names("m5_jump", 6), MinerBodyPx, 12)!;
        _dig = AnimClip.Build("dig", Names("m5_dig", 6), MinerBodyPx, 18) ?? _idle;
        _digOver = AnimClip.Build("digOver", Names("m11_dig", 7), MinerBodyPx, 18) ?? _dig;
        _crawl = AnimClip.Build("crawl", Names("crawl", 8), CrawlBodyPx, 13)!;
        _crawlDigHigh = AnimClip.Build("crawlDigHigh", Names("m12_dig", 7), CrawlBodyPx, 18) ?? _crawl;
        _crawlDigLow = AnimClip.Build("crawlDigLow", Names("m13_dig", 7), CrawlBodyPx, 18) ?? _crawl;
        _ladder = AnimClip.Build("ladder", Names("m9_climb", 6), MinerBodyPx, 10) ?? _idle;
    }

    private static string[] Names(string prefix, int count)
    {
        string[] names = new string[count];
        for (int i = 0; i < count; i++) names[i] = prefix + i;
        return names;
    }

    /// <summary>The miner clips, for the self-test (keeps the art data honest).</summary>
    internal static IReadOnlyList<AnimClip> MinerClips
    {
        get
        {
            BuildClips();
            var clips = new List<AnimClip>(9);
            foreach (AnimClip? c in new[] { _idle, _walk, _jump, _dig, _digOver, _crawl, _crawlDigHigh, _crawlDigLow, _ladder })
                if (c != null) clips.Add(c);
            return clips;
        }
    }

    /// <summary>
    /// Draws one frame of a clip with its pivot on the miner's feet, at the clip's own scale, so
    /// every pose of a cycle is the same size and stays in the same place. <paramref name="squash"/>
    /// squashes the sprite vertically (landing) without moving the feet.
    /// </summary>
    private static void DrawFrame(DrawingContext dc, AnimClip clip, AnimFrame frame, Miner m, double squash)
    {
        Sprite s = frame.Sprite;
        double w = s.PixelW * clip.Scale;
        double h = s.PixelH * clip.Scale;
        double pivotX = frame.PivotX * clip.Scale;
        double pivotY = frame.PivotY * clip.Scale;
        if (m.Facing < 0) dc.PushTransform(new ScaleTransform(-1, 1, m.X, 0));
        dc.DrawImage(s.Bitmap, new Rect(m.X - pivotX, m.Bottom - pivotY * squash, w, h * squash));
        if (m.Facing < 0) dc.Pop();
    }

    /// <summary>Draws the miner where he stands, in whatever state he is in (crawling, digging, climbing...).</summary>
    public static void DrawMiner(DrawingContext dc, Game game)
    {
        Miner m = game.Miner;
        BuildClips();
        if (_idle == null || _walk == null || _jump == null || _crawl == null || _ladder == null)
        {
            // the miner sheets are part of the art pack; without them there is nothing to draw
            return;
        }

        // ground shadow: wider and softer while he crawls, and only while he touches the floor
        if (m.OnGround)
        {
            if (m.Crawling) dc.DrawEllipse(C.Brush(0, 0, 0, 80), null, new Point(m.X, m.Bottom - 1), 17, 4.5);
            else dc.DrawEllipse(C.Brush(0, 0, 0, 90), null, new Point(m.X, m.Bottom - 1), 15, 5);
        }

        AnimClip clip;
        AnimFrame frame;
        if (m.SwingTime > 0)
        {
            // a swing always plays the whole cycle, timed by the swing itself (not by the clock),
            // so the pickaxe really strikes the dig target on the frame that shows the hit
            double phase = 1 - C.Clamp(m.SwingTime / C.SwingDuration, 0, 1);
            bool overhead = m.DigDirY < 0;
            if (m.Crawling) clip = overhead ? _crawlDigHigh! : _crawlDigLow!;
            else clip = overhead ? _digOver! : _dig!;
            frame = clip.AtPhase(phase);
        }
        else if (m.Crawling)
        {
            clip = _crawl!;
            // the cycle is driven by distance covered, so hands and knees do not slide; at rest it
            // drops to a slow wriggle instead of freezing on one frame
            double gait = C.Clamp(Math.Abs(m.VX) / Math.Max(1, C.CrawlSpeed), 0.12, 1.25);
            frame = clip.AtTime(m.AnimTime * gait);
        }
        else if (m.OnLadder && !m.OnGround)
        {
            // the ladder is climbed on the Sheet9 back-view cycle; hanging still holds the first frame
            clip = _ladder!;
            frame = Math.Abs(m.VY) > 12 ? clip.AtTime(m.AnimTime) : clip[0];
        }
        else if (!m.OnGround)
        {
            // hop: launch, tuck, float, then the brace as he comes down
            clip = _jump!;
            frame = m.VY < -140 ? clip[1] : m.VY < 140 ? clip[2] : clip[3];
        }
        else if (m.LandTimer > 0)
        {
            // touching down hard: the landing frame, then the one where he straightens up
            clip = _jump!;
            frame = m.LandTimer > 0.12 ? clip[4] : clip[5];
        }
        else if (Math.Abs(m.VX) > 26)
        {
            clip = _walk!;
            double gait = C.Clamp(Math.Abs(m.VX) / Math.Max(1, C.WalkSpeed), 0.55, 1.2);
            frame = clip.AtTime(m.AnimTime * gait);
        }
        else
        {
            clip = _idle!;
            frame = clip.AtTime(m.AnimTime);
        }

        double squash = m.LandTimer > 0 ? 1 - m.LandTimer * 0.8 : 1.0;
        DrawFrame(dc, clip, frame, m, squash);
    }
}
