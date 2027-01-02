using Android.Content;
using Android.OS;

namespace GoldFever;

/// <summary>
/// What the phone can feel: the heavy moments of a shift. The simulation never raises these itself —
/// the host feels them from the sound cues, whose gain already says how near the camera the thing
/// happened and how hard it was (see <c>GoldFeverGame.OnGameSound</c>).
/// </summary>
public enum HapticCue
{
    /// <summary>A boulder has started to give way: gravel shifting before it comes down.</summary>
    BoulderRumble,

    /// <summary>A boulder found the floor: one heavy thud.</summary>
    BoulderLand,

    /// <summary>The pickaxe rang off a boulder too hard for it: a hard double knock.</summary>
    PickClang,

    /// <summary>The miner landed after a long fall: one deep bump.</summary>
    HardLanding,

    /// <summary>TNT went off: the hardest pulse the motor has, with an after-shock.</summary>
    Explosion,

    /// <summary>The roof came down: a hard jolt underfoot with the fall rumbling out behind it.</summary>
    CaveIn,

    /// <summary>The vibration switch was turned back on: one short confirming tick.</summary>
    Tick,
}

/// <summary>
/// The phone's vibration motor, the counterpart of <see cref="Audio.AudioEngine"/>. A cue is a short
/// pattern of pulses whose bite scales with the strength the caller passes, so a boulder coming down
/// beside the miner is a jolt and one across the screen is a lighter thump. Like the mixer it never
/// gets in the game's way: a phone with no motor, no permission, or a motor that refuses leaves
/// <see cref="Available"/> false and every call a no-op. A cue is not retriggered more often than its
/// own minimum gap allows, so a hail of falling boulders reads as a rumble instead of a buzz.
/// </summary>
public sealed class HapticEngine
{
    private readonly Dictionary<HapticCue, long> _lastPlayed = new();
    private Vibrator? _vibrator;
    private volatile bool _enabled = true;

    /// <summary>False when the phone has no motor, or the motor could not be reached: the game runs, unfelt.</summary>
    public bool Available { get; private set; }

    /// <summary>False while the player has switched the vibration off; nothing is felt then.</summary>
    public bool Enabled
    {
        get => _enabled;
        set => _enabled = value;
    }

    public HapticEngine() => Available = TryOpen();

    // ------------------------------------------------------------------ playing

    /// <summary>
    /// Feels <paramref name="cue"/> at <paramref name="strength"/> (0 = a whisper, 1 = the whole
    /// motor). The strength usually comes from the cue's own gain, so how hard the phone buzzes is
    /// how near and how heavy the thing was.
    /// </summary>
    public void Play(HapticCue cue, double strength = 1.0)
    {
        if (!Available || !_enabled || strength <= 0.02) return;
        Vibrator? vibrator = _vibrator;
        if (vibrator == null) return;

        long now = System.Environment.TickCount64;
        if (_lastPlayed.TryGetValue(cue, out long last) && now - last < MinimumGapMs(cue)) return;
        _lastPlayed[cue] = now;

        try
        {
            (long[] timings, int[] amplitudes) = Pattern(cue, Math.Clamp(strength, 0.0, 1.0));
            VibrationEffect? effect = VibrationEffect.CreateWaveform(timings, amplitudes, -1);
            if (effect != null) vibrator.Vibrate(effect);
        }
        catch (Exception)
        {
            Available = false;   // no permission, or the motor went away: go quiet, stay playable
        }
    }

    /// <summary>How often the same moment may be felt again.</summary>
    private static int MinimumGapMs(HapticCue cue) => cue switch
    {
        HapticCue.BoulderRumble => 400,   // a warning, not a rattle
        HapticCue.BoulderLand => 130,     // a whole collapse can still land as separate thuds
        HapticCue.PickClang => 150,       // never faster than the pick can swing
        HapticCue.HardLanding => 200,
        HapticCue.Explosion => 160,       // a chained stick of TNT is still its own bang
        HapticCue.CaveIn => 220,          // a roof comes down once, and it comes down for a while
        HapticCue.Tick => 100,
        _ => 120,
    };

    /// <summary>
    /// A cue's pulse pattern: the on/off durations in milliseconds and the motor strength of each
    /// pulse. A zero amplitude is a pause between two pulses. Every pulse is scaled by the cue's own
    /// strength, so the same pattern is a light tap at arm's length and a hard jolt underfoot.
    /// </summary>
    private static (long[] Timings, int[] Amplitudes) Pattern(HapticCue cue, double strength)
    {
        (long[] timings, int[] amplitudes) = cue switch
        {
            // gravel shifting under a boulder: one short tick
            HapticCue.BoulderRumble => (new long[] { 40 }, new[] { 120 }),
            // the boulder finding the floor: one heavy thud
            HapticCue.BoulderLand => (new long[] { 95 }, new[] { 210 }),
            // the bit ringing off a boulder it cannot bite: a hard double knock
            HapticCue.PickClang => (new long[] { 28, 38, 64 }, new[] { 150, 0, 235 }),
            // a long fall ending: one deep bump
            HapticCue.HardLanding => (new long[] { 120 }, new[] { 200 }),
            // TNT: the whole motor, then an after-shock as the blast rolls out
            HapticCue.Explosion => (new long[] { 150, 55, 120 }, new[] { 255, 0, 190 }),
            // a roof coming down: a hard jolt, then the fall rumbling out behind it
            HapticCue.CaveIn => (new long[] { 90, 50, 150 }, new[] { 200, 0, 255 }),
            // the vibration switch turned back on: one short tick
            HapticCue.Tick => (new long[] { 30 }, new[] { 150 }),
            _ => (new long[] { 40 }, new[] { 140 }),
        };

        int[] scaled = new int[amplitudes.Length];
        for (int i = 0; i < amplitudes.Length; i++)
        {
            if (amplitudes[i] == 0) continue;                 // keep the pauses silent
            scaled[i] = Math.Clamp((int)Math.Round(amplitudes[i] * strength), 1, 255);
        }
        return (timings, scaled);
    }

    // ------------------------------------------------------------------ the motor

    /// <summary>
    /// Reaches the motor. Android 12 and later hand it out through a <see cref="VibratorManager"/>;
    /// before that the vibrator service is the motor itself. A phone without one — and any failure
    /// on the way — simply leaves <see cref="Available"/> false.
    /// </summary>
    private bool TryOpen()
    {
        try
        {
            Context? context = Application.Context;
            if (context == null) return false;

            Vibrator? vibrator;
            if (OperatingSystem.IsAndroidVersionAtLeast(31))
            {
                VibratorManager? manager = context.GetSystemService(Context.VibratorManagerService) as VibratorManager;
                vibrator = manager?.DefaultVibrator;
            }
            else
            {
#pragma warning disable CA1422 // the vibrator service is the only road in before Android 12
                vibrator = context.GetSystemService(Context.VibratorService) as Vibrator;
#pragma warning restore CA1422
            }

            if (vibrator == null || !vibrator.HasVibrator) return false;
            _vibrator = vibrator;
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }
}
