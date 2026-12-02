using System;

namespace Champ.Sim
{
    /// <summary>Every sound the game makes, each one synthesised by <see cref="SoundSynth"/>.</summary>
    public enum SoundKind
    {
        // The hero.
        Swing,
        Hit,
        HitHeavy,
        HeroHurt,
        Warded,
        HeroDeath,
        Recall,

        // Monsters and lairs.
        MonsterDeath,
        LairRazed,

        // Gathering: the hero's work by resource, and minions' far quieter.
        Chop,
        Pick,
        Chime,
        Squelch,
        Coin,

        // Minions.
        MinionHit,
        Horn,

        // The throne room and the castle's news.
        MenuOpen,
        Upgrade,
        Denied,
        Announce,

        // The Gloam.
        GloamWake,
        GloamGrowl,
        GloamWindUp,
        GloamSlam,
        GloamLunge,
        GloamSnuff,
        GloamDeath,
        Victory,
    }

    /// <summary>
    /// The game's sounds, made from oscillators, noise and filters at start-up rather than loaded
    /// from files -- the sound equivalent of the pixel sprites. Mono samples in -1..1, every one
    /// the same each time (the noise is seeded), each normalised to the same peak so the view
    /// sets loudness alone. No engine types, so it lives in the sim and is tested there.
    /// </summary>
    public static class SoundSynth
    {
        public const int SampleRate = 44100;

        const float Peak = 0.9f;
        const float Tau = 2f * MathF.PI;

        public static float[] Create(SoundKind kind, int rate = SampleRate)
        {
            var s = new Synth(rate, (uint)kind * 2654435761u + 17u);
            float[] data = kind switch
            {
                SoundKind.Swing => Swing(s),
                SoundKind.Hit => Thump(s, 170f, 60f, 0.16f, 0.5f),
                SoundKind.HitHeavy => Thump(s, 120f, 38f, 0.32f, 0.8f),
                SoundKind.HeroHurt => HeroHurt(s),
                SoundKind.Warded => Bell(s, 1800f, new[] { 1f, 1.47f, 2.17f }, 0.35f, 0.12f),
                SoundKind.HeroDeath => Notes(s, new[] { 440f, 349.2f, 293.7f, 220f }, 0.28f, 0.7f, Wave.Triangle, 1600f),
                SoundKind.Recall => Recall(s),
                SoundKind.MonsterDeath => MonsterDeath(s),
                SoundKind.LairRazed => LairRazed(s),
                SoundKind.Chop => Chop(s),
                SoundKind.Pick => Pick(s),
                SoundKind.Chime => Bell(s, 1320f, new[] { 1f, 2.76f, 5.4f }, 0.7f, 0.5f),
                SoundKind.Squelch => Squelch(s),
                SoundKind.Coin => Bell(s, 1500f, new[] { 1f, 2.4f }, 0.09f, 0.04f),
                SoundKind.MinionHit => Thump(s, 280f, 120f, 0.08f, 0.35f),
                SoundKind.Horn => Horn(s),
                SoundKind.MenuOpen => Notes(s, new[] { 600f, 900f }, 0.05f, 0.08f, Wave.Triangle, 3000f),
                SoundKind.Upgrade => Notes(s, new[] { 523.3f, 659.3f, 784f, 1046.5f }, 0.075f, 0.45f, Wave.Triangle, 5000f),
                SoundKind.Denied => Notes(s, new[] { 150f, 150f }, 0.09f, 0.07f, Wave.Square, 900f),
                SoundKind.Announce => Announce(s),
                SoundKind.GloamWake => Roar(s, 72f, 1.7f, 1f),
                SoundKind.GloamGrowl => Roar(s, 95f, 0.8f, 0.6f),
                SoundKind.GloamWindUp => WindUp(s),
                SoundKind.GloamSlam => Thump(s, 75f, 26f, 0.9f, 1f, rumble: true),
                SoundKind.GloamLunge => Lunge(s),
                SoundKind.GloamSnuff => Snuff(s),
                SoundKind.GloamDeath => GloamDeath(s),
                SoundKind.Victory => Victory(s),
                _ => new float[1],
            };
            return Normalise(data);
        }

