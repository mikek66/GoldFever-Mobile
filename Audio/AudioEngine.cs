using Android.Media;

namespace GoldFever.Audio;

/// <summary>
/// The game's mixer. It keeps a small PCM stream running on the phone's audio output and mixes
/// every sounding voice into it, resampling from the synthesized waveforms so cues can be pitched
/// and can overlap — exactly the mixer the desktop game feeds to the wave-out device, wired to an
/// Android <see cref="AudioTrack"/> instead. The master volume is applied while mixing, so moving
/// the slider changes a bang that is already playing, and muting simply mixes silence. If no output
/// can be opened the engine reports <see cref="Available"/> = false and every play call is a no-op —
/// the game never depends on the sound being there.
/// </summary>
public sealed class AudioEngine : IDisposable
{
    public const int SampleRate = SoundBank.SampleRate;

    private const int BufferSamples = 512;   // ~11.6 ms of audio per buffer at 44.1 kHz
    private const int MaxVoices = 24;

    private readonly Dictionary<SfxCue, float[]> _sounds = new();
    private readonly Dictionary<SfxCue, long> _lastPlayed = new();
    private readonly List<Voice> _voices = new();
    private readonly object _sync = new();
    private readonly int[] _mix = new int[BufferSamples];
    private readonly short[] _pcm = new short[BufferSamples];

    private AudioTrack? _track;
    private Thread? _thread;
    private volatile bool _stop;
    private volatile bool _enabled = true;
    private volatile int _volumeMilli = 700;

    /// <summary>False when no audio output could be opened: the game runs, silently.</summary>
    public bool Available { get; private set; }

    /// <summary>False while the player has muted the game; muting never loses the voices that are up.</summary>
    public bool Enabled
    {
        get => _enabled;
        set => _enabled = value;
    }

    /// <summary>Master volume, 0 (silent) to 1 (full). It scales the mix, not the cues themselves.</summary>
    public double Volume
    {
        get => _volumeMilli / 1000.0;
        set => _volumeMilli = (int)Math.Round(Math.Clamp(value, 0.0, 1.0) * 1000);
    }

    public AudioEngine()
    {
        foreach (SfxCue cue in Enum.GetValues<SfxCue>()) _sounds[cue] = SoundBank.Get(cue);
        Available = TryOpen();
    }

    // ------------------------------------------------------------------ playing

    /// <summary>
    /// Plays <paramref name="cue"/>. <paramref name="gain"/> scales this one shot (used for world
    /// cues that fade with distance) and <paramref name="pitch"/> shifts it in semitones, so the same
    /// rock hit can sound slightly different every time. A cue is not restarted more often than its
    /// own minimum gap allows, which keeps a burst of hits from turning into a buzz.
    /// </summary>
    public void Play(SfxCue cue, double gain = 1.0, double pitch = 0.0)
    {
        if (!Available || !_enabled || _volumeMilli == 0 || gain <= 0.001) return;
        if (!_sounds.TryGetValue(cue, out float[]? data)) return;

        long now = Environment.TickCount64;
        lock (_sync)
        {
            if (_lastPlayed.TryGetValue(cue, out long last) && now - last < MinimumGapMs(cue)) return;
            _lastPlayed[cue] = now;
            if (_voices.Count >= MaxVoices) _voices.RemoveAt(0);   // the oldest voice makes way
            _voices.Add(new Voice
            {
                Data = data,
                Rate = Math.Clamp(Math.Pow(2.0, pitch / 12.0), 0.25, 4.0),
                Gain = Math.Clamp(gain, 0.0, 1.5),
            });
        }
    }

    /// <summary>How often the same cue may be retriggered.</summary>
    private static int MinimumGapMs(SfxCue cue) => cue switch
    {
        SfxCue.UiClick => 25,
        SfxCue.PickSwing => 50,
        SfxCue.PickHit => 40,
        SfxCue.PickClang => 150,
        SfxCue.PickDirt => 40,
        SfxCue.PickWood => 40,
        SfxCue.PickOre => 40,
        SfxCue.PickGem => 40,
        SfxCue.PickWhiff => 50,
        SfxCue.RockBreak => 40,
        SfxCue.DirtBreak => 40,
        SfxCue.WoodBreak => 45,
        SfxCue.GemBreak => 50,
        SfxCue.Pickup => 35,
        SfxCue.Land => 120,
        SfxCue.Hurt => 150,
        SfxCue.Rumble => 400,
        SfxCue.Splash => 220,
        SfxCue.Pump => 400,
        SfxCue.BackpackFull => 1500,
        SfxCue.Oil => 400,
        SfxCue.Thunder => 1200,
        _ => 60,
    };

