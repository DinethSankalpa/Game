using Subject22.Player;
using UnityEngine;

namespace Subject22.Audio
{
    /// <summary>
    /// The player's own sounds from the sound bank: a splash when falling into deep water (swimming starts),
    /// fast breathing when stamina runs out, and now and then a short creak of old boards when walking on the
    /// wooden floors of the abandoned houses (not in bunkers, not outside, never when standing still).
    /// Lives on the Player (step 8).
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class PlayerSounds : MonoBehaviour
    {
        AudioSource _src, _creak, _splash;
        float _splashStop = -1f, _nextSplash;

        /// <summary>
        /// Only the first splash of the clip, faded out (the recording is ~6 s of several splashes one after another:
        /// play-test, "splash sounds at the campsite"), and at most one every few seconds while bobbing at a shore.
        /// </summary>
        const float SplashLength = 1.3f, SplashGap = 4f;
        CharacterController _cc;
        float _walked, _creakStop, _creakLen, _creakVol;
        PlayerTraversal _trav;
        PlayerStamina _stamina;
        bool _wasSwimming, _wasExhausted;
        float _nextBreath, _nextCreak;

        void Awake()
        {
            _src = GetComponent<AudioSource>();
            _src.playOnAwake = false;
            _src.spatialBlend = 0f;
            _trav = GetComponent<PlayerTraversal>();
            _stamina = GetComponent<PlayerStamina>();
            _cc = GetComponent<CharacterController>();
            // Its own source: the creak is a short slice of the clip, faded in and out, cut off when the player stops.
            var go = new GameObject("Sfx_FloorCreak");
            go.transform.SetParent(transform, false);
            _creak = go.AddComponent<AudioSource>();
            Subject22.Settings.SoundMixer.Scripted(_creak);
            _creak.playOnAwake = false;
            _creak.spatialBlend = 0f;
            _creak.loop = false;
            var sg = new GameObject("Sfx_Splash");
            sg.transform.SetParent(transform, false);
            _splash = sg.AddComponent<AudioSource>();
            Subject22.Settings.SoundMixer.Scripted(_splash);
            _splash.playOnAwake = false;
            _splash.spatialBlend = 0f;
            _splash.loop = false;
        }

        void Update()
        {
            bool swimming = _trav != null && _trav.Current == PlayerTraversal.State.Swimming;
            if (swimming && !_wasSwimming) Splash();
            _wasSwimming = swimming;
            if (_splashStop > 0f)
            {
                float left = _splashStop - Time.time;
                _splash.volume = 0.8f * Mathf.Clamp01(left / 0.4f) * Subject22.Settings.GameSettings.Effects;
                if (left <= 0f) { _splash.Stop(); _splashStop = -1f; }
            }

            // Heavy breathing whenever stamina is low (below a quarter), not only when it runs out.
            bool low = _stamina != null && (_stamina.IsExhausted || _stamina.Normalized < 0.25f);
            if (low && Time.time > _nextBreath)
            {
                Play("Player.Breathing", 0.5f);
                _nextBreath = Time.time + 4.5f;
            }
            _wasExhausted = low;

            Creak();
        }

        // ------------------------------------------------------------------ floor creaks

        void Creak()
        {
            bool moving = _cc != null && _cc.isGrounded && _cc.velocity.sqrMagnitude > 1f;
            bool onBoards = moving && OnWoodenFloor();
            if (_creak.isPlaying)
            {
                // Fade in and out over the slice; stop at once (with a quick fade) when the player stops or steps off.
                float left = _creakStop - Time.time, into = _creakLen - left;
                float env = Mathf.Clamp01(into / 0.06f) * Mathf.Clamp01(left / 0.12f);
                if (!onBoards) _creakStop = Mathf.Min(_creakStop, Time.time + 0.08f);
                _creak.volume = _creakVol * env * Subject22.Settings.GameSettings.Effects;
                if (left <= 0f) _creak.Stop();
            }
            if (!onBoards) { _walked = 0f; return; }

            // About once a stride, a chance of a creak: random, not on every step.
            _walked += _cc.velocity.magnitude * Time.deltaTime;
            if (_walked < 1.5f) return;
            _walked = 0f;
            if (_creak.isPlaying || Time.time < _nextCreak || Random.value > 0.3f) return;
            var clip = SoundBank.Pick("World.FloorCreak");
            if (clip == null || clip.length < 0.3f) return;
            _creakLen = Random.Range(0.35f, Mathf.Min(0.75f, clip.length));
            _creak.clip = clip;
            _creak.time = Random.Range(0f, Mathf.Max(0f, clip.length - _creakLen));
            _creak.pitch = Random.Range(0.9f, 1.08f);
            _creakVol = Random.Range(0.22f, 0.38f);
            _creak.volume = 0f;
            _creakStop = Time.time + _creakLen;
            _creak.Play();
            _nextCreak = Time.time + Random.Range(2f, 5f);
        }

        /// <summary>Standing on the floor or stairs of an abandoned wooden-floored house (the Flooded Grounds brick
        /// houses and cabins). Bunkers, industrial ruins, the church and the ground outside never creak.</summary>
        bool OnWoodenFloor()
        {
            if (!Physics.Raycast(transform.position + Vector3.up * 0.3f, Vector3.down, out var floor, 0.8f, ~0, QueryTriggerInteraction.Ignore)) return false;
            if (floor.collider is TerrainCollider || floor.normal.y < 0.6f) return false;
            var t = floor.collider.transform;
            for (int i = 0; t != null && i < 8; i++, t = t.parent)
            {
                if (t.name.Contains("Bunker")) return false;
                if (t.name.StartsWith("Model_Pref_BrickHouse") || t.name.StartsWith("Model_Pref_Cabin")) return true;
            }
            return false;
        }

        void Splash()
        {
            if (Time.time < _nextSplash) return;
            var clip = SoundBank.Pick("Player.Splash");
            if (clip == null) return;
            _nextSplash = Time.time + SplashGap;
            _splash.clip = clip;
            _splash.time = 0f;
            _splash.volume = 0.8f * Subject22.Settings.GameSettings.Effects;
            _splash.Play();
            _splashStop = Time.time + Mathf.Min(SplashLength, clip.length);
        }

        void Play(string key, float volume)
        {
            var clip = SoundBank.Pick(key);
            if (clip != null) _src.PlayOneShot(clip, volume);
        }
    }
}