        /// <summary>
        /// The night, looped: wind in the trees rising and falling and crickets near and far.
        /// The end runs seamlessly into the start.
        /// </summary>
        public static float[] CreateAmbience(int rate = SampleRate)
        {
            const float length = 12f;
            var s = new Synth(rate, 9001u);
            var n = (int)(length * rate);
            var fade = rate / 2;
            var data = new float[n + fade];
            var wind = new Lowpass();
            for (var i = 0; i < data.Length; i++)
            {
                var t = (float)i / rate;
                // Gusts: slow swells that repeat exactly over the loop.
                var gust = 0.55f + 0.25f * MathF.Sin(Tau * t * 2f / length) + 0.2f * MathF.Sin(Tau * t * 5f / length + 1.3f);
                var cutoff = 250f + 350f * gust;
                data[i] = wind.Next(s.Noise(), cutoff, rate) * gust * 0.9f;
            }

            // Crickets: short trills of chirps, a high pure tone pulsed, scattered over the loop.
            for (var c = 0; c < 14; c++)
            {
                var start = s.Range(0f, length - 0.4f);
                var pitch = s.Range(4200f, 5200f);
                var level = s.Range(0.05f, 0.16f);
                var chirps = 2 + (int)s.Range(0f, 3.99f);
                for (var k = 0; k < chirps; k++)
                {
                    var at = (int)((start + k * 0.075f) * rate);
                    var len = (int)(0.035f * rate);
                    for (var i = 0; i < len && at + i < data.Length; i++)
                    {
                        var t = (float)i / rate;
                        var env = MathF.Sin(MathF.PI * i / len);
                        data[at + i] += MathF.Sin(Tau * pitch * t) * env * level;
                    }
                }
            }

            return Normalise(Loop(data, n, fade), 0.6f);
        }

        /// <summary>
        /// The Gloam's fight, looped: a low detuned drone that breathes, under a slow double
        /// heartbeat. The end runs seamlessly into the start.
        /// </summary>
        public static float[] CreateBossDrone(int rate = SampleRate)
        {
            const float length = 8f;
            var s = new Synth(rate, 4242u);
            var n = (int)(length * rate);
            var fade = rate / 2;
            var data = new float[n + fade];
            var filter = new Lowpass();
            float p1 = 0f, p2 = 0f, p3 = 0f;
            for (var i = 0; i < data.Length; i++)
            {
                var t = (float)i / rate;
                p1 += 55f / rate;
                p2 += 55.4f / rate;
                p3 += 82.5f / rate;
                var raw = Saw(p1) + Saw(p2) + 0.6f * Saw(p3);
                // Opening and closing twice over the loop.
                var cutoff = 180f + 260f * (0.5f + 0.5f * MathF.Sin(Tau * t * 2f / length));
                data[i] = filter.Next(raw, cutoff, rate) * 0.35f;

                // Heartbeat: two low thumps every second.
                var beat = t % 1f;
                data[i] += Beat(beat) + Beat(beat - 0.22f) * 0.7f;
            }

            return Normalise(Loop(data, n, fade), 0.7f);

            float Beat(float u) => u < 0f || u > 0.25f ? 0f : MathF.Sin(Tau * (50f * u - 40f * u * u)) * MathF.Exp(-u * 22f) * 0.8f;
        }

        // ---- Recipes ----

        static float[] Swing(Synth s)
        {
            var d = s.Buffer(0.2f);
            var bp = new Bandpass();
            for (var i = 0; i < d.Length; i++)
            {
                var u = (float)i / d.Length;
                var cutoff = 500f + 2200f * MathF.Sin(MathF.PI * u);
                d[i] = bp.Next(s.Noise(), cutoff, 1.2f, s.Rate) * Env(u, 0.25f);
            }

            return d;
        }

