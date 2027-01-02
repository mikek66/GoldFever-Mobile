using System.Windows.Media;

namespace GoldFever.Core;

/// <summary>Global tuning constants and small math helpers.</summary>
public static class C
{
    // ---- world geometry ----
    public const int TS = 36;               // tile size in world pixels
    public const int WorldW = 180;          // tiles: the mine is 50 % wider than the original 120
    public const int WorldH = 544;          // tiles (row 0 = top of the sky): 16 sky rows over 528 mine rows
    public const int SurfaceRow = 16;       // first grass row
    // The camp and the mine head stand ten tiles further east than they used to: the first stretch
    // of prairie is left free so the covered wagon can be parked on the far left of the claim (see
    // WorldView.DrawProps). A shift saved before that slide has its shaft and its miner where the
    // old layout had them, so it no longer matches the mine this code generates.
    public const int ShaftXL = 45;          // 2 wide mine shaft: columns 45 & 46
    public const int ShaftXR = 46;
    public const int MineFloorRow = SurfaceRow + 14; // floor of the starter cavern
    /// <summary>Deepest tile row the miner can dig to, in tiles below the surface.</summary>
    public const int MaxDepthTiles = WorldH - 1 - SurfaceRow;

    public const int ShelterCol = 22;       // centre column of the shelter
    public const int StoreCol = 34;         // centre column of the trading post
    public const int HomesteadACol = 64;    // centre columns of the two Sheet15 homesteads, which
    public const int HomesteadBCol = 107;   // stand out along the claim as scenery only
    public const int DepthFeetPerTile = 5;

    // ---- player movement ----
    public const double WalkSpeed = 170;
    public const double WaterSpeed = 92;
    public const double ClimbSpeed = 116;
    public const double Gravity = 1500;
    public const double MaxFall = 780;
    public const double JumpSpeed = 470;
    public const double WaterGravity = 360;
    public const double MaxSink = 105;
    public const double SwimUpSpeed = 88;
    public const double MinerHalfW = 11;
    public const double MinerHeight = 44;
    public const double MinerCrawlHeight = 30;   // fits a single-tile-high passage
    public const double CrawlSpeed = 104;        // slower than walking

    // ---- energy / fuel ----
    public const double MaxEnergy = 100;
    public const double SwingDuration = 0.34;
    /// <summary>Fraction of a swing that is still left when the pickaxe lands on the rock.</summary>
    public const double SwingHitRemaining = 0.42;
    public const double BreadEnergy = 40;
    public const double WalkEnergyPerSec = 0.12;
    public const double ClimbEnergyPerSec = 0.20;
    public const double JumpEnergy = 0.35;
    public const double WaterEnergyPerSec = 1.8;
    public const double WaterEnergyPerSecPumped = 0.32;
    public const double MaxBreath = 14.0;           // seconds of air with the miner's head under water
    public const double BreathRecoverPerSec = 7.0;  // air refills as soon as his head breaks the surface
    public const double DrownDamagePerSec = 15.0;   // health lost per second once the air has run out
    public const double DrownTickInterval = 0.6;    // seconds between two drowning hits
    public const double FuelPerSec = 1.0;

    // ---- ladders ----
    public const double LadderDropInterval = 0.05; // seconds a rung hangs in the air before it drops a cell

    // ---- placed elevator shafts ----
    public const int ElevatorShaftTiles = 50;      // tiles a placed shaft sinks down from the placement row
    /// <summary>The elevator shaft's depth in feet (5 ft per tile): 50 tiles reads as 250 ft.</summary>
    public const int ElevatorShaftFeet = ElevatorShaftTiles * DepthFeetPerTile;
    public const int ElevatorShaftCols = 3;        // tiles wide: the shaft is wide enough for the lift car to ride in
    public const int ElevatorHeadroomTiles = 3;    // rows of open shaft mouth above the car floor at the top of its run
    public const int ElevatorFrameTiles = 4;       // rows cleared above the mouth for the head frame, beam and pulley
    public const double ElevatorSpeed = 220;       // px/s the lift car rides while the miner holds up/down
    public const double ElevatorCallSpeed = 280;   // px/s the empty car travels when called to the miner
    /// <summary>
    /// What the trading post charges for one loose shaft. A shaft spares a
    /// <see cref="ElevatorShaftFeet"/> foot climb wherever it is sunk, so it is priced as a real
    /// purchase instead of as pocket change beside a four dollar ladder.
    /// </summary>
    public const int ElevatorShaftPrice = 520;
    /// <summary>
    /// Depth (tiles below the surface) that the miner has to have worked before the trading post
    /// stocks an elevator shaft at all. A placed shaft spares a <see cref="ElevatorShaftFeet"/> foot
    /// climb for the rest of the shift, so it is earned deep down: 100 tiles is just past the diamond
    /// seams and about a fifth of the way to the bottom of the mine — far below the starter cavern,
    /// where the first copper (which alone used to unlock it) lies in the rock.
    /// <see cref="ElevatorMinDepthFeet"/> is the same gate in the number the HUD shows.
    /// </summary>
    public const int ElevatorMinDepthTiles = 100;
    /// <summary>The elevator's depth gate in feet (5 ft per tile): 100 tiles reads as 500 ft.</summary>
    public const int ElevatorMinDepthFeet = ElevatorMinDepthTiles * DepthFeetPerTile;

