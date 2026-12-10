using Subject22.Audio;
using Subject22.Player;
using Subject22.Story;
using Subject22.UI;
using UnityEngine;

namespace Subject22.Combat
{
    /// <summary>
    /// GDD Act III: the bear is a surprise. It isn't there (no model, no sound, no health bar) until the player walks
    /// down the path past the rock shelter; then it leaps down from the rocks above the path with a roar and a drum hit,
    /// lands in front of the player and the fight starts. A stand-in for the full cutscene (TODO C2).
    /// Sits on Creature_BearBoss (step 6). Once it has happened (flag act3_bear_ambushed) the bear just stays.
    /// </summary>
    [RequireComponent(typeof(Creature))]
    public sealed class BearAmbush : MonoBehaviour
    {
        [SerializeField] float triggerRange = 15f;
        [SerializeField] float leapTime = 0.95f;
        [SerializeField] float leapHeight = 6f;
        public const string Flag = "act3_bear_ambushed";

        Creature _creature;
        Renderer[] _renderers;
        Collider[] _colliders;
        Transform _player;
        Vector3 _land;
        Quaternion _landRot;
        bool _hidden, _leaping;
        float _t;
        Vector3 _from;

        void Awake()
        {
            _creature = GetComponent<Creature>();
            _renderers = GetComponentsInChildren<Renderer>(true);
            _colliders = GetComponentsInChildren<Collider>(true);
            _land = transform.position;
            _landRot = transform.rotation;
        }

        void Start()
        {
            var p = GameObject.FindWithTag("Player");
            _player = p != null ? p.transform : null;
            if (!StoryState.Has(Flag) && _creature.Alive) Hide(true);
        }

        Transform _campFire;

        /// <summary>
        /// Play-test: the bear (its video and roar) came while the player was still at the cave-exit camp. Wait until
        /// they've walked on past the camp (the rock beside the sleeping bag) towards the bear.
        /// </summary>
        bool PastTheCamp()
        {
            if (_campFire == null)
            {
                var shelter = GameObject.Find("Campsite2_RockShelter");
                _campFire = shelter != null ? shelter.transform.Find("Campfire") ?? shelter.transform : null;
                if (_campFire == null) return true;
            }
            Vector3 fire = _campFire.position, me = _player.position;
            float fromFire = new Vector2(me.x - fire.x, me.z - fire.z).magnitude;
            float fireToBear = new Vector2(_land.x - fire.x, _land.z - fire.z).magnitude;
            float meToBear = new Vector2(_land.x - me.x, _land.z - me.z).magnitude;
            return fromFire > 6f && meToBear < fireToBear - 2f;
        }

        void Hide(bool hide)
        {
            _hidden = hide;
            foreach (var r in _renderers) if (r != null) r.enabled = !hide;
            foreach (var c in _colliders) if (c != null) c.enabled = !hide;
            _creature.enabled = !hide;
        }

        void Update()
        {
            if (_player == null) return;
            if (_leaping) { Leap(); return; }
            if (!_hidden) return;
            bool itsTime = ActGate.ActReached(3) || !ActGate.Enforced;
            var d = _player.position - _land; d.y = 0f;
            if (!itsTime || d.magnitude > triggerRange) return;
            if (!PastTheCamp()) return;
            if (!_player.TryGetComponent<FirstPersonController>(out var controller) || !controller.InputEnabled) return;
            if (CutsceneVideo.TryPlay(controller, "bear", Land, (0.3f, "Oh shit."))) return;
            // Start on the rocks above, on the far side from the player.
            var away = -d.normalized;
            _from = _land + away * 5f + Vector3.up * leapHeight;
            if (Physics.Raycast(_land + away * 5f + Vector3.up * 20f, Vector3.down, out var hit, 30f, ~0, QueryTriggerInteraction.Ignore))
                _from.y = Mathf.Max(_from.y, hit.point.y + 0.2f);
            foreach (var r in _renderers) if (r != null) r.enabled = true;
            transform.position = _from;
            var face = _player.position - _land; face.y = 0f;
            if (face.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(face) * Quaternion.Inverse(Quaternion.Euler(0f, _landRot.eulerAngles.y, 0f)) * _landRot;
            _landRot = transform.rotation;
            _leaping = true;
            _t = 0f;
            Play("Bear.Alert", transform.position, 1f, 1f);
            Play("Music.Drum", _player.position, 0.9f, 0f);
        }

        void Leap()
        {
            _t += Time.deltaTime / leapTime;
            float k = Mathf.Clamp01(_t);
            var p = Vector3.Lerp(_from, _land, k);
            p.y += Mathf.Sin(k * Mathf.PI) * 2f;
            transform.position = p;
            if (k < 1f) return;
            Land();
        }

        void Land()
        {
            transform.position = _land;
            transform.rotation = _landRot;
            _leaping = false;
            StoryState.Set(Flag);
            Hide(false);
        }

        static void Play(string key, Vector3 at, float volume, float spatial)
        {
            var clip = SoundBank.Pick(key);
            if (clip == null) return;
            var go = new GameObject("Sfx_" + key);
            go.transform.position = at;
            var a = go.AddComponent<AudioSource>();
            a.clip = clip; a.volume = volume; a.spatialBlend = spatial; a.minDistance = 4f; a.maxDistance = 60f;
            a.Play();
            Destroy(go, clip.length + 0.2f);
        }
    }
}
