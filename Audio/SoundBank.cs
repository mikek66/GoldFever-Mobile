namespace GoldFever.Audio;

/// <summary>
/// The game's sound effects, synthesized in code. Every cue is a mono waveform at
/// <see cref="SampleRate"/> samples per second, rendered the first time it is asked for and cached
/// from then on — the game loads no audio files, and a cue can be tuned by editing its recipe here.
/// Each recipe uses only oscillators, filtered noise and an envelope, so the whole bank costs a few
/// milliseconds at start-up and sounds exactly the same on every launch.
/// </summary>
public static class SoundBank
{
    public const int SampleRate = 44100;

    private static readonly Dictionary<SfxCue, float[]> Cache = new();

    /// <summary>The waveform of <paramref name="cue"/> in the range -1..1 (rendered on first use).</summary>
    public static float[] Get(SfxCue cue)
    {
        lock (Cache)
        {
            if (Cache.TryGetValue(cue, out float[]? cached)) return cached;
            float[] data = Render(cue);
            Cache[cue] = data;
            return data;
        }
    }

    /// <summary>Renders a cue from scratch (edge trim and safety scaling included).</summary>
    public static float[] Render(SfxCue cue)
    {
        float[] data = cue switch
        {
            SfxCue.UiClick => UiClick(),
            SfxCue.PickSwing => PickSwing(),
            SfxCue.PickHit => PickHit(),
            SfxCue.PickClang => PickClang(),
            SfxCue.RockBreak => RockBreak(),
            SfxCue.Pickup => Pickup(),
            SfxCue.Coin => Coin(),
            SfxCue.Purchase => Purchase(),
            SfxCue.Jump => Jump(),
            SfxCue.Land => Land(),
            SfxCue.Splash => Splash(),
            SfxCue.Fuse => Fuse(),
            SfxCue.Explosion => Explosion(),
            SfxCue.Rumble => Rumble(),
            SfxCue.BoulderLand => BoulderLand(),
            SfxCue.Hurt => Hurt(),
            SfxCue.Death => Death(),
            SfxCue.PlaceWood => PlaceWood(),
            SfxCue.PlaceMetal => PlaceMetal(),
            SfxCue.ElevatorDing => ElevatorDing(),
            SfxCue.Eat => Eat(),
            SfxCue.BackpackFull => BackpackFull(),
            SfxCue.Pump => Pump(),
            SfxCue.Discovery => Discovery(),
            SfxCue.Sleep => Sleep(),
            SfxCue.PickDirt => PickDirt(),
            SfxCue.PickWood => PickWood(),
            SfxCue.PickOre => PickOre(),
            SfxCue.PickGem => PickGem(),
            SfxCue.PickWhiff => PickWhiff(),
            SfxCue.DirtBreak => DirtBreak(),
            SfxCue.WoodBreak => WoodBreak(),
            SfxCue.GemBreak => GemBreak(),
            SfxCue.Oil => Oil(),
            SfxCue.Thunder => Thunder(),
            SfxCue.CaveCreak => CaveCreak(),
            SfxCue.CaveIn => CaveIn(),
            _ => UiClick(),
        };
        Finish(data);
        return data;
    }

    // ------------------------------------------------------------------ building blocks

    /// <summary>An empty mono buffer for <paramref name="seconds"/> of sound.</summary>
    private static float[] Buffer(double seconds) => new float[Math.Max(1, (int)(seconds * SampleRate))];

    /// <summary>Deterministic noise: cue <paramref name="cue"/> always gets the same generator.</summary>
    private static Random Noise(SfxCue cue) => new(17 + (int)cue * 7919);

    private static double WhiteNoise(Random rng) => rng.NextDouble() * 2 - 1;

    /// <summary>One-pole low pass; the caller keeps the state so a loop can chain samples.</summary>
    private static double LowPass(double input, ref double state, double cutoffHz)
    {
        double a = 1 - Math.Exp(-2 * Math.PI * Math.Clamp(cutoffHz, 20, SampleRate * 0.45) / SampleRate);
        state += a * (input - state);
        return state;
    }

    /// <summary>One-pole high pass (what the low pass keeps, subtracted from the input).</summary>
    private static double HighPass(double input, ref double state, double cutoffHz)
    {
        double a = 1 - Math.Exp(-2 * Math.PI * Math.Clamp(cutoffHz, 20, SampleRate * 0.45) / SampleRate);
        state += a * (input - state);
        return input - state;
    }

