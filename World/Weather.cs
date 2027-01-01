using GoldFever.Core;

namespace GoldFever.World;

/// <summary>What the sky over the claim is doing.</summary>
public enum WeatherKind : byte
{
    Clear = 0,
    Overcast = 1,
    Rain = 2,
    Storm = 3,
}

/// <summary>
/// The weather over the claim. Nothing here is stored on the game: the sky is a pure function of
/// the shift's seed, the day and the clock, like the shape of the mine. A save, a reload of the
/// same slot and the same day lived twice therefore all see the same weather, and the sky can
/// never drift out of step with the clock the HUD shows.
///
/// The clock is cut into <see cref="BlockMinutes"/> blocks (eight to a day). Each block rolls its
/// own weather, and the first <see cref="BlendMinutes"/> of a block ramp the cloud and the rain
/// over from the block before, so a shower rolls in across a few seconds of play instead of
/// snapping on, and clears the same way.
/// </summary>
public static class Weather
{
    /// <summary>Game-clock minutes in one weather block: three hours, two minutes of real play.</summary>
    public const double BlockMinutes = 180.0;

    /// <summary>Game-clock minutes a block's weather takes to arrive from the one before it.</summary>
    public const double BlendMinutes = 30.0;

    /// <summary>Blocks in a day: 24 hours of <see cref="BlockMinutes"/>.</summary>
    private const int BlocksPerDay = 8;

    /// <summary>
    /// Tile-masses of water one open shaft column takes per second at full storm. A storm is 120
    /// seconds long, so a shaft two tiles wide left open under one swallows about forty tiles of
    /// water before the sky clears again: enough to fill the starter shaft and start on the cavern
    /// floor below, and slow enough to dig a channel, lay a plank over the mouth or get out.
    /// </summary>
    public const double RainTilesPerSecond = 0.34;

    /// <summary>How dark the open ground goes at midnight: the lantern pool still shows through it.</summary>
    public const double NightSurfaceDim = 0.5;

    /// <summary>How much gloom the thickest cloud cover adds to daylight (0..1 of the night dim).</summary>
    public const double CloudGloom = 0.3;

    /// <summary>The name the HUD shows for a block's weather.</summary>
    public static string Label(WeatherKind kind) => kind switch
    {
        WeatherKind.Overcast => "Overcast",
        WeatherKind.Rain => "Rain",
        WeatherKind.Storm => "Storm",
        _ => "Clear",
    };

    /// <summary>
    /// The sky at a moment of the shift: the weather block the clock is standing in, plus the cloud
    /// cover and the rain (both 0..1) it has actually reached by that minute. The blocks are counted
    /// on from the clock itself rather than from the hour of the day, so a shift that plays straight
    /// past midnight blends on into the small hours instead of snapping back to the morning's sky.
    /// </summary>
    public static (WeatherKind kind, double cloud, double rain) Sample(int seed, int day, double clockMinutes)
    {
        if (clockMinutes < 0) clockMinutes = 0;
        long block = (long)Math.Floor(clockMinutes / BlockMinutes);
        double into = clockMinutes - block * BlockMinutes;

        long index = (long)day * BlocksPerDay + block;
        WeatherKind kind = Pick(seed, index);
        (double cloud, double rain) now = Amounts(kind);
        (double cloud, double rain) before = Amounts(Pick(seed, index - 1));
        double f = C.Smooth01(into / BlendMinutes);
        return (kind, C.Lerp(before.cloud, now.cloud, f), C.Lerp(before.rain, now.rain, f));
    }

    /// <summary>
    /// True when rain falling on column <paramref name="x"/> runs off the claim and into the mine:
    /// the surface cell there is open to the sky (air, standing water or the rungs of a shaft
    /// ladder) and still has room in it. Grass, dirt, a bridge plank or a roof of rock closes the
    /// hole, and the rain that lands on them just soaks away where it fell.
    /// </summary>
    public static bool OpenToSky(MineWorld world, int x)
    {
        Cell cell = world.Cells[x, C.SurfaceRow];
        if (cell.Water >= 0.995f) return false;
        return cell.Type == TileType.Air || cell.Type == TileType.Water || cell.Type == TileType.Ladder;
    }

    /// <summary>How many columns of the claim are open to the rain.</summary>
    public static int OpenColumns(MineWorld world)
    {
        int n = 0;
        for (int x = 0; x < MineWorld.W; x++)
            if (OpenToSky(world, x)) n++;
        return n;
    }

    /// <summary>Which weather a block of the shift rolls, from the seed, the day and the block.</summary>
    private static WeatherKind Pick(int seed, long index)
    {
        double roll = Roll(seed, index);
        if (roll < 0.46) return WeatherKind.Clear;
        if (roll < 0.71) return WeatherKind.Overcast;
        if (roll < 0.92) return WeatherKind.Rain;
        return WeatherKind.Storm;
    }

    /// <summary>Cloud cover and rain a kind of weather settles at.</summary>
    private static (double cloud, double rain) Amounts(WeatherKind kind) => kind switch
    {
        WeatherKind.Overcast => (0.78, 0.0),
        WeatherKind.Rain => (0.93, 0.62),
        WeatherKind.Storm => (1.0, 1.0),
        // a clear sky carries no cloud at all: a veil of even a twentieth would have the ground
        // light dimming on the brightest day of the year
        _ => (0.0, 0.0),
    };

    /// <summary>A stable 0..1 roll for one block of one day of one shift.</summary>
    private static double Roll(int seed, long index)
    {
        unchecked
        {
            ulong h = (ulong)(uint)seed * 0x9E3779B97F4A7C15UL;
            h ^= (ulong)index * 0xBF58476D1CE4E5B9UL;
            h ^= h >> 29;
            h *= 0x94D049BB133111EBUL;
            h ^= h >> 32;
            return (h >> 11) / 9007199254740992.0;   // 53 bits of the hash, 0..1
        }
    }
}
