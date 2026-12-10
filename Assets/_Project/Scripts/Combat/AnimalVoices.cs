using System;
using System.Collections.Generic;
using UnityEngine;

namespace Subject22.Combat
{
    public enum AnimalKind { Dog, Wolf, Bear, Crocodile, Eagle }

    /// <summary>What an animal is saying.</summary>
    public enum AnimalCall
    {
        Alert,   // it has seen you: dog barks, wolf howls, bear roars, crocodile hisses
        Snarl,   // an attack's wind-up (the sound cue to parry or dodge)
        Chase,   // now and then while running at you
        Hurt,    // hit
        Death,
        Idle     // now and then near home, so you hear it before you see it
    }

    /// <summary>
    /// Placeholder animal voices generated in code, until the audio pass (TODO AU2) brings recorded ones.
    /// A buzzing sawtooth voice (its harmonics carry the sound even on small speakers, unlike a pure low tone),
    /// breath noise, a filter for brightness and a fast tremble for the gravel of a growl. Each clip is made once.
    /// </summary>
    public static class AnimalVoices
    {
        static readonly Dictionary<(AnimalKind, AnimalCall), AudioClip> Cache = new Dictionary<(AnimalKind, AnimalCall), AudioClip>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetForPlayMode() => Cache.Clear();

        public static AnimalKind KindOf(string name)
        {
            name = (name ?? "").ToLowerInvariant();
            if (name.Contains("bear")) return AnimalKind.Bear;
            if (name.Contains("wolf")) return AnimalKind.Wolf;
            if (name.Contains("croc")) return AnimalKind.Crocodile;
            if (name.Contains("eagle")) return AnimalKind.Eagle;
            return AnimalKind.Dog;
        }

        static AudioClip _silent;
        static AudioClip Silent => _silent ??= AudioClip.Create("Silent", 64, 1, 22050, false);

        public static AudioClip Get(AnimalKind kind, AnimalCall call)
        {
            // A recorded sound wins over the generated one (Audio/SoundBank, keys like "Wolf.Alert").
            var real = Subject22.Audio.SoundBank.Pick(kind + "." + call);
            if (real != null) return real;
            // Play-test: the generated yelps and screeches sounded wrong in fights. Use the animal's own recorded
            // growl or call instead, or stay quiet.
            foreach (var alt in new[] { AnimalCall.Snarl, AnimalCall.Alert, AnimalCall.Chase })
            {
                if (call != AnimalCall.Hurt && call != AnimalCall.Death) break;
                var other = Subject22.Audio.SoundBank.Pick(kind + "." + alt);
                if (other != null) return other;
            }
            if (kind != AnimalKind.Crocodile) return Silent;
            if (Cache.TryGetValue((kind, call), out var clip) && clip != null) return clip;
            clip = Build(kind, call);
            Cache[(kind, call)] = clip;
            return clip;
        }

        /// <summary>A voice's settings over the clip: pitch and loudness by time (seconds).</summary>
        struct Voice
        {
            public float seconds;
            public Func<float, float> pitch;   // Hz
            public Func<float, float> amp;     // 0-1
            public float breath;               // 0 = all voice, 1 = all noise
            public float bright;               // filter cut-off, Hz
            public float rattleHz, rattle;     // growl tremble rate and depth (0-1)
            public float jitter;               // pitch wobble (fraction)
        }

