using UnityEngine;

namespace Subject22.Combat
{
    /// <summary>
    /// Combat sounds (TODO AU2). A recorded clip in the SoundBank (key "Combat.Name", Subject 22 > Build Steps) is
    /// used when there is one; otherwise the clip is generated in code: the blade's swing, flesh hits,
    /// the parry clang, the dodge, the bow (draw creak, loose twang, arrow impacts), and the player's own hurt thump,
    /// low-health heartbeat and collapse (F5). Animal voices are in <see cref="AnimalVoices"/>.
    /// Each clip is made once, on first use. Low sounds get harmonics so they carry on laptop speakers.
    /// </summary>
    public static class CombatSounds
    {
        static AudioClip _swing, _hit, _heavyHit, _clang, _dodge, _growl, _bite, _roar;
        static AudioClip _bowDraw, _bowLoose, _arrowThunk, _arrowFlesh, _hurt, _heartbeat, _collapse;

        const float TwoPi = 2f * Mathf.PI;

        /// <summary>A whoosh: noise whose brightness rises and falls with the blade's speed.</summary>
        public static AudioClip Swing => Subject22.Audio.SoundBank.Pick("Combat.Swing") ?? (_swing ??= MakeFiltered("Swing", 0.26f,
            t => Mathf.Lerp(0.93f, 0.55f, Mathf.Sin(Mathf.Clamp01(t / 0.26f) * Mathf.PI)),
            (t, n) => n * Env(t, 0.26f, 0.07f) * 0.6f));

        /// <summary>A blade into flesh: a body thump with a wet crunch on top.</summary>
        public static AudioClip Hit => Subject22.Audio.SoundBank.Pick("Combat.Hit") ?? (_hit ??= Make("Hit", 0.28f, (t, n) =>
            (Sine(t, 95f - 40f * t) * 0.8f + Sine(t, 190f - 80f * t) * 0.3f) * Env(t, 0.28f, 0.004f)
            + n * Env(t, 0.12f, 0.002f) * 0.7f, 0.35f));

        /// <summary>A heavy blow: deeper and longer than <see cref="Hit"/>.</summary>
        public static AudioClip HeavyHit => Subject22.Audio.SoundBank.Pick("Combat.HeavyHit") ?? Subject22.Audio.SoundBank.Pick("Combat.Hit") ?? (_heavyHit ??= Make("HeavyHit", 0.45f, (t, n) =>
            (Sine(t, 70f - 30f * t) * 0.9f + Sine(t, 140f - 60f * t) * 0.4f + Sine(t, 210f) * 0.15f) * Env(t, 0.45f, 0.004f)
            + n * Env(t, 0.18f, 0.002f) * 0.8f, 0.5f));

        /// <summary>Steel on tooth and claw: a bright clang with an inharmonic ring.</summary>
        public static AudioClip Clang => Subject22.Audio.SoundBank.Pick("Combat.Clang") ?? (_clang ??= Make("Clang", 0.75f, (t, n) =>
            (Sine(t, 1240f) * Mathf.Exp(-t * 6f) + 0.7f * Sine(t, 1873f) * Mathf.Exp(-t * 8f)
             + 0.5f * Sine(t, 2711f) * Mathf.Exp(-t * 11f) + 0.35f * Sine(t, 3990f) * Mathf.Exp(-t * 16f)
             + n * Env(t, 0.05f, 0.001f)) * Mathf.Clamp01(t / 0.002f) * 0.45f, 0f));

        public static AudioClip Dodge => Subject22.Audio.SoundBank.Pick("Combat.Dodge") ?? (_dodge ??= MakeFiltered("Dodge", 0.32f,
            t => Mathf.Lerp(0.95f, 0.75f, Mathf.Clamp01(t / 0.32f)), (t, n) => n * Env(t, 0.32f, 0.05f) * 0.45f));