    /// <summary>Takes the click off both ends and keeps a hot cue inside the ±1 range.</summary>
    private static void Finish(float[] data)
    {
        int fade = Math.Min(64, data.Length / 4);
        for (int i = 0; i < fade; i++)
        {
            float k = (float)i / fade;
            data[i] *= k;
            data[data.Length - 1 - i] *= k;
        }

        float peak = 0;
        foreach (float sample in data)
            if (Math.Abs(sample) > peak) peak = Math.Abs(sample);
        if (peak <= 0.92f) return;
        float scale = 0.92f / peak;
        for (int i = 0; i < data.Length; i++) data[i] *= scale;
    }

    // ------------------------------------------------------------------ the cues

    /// <summary>A short, bright tick for the themed buttons.</summary>
    private static float[] UiClick()
    {
        float[] b = Buffer(0.06);
        Random rng = Noise(SfxCue.UiClick);
        double hp = 0;
        for (int i = 0; i < b.Length; i++)
        {
            double t = (double)i / SampleRate;
            double env = Math.Exp(-t * 90);
            double body = Math.Sin(2 * Math.PI * 1650 * t) * 0.45;
            double tick = HighPass(WhiteNoise(rng), ref hp, 2600) * 0.35;
            b[i] = (float)((body + tick) * env);
        }
        return b;
    }

    /// <summary>The blade cutting air: filtered noise that opens up and dies away.</summary>
    private static float[] PickSwing()
    {
        float[] b = Buffer(0.17);
        Random rng = Noise(SfxCue.PickSwing);
        double lp = 0;
        for (int i = 0; i < b.Length; i++)
        {
            double t = (double)i / SampleRate;
            double u = (double)i / b.Length;
            double env = Math.Pow(Math.Sin(Math.PI * u), 1.6);
            double air = LowPass(WhiteNoise(rng), ref lp, 1500 + 2400 * u) * 1.6;
            double body = Math.Sin(2 * Math.PI * (190 + 120 * u) * t) * 0.22;
            b[i] = (float)((air + body) * env);
        }
        return b;
    }

    /// <summary>A pickaxe biting into rock: a low thump with a scratch of grit on top.</summary>
    private static float[] PickHit()
    {
        float[] b = Buffer(0.11);
        Random rng = Noise(SfxCue.PickHit);
        double hp = 0, lp = 0;
        for (int i = 0; i < b.Length; i++)
        {
            double t = (double)i / SampleRate;
            double u = (double)i / b.Length;
            double env = Math.Exp(-t * 46);
            double thump = Math.Sin(2 * Math.PI * (165 - 70 * u) * t) * 0.85;
            double grit = HighPass(WhiteNoise(rng), ref hp, 900) * Math.Exp(-t * 240) * 0.7;
            b[i] = (float)LowPass((thump + grit) * env, ref lp, 2600);
        }
        return b;
    }

    /// <summary>The "you cannot cut this" ring of the pickaxe on a hard boulder.</summary>
    private static float[] PickClang()
    {
        float[] b = Buffer(0.32);
        Random rng = Noise(SfxCue.PickClang);
        double[] freq = { 1180, 1780, 2630, 3520 };
        double[] decay = { 9.5, 13.0, 18.0, 26.0 };
        double hp = 0;
        for (int i = 0; i < b.Length; i++)
        {
            double t = (double)i / SampleRate;
            double s = 0;
            for (int p = 0; p < freq.Length; p++)
                s += Math.Sin(2 * Math.PI * freq[p] * t) * Math.Exp(-t * decay[p]) * (0.34 / (p + 1));
            s += HighPass(WhiteNoise(rng), ref hp, 3000) * Math.Exp(-t * 260) * 0.7;
            b[i] = (float)s;
        }
        return b;
    }

    /// <summary>A pickaxe in soft ground: a dull thump with a muffled crumble of soil around it.</summary>
    private static float[] PickDirt()
    {
        float[] b = Buffer(0.13);
        Random rng = Noise(SfxCue.PickDirt);
        double lp = 0, lp2 = 0;
        for (int i = 0; i < b.Length; i++)
        {
            double t = (double)i / SampleRate;
            double u = (double)i / b.Length;
            double env = Math.Exp(-t * 38);
            double thump = Math.Sin(2 * Math.PI * (118 - 44 * u) * t) * 0.85;
            double crumble = LowPass(LowPass(WhiteNoise(rng), ref lp, 720), ref lp2, 480) * 2.2;
            b[i] = (float)((thump + crumble) * env);
        }
        return b;
    }