        // A blow landing: a sine dropping in pitch, a click of noise on top; heavy ones rumble on.
        static float[] Thump(Synth s, float from, float to, float seconds, float noise, bool rumble = false)
        {
            var d = s.Buffer(seconds);
            var lp = new Lowpass();
            var phase = 0f;
            for (var i = 0; i < d.Length; i++)
            {
                var t = (float)i / s.Rate;
                var u = (float)i / d.Length;
                phase += (to + (from - to) * MathF.Exp(-t * 30f / seconds * 0.3f)) / s.Rate;
                var body = MathF.Sin(Tau * phase) * MathF.Exp(-u * 5f);
                var click = lp.Next(s.Noise(), rumble ? 500f : 2500f, s.Rate) * MathF.Exp(-t * (rumble ? 6f : 60f)) * noise;
                d[i] = body + click;
            }

            return d;
        }

        static float[] HeroHurt(Synth s)
        {
            var d = s.Buffer(0.24f);
            var lp = new Lowpass();
            var phase = 0f;
            for (var i = 0; i < d.Length; i++)
            {
                var u = (float)i / d.Length;
                phase += (230f - 90f * u) / s.Rate;
                d[i] = lp.Next(Saw(phase) * 0.8f + s.Noise() * 0.3f, 1200f, s.Rate) * Env(u, 0.08f);
            }

            return d;
        }

        // Struck metal and glass: a few inharmonic partials ringing down, the higher ones faster.
        static float[] Bell(Synth s, float pitch, float[] ratios, float seconds, float decay)
        {
            var d = s.Buffer(seconds);
            for (var i = 0; i < d.Length; i++)
            {
                var t = (float)i / s.Rate;
                var v = 0f;
                for (var k = 0; k < ratios.Length; k++)
                    v += MathF.Sin(Tau * pitch * ratios[k] * t) * MathF.Exp(-t / (decay / (1f + k * 0.8f))) / (1f + k);
                d[i] = v * MathF.Min(1f, t * 2000f);
            }

            return d;
        }

        enum Wave
        {
            Triangle,
            Square,
        }

        // A little tune: each note struck and left to ring under a lowpass.
        static float[] Notes(Synth s, float[] pitches, float step, float ring, Wave wave, float cutoff)
        {
            var d = s.Buffer(step * (pitches.Length - 1) + ring);
            for (var k = 0; k < pitches.Length; k++)
            {
                var start = (int)(k * step * s.Rate);
                var len = (int)(ring * s.Rate);
                var lp = new Lowpass();
                var phase = 0f;
                for (var i = 0; i < len && start + i < d.Length; i++)
                {
                    var u = (float)i / len;
                    phase += pitches[k] / s.Rate;
                    var raw = wave == Wave.Triangle ? Triangle(phase) : MathF.Sign(MathF.Sin(Tau * phase)) * 0.6f;
                    d[start + i] += lp.Next(raw, cutoff, s.Rate) * Env(u, 0.02f) * 0.6f;
                }
            }

            return d;
        }

        static float[] Recall(Synth s)
        {
            var d = s.Buffer(0.6f);
            var phase = 0f;
            for (var i = 0; i < d.Length; i++)
            {
                var u = (float)i / d.Length;
                phase += (300f + 1100f * u * u) / s.Rate;
                var shimmer = 0.6f + 0.4f * MathF.Sin(Tau * 18f * u);
                d[i] = (MathF.Sin(Tau * phase) * shimmer + s.Noise() * 0.08f) * Env(u, 0.6f);
            }

            return d;
        }

        static float[] MonsterDeath(Synth s)
        {
            var d = s.Buffer(0.5f);
            var lp = new Lowpass();
            var phase = 0f;
            for (var i = 0; i < d.Length; i++)
            {
                var u = (float)i / d.Length;
                phase += (190f - 140f * u) / s.Rate;
                var wobble = 0.7f + 0.3f * MathF.Sin(Tau * 24f * u);
                d[i] = lp.Next(Saw(phase) * wobble + s.Noise() * 0.4f, 900f - 600f * u, s.Rate) * Env(u, 0.05f);
            }

            return d;
        }

