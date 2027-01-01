namespace GoldFever.World;

/// <summary>
/// The twenty-four hour clock the shift runs on. The sun and the moon, the light on the open
/// ground, the lantern's reach above ground and the HUD's label all read the same curve from here,
/// so they can never disagree about whether it is dark yet.
/// </summary>
public static class DayCycle
{
    /// <summary>
    /// How dark it is outside: 0 in full daylight, 1 at midnight. First light is 04:36, the sun is
    /// fully up by 06:36, it starts going at 18:12 and is gone by 20:24 — the same curve the sky
    /// palette has always used for its night colours.
    /// </summary>
    public static double NightFactor(double clockMinutes)
    {
        double h = ((clockMinutes / 60.0) % 24.0 + 24.0) % 24.0;
        return h < 4.6 ? 1
            : h < 6.6 ? 1 - (h - 4.6) / 2.0
            : h < 18.2 ? 0
            : h < 20.4 ? (h - 18.2) / 2.2
            : 1;
    }

    /// <summary>True once the sun is down far enough for the lantern to matter up top as well.</summary>
    public static bool IsNight(double clockMinutes) => NightFactor(clockMinutes) >= 0.5;

    /// <summary>The word the HUD puts beside the clock: Dawn, Day, Dusk or Night.</summary>
    public static string Phase(double clockMinutes)
    {
        double night = NightFactor(clockMinutes);
        if (night >= 0.95) return "Night";
        if (night <= 0.03) return "Day";
        double h = ((clockMinutes / 60.0) % 24.0 + 24.0) % 24.0;
        return h < 12.0 ? "Dawn" : "Dusk";
    }
}