    /// <summary>A pickaxe in timber: a hollow knock, the grain ringing a little behind it.</summary>
    private static float[] PickWood()
    {
        float[] b = Buffer(0.18);
        Random rng = Noise(SfxCue.PickWood);
        double hp = 0;
        for (int i = 0; i < b.Length; i++)
        {
            double t = (double)i / SampleRate;
            double knock = Math.Sin(2 * Math.PI * 196 * t) * Math.Exp(-t * 34) * 0.8
                         + Math.Sin(2 * Math.PI * 318 * t) * Math.Exp(-t * 46) * 0.4
                         + Math.Sin(2 * Math.PI * 497 * t) * Math.Exp(-t * 62) * 0.18;
            double grain = HighPass(WhiteNoise(rng), ref hp, 1600) * Math.Exp(-t * 150) * 0.5;
            b[i] = (float)(knock + grain);
        }
        return b;
    }

    /// <summary>A pickaxe on an ore vein: the chip of rock, with metal left ringing in the seam.</summary>
    private static float[] PickOre()
    {
        float[] b = Buffer(0.28);
        Random rng = Noise(SfxCue.PickOre);
        double hp = 0, lp = 0;
        double[] freq = { 1320, 1980, 2970 };
        double[] decay = { 12.0, 17.0, 24.0 };
        for (int i = 0; i < b.Length; i++)
        {
            double t = (double)i / SampleRate;
            double u = (double)i / b.Length;
            double chip = Math.Sin(2 * Math.PI * (240 - 90 * u) * t) * Math.Exp(-t * 60) * 0.55;
            double ring = 0;
            for (int p = 0; p < freq.Length; p++)
                ring += Math.Sin(2 * Math.PI * freq[p] * t) * Math.Exp(-t * decay[p]) * (0.3 / (p + 1));
            double grit = HighPass(WhiteNoise(rng), ref hp, 1400) * Math.Exp(-t * 170) * 0.6;
            b[i] = (float)LowPass(chip + ring + grit, ref lp, 6500);
        }
        return b;
    }

    /// <summary>A pickaxe on a gem: a bright, glassy chime sitting on top of the rock.</summary>
    private static float[] PickGem()
    {
        float[] b = Buffer(0.34);
        Random rng = Noise(SfxCue.PickGem);
        double hp = 0;
        double[] freq = { 2340, 3120, 4680 };
        double[] decay = { 8.0, 12.0, 18.0 };
        for (int i = 0; i < b.Length; i++)
        {
            double t = (double)i / SampleRate;
            double s = 0;
            for (int p = 0; p < freq.Length; p++)
                s += Math.Sin(2 * Math.PI * freq[p] * t) * Math.Exp(-t * decay[p]) * (0.26 / (p + 1));
            s += HighPass(WhiteNoise(rng), ref hp, 4000) * Math.Exp(-t * 120) * 0.4;
            b[i] = (float)(s * 1.5);   // a chime carries: keep it as loud as the chip of stone
        }
        return b;
    }

    /// <summary>The pickaxe through empty air: a short swish with nothing behind it.</summary>
    private static float[] PickWhiff()
    {
        float[] b = Buffer(0.16);
        Random rng = Noise(SfxCue.PickWhiff);
        double hp = 0, lp = 0;
        for (int i = 0; i < b.Length; i++)
        {
            double t = (double)i / SampleRate;
            double u = (double)i / b.Length;
            double env = Math.Sin(Math.PI * Math.Min(1.0, u * 1.15)) * Math.Exp(-t * 6);
            double air = LowPass(HighPass(WhiteNoise(rng), ref hp, 1200), ref lp, 3800 - 2600 * u);
            b[i] = (float)(air * env * 1.6);
        }
        return b;
    }

    /// <summary>A cell breaking up: gravel, chattering as it falls.</summary>
    private static float[] RockBreak()
    {
        float[] b = Buffer(0.34);
        Random rng = Noise(SfxCue.RockBreak);
        double lp = 0;
        for (int i = 0; i < b.Length; i++)
        {
            double t = (double)i / SampleRate;
            double u = (double)i / b.Length;
            double env = Math.Exp(-t * 11) * (0.55 + 0.45 * Math.Sin(2 * Math.PI * 33 * t));
            double gravel = LowPass(WhiteNoise(rng), ref lp, 2600 - 2100 * u);
            b[i] = (float)(gravel * env * 1.8);
        }
        return b;
    }

