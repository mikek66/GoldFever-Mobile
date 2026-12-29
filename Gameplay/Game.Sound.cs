using GoldFever.Audio;
using GoldFever.Core;

namespace GoldFever.Gameplay;

/// <summary>
/// The simulation never talks to the audio device itself: it raises a cue with a gain and a pitch,
/// and the window hands that to the <see cref="AudioEngine"/>. Cues that belong to a spot in the
/// mine carry a gain already faded by their distance from the camera, so an explosion two screens
/// below the miner is a dull thump instead of a bang beside his ear.
/// </summary>
public sealed partial class Game
{
    /// <summary>
    /// Raised for every sound the shift makes: the cue, its gain (0 = inaudible) and a pitch offset
    /// in semitones. Nothing is raised while no one listens, so a headless game is silent and cheap.
    /// </summary>
    public event Action<SfxCue, double, double>? Sound;

    /// <summary>Its own generator, so adding a sound never changes what the mine does.</summary>
    private readonly Random _sfxRng = new(8642);

    private void PlaySound(SfxCue cue, double gain = 1.0, double pitch = 0.0)
    {
        if (Sound == null) return;
        Sound(cue, C.Clamp(gain, 0.0, 1.5), C.Clamp(pitch, -12.0, 12.0));
    }

    /// <summary>Gain for a cue at a world position: full beside the camera, gone about 22 tiles away.</summary>
    private double GainAt(double x, double y)
    {
        double dx = (x - CamX) / C.TS;
        double dy = (y - CamY) / C.TS;
        return C.Clamp(1.0 - Math.Sqrt(dx * dx + dy * dy) / 22.0, 0.0, 1.0);
    }

    /// <summary>A little pitch scatter, so repeated hits do not sound like a machine.</summary>
    private double Scatter(double semitones = 1.5) => (_sfxRng.NextDouble() * 2 - 1) * semitones;
}