        public static AudioClip Growl => Subject22.Audio.SoundBank.Pick("Combat.Growl") ?? (_growl ??= Make("Growl", 1.1f, (t, n) =>
            (Sine(t, 70f + 18f * Mathf.Sin(t * 23f)) * 0.7f + n * 0.5f) * (0.6f + 0.4f * Mathf.Sin(t * 41f)) * Env(t, 1.1f, 0.15f), 0.6f));
        public static AudioClip Bite => Subject22.Audio.SoundBank.Pick("Combat.Bite") ?? (_bite ??= Make("Bite", 0.2f, (t, n) => (n * 0.8f + Sine(t, 180f) * 0.4f) * Env(t, 0.2f, 0.003f), 0.3f));
        public static AudioClip Roar => Subject22.Audio.SoundBank.Pick("Combat.Roar") ?? (_roar ??= Make("Roar", 1.8f, (t, n) =>
            (Sine(t, 55f + 25f * Mathf.Sin(t * 9f)) * 0.6f + n * 0.7f) * Env(t, 1.8f, 0.25f), 0.7f));

        // ------------------------------------------------------------------ the bow (F4)

        /// <summary>Wood and string creaking as the bow is drawn.</summary>
        public static AudioClip BowDraw => Subject22.Audio.SoundBank.Pick("Combat.BowDraw") ?? (_bowDraw ??= Make("BowDraw", 0.6f, (t, n) =>
        {
            float creak = Saw(t, 38f + 14f * t) * (0.5f + 0.5f * Mathf.Sin(t * 70f));
            return (creak * 0.25f + n * 0.35f) * Mathf.Clamp01(t / 0.08f) * Mathf.Clamp01((0.6f - t) / 0.15f);
        }, 0.8f));

        /// <summary>The string's twang and the arrow leaving.</summary>
        public static AudioClip BowLoose => Subject22.Audio.SoundBank.Pick("Combat.BowLoose") ?? (_bowLoose ??= Make("BowLoose", 0.5f, (t, n) =>
            (Sine(t, 112f) * 0.7f + Sine(t, 224f) * 0.45f + Sine(t, 336f) * 0.25f + Sine(t, 560f) * 0.1f)
            * Mathf.Exp(-t * 9f) * Mathf.Clamp01(t / 0.002f)
            + n * Env(t, 0.18f, 0.01f) * 0.35f, 0.6f));

        /// <summary>An arrow into wood, earth or stone.</summary>
        public static AudioClip ArrowThunk => Subject22.Audio.SoundBank.Pick("Combat.ArrowThunk") ?? (_arrowThunk ??= Make("ArrowThunk", 0.22f, (t, n) =>
            (Sine(t, 160f - 120f * t) * 0.8f + Sine(t, 420f) * 0.2f * Mathf.Exp(-t * 30f)) * Env(t, 0.22f, 0.002f)
            + n * Env(t, 0.05f, 0.001f) * 0.6f, 0.2f));

        /// <summary>An arrow into an animal.</summary>
        public static AudioClip ArrowFlesh => Subject22.Audio.SoundBank.Pick("Combat.ArrowFlesh") ?? (_arrowFlesh ??= Make("ArrowFlesh", 0.2f, (t, n) =>
            Sine(t, 110f - 50f * t) * 0.6f * Env(t, 0.2f, 0.003f) + n * Env(t, 0.1f, 0.002f) * 0.8f, 0.55f));

        // ------------------------------------------------------------------ the player (F5)

        /// <summary>The player taking a hit: a dull thump and a short breath.</summary>
        public static AudioClip Hurt => Subject22.Audio.SoundBank.Pick("Combat.Hurt") ?? (_hurt ??= Make("Hurt", 0.4f, (t, n) =>
            (Sine(t, 85f - 30f * t) * 0.8f + Sine(t, 170f - 60f * t) * 0.35f) * Env(t, 0.3f, 0.003f)
            + n * Mathf.Clamp01((t - 0.06f) / 0.05f) * Env(t, 0.4f, 0.01f) * 0.25f, 0.85f));

        /// <summary>Lub-dub: one beat, played on a loop while health is low.</summary>
        public static AudioClip Heartbeat => Subject22.Audio.SoundBank.Pick("Combat.Heartbeat") ?? (_heartbeat ??= Make("Heartbeat", 0.85f, (t, n) =>
            Beat(t, 0f) + Beat(t, 0.22f) * 0.7f, 0f));