    /// <summary>Loose ground giving way: a muffled collapse with a soft thud under it.</summary>
    private static float[] DirtBreak()
    {
        float[] b = Buffer(0.3);
        Random rng = Noise(SfxCue.DirtBreak);
        double lp = 0, lp2 = 0;
        for (int i = 0; i < b.Length; i++)
        {
            double t = (double)i / SampleRate;
            double u = (double)i / b.Length;
            double env = Math.Exp(-t * 10) * (0.6 + 0.4 * Math.Sin(2 * Math.PI * 22 * t));
            double thud = Math.Sin(2 * Math.PI * (96 - 40 * u) * t) * Math.Exp(-t * 22) * 0.7;
            double soil = LowPass(LowPass(WhiteNoise(rng), ref lp, 900 - 500 * u), ref lp2, 600);
            b[i] = (float)((soil * 2.6 + thud) * env);
        }
        return b;
    }

    /// <summary>Timber splintering: one crack, then a few dry snaps as it lets go.</summary>
    private static float[] WoodBreak()
    {
        float[] b = Buffer(0.34);
        Random rng = Noise(SfxCue.WoodBreak);
        double hp = 0, snap = 0;
        for (int i = 0; i < b.Length; i++)
        {
            double t = (double)i / SampleRate;
            if (rng.NextDouble() < 0.0018) snap = 1;
            snap *= 0.986;
            double crack = Math.Sin(2 * Math.PI * (150 - 60 * Math.Min(1.0, t * 4)) * t) * Math.Exp(-t * 40) * 0.6;
            double splinter = HighPass(WhiteNoise(rng), ref hp, 1800) * (Math.Exp(-t * 90) + snap * 0.9) * 0.8;
            b[i] = (float)(crack + splinter);
        }
        return b;
    }

    /// <summary>A gem breaking out of its seam: a scatter of shards, each ringing where it fell.</summary>
    private static float[] GemBreak()
    {
        float[] b = Buffer(0.46);
        Random rng = Noise(SfxCue.GemBreak);
        double hp = 0;
        double[] at = { 0.0, 0.035, 0.08, 0.135, 0.21, 0.3 };
        double[] freq = { 3140, 2480, 3720, 2860, 4180, 2640 };
        for (int i = 0; i < b.Length; i++)
        {
            double t = (double)i / SampleRate;
            double s = 0;
            for (int n = 0; n < at.Length; n++)
            {
                double dt = t - at[n];
                if (dt < 0) continue;
                s += Math.Sin(2 * Math.PI * freq[n] * dt) * Math.Exp(-dt * 22) * 0.22
                   + Math.Sin(4 * Math.PI * freq[n] * dt) * Math.Exp(-dt * 34) * 0.06;
            }
            s += HighPass(WhiteNoise(rng), ref hp, 3200) * Math.Exp(-t * 70) * 0.35;
            b[i] = (float)(s * 1.7);   // the shards should land as hard as the rock they came out of
        }
        return b;
    }

    /// <summary>Loot going into the pack: a short scoop upwards.</summary>
    private static float[] Pickup()
    {
        float[] b = Buffer(0.18);
        double phase = 0;
        for (int i = 0; i < b.Length; i++)
        {
            double t = (double)i / SampleRate;
            double u = (double)i / b.Length;
            phase += 2 * Math.PI * (760 + 520 * Math.Min(1, u * 3)) / SampleRate;
            double env = Math.Min(1, t / 0.004) * Math.Exp(-t * 20);
            b[i] = (float)((Math.Sin(phase) * 0.6 + Math.Sin(phase * 2) * 0.16) * env);
        }
        return b;
    }

    /// <summary>Cash: the two-note "ka-ching" of the trading post.</summary>
    private static float[] Coin()
    {
        float[] b = Buffer(0.42);
        double phase = 0;
        for (int i = 0; i < b.Length; i++)
        {
            double t = (double)i / SampleRate;
            double f = t < 0.085 ? 1046.5 : 1568.0;
            phase += 2 * Math.PI * f / SampleRate;
            double env = Math.Min(1, t / 0.003) * (t < 0.085 ? 1.0 : Math.Exp(-(t - 0.085) * 8));
            double ring = Math.Sin(phase) * 0.5 + Math.Sin(phase * 2.01) * 0.2 + Math.Sin(phase * 3.02) * 0.1;
            b[i] = (float)(ring * env);
        }
        return b;
    }

    /// <summary>Bought something: a rising two-note blip.</summary>
    private static float[] Purchase()
    {
        float[] b = Buffer(0.3);
        double phase = 0;
        for (int i = 0; i < b.Length; i++)
        {
            double t = (double)i / SampleRate;
            double f = t < 0.1 ? 523.25 : 783.99;
            phase += 2 * Math.PI * f / SampleRate;
            double env = Math.Min(1, t / 0.004) * Math.Exp(-t * 9);
            b[i] = (float)((Math.Sin(phase) * 0.45 + Math.Sin(phase * 2) * 0.12) * env);
        }
        return b;
    }