        static AudioClip Build(AnimalKind kind, AnimalCall call)
        {
            string name = $"{kind}_{call}";
            switch (kind)
            {
                case AnimalKind.Dog:
                    switch (call)
                    {
                        case AnimalCall.Alert: return Barks(name, 3, 0.26f);
                        case AnimalCall.Chase: return Barks(name, 2, 0.22f);
                        case AnimalCall.Snarl: return Make(name, Growl(0.7f, 150f, 30f, 0.75f, 2200f));
                        case AnimalCall.Hurt: return Make(name, Yelp(0.32f, 950f, 560f));
                        case AnimalCall.Death: return Make(name, Yelp(1.0f, 760f, 300f));
                        default: return Make(name, Growl(0.9f, 115f, 24f, 0.6f, 1500f, 0.5f));
                    }
                case AnimalKind.Wolf:
                    switch (call)
                    {
                        case AnimalCall.Alert: return Make(name, Howl(2.2f, 360f, 590f, 470f));
                        case AnimalCall.Idle: return Make(name, Howl(2.6f, 330f, 540f, 400f, 0.6f));
                        case AnimalCall.Chase: return Make(name, Growl(0.5f, 135f, 28f, 0.7f, 2000f));
                        case AnimalCall.Snarl: return Make(name, Growl(0.8f, 125f, 28f, 0.8f, 2000f));
                        case AnimalCall.Hurt: return Make(name, Yelp(0.35f, 820f, 480f));
                        default: return Make(name, Howl(1.6f, 480f, 420f, 220f, 0.8f));
                    }
                case AnimalKind.Bear:
                    switch (call)
                    {
                        case AnimalCall.Alert: return Make(name, Roar(2.0f, 105f, 160f, 85f));
                        case AnimalCall.Snarl: return Make(name, Roar(0.9f, 120f, 150f, 110f));
                        case AnimalCall.Chase: return Make(name, Huff(name));
                        case AnimalCall.Hurt: return Make(name, Roar(0.6f, 150f, 175f, 120f));
                        case AnimalCall.Death: return Make(name, Roar(2.4f, 120f, 100f, 55f));
                        default: return Make(name, Growl(1.1f, 85f, 14f, 0.5f, 1100f, 0.55f));
                    }
                case AnimalKind.Eagle:   // a raptor's scream: high, falling, raspy
                    switch (call)
                    {
                        case AnimalCall.Alert: return Make(name, Screech(1.1f, 2600f, 1700f));
                        case AnimalCall.Snarl: return Make(name, Screech(0.7f, 3000f, 2100f));
                        case AnimalCall.Chase: return Make(name, Screech(0.45f, 2400f, 2000f, 0.6f));
                        case AnimalCall.Hurt: return Make(name, Screech(0.35f, 3200f, 2400f));
                        case AnimalCall.Death: return Make(name, Screech(1.3f, 2200f, 900f));
                        default: return Make(name, Screech(0.9f, 2300f, 1800f, 0.55f));
                    }
                default:   // crocodile: hisses and a low rumble
                    switch (call)
                    {
                        case AnimalCall.Hurt:
                        case AnimalCall.Snarl: return Make(name, Hiss(0.9f));
                        case AnimalCall.Alert:
                        case AnimalCall.Idle: return Make(name, Growl(1.3f, 70f, 11f, 0.6f, 900f, 0.45f));
                        default: return Make(name, Hiss(1.4f));
                    }
            }
        }

        // ------------------------------------------------------------------ the voices

        static Voice Growl(float s, float hz, float rattleHz, float rattle, float bright, float breath = 0.35f) => new Voice
        {
            seconds = s, breath = breath, bright = bright, rattleHz = rattleHz, rattle = rattle, jitter = 0.06f,
            pitch = t => hz * (1f + 0.12f * Mathf.Sin(t / s * Mathf.PI)),
            amp = t => Env(t, s, 0.08f, 0.25f)
        };

        static Voice Yelp(float s, float from, float to) => new Voice
        {
            seconds = s, breath = 0.12f, bright = 4500f, rattleHz = 0f, rattle = 0f, jitter = 0.02f,
            pitch = t => Mathf.Lerp(from, to, Mathf.Sqrt(Mathf.Clamp01(t / s))),
            amp = t => Env(t, s, 0.015f, 0.5f)
        };

        static Voice Howl(float s, float start, float peak, float end, float loud = 1f) => new Voice
        {
            seconds = s, breath = 0.08f, bright = 1500f, rattleHz = 5.5f, rattle = 0.12f, jitter = 0.01f,
            pitch = t =>
            {
                float k = Mathf.Clamp01(t / s);
                float f = k < 0.3f ? Mathf.Lerp(start, peak, Mathf.SmoothStep(0f, 1f, k / 0.3f))
                                   : Mathf.Lerp(peak, end, Mathf.SmoothStep(0f, 1f, (k - 0.3f) / 0.7f));
                return f * (1f + 0.012f * Mathf.Sin(t * 2f * Mathf.PI * 5.5f));   // vibrato
            },
            amp = t => Env(t, s, 0.25f, 0.4f) * loud
        };

        static Voice Roar(float s, float start, float peak, float end) => new Voice
        {
            seconds = s, breath = 0.5f, bright = 2600f, rattleHz = 17f, rattle = 0.55f, jitter = 0.08f,
            pitch = t =>
            {
                float k = Mathf.Clamp01(t / s);
                return k < 0.35f ? Mathf.Lerp(start, peak, k / 0.35f) : Mathf.Lerp(peak, end, (k - 0.35f) / 0.65f);
            },
            amp = t => Env(t, s, 0.12f, 0.35f)
        };