        // Stone coming down: a low rumble under a patter of falling pieces.
        static float[] LairRazed(Synth s)
        {
            var d = s.Buffer(1.3f);
            var lp = new Lowpass();
            var grains = new Lowpass();
            var grain = 0f;
            for (var i = 0; i < d.Length; i++)
            {
                var t = (float)i / s.Rate;
                var u = (float)i / d.Length;
                if (s.Range(0f, 1f) < 0.0015f * (1.2f - u))
                    grain = s.Range(0.4f, 1f);
                grain *= 0.9993f;
                var rumble = lp.Next(s.Noise(), 160f, s.Rate) * 2.5f + MathF.Sin(Tau * 48f * t) * 0.3f;
                d[i] = (rumble * Env(u, 0.03f) + grains.Next(s.Noise(), 1800f, s.Rate) * grain) * (1f - u);
            }

            return d;
        }

        static float[] Chop(Synth s)
        {
            var d = s.Buffer(0.16f);
            var bp = new Bandpass();
            var phase = 0f;
            for (var i = 0; i < d.Length; i++)
            {
                var t = (float)i / s.Rate;
                phase += (320f - 120f * t / 0.16f) / s.Rate;
                d[i] = bp.Next(s.Noise(), 1000f, 2f, s.Rate) * MathF.Exp(-t * 45f) * 1.5f +
                       MathF.Sin(Tau * phase) * MathF.Exp(-t * 30f) * 0.7f;
            }

            return d;
        }

        // A pick on rock: a bright ring and a gritty click.
        static float[] Pick(Synth s)
        {
            var d = Bell(s, 2300f, new[] { 1f, 1.52f }, 0.22f, 0.05f);
            for (var i = 0; i < d.Length; i++)
                d[i] += s.Noise() * MathF.Exp(-(float)i / s.Rate * 120f) * 0.6f;
            return d;
        }

        static float[] Squelch(Synth s)
        {
            var d = s.Buffer(0.28f);
            var lp = new Lowpass();
            var phase = 0f;
            for (var i = 0; i < d.Length; i++)
            {
                var u = (float)i / d.Length;
                phase += (110f + 260f * u) / s.Rate;
                var cutoff = 300f + 500f * MathF.Abs(MathF.Sin(Tau * 3f * u));
                d[i] = (lp.Next(s.Noise(), cutoff, s.Rate) * 1.5f + MathF.Sin(Tau * phase) * 0.5f) * Env(u, 0.1f);
            }

            return d;
        }

        // A wave setting out: a short call on a horn, root and fifth, with a little vibrato.
        static float[] Horn(Synth s)
        {
            var d = s.Buffer(1.1f);
            var lp = new Lowpass();
            float a = 0f, b = 0f;
            for (var i = 0; i < d.Length; i++)
            {
                var t = (float)i / s.Rate;
                var u = (float)i / d.Length;
                var vib = 1f + 0.006f * MathF.Sin(Tau * 5.5f * t);
                a += 196f * vib / s.Rate;
                b += 293.7f * vib / s.Rate;
                var env = MathF.Min(1f, t / 0.08f) * (u < 0.75f ? 1f : (1f - u) / 0.25f);
                d[i] = lp.Next(Saw(a) + Saw(b) * 0.6f, 700f + 500f * MathF.Min(1f, t / 0.15f), s.Rate) * env;
            }

            return d;
        }

        static float[] Announce(Synth s)
        {
            var d = s.Buffer(0.9f);
            var first = Bell(s, 660f, new[] { 1f, 2f, 3.01f }, 0.6f, 0.25f);
            var second = Bell(s, 880f, new[] { 1f, 2f, 3.01f }, 0.7f, 0.3f);
            var offset = (int)(0.16f * s.Rate);
            for (var i = 0; i < first.Length; i++)
                d[i] += first[i];
            for (var i = 0; i < second.Length && offset + i < d.Length; i++)
                d[offset + i] += second[i];
            return d;
        }