    /// <summary>Jumping: a quick sweep up with a breath of air.</summary>
    private static float[] Jump()
    {
        float[] b = Buffer(0.13);
        Random rng = Noise(SfxCue.Jump);
        double phase = 0, hp = 0;
        for (int i = 0; i < b.Length; i++)
        {
            double t = (double)i / SampleRate;
            double u = (double)i / b.Length;
            phase += 2 * Math.PI * (300 + 420 * u) / SampleRate;
            double env = Math.Exp(-t * 24);
            double air = HighPass(WhiteNoise(rng), ref hp, 1400) * 0.18;
            b[i] = (float)((Math.Sin(phase) * 0.4 + air) * env);
        }
        return b;
    }

    /// <summary>Landing: a thud with a puff of dust.</summary>
    private static float[] Land()
    {
        float[] b = Buffer(0.2);
        Random rng = Noise(SfxCue.Land);
        double lp = 0;
        for (int i = 0; i < b.Length; i++)
        {
            double t = (double)i / SampleRate;
            double u = (double)i / b.Length;
            double env = Math.Exp(-t * 26);
            double thud = Math.Sin(2 * Math.PI * (120 - 60 * u) * t) * 0.8;
            double dirt = LowPass(WhiteNoise(rng), ref lp, 700) * Math.Exp(-t * 60) * 1.4;
            b[i] = (float)((thud + dirt) * env);
        }
        return b;
    }

    /// <summary>Breaking the surface of a pool.</summary>
    private static float[] Splash()
    {
        float[] b = Buffer(0.42);
        Random rng = Noise(SfxCue.Splash);
        double hp = 0, lp = 0;
        for (int i = 0; i < b.Length; i++)
        {
            double t = (double)i / SampleRate;
            double env = Math.Min(1, t / 0.02) * Math.Exp(-t * 7);
            double spray = HighPass(WhiteNoise(rng), ref hp, 900);
            double body = LowPass(spray, ref lp, 2400) * 0.5;
            b[i] = (float)((spray * 0.8 + body) * env);
        }
        return b;
    }

    /// <summary>A fuse catching: a hiss with grains of powder popping in it.</summary>
    private static float[] Fuse()
    {
        float[] b = Buffer(0.45);
        Random rng = Noise(SfxCue.Fuse);
        double hp = 0, burst = 0;
        for (int i = 0; i < b.Length; i++)
        {
            double t = (double)i / SampleRate;
            double env = Math.Min(1, t / 0.02) * Math.Exp(-t * 3.4);
            if (rng.NextDouble() < 0.0025) burst = 1;
            burst *= 0.995;
            double hiss = HighPass(WhiteNoise(rng), ref hp, 2200) * (0.25 + burst * 1.5);
            b[i] = (float)(hiss * env);
        }
        return b;
    }

    /// <summary>TNT: a sub-bass punch under a falling wall of noise.</summary>
    private static float[] Explosion()
    {
        float[] b = Buffer(1.1);
        Random rng = Noise(SfxCue.Explosion);
        double lp = 0, lp2 = 0;
        for (int i = 0; i < b.Length; i++)
        {
            double t = (double)i / SampleRate;
            double u = (double)i / b.Length;
            double attack = Math.Min(1, t / 0.006);
            double boom = Math.Sin(2 * Math.PI * (95 - 60 * u) * t) * 0.9;
            double roar = LowPass(LowPass(WhiteNoise(rng), ref lp, 1400 - 1100 * u), ref lp2, 900 - 700 * u);
            b[i] = (float)((boom + roar * 3.2) * attack * Math.Exp(-t * 2.6));
        }
        return b;
    }

    /// <summary>A boulder shifting: low, growling noise.</summary>
    private static float[] Rumble()
    {
        float[] b = Buffer(0.6);
        Random rng = Noise(SfxCue.Rumble);
        double lp = 0, lp2 = 0;
        for (int i = 0; i < b.Length; i++)
        {
            double t = (double)i / SampleRate;
            double env = Math.Min(1, t / 0.08) * Math.Exp(-t * 3.2) * (0.7 + 0.3 * Math.Sin(2 * Math.PI * 9 * t));
            double growl = LowPass(LowPass(WhiteNoise(rng), ref lp, 190), ref lp2, 120);
            b[i] = (float)(growl * env * 7.0);
        }
        return b;
    }