        static Voice Screech(float s, float from, float to, float loud = 1f) => new Voice
        {
            seconds = s, breath = 0.3f, bright = 7500f, rattleHz = 70f, rattle = 0.35f, jitter = 0.03f,
            pitch = t =>
            {
                float k = Mathf.Clamp01(t / s);
                return Mathf.Lerp(from, to, k * k) * (1f + 0.03f * Mathf.Sin(t * 2f * Mathf.PI * 13f));
            },
            amp = t => Env(t, s, 0.03f, 0.55f) * loud
        };

        static Voice Hiss(float s) => new Voice
        {
            seconds = s, breath = 1f, bright = 7000f, rattleHz = 0f, rattle = 0f, jitter = 0f,
            pitch = t => 100f,
            amp = t => Env(t, s, 0.1f, 0.45f) * 0.8f
        };

        /// <summary>Two short breathy grunts.</summary>
        static Voice Huff(string name) => new Voice
        {
            seconds = 0.9f, breath = 0.75f, bright = 1400f, rattleHz = 12f, rattle = 0.3f, jitter = 0.05f,
            pitch = t => 95f,
            amp = t => Env(t, 0.32f, 0.03f, 0.6f) + Env(t - 0.45f, 0.4f, 0.03f, 0.6f)
        };

        /// <summary><paramref name="count"/> barks, each a quick falling "rruf".</summary>
        static AudioClip Barks(string name, int count, float gap)
        {
            const float bark = 0.17f;
            float s = count * gap + 0.05f;
            return Make(name, new Voice
            {
                seconds = s, breath = 0.3f, bright = 3200f, rattleHz = 45f, rattle = 0.25f, jitter = 0.05f,
                pitch = t =>
                {
                    float local = Mathf.Repeat(t, gap);
                    int i = Mathf.Min(count - 1, Mathf.FloorToInt(t / gap));
                    return Mathf.Lerp(560f, 330f, Mathf.Clamp01(local / bark)) * (1f - 0.04f * i);
                },
                amp = t =>
                {
                    float local = Mathf.Repeat(t, gap);
                    return t < count * gap ? Env(local, bark, 0.008f, 0.6f) : 0f;
                }
            });
        }

        /// <summary>Rises over <paramref name="attack"/> s, holds, and fades over the last <paramref name="release"/> share.</summary>
        static float Env(float t, float length, float attack, float release)
        {
            if (t <= 0f || t >= length) return 0f;
            float up = Mathf.Clamp01(t / attack);
            float down = Mathf.Clamp01((length - t) / (length * release));
            return up * Mathf.SmoothStep(0f, 1f, down);
        }

        // ------------------------------------------------------------------ the synth

        static AudioClip Make(string name, Voice v)
        {
            const int rate = 44100;
            int n = Mathf.CeilToInt(v.seconds * rate);
            var data = new float[n];
            var rng = new System.Random(name.GetHashCode());
            float phase = 0f, wob = 0f, lp1 = 0f, lp2 = 0f, hp = 0f, peak = 0.0001f;
            float a1 = 1f - Mathf.Exp(-2f * Mathf.PI * v.bright / rate);
            float a2 = 1f - Mathf.Exp(-2f * Mathf.PI * v.bright * 0.35f / rate);
            float aw = 1f - Mathf.Exp(-2f * Mathf.PI * 9f / rate);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float white = (float)rng.NextDouble() * 2f - 1f;
                wob += aw * (white - wob);   // slow random wobble for the pitch
                float hz = Mathf.Max(20f, v.pitch(t) * (1f + v.jitter * wob * 4f));
                phase += hz / rate;
                phase -= Mathf.Floor(phase);
                float saw = 2f * phase - 1f;
                float pulse = phase < 0.3f ? 1f : -0.43f;   // a nasal edge on top of the saw
                float tone = saw * 0.6f + pulse * 0.4f;
                float x = Mathf.Lerp(tone, white, v.breath);
                // Two low-passes: the body, and a softer layer; their mix shapes the vowel.
                lp1 += a1 * (x - lp1);
                lp2 += a2 * (x - lp2);
                float y = lp1 * 0.75f + lp2 * 0.6f;
                // Drop the DC and deep rumble that small speakers can't play anyway.
                hp += 0.004f * (y - hp);
                y -= hp;
                if (v.rattle > 0f) y *= 1f - v.rattle * 0.5f * (1f + Mathf.Sin(t * 2f * Mathf.PI * v.rattleHz + wob * 3f));
                y *= v.amp(t);
                data[i] = y;
                peak = Mathf.Max(peak, Mathf.Abs(y));
            }
            float gain = 0.9f / peak;
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(data[i] * gain, -1f, 1f);
            var clip = AudioClip.Create("Animal_" + name, n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