    // ------------------------------------------------------------------ mixing

    /// <summary>Renders one buffer: every voice is read at its own rate and summed.</summary>
    private void Mix()
    {
        Array.Clear(_mix, 0, BufferSamples);
        lock (_sync)
        {
            for (int v = _voices.Count - 1; v >= 0; v--)
            {
                Voice voice = _voices[v];
                float[] data = voice.Data;
                double pos = voice.Pos;
                double rate = voice.Rate;
                double gain = voice.Gain * 32767.0;
                bool finished = false;
                for (int i = 0; i < BufferSamples; i++)
                {
                    int at = (int)pos;
                    if (at + 1 >= data.Length) { finished = true; break; }
                    double frac = pos - at;
                    double sample = data[at] + (data[at + 1] - data[at]) * frac;
                    _mix[i] += (int)(sample * gain);
                    pos += rate;
                }
                voice.Pos = pos;
                if (finished) _voices.RemoveAt(v);
            }
        }
    }

    /// <summary>Turns the mix into 16-bit samples, applying the master volume and muting.</summary>
    private void Render()
    {
        Mix();
        long volume = _enabled ? _volumeMilli : 0L;
        for (int i = 0; i < BufferSamples; i++)
        {
            long sample = _mix[i] * volume / 1000;
            if (sample > 32767) sample = 32767;
            else if (sample < -32768) sample = -32768;
            _pcm[i] = (short)sample;
        }
    }

    /// <summary>Feeds the output until the game closes it; a short write just waits for the sink.</summary>
    private void Pump()
    {
        while (!_stop)
        {
            Render();
            try
            {
                AudioTrack? track = _track;
                if (track == null) break;
                int written = track.Write(_pcm, 0, BufferSamples);
                if (written <= 0) Thread.Sleep(3);
            }
            catch (Exception)
            {
                Available = false;      // the output went away: go quiet, stay playable
                return;
            }
        }
    }

    // ------------------------------------------------------------------ the audio output

    private bool TryOpen()
    {
        try
        {
            using AudioAttributes.Builder attributesBuilder = new AudioAttributes.Builder()!;
            attributesBuilder.SetUsage(AudioUsageKind.Game);
            attributesBuilder.SetContentType(AudioContentType.Sonification);
            AudioAttributes attributes = attributesBuilder.Build()!;

            using AudioFormat.Builder formatBuilder = new AudioFormat.Builder()!;
            formatBuilder.SetEncoding(Encoding.Pcm16bit);
            formatBuilder.SetSampleRate(SampleRate);
            formatBuilder.SetChannelMask(ChannelOut.Mono);
            AudioFormat format = formatBuilder.Build()!;

            int minBytes = AudioTrack.GetMinBufferSize(SampleRate, ChannelOut.Mono, Encoding.Pcm16bit);
            int bufferBytes = Math.Max(minBytes, BufferSamples * sizeof(short) * 4);

            AudioTrack? track = new(attributes, format, bufferBytes, AudioTrackMode.Stream, 0);
            if (track == null || track.State != AudioTrackState.Initialized)
            {
                track?.Release();
                track?.Dispose();
                return false;
            }

            if (track.PlayState != PlayState.Playing) track.Play();
            _track = track;

            _thread = new Thread(Pump) { IsBackground = true, Name = "GoldFever sound" };
            _thread.Start();
            return true;
        }
        catch (Exception)
        {
            Close();
            return false;
        }
    }

    private void Close()
    {
        _stop = true;
        if (_thread != null && _thread.IsAlive && _thread != Thread.CurrentThread)
        {
            try { _thread.Join(500); } catch (Exception) { }
        }
        _thread = null;

        if (_track != null)
        {
            try
            {
                _track.Stop();
                _track.Release();
                _track.Dispose();
            }
            catch (Exception)
            {
                // the output is already gone
            }
            _track = null;
        }
        Available = false;
    }

    public void Dispose() => Close();

    private sealed class Voice
    {
        public required float[] Data;
        public double Pos;
        public double Rate;
        public double Gain;
    }
}