    /// <summary>A boulder hitting the floor: heavy, with grit settling after it.</summary>
    private static float[] BoulderLand()
    {
        float[] b = Buffer(0.5);
        Random rng = Noise(SfxCue.BoulderLand);
        double lp = 0;
        for (int i = 0; i < b.Length; i++)
        {
            double t = (double)i / SampleRate;
            double u = (double)i / b.Length;
            double thud = Math.Sin(2 * Math.PI * (76 - 34 * u) * t) * Math.Exp(-t * 8) * 0.9;
            double dust = LowPass(WhiteNoise(rng), ref lp, 420) * Math.Exp(-t * 9) * 2.6;
            b[i] = (float)(thud + dust);
        }
        return b;
    }

    /// <summary>Taking damage: a short, rough groan of a tone with grit in it.</summary>
    private static float[] Hurt()
    {
        float[] b = Buffer(0.32);
        Random rng = Noise(SfxCue.Hurt);
        double phase = 0, lp = 0;
        for (int i = 0; i < b.Length; i++)
        {
            double t = (double)i / SampleRate;
            double u = (double)i / b.Length;
            double f = 240 - 110 * u + 14 * Math.Sin(2 * Math.PI * 22 * t);
            phase += f / SampleRate;
            double saw = 2 * (phase % 1) - 1;
            double rough = LowPass(saw * 0.6 + WhiteNoise(rng) * 0.3, ref lp, 1400);
            double env = Math.Min(1, t / 0.006) * Math.Exp(-t * 9);
            b[i] = (float)(rough * env * 0.9);
        }
        return b;
    }

    /// <summary>Out of health: a long tone falling away under a dark rumble.</summary>
    private static float[] Death()
    {
        float[] b = Buffer(1.2);
        Random rng = Noise(SfxCue.Death);
        double phase = 0, lp = 0;
        for (int i = 0; i < b.Length; i++)
        {
            double t = (double)i / SampleRate;
            double u = (double)i / b.Length;
            phase += (250 * Math.Exp(-u * 2.2) + 48) / SampleRate;
            double tone = Math.Sin(2 * Math.PI * phase) * 0.5 + Math.Sin(4 * Math.PI * phase) * 0.12;
            double air = LowPass(WhiteNoise(rng), ref lp, 300) * 1.6;
            double env = Math.Min(1, t / 0.01) * Math.Exp(-t * 2.2);
            b[i] = (float)((tone + air) * env);
        }
        return b;
    }

    /// <summary>A wooden knock: ladder, ceiling support or bridge plank going down.</summary>
    private static float[] PlaceWood()
    {
        float[] b = Buffer(0.16);
        Random rng = Noise(SfxCue.PlaceWood);
        double hp = 0;
        for (int i = 0; i < b.Length; i++)
        {
            double t = (double)i / SampleRate;
            double knock = Math.Sin(2 * Math.PI * 265 * t) * Math.Exp(-t * 42) * 0.8
                         + Math.Sin(2 * Math.PI * 420 * t) * Math.Exp(-t * 60) * 0.35;
            double tap = HighPass(WhiteNoise(rng), ref hp, 1800) * Math.Exp(-t * 200) * 0.6;
            b[i] = (float)(knock + tap);
        }
        return b;
    }

    /// <summary>A metal clank: a pump or an elevator shaft being set in place.</summary>
    private static float[] PlaceMetal()
    {
        float[] b = Buffer(0.34);
        Random rng = Noise(SfxCue.PlaceMetal);
        double hp = 0;
        double[] freq = { 640, 960, 1420 };
        for (int i = 0; i < b.Length; i++)
        {
            double t = (double)i / SampleRate;
            double s = 0;
            for (int p = 0; p < freq.Length; p++)
                s += Math.Sin(2 * Math.PI * freq[p] * t) * Math.Exp(-t * (11 + p * 5)) * (0.4 / (p + 1));
            s += HighPass(WhiteNoise(rng), ref hp, 2500) * Math.Exp(-t * 180) * 0.5;
            b[i] = (float)s;
        }
        return b;
    }

    /// <summary>The lift car's bell.</summary>
    private static float[] ElevatorDing()
    {
        float[] b = Buffer(0.9);
        for (int i = 0; i < b.Length; i++)
        {
            double t = (double)i / SampleRate;
            double env = Math.Min(1, t / 0.005) * Math.Exp(-t * 4.2);
            double s = Math.Sin(2 * Math.PI * 880 * t) * 0.4
                     + Math.Sin(2 * Math.PI * 1760 * t) * 0.14
                     + Math.Sin(2 * Math.PI * 2640 * t) * 0.07;
            b[i] = (float)(s * env);
        }
        return b;
    }

