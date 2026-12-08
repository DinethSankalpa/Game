using UnityEngine;

namespace Subject22.Combat
{
    /// <summary>
    /// Placeholder combat sounds generated in code (swing, flesh hit, parry clang, dodge, growl, bite), until the
    /// audio pass (TODO AU2) brings real ones. Each clip is made once, on first use.
    /// </summary>
    public static class CombatSounds
    {
        static AudioClip _swing, _hit, _clang, _dodge, _growl, _bite, _roar;

        public static AudioClip Swing => Subject22.Audio.SoundBank.Pick("Combat.Swing") ?? (_swing ??= Make("Swing", 0.22f, (t, n) => n * Env(t, 0.22f, 0.04f) * 0.5f, 0.75f));
        public static AudioClip Hit => Subject22.Audio.SoundBank.Pick("Combat.Hit") ?? (_hit ??= Make("Hit", 0.25f, (t, n) => (Mathf.Sin(t * 2f * Mathf.PI * 95f) * 0.8f + n * 0.6f) * Env(t, 0.25f, 0.005f), 0.35f));
        public static AudioClip Clang => Subject22.Audio.SoundBank.Pick("Combat.Clang") ?? (_clang ??= Make("Clang", 0.6f, (t, n) =>
            (Mathf.Sin(t * 2f * Mathf.PI * 1240f) + 0.7f * Mathf.Sin(t * 2f * Mathf.PI * 1873f) + 0.5f * Mathf.Sin(t * 2f * Mathf.PI * 2711f) + n * 0.4f)
            * Env(t, 0.6f, 0.002f) * 0.45f, 0f));
        public static AudioClip Dodge => Subject22.Audio.SoundBank.Pick("Combat.Dodge") ?? (_dodge ??= Make("Dodge", 0.3f, (t, n) => n * Env(t, 0.3f, 0.06f) * 0.35f, 0.9f));
        public static AudioClip Growl => Subject22.Audio.SoundBank.Pick("Combat.Growl") ?? (_growl ??= Make("Growl", 1.1f, (t, n) =>
            (Mathf.Sin(t * 2f * Mathf.PI * (70f + 18f * Mathf.Sin(t * 23f))) * 0.7f + n * 0.5f) * (0.6f + 0.4f * Mathf.Sin(t * 41f)) * Env(t, 1.1f, 0.15f), 0.6f));
        public static AudioClip Bite => Subject22.Audio.SoundBank.Pick("Combat.Bite") ?? (_bite ??= Make("Bite", 0.2f, (t, n) => (n * 0.8f + Mathf.Sin(t * 2f * Mathf.PI * 180f) * 0.4f) * Env(t, 0.2f, 0.003f), 0.3f));
        public static AudioClip Roar => Subject22.Audio.SoundBank.Pick("Combat.Roar") ?? (_roar ??= Make("Roar", 1.8f, (t, n) =>
            (Mathf.Sin(t * 2f * Mathf.PI * (55f + 25f * Mathf.Sin(t * 9f))) * 0.6f + n * 0.7f) * Env(t, 1.8f, 0.25f), 0.7f));

        /// <summary>Attack then decay over the clip's length.</summary>
        static float Env(float t, float length, float attack) =>
            Mathf.Clamp01(t / attack) * Mathf.Pow(Mathf.Clamp01(1f - t / length), 2f);

        /// <summary>Builds a mono clip; noise is low-passed by <paramref name="smooth"/> (0 = white).</summary>
        static AudioClip Make(string name, float seconds, System.Func<float, float, float> wave, float smooth)
        {
            const int rate = 44100;
            int n = Mathf.CeilToInt(seconds * rate);
            var data = new float[n];
            var rng = new System.Random(name.GetHashCode());
            float noise = 0f;
            for (int i = 0; i < n; i++)
            {
                float white = (float)rng.NextDouble() * 2f - 1f;
                noise = noise * smooth + white * (1f - smooth);
                data[i] = Mathf.Clamp(wave(i / (float)rate, noise / Mathf.Max(0.25f, 1f - smooth)), -1f, 1f);
            }
            var clip = AudioClip.Create("Combat_" + name, n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetForPlayMode() { _swing = _hit = _clang = _dodge = _growl = _bite = _roar = null; }
    }
}