        // The Gloam's voice: two low saws and breath, swelling and falling, the filter opening as
        // it roars.
        static float[] Roar(Synth s, float pitch, float seconds, float rasp)
        {
            var d = s.Buffer(seconds);
            var lp = new Lowpass();
            float a = 0f, b = 0f;
            for (var i = 0; i < d.Length; i++)
            {
                var t = (float)i / s.Rate;
                var u = (float)i / d.Length;
                var bend = 1f + 0.25f * MathF.Sin(MathF.PI * u) + 0.03f * MathF.Sin(Tau * 7f * t);
                a += pitch * bend / s.Rate;
                b += pitch * 1.49f * bend / s.Rate;
                var raw = Saw(a) + Saw(b) * 0.7f + s.Noise() * rasp;
                d[i] = lp.Next(raw, 250f + 900f * MathF.Sin(MathF.PI * u), s.Rate) * Env(u, 0.3f);
            }

            return d;
        }

        // Gathering itself for a slam: rumble rising in pitch and weight.
        static float[] WindUp(Synth s)
        {
            var d = s.Buffer(1f);
            var lp = new Lowpass();
            var phase = 0f;
            for (var i = 0; i < d.Length; i++)
            {
                var u = (float)i / d.Length;
                phase += (40f + 40f * u) / s.Rate;
                d[i] = (lp.Next(s.Noise(), 80f + 300f * u, s.Rate) * 3f + MathF.Sin(Tau * phase) * 0.5f) * u * u;
            }

            return d;
        }

        static float[] Lunge(Synth s)
        {
            var d = s.Buffer(0.55f);
            var bp = new Bandpass();
            var growl = Roar(s, 110f, 0.55f, 0.4f);
            for (var i = 0; i < d.Length; i++)
            {
                var u = (float)i / d.Length;
                d[i] = bp.Next(s.Noise(), 200f + 900f * u, 0.8f, s.Rate) * Env(u, 0.3f) * 1.4f + growl[i] * 0.5f;
            }

            return d;
        }

        // The dark drawing in: a swell of breath and a falling tone, growing to a sudden stop --
        // as long as the snuff's wind-up, ending as the lights go out.
        static float[] Snuff(Synth s)
        {
            var d = s.Buffer(1.75f);
            var lp = new Lowpass();
            var phase = 0f;
            var end = 1.6f / 1.75f;
            for (var i = 0; i < d.Length; i++)
            {
                var u = (float)i / d.Length;
                if (u < end)
                {
                    var g = u / end;
                    phase += (420f - 300f * g) / s.Rate;
                    d[i] = (lp.Next(s.Noise(), 300f + 1200f * g, s.Rate) * 1.5f + MathF.Sin(Tau * phase) * 0.4f) * g * g * g;
                }
                else
                {
                    // The lights going out: one soft low thud.
                    var t = (u - end) * 1.75f;
                    d[i] = MathF.Sin(Tau * 55f * t) * MathF.Exp(-t * 25f) * 0.9f;
                }
            }

            return d;
        }

        // Its last roar falling away, then the night lifting: a high shimmer.
        static float[] GloamDeath(Synth s)
        {
            var d = s.Buffer(2.8f);
            var lp = new Lowpass();
            float a = 0f;
            for (var i = 0; i < d.Length; i++)
            {
                var t = (float)i / s.Rate;
                var u = (float)i / d.Length;
                a += (90f - 60f * u) / s.Rate;
                var roar = lp.Next(Saw(a) + s.Noise() * 0.8f, 900f - 750f * u, s.Rate) * MathF.Max(0f, 1f - u * 1.6f);
                var shimmer = u < 0.45f ? 0f :
                    (MathF.Sin(Tau * 1318.5f * t) + MathF.Sin(Tau * 1975.5f * t) * 0.6f) * 0.15f * MathF.Sin(MathF.PI * (u - 0.45f) / 0.55f);
                d[i] = roar + shimmer;
            }

            return d;
        }