    // ---- tnt ----
    public const double TntFuse = 2.3;
    public const double TntRadius = 2.45;   // tiles
    public const double TntMaxDamage = 95;
    public const double TntDamageRange = 3.6; // tiles (damage reaches this far)
    public const int TntPrice = 60;
    public const int TimberPrice = 12;
    public const int LadderPrice = 4;
    public const int BridgePrice = 10;
    public const int PumpPrice = 28;
    public const int BreadPrice = 12;
    public const int OilPrice = 12;
    /// <summary>
    /// How much of a full tank one bottle of lamp oil pours into the lantern. A bottle tops the lamp
    /// up by this fraction of its tank and never past full, so oil is carried down the mine in the
    /// pack and poured when the light runs low instead of filling the lantern on the spot.
    /// </summary>
    public const double OilFuelFraction = 0.5;

    // ---- boulders ----
    public const double BoulderWiggleTime = 1.7;
    public const double BoulderGravity = 1250;
    public const double BoulderMaxFall = 900;
    public const double CrushSpeed = 90;

    // ---- cave-ins ----
    /// <summary>
    /// Widest span of roof rock (in tiles) that arches over open ground without a timber post under
    /// it. A working wider than this — a tunnel driven more than this many tiles, a cavern widened
    /// past it — starts to creak as soon as its ceiling is undermined, and comes down
    /// <see cref="CaveInWarnTime"/> seconds later.
    /// </summary>
    public const int RoofSafeSpan = 6;
    /// <summary>
    /// How far below a roof a timber post still carries it, in rows: a post standing on the floor of
    /// a two or three tile high working reaches the rock above it and takes the weight.
    /// </summary>
    public const int RoofPostReach = 3;
    /// <summary>
    /// Tiles either side of the undermined cell that come down with it. A span wider than this
    /// (a cavern roof that a tunnel has just broken into) sags where it was undermined rather than
    /// dropping its whole length on the miner's head.
    /// </summary>
    public const int CaveInReach = 4;
    /// <summary>Seconds a creaking roof holds before the rock lets go: time to prop it or to run.</summary>
    public const double CaveInWarnTime = 2.4;
    /// <summary>
    /// Seconds between neighbouring columns letting go, so the fall ripples out from the cell that
    /// was undermined instead of snapping the whole span off at once.
    /// </summary>
    public const double CaveInStagger = 0.045;
    /// <summary>Seconds between a failing roof's creaks, and between the trickles of dust it drops.</summary>
    public const double CaveInCreakInterval = 0.7;
    public const double CaveInDustInterval = 0.16;
    /// <summary>How much of the miner one falling column of roof rock takes off him.</summary>
    public const double CaveInDamage = 16;
    /// <summary>Shortest gap between two collapse sounds, so a whole span coming down is one roar.</summary>
    public const double CaveInSoundGap = 0.55;

    // ---- camera ----
    public const double VisibleTilesY = 16.5;

    // ---- palette ----
    public static readonly Color CaveBg = Color.FromRgb(36, 40, 41);       // exact sheet background
    public static readonly Color Gold = Color.FromRgb(245, 179, 1);
    public static readonly Color Amber = Color.FromRgb(255, 205, 92);
    public static readonly Color Ink = Color.FromRgb(20, 22, 25);
    public static readonly Color Panel = Color.FromRgb(24, 27, 31);
    public static readonly Color Text = Color.FromRgb(236, 231, 220);
    public static readonly Color Muted = Color.FromRgb(154, 160, 168);
    public static readonly Color Good = Color.FromRgb(112, 214, 124);
    public static readonly Color Danger = Color.FromRgb(235, 87, 87);
    public static readonly Color Cyan = Color.FromRgb(120, 200, 235);

    public static double Clamp(double v, double lo, double hi) => v < lo ? lo : (v > hi ? hi : v);
    public static double Lerp(double a, double b, double t) => a + (b - a) * t;
    public static double MoveTowards(double cur, double target, double maxDelta)
        => Math.Abs(target - cur) <= maxDelta ? target : cur + Math.Sign(target - cur) * maxDelta;
    public static double Smooth01(double t) => t <= 0 ? 0 : (t >= 1 ? 1 : t * t * (3 - 2 * t));
    public static double ApproachExp(double cur, double target, double rate, double dt)
        => target + (cur - target) * Math.Exp(-rate * dt);

    public static SolidColorBrush Brush(Color c)
    {
        // brushes are frozen and never mutated once made, and the HUD and the particles ask for the
        // same few colours thousands of times a second, so each colour is built once and shared
        int argb = c.ToArgb();
        if (BrushCache.TryGetValue(argb, out SolidColorBrush? known)) return known;
        if (BrushCache.Count >= BrushCacheLimit) BrushCache.Clear();
        SolidColorBrush b = new(c);
        b.Freeze();
        BrushCache[argb] = b;
        return b;
    }

    /// <summary>
    /// Colours kept. The debris a broken cell throws gives every chip its own shade, so a long shift
    /// would otherwise leave tens of thousands of brushes (and, on the phone, one Android paint each)
    /// behind: memory that never comes back, and every collection afterwards has to walk all of them.
    /// Dropping the table costs one rebuild of the handful of colours the HUD and the tiles reuse.
    /// </summary>
    private const int BrushCacheLimit = 512;

    private static readonly Dictionary<int, SolidColorBrush> BrushCache = new();

    public static SolidColorBrush Brush(byte r, byte g, byte b, byte a = 255)
        => Brush(Color.FromArgb(a, r, g, b));
}

public static class ColorExtensions
{
    public static SolidColorBrush ToBrush(this Color c) => C.Brush(c);
}