        /// <summary>Collapsing: a low boom and a fading ring in the ears.</summary>
        public static AudioClip Collapse => Subject22.Audio.SoundBank.Pick("Combat.Collapse") ?? (_collapse ??= Make("Collapse", 2.6f, (t, n) =>
            (Sine(t, 48f) * 0.7f + Sine(t, 96f) * 0.3f + n * 0.4f) * Env(t, 1.1f, 0.01f)
            + Sine(t, 2900f) * 0.09f * Mathf.Clamp01(t / 0.3f) * Mathf.Clamp01(1f - t / 2.6f), 0.7f));

        static AudioClip _uiHover, _uiClick;

        /// <summary>Menu: a soft, short tick when the mouse moves onto another button.</summary>
        public static AudioClip UiHover => Subject22.Audio.SoundBank.Pick("UI.Hover") ?? (_uiHover ??= Make("UiHover", 0.06f, (t, n) =>
            (Sine(t, 2300f) * 0.5f + Sine(t, 3450f) * 0.2f + n * 0.15f) * Mathf.Exp(-t * 70f) * Mathf.Clamp01(t / 0.0015f) * 0.5f, 0f));

        /// <summary>Menu: a slightly fuller click when a button is pressed.</summary>
        public static AudioClip UiClick => Subject22.Audio.SoundBank.Pick("UI.Click") ?? (_uiClick ??= Make("UiClick", 0.12f, (t, n) =>
            (Sine(t, 1400f) * 0.55f + Sine(t, 700f) * 0.35f + n * 0.2f) * Mathf.Exp(-t * 38f) * Mathf.Clamp01(t / 0.002f) * 0.6f, 0f));

        // ------------------------------------------------------------------ building blocks

        static float Sine(float t, float hz) => Mathf.Sin(t * TwoPi * hz);
        static float Saw(float t, float hz) { float p = t * hz; return 2f * (p - Mathf.Floor(p)) - 1f; }

        static float Beat(float t, float at)
        {
            float u = t - at;
            if (u < 0f || u > 0.16f) return 0f;
            return (Sine(u, 52f) * 0.9f + Sine(u, 104f) * 0.4f) * Mathf.Clamp01(u / 0.004f) * Mathf.Pow(1f - u / 0.16f, 2f);
        }

        /// <summary>Attack then decay over the clip's length.</summary>
        static float Env(float t, float length, float attack) =>
            Mathf.Clamp01(t / attack) * Mathf.Pow(Mathf.Clamp01(1f - t / length), 2f);

        /// <summary>Builds a mono clip; noise is low-passed by <paramref name="smooth"/> (0 = white).</summary>
        static AudioClip Make(string name, float seconds, System.Func<float, float, float> wave, float smooth) =>
            MakeFiltered(name, seconds, _ => smooth, wave);

        /// <summary>Like <see cref="Make"/>, with the noise filter changing over time (a whoosh).</summary>
        static AudioClip MakeFiltered(string name, float seconds, System.Func<float, float> smoothAt, System.Func<float, float, float> wave)
        {
            const int rate = 44100;
            int n = Mathf.CeilToInt(seconds * rate);
            var data = new float[n];
            var rng = new System.Random(name.GetHashCode());
            float noise = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float smooth = smoothAt(t);
                float white = (float)rng.NextDouble() * 2f - 1f;
                noise = noise * smooth + white * (1f - smooth);
                data[i] = Mathf.Clamp(wave(t, noise / Mathf.Max(0.25f, 1f - smooth)), -1f, 1f);
            }
            var clip = AudioClip.Create("Combat_" + name, n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetForPlayMode()
        {
            _swing = _hit = _heavyHit = _clang = _dodge = _growl = _bite = _roar = null;
            _bowDraw = _bowLoose = _arrowThunk = _arrowFlesh = _hurt = _heartbeat = _collapse = null;
            _uiHover = _uiClick = null;
        }
    }
}
