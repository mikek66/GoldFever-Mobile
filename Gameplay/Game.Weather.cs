using GoldFever.Audio;
using GoldFever.Core;
using GoldFever.World;
using WeatherModel = GoldFever.World.Weather;

namespace GoldFever.Gameplay;

/// <summary>
/// Weather and daylight. The sky itself is a pure function of the seed, the day and the clock (see
/// <see cref="WeatherModel.Sample"/>), so this file only mirrors it onto the game and does the one
/// thing a sky cannot: it pours the rain into the mine.
/// </summary>
public sealed partial class Game
{
    // ------------------------------------------------------------------ the sky right now

    /// <summary>The weather block the clock is standing in.</summary>
    public WeatherKind Weather = WeatherKind.Clear;

    /// <summary>Cloud cover, 0..1.</summary>
    public double Cloud;

    /// <summary>How hard it is raining, 0..1.</summary>
    public double Rain;

    /// <summary>How dark the outside is: 0 in daylight, 1 at midnight.</summary>
    public double Night;

    /// <summary>A lightning bolt's flash: set to 1 when it goes, faded out over half a second.</summary>
    public double Lightning;

    /// <summary>Rain that has fallen on the open claim since it was last poured into a shaft.</summary>
    private float _rainPool;

    private double _thunderTimer = 3.0;
    private bool _wasRaining;

    /// <summary>Its own generator, so the weather never changes what the mine does.</summary>
    private readonly Random _weatherRng = new(0x5EED1);

    /// <summary>
    /// Least rain poured into the mine at one time. <see cref="MineWorld.SetWater"/> snaps away any
    /// film thinner than <see cref="WaterFlow.DryMass"/>, so a slow drizzle is gathered here until
    /// it is worth a drop that survives.
    /// </summary>
    private const float RainStep = 0.02f;

    /// <summary>The word for the weather block: Clear, Overcast, Rain or Storm.</summary>
    public string WeatherLabel => WeatherModel.Label(Weather);

    /// <summary>What the HUD puts beside the clock: "Day  ·  Clear", "Night  ·  Rain", ...</summary>
    public string SkyLabel => $"{DayCycle.Phase(ClockMinutes)}  ·  {WeatherLabel}";

    /// <summary>
    /// How dark the open ground is: night, with the gloom of thick cloud over it in the daytime —
    /// the same value the clouds darken the daylight by.
    /// </summary>
    public double SkyDarkness => C.Clamp(Night + Cloud * WeatherModel.CloudGloom * (1 - Night), 0, 1);

    // ------------------------------------------------------------------ the sky on the game

    /// <summary>
    /// Mirrors the sky onto the game: daylight, cloud, rain and the block's weather all follow the
    /// clock alone, so this runs on every screen — a paused shift still shows the sky its own clock
    /// calls for.
    /// </summary>
    private void SyncSky()
    {
        (WeatherKind kind, double cloud, double rain) = WeatherModel.Sample(World?.Seed ?? 0, Day, ClockMinutes);
        Weather = kind;
        Cloud = cloud;
        Rain = rain;
        Night = DayCycle.NightFactor(ClockMinutes);
    }

    /// <summary>Puts the weather back to a clean slate: used when a shift starts or is loaded.</summary>
    private void ResetWeather()
    {
        _rainPool = 0f;
        _thunderTimer = 2.0 + _weatherRng.NextDouble() * 4.0;
        _wasRaining = false;
        Lightning = 0;
        SyncSky();
    }

    // ------------------------------------------------------------------ rain, lightning

    /// <summary>
    /// The rain reaches the mine. What falls on the open claim runs off the grass and finds the
    /// mouths the miner has left in it — the starter shaft, the ladder column beside it, and every
    /// hole dug down from the surface — and is poured in at the top of each one, where the ordinary
    /// water simulation (<see cref="WaterFlow"/>) carries it down the shaft and levels it out along
    /// the cavern floor below. A shaft left open under a storm fills from the top down, and it keeps
    /// filling until the miner digs a channel for it, roofs it over with a plank or pumps it out.
    /// </summary>
    private void UpdateWeather(double dt)
    {
        UpdateLightning(dt);

        bool raining = Rain > 0.05;
        if (raining && !_wasRaining)
        {
            ShowToast(Rain > 0.8
                ? "A storm is breaking — the mine will take water"
                : "Rain is setting in — the mine will take water", 2.8);
        }
        _wasRaining = raining;
        if (Rain <= 0.01)
        {
            _rainPool = 0f;
            return;
        }

        _rainPool += (float)(Rain * WeatherModel.RainTilesPerSecond * dt);
        if (_rainPool < RainStep) return;

        MineWorld world = World;
        int mouths = WeatherModel.OpenColumns(world);
        if (mouths <= 0)
        {
            _rainPool = 0f;          // the claim is watertight: the rain just soaks away where it fell
            return;
        }

        float share = _rainPool / mouths;
        _rainPool = 0f;
        for (int x = 0; x < MineWorld.W; x++)
        {
            if (!WeatherModel.OpenToSky(world, x)) continue;
            world.SetWater(x, C.SurfaceRow, world.Cells[x, C.SurfaceRow].Water + share);
        }
    }

    /// <summary>
    /// Thunder and lightning. A storm throws a bolt every few seconds: the flash is set here and
    /// drawn over the whole scene, and the crack is dulled with depth — the rock swallows most of
    /// it, so a bolt overhead is only a rumble by the time it reaches a deep seam.
    /// </summary>
    private void UpdateLightning(double dt)
    {
        if (Lightning > 0) Lightning = Math.Max(0, Lightning - dt * 2.4);

        if (Weather != WeatherKind.Storm || Rain < 0.7)
        {
            _thunderTimer = Math.Max(_thunderTimer, 1.6);
            return;
        }

        _thunderTimer -= dt;
        if (_thunderTimer > 0) return;
        _thunderTimer = 3.0 + _weatherRng.NextDouble() * 6.5;
        Lightning = 1;

        double deep = C.Clamp(1.0 - DepthTiles / 60.0, 0.18, 1.0);
        PlaySound(SfxCue.Thunder, 0.55 + 0.35 * deep, -6.0 * (1 - deep) + Scatter(0.8));
    }
}