    /// <summary>Eating a roll: two bites, each a low chomp.</summary>
    private static float[] Eat()
    {
        float[] b = Buffer(0.34);
        Random rng = Noise(SfxCue.Eat);
        double lp = 0;
        double[] bites = { 0.0, 0.15 };
        for (int i = 0; i < b.Length; i++)
        {
            double t = (double)i / SampleRate;
            double env = 0;
            double chomp = 0;
            foreach (double at in bites)
            {
                double dt = t - at;
                if (dt < 0 || dt > 0.1) continue;
                env = Math.Exp(-dt * 34);
                chomp += Math.Sin(2 * Math.PI * (150 - 500 * dt) * dt) * 0.55;
            }
            double chew = LowPass(WhiteNoise(rng), ref lp, 1100) * 1.8;
            b[i] = (float)((chomp + chew) * env);
        }
        return b;
    }

    /// <summary>No room left: a dull, slightly annoyed buzz.</summary>
    private static float[] BackpackFull()
    {
        float[] b = Buffer(0.26);
        double phase = 0, lp = 0;
        for (int i = 0; i < b.Length; i++)
        {
            double t = (double)i / SampleRate;
            phase += 150 / (double)SampleRate;
            double square = (phase % 1) < 0.5 ? 0.4 : -0.4;
            double wobble = 1 + 0.3 * Math.Sin(2 * Math.PI * 12 * t);
            double env = Math.Min(1, t / 0.012) * Math.Exp(-t * 8);
            b[i] = (float)(LowPass(square * wobble, ref lp, 900) * env);
        }
        return b;
    }

    /// <summary>The hand pump working: water being slurped away.</summary>
    private static float[] Pump()
    {
        float[] b = Buffer(0.55);
        Random rng = Noise(SfxCue.Pump);
        double lp = 0, lp2 = 0;
        for (int i = 0; i < b.Length; i++)
        {
            double t = (double)i / SampleRate;
            double gurgle = 0.6 + 0.4 * Math.Sin(2 * Math.PI * (7 + 3 * Math.Sin(t * 9)) * t);
            double env = Math.Min(1, t / 0.05) * Math.Exp(-t * 2.6);
            double water = LowPass(LowPass(WhiteNoise(rng), ref lp, 900), ref lp2, 600);
            b[i] = (float)(water * gurgle * env * 2.4);
        }
        return b;
    }

    /// <summary>Pouring a bottle of lamp oil into the lantern: three glugs, then the wick taking it.</summary>
    private static float[] Oil()
    {
        float[] b = Buffer(0.4);
        Random rng = Noise(SfxCue.Oil);
        double lp = 0;
        double[] glugs = { 0.0, 0.11, 0.22 };
        for (int i = 0; i < b.Length; i++)
        {
            double t = (double)i / SampleRate;
            double glug = 0;
            foreach (double at in glugs)
            {
                double dt = t - at;
                if (dt < 0 || dt > 0.1) continue;
                double bubble = Math.Sin(Math.PI * dt / 0.1);          // one bubble, swelling then popping
                glug += Math.Sin(2 * Math.PI * (220 + 700 * dt) * dt) * 0.6 * bubble;
            }
            double pour = LowPass(WhiteNoise(rng), ref lp, 750) * 0.9;
            double env = Math.Min(1, t / 0.02) * Math.Exp(-t * 6);
            b[i] = (float)((glug + pour) * env);
        }
        return b;
    }

    /// <summary>A find worth telling the trading post about: three rising notes.</summary>
    private static float[] Discovery()
    {
        float[] b = Buffer(0.85);
        double[] notes = { 523.25, 659.25, 783.99 };
        for (int i = 0; i < b.Length; i++)
        {
            double t = (double)i / SampleRate;
            double s = 0;
            for (int n = 0; n < notes.Length; n++)
            {
                double dt = t - n * 0.11;
                if (dt < 0) continue;
                double env = Math.Min(1, dt / 0.005) * Math.Exp(-dt * 4.5);
                s += (Math.Sin(2 * Math.PI * notes[n] * dt) * 0.34
                    + Math.Sin(4 * Math.PI * notes[n] * dt) * 0.1
                    + Math.Sin(6 * Math.PI * notes[n] * dt) * 0.04) * env;
            }
            b[i] = (float)s;
        }
        return b;
    }

