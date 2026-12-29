using GoldFever.Core;
using GoldFever.World;

namespace GoldFever.Gameplay;

/// <summary>
/// Water and air. The loose water simulation ticks a dozen times a second so a pool pours into any
/// gap the miner digs under it, and the miner's breath drains while his head is under water — once
/// the air is gone his health starts dropping.
/// </summary>
public sealed partial class Game
{
    /// <summary>Seconds between two water simulation steps (about a dozen per second).</summary>
    private const double WaterStepInterval = 0.08;

    private double _waterTimer;
    private bool _waterLeftFirst;
    private double _drownTick;

    /// <summary>Runs the water simulation: the scan direction flips every step so pools stay level.</summary>
    private void UpdateWater(double dt)
    {
        _waterTimer += dt;
        if (_waterTimer < WaterStepInterval) return;
        _waterTimer = 0;
        _waterLeftFirst = !_waterLeftFirst;
        WaterFlow.Step(World, _waterLeftFirst);
    }

    /// <summary>
    /// Breath: only a head above water breathes. With his head under a flooded cell the miner's air
    /// runs out, and once it is empty every <see cref="C.DrownTickInterval"/> seconds take a bite
    /// out of his health until he surfaces (holding jump swims him up) or drowns. A pump keeps the
    /// water down around it, which is what makes a pumped shaft safe to work in.
    /// </summary>
    private void UpdateBreath(double dt)
    {
        if (Screen != ScreenState.Playing) return;

        if (!Miner.Submerged)
        {
            if (Breath < MaxBreath) Breath = Math.Min(MaxBreath, Breath + C.BreathRecoverPerSec * dt);
            _drownTick = 0;
            return;
        }

        if (Breath > 0)
        {
            Breath = Math.Max(0, Breath - dt);
            if (Breath <= 0) ShowToast("Out of breath — get your head above water!", 2.6);
            return;
        }

        _drownTick += dt;
        if (_drownTick < C.DrownTickInterval) return;
        _drownTick -= C.DrownTickInterval;
        DamageMiner(C.DrownDamagePerSec * C.DrownTickInterval, "Drowned in a flooded shaft", shake: 0);
    }
}