        // A short fanfare on brass: C, E, G, then a held C over a G and E.
        static float[] Victory(Synth s)
        {
            var notes = new (float Start, float Length, float[] Pitches)[]
            {
                (0f, 0.22f, new[] { 261.6f }),
                (0.22f, 0.22f, new[] { 329.6f }),
                (0.44f, 0.22f, new[] { 392f }),
                (0.7f, 2f, new[] { 523.3f, 392f, 329.6f }),
            };
            var d = s.Buffer(2.9f);
            foreach (var n in notes)
            {
                var start = (int)(n.Start * s.Rate);
                var len = (int)(n.Length * s.Rate);
                foreach (var pitch in n.Pitches)
                {
                    var lp = new Lowpass();
                    var phase = 0f;
                    for (var i = 0; i < len && start + i < d.Length; i++)
                    {
                        var t = (float)i / s.Rate;
                        var u = (float)i / len;
                        phase += pitch * (1f + 0.004f * MathF.Sin(Tau * 5f * t)) / s.Rate;
                        var env = MathF.Min(1f, t / 0.03f) * (u < 0.7f ? 1f : (1f - u) / 0.3f);
                        d[start + i] += lp.Next(Saw(phase), 1400f + 800f * MathF.Min(1f, t / 0.1f), s.Rate) * env * 0.35f;
                    }
                }
            }

            return d;
        }

        // ---- Building blocks ----

        // Quick rise over the first `attack` of the sound, then a smooth fall to nothing.
        static float Env(float u, float attack) =>
            u < attack ? u / attack : MathF.Pow(1f - (u - attack) / (1f - attack), 2f);

        static float Saw(float phase) => 2f * (phase - MathF.Floor(phase)) - 1f;

        static float Triangle(float phase)
        {
            var f = phase - MathF.Floor(phase);
            return f < 0.5f ? 4f * f - 1f : 3f - 4f * f;
        }

        // Folds the overhang past n back over the start, fading across, so the loop has no seam.
        static float[] Loop(float[] data, int n, int fade)
        {
            var loop = new float[n];
            Array.Copy(data, loop, n);
            for (var i = 0; i < fade; i++)
            {
                var w = (float)i / fade;
                loop[i] = loop[i] * w + data[n + i] * (1f - w);
            }

            return loop;
        }

        static float[] Normalise(float[] data, float peak = Peak)
        {
            var max = 0f;
            for (var i = 0; i < data.Length; i++)
                max = MathF.Max(max, MathF.Abs(data[i]));
            if (max < 1e-6f)
                return data;
            var k = peak / max;
            for (var i = 0; i < data.Length; i++)
                data[i] *= k;
            return data;
        }

        sealed class Synth
        {
            public readonly int Rate;
            uint _state;

            public Synth(int rate, uint seed)
            {
                Rate = rate;
                _state = seed == 0 ? 1u : seed;
            }

            public float[] Buffer(float seconds) => new float[Math.Max(1, (int)(seconds * Rate))];

            // White noise in -1..1 from xorshift: the same every time, Unity's Mono or .NET alike.
            public float Noise()
            {
                _state ^= _state << 13;
                _state ^= _state >> 17;
                _state ^= _state << 5;
                return _state / (float)uint.MaxValue * 2f - 1f;
            }

            public float Range(float min, float max) => min + (Noise() * 0.5f + 0.5f) * (max - min);
        }

        // One-pole lowpass: dulls whatever goes through it above the cutoff.
        sealed class Lowpass
        {
            float _y;

            public float Next(float x, float cutoff, int rate)
            {
                var a = 1f - MathF.Exp(-Tau * cutoff / rate);
                _y += a * (x - _y);
                return _y;
            }
        }

        // State-variable bandpass: keeps a band round the cutoff, narrower for a higher q.
        sealed class Bandpass
        {
            float _low;
            float _band;

            public float Next(float x, float cutoff, float q, int rate)
            {
                var f = 2f * MathF.Sin(MathF.PI * MathF.Min(cutoff, rate / 6f) / rate);
                _low += f * _band;
                var high = x - _low - _band / q;
                _band += f * high;
                return _band;
            }
        }
    }
}