    /// <summary>The day ending: two soft, low chimes.</summary>
    private static float[] Sleep()
    {
        float[] b = Buffer(1.3);
        double[] notes = { 392.0, 293.66 };
        for (int i = 0; i < b.Length; i++)
        {
            double t = (double)i / SampleRate;
            double s = 0;
            for (int n = 0; n < notes.Length; n++)
            {
                double dt = t - n * 0.28;
                if (dt < 0) continue;
                double env = Math.Min(1, dt / 0.02) * Math.Exp(-dt * 2.4);
                s += (Math.Sin(2 * Math.PI * notes[n] * dt) * 0.3
                    + Math.Sin(4 * Math.PI * notes[n] * dt) * 0.08) * env;
            }
            b[i] = (float)s;
        }
        return b;
    }

    /// <summary>
    /// A lightning bolt: one sharp crack overhead, then the low roll of it rolling away across the
    /// valley. The crack dies in a few hundredths of a second; the roll is filtered noise under a
    /// slow swell, so it reads as distance rather than as a bang beside the miner's ear.
    /// </summary>
    private static float[] Thunder()
    {
        float[] b = Buffer(2.2);
        Random rng = Noise(SfxCue.Thunder);
        double lp = 0, lp2 = 0, hp = 0;
        for (int i = 0; i < b.Length; i++)
        {
            double t = (double)i / SampleRate;
            double u = (double)i / b.Length;
            double attack = Math.Min(1, t / 0.012);
            double crack = HighPass(WhiteNoise(rng), ref hp, 1200) * Math.Exp(-t * 26) * 0.9;
            double body = LowPass(LowPass(WhiteNoise(rng), ref lp, 230 - 160 * u), ref lp2, 115);
            double swell = 0.72 + 0.28 * Math.Sin(2 * Math.PI * (4.5 - 3.0 * u) * t);
            double roll = body * Math.Exp(-t * 1.6) * swell * 3.6;
            b[i] = (float)((crack + roll) * attack);
        }
        return b;
    }

    /// <summary>
    /// Roof rock shifting overhead: a low groan that slides down as the ceiling settles, dragged out by
    /// a slow judder and a rasp of grit. It reads as weight rather than as an impact — the impact is
    /// <see cref="CaveIn"/>.
    /// </summary>
    private static float[] CaveCreak()
    {
        float[] b = Buffer(0.9);
        Random rng = Noise(SfxCue.CaveCreak);
        double lp = 0, lp2 = 0, phase = 0;
        for (int i = 0; i < b.Length; i++)
        {
            double t = (double)i / SampleRate;
            double u = (double)i / b.Length;
            double swell = Math.Min(1, t / 0.05) * Math.Exp(-t * 2.2);
            // the groan sags in pitch as the rock gives
            phase += 2 * Math.PI * (76 - 28 * u) / SampleRate;
            double groan = Math.Sin(phase) * 0.5 + Math.Sin(phase * 1.5 + 0.7) * 0.22;
            double grit = LowPass(LowPass(WhiteNoise(rng), ref lp, 340 - 200 * u), ref lp2, 170) * 3.4;
            double judder = 0.62 + 0.38 * Math.Sin(2 * Math.PI * 9.5 * t);   // stone dragging on stone
            b[i] = (float)((groan + grit) * swell * judder);
        }
        return b;
    }

    /// <summary>
    /// A roof coming down: one heavy crunch as the slab lets go, the low body of the fall under it, and
    /// gravel pattering out of the dust after it.
    /// </summary>
    private static float[] CaveIn()
    {
        float[] b = Buffer(1.05);
        Random rng = Noise(SfxCue.CaveIn);
        double lp = 0, lp2 = 0, hp = 0, chips = 0;
        for (int i = 0; i < b.Length; i++)
        {
            double t = (double)i / SampleRate;
            double u = (double)i / b.Length;
            double attack = Math.Min(1, t / 0.008);
            double thud = Math.Sin(2 * Math.PI * (88 - 54 * u) * t) * Math.Exp(-t * 9) * 0.85;
            double body = LowPass(LowPass(WhiteNoise(rng), ref lp, 1500 - 1000 * u), ref lp2, 240) * Math.Exp(-t * 4.0) * 3.2;
            // chips: the high scatter of small stones coming down after the slab, thinning out
            if (rng.NextDouble() < 0.02) chips = 1;
            chips *= 0.985;
            double gravel = HighPass(WhiteNoise(rng), ref hp, 1500) * chips * Math.Exp(-t * 2.4) * 0.6;
            b[i] = (float)((thud + body + gravel) * attack);
        }
        return b;
    }
}
