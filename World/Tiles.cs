using GoldFever.Core;

namespace GoldFever.World;

public enum TileType : byte
{
    Air = 0,
    Water = 1,
    Ladder = 2,
    // --- solids ---
    Grass = 3,
    Dirt = 4,
    Sandy = 5,
    Clay = 6,
    Mud = 7,
    Red = 8,
    Mossy = 9,
    Cracked = 10,
    Sandstone = 11,
    Stone = 12,
    Timber = 13,
    BoulderSoft = 14,
    BoulderHard = 15,
    Ore = 16,
    Gem = 17,
    Artifact = 18,
    Bridge = 19,   // one-way plank: you can stand on it and jump up through it
}

public struct Cell
{
    public TileType Type;
    public byte Variant;
    public byte Ore;      // ItemKind index when Type is Ore / Gem / Artifact
    public float Damage;  // accumulated pickaxe damage
    public float Water;   // water held in an open cell, 0..1 tile (see WaterFlow)

    public static Cell Make(TileType type, int variant = -1) => new()
    {
        Type = type,
        Variant = (byte)(variant < 0 ? Random.Shared.Next(0, 16) : variant),
        Ore = 0,
        Damage = 0,
        Water = type == TileType.Water ? 1f : 0f,
    };
}

public static class Tiles
{
    public static bool IsSolid(TileType t) => t >= TileType.Grass && t != TileType.Bridge;
    public static bool IsBoulder(TileType t) => t == TileType.BoulderSoft || t == TileType.BoulderHard;
    public static bool IsDiggable(TileType t) => t >= TileType.Grass;

    /// <summary>Hardness at zero depth; multiplied by the depth factor in <see cref="Hardness"/>.</summary>
    public static double BaseHardness(TileType t) => t switch
    {
        TileType.Grass => 0.9,
        TileType.Dirt => 1.0,
        TileType.Sandy => 1.05,
        TileType.Clay => 1.25,
        TileType.Mud => 1.15,
        TileType.Red => 1.45,
        TileType.Mossy => 1.6,
        TileType.Cracked => 2.05,
        TileType.Sandstone => 1.8,
        TileType.Stone => 2.4,
        TileType.Timber => 1.8,
        TileType.Bridge => 0.8,
        TileType.BoulderSoft => 6.5,
        TileType.BoulderHard => double.PositiveInfinity,
        TileType.Ore => 2.3,
        TileType.Gem => 2.5,
        TileType.Artifact => 2.6,
        _ => 1.0,
    };

    /// <summary>Total pickaxe damage needed to break a cell. Deeper rock is tougher.</summary>
    public static double Hardness(TileType type, int depthTiles)
    {
        if (type == TileType.BoulderHard) return double.PositiveInfinity;
        double depth = Math.Max(0, depthTiles);
        double factor = 1.0 + depth / 22.0;
        // Soft boulders get a gentler depth curve: they stay "a lot of effort", not impossible.
        if (type == TileType.BoulderSoft) factor = 1.0 + depth / 70.0;
        double h = BaseHardness(type) * factor;
        if (type == TileType.Ore || type == TileType.Gem || type == TileType.Artifact) h += depth / 40.0;
        return Math.Max(1.0, h);
    }

    public static string SpriteName(TileType type, byte variant, byte ore)
    {
        switch (type)
        {
            case TileType.Grass: return "grass" + (variant % 3);
            case TileType.Dirt: return "dirt" + (variant % 3);
            case TileType.Sandy: return "sandy" + (variant % 3);
            case TileType.Clay: return "clay" + (variant % 3);
            case TileType.Mud: return "mud" + (variant % 3);
            case TileType.Red: return "red" + (variant % 3);
            case TileType.Mossy: return "mossy" + (variant % 3);
            case TileType.Cracked: return "cracked" + (variant % 3);
            case TileType.Sandstone: return "sand" + (variant % 6);
            case TileType.Stone: return "stone" + (variant % 6);
            case TileType.Timber: return "timber_frame";
            case TileType.Bridge: return "beam_truss";
            case TileType.BoulderSoft:
                return (variant % 3) switch { 0 => "rockgray0", 1 => "rockpale0", _ => "rocksand0" };
            case TileType.BoulderHard: return "rockvein0";
            case TileType.Water: return "deepwater" + (variant % 5);
            case TileType.Ladder: return "ladder";
            case TileType.Ore: return ore switch
            {
                4 => "oretile4", // coal
                5 => "oretile2", // copper
                6 => "oretile1", // silver
                7 => "oretile0", // gold
                _ => "oretile0",
            };
            case TileType.Gem: return "gemtile" + Math.Clamp(ore - 8, 0, 4);
            case TileType.Artifact: return "gemtile4";
            default: return "";
        }
    }

    public static string WaterTopSprite(byte variant) => "wave" + (variant % 6);

    /// <summary>
    /// The plain dark water plate from Sheet1. Every wet cell is flooded with it first, so the wave
    /// and deep tiles stitched on top share one even body colour instead of showing their own rims.
    /// </summary>
    public static string WaterBodySprite() => "waterfill";

    public static (byte r, byte g, byte b) DebrisColor(TileType type) => type switch
    {
        TileType.Grass or TileType.Dirt or TileType.Sandy => (140, 104, 66),
        TileType.Clay or TileType.Red => (168, 92, 62),
        TileType.Mud => (92, 78, 66),
        TileType.Mossy => (104, 128, 72),
        TileType.Cracked => (104, 108, 112),
        TileType.Sandstone => (196, 158, 108),
        TileType.Stone => (146, 150, 154),
        TileType.Timber => (150, 108, 62),
        TileType.Bridge => (168, 126, 78),
        TileType.BoulderSoft or TileType.BoulderHard => (128, 130, 134),
        TileType.Ore => (176, 150, 92),
        TileType.Gem => (150, 170, 210),
        _ => (130, 130, 130),
    };
}
