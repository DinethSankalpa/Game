using Subject22.Items;
using UnityEngine;

namespace Subject22.Combat
{
    /// <summary>
    /// One arrow from the player's bow (TODO F4). It flies with a little drop, checking the path it covers each
    /// frame with a thin sphere cast, so it can't pass through anything. It sticks where it lands. An arrow in the
    /// ground, or in an animal that's dead, is picked up again by walking over it. Made by <see cref="PlayerBow"/>.
    /// </summary>
    public sealed class Arrow : MonoBehaviour
    {
        // Play-test: "don't use exaggerated projectile physics". Nearly straight: a slight drop only over long shots.
        const float Gravity = 1.5f;
        const float MaxFlight = 6f;         // seconds before an arrow that hit nothing is gone
        const float StuckLife = 180f;       // seconds an arrow stays in the ground
        const float PickupRadius = 1.6f;

        Vector3 _vel;
        float _damage, _headMultiplier, _flight, _stuckFor;
        Transform _player;
        ItemDefinition _item;
        IDamageable _stuckIn;
        bool _stuck, _recoverable;

        static AudioSource _sfx;

        public static Arrow Fire(Vector3 from, Vector3 velocity, float damage, float headMultiplier, Transform player, ItemDefinition item)
        {
            var go = Build();
            go.transform.SetPositionAndRotation(from, Quaternion.LookRotation(velocity));
            var a = go.AddComponent<Arrow>();
            a._vel = velocity;
            a._damage = damage;
            a._headMultiplier = headMultiplier;
            a._player = player;
            a._item = item;
            return a;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (_stuck) { Stuck(dt); return; }

            _flight += dt;
            if (_flight > MaxFlight) { Destroy(gameObject); return; }
            var from = transform.position;
            _vel += Vector3.down * Gravity * dt;
            var step = _vel * dt;
            float len = step.magnitude;
            if (len < 1e-5f) return;
            var hits = Physics.SphereCastAll(from, 0.04f, step / len, len, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (x, y) => x.distance.CompareTo(y.distance));
            foreach (var h in hits)
            {
                if (_player != null && h.collider.transform.IsChildOf(_player)) continue;
                var point = h.distance > 0f ? h.point : from;
                var target = h.collider.GetComponentInParent<IDamageable>();
                if (target != null && !target.Alive) target = null;
                if (target != null)
                {
                    bool head = h.collider.GetComponentInParent<IHasHead>() is IHasHead hh && hh.IsHead(point);
                    target.TakeHit(new PlayerHit
                    {
                        damage = _damage * (head ? _headMultiplier : 1f),
                        heavy = head,
                        point = point,
                        direction = _vel.normalized,
                        ranged = true,
                        headshot = head,
                    });
                    PlayerBow.Instance?.MarkHit(head);
                    PlayAt(CombatSounds.ArrowFlesh, point, 1f);
                }
                else PlayAt(CombatSounds.ArrowThunk, point, 0.8f);
                StickAt(point, h.collider.transform, target);
                return;
            }
            transform.position = from + step;
            transform.rotation = Quaternion.LookRotation(_vel);
        }

        void StickAt(Vector3 point, Transform into, IDamageable target)
        {
            _stuck = true;
            // Sink the tip in a little.
            transform.position = point + _vel.normalized * 0.12f;
            // Only animals carry their arrows along: the ground and props hold still (and may be scaled unevenly).
            if (target != null) transform.SetParent(into, true);
            _stuckIn = target;
            _recoverable = target == null;
        }

        void Stuck(float dt)
        {
            _stuckFor += dt;
            if (_stuckFor > StuckLife) { Destroy(gameObject); return; }
            // An arrow in an animal comes back once it's dead.
            if (!_recoverable && _stuckIn != null && !_stuckIn.Alive) _recoverable = true;
            if (!_recoverable || _player == null || _item == null) return;
            var d = _player.position + Vector3.up * 0.9f - transform.position;
            if (d.sqrMagnitude > PickupRadius * PickupRadius) return;
            var bag = _player.GetComponent<Inventory>();
            if (bag == null) return;
            // Getting your own arrow back isn't a find: no XP for it.
            Progress.Experience.Muted = true;
            try { bag.Add(_item, 1); }
            finally { Progress.Experience.Muted = false; }
            Destroy(gameObject);
        }

        static void PlayAt(AudioClip clip, Vector3 at, float volume)
        {
            if (clip == null) return;
            if (_sfx == null)
            {
                var go = new GameObject("Arrow_Sounds");
                _sfx = go.AddComponent<AudioSource>();
                _sfx.playOnAwake = false;
                _sfx.spatialBlend = 1f;
                _sfx.minDistance = 3f;
                _sfx.maxDistance = 60f;
            }
            _sfx.transform.position = at;
            _sfx.pitch = Random.Range(0.92f, 1.08f);
            _sfx.PlayOneShot(clip, volume);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetForPlayMode() => _sfx = null;

        // ------------------------------------------------------------------ the stand-in arrow model

        static Material _shaftMat, _tipMat, _fletchMat;

        /// <summary>A shaft, a metal tip and three fletches, about 0.7 m long, pointing along +Z.</summary>
        public static GameObject Build()
        {
            _shaftMat ??= PlayerCombat.MakeMat(new Color(0.45f, 0.33f, 0.2f), 0f, 0.25f);
            _tipMat ??= PlayerCombat.MakeMat(new Color(0.4f, 0.4f, 0.4f), 0.8f, 0.5f);
            _fletchMat ??= PlayerCombat.MakeMat(new Color(0.75f, 0.72f, 0.66f), 0f, 0.1f);
            var root = new GameObject("Arrow");
            PlayerCombat.Part(root.transform, "Shaft", new Vector3(0f, 0f, -0.3f), new Vector3(0.012f, 0.012f, 0.66f), _shaftMat);
            var tip = PlayerCombat.Part(root.transform, "Tip", new Vector3(0f, 0f, 0.04f), new Vector3(0.024f, 0.024f, 0.05f), _tipMat);
            tip.localRotation = Quaternion.Euler(0f, 0f, 45f);
            for (int i = 0; i < 3; i++)
            {
                var f = PlayerCombat.Part(root.transform, "Fletch", new Vector3(0f, 0f, -0.57f), new Vector3(0.001f, 0.035f, 0.09f), _fletchMat);
                f.localRotation = Quaternion.Euler(0f, 0f, i * 120f);
                f.localPosition += f.localRotation * new Vector3(0f, 0.018f, 0f);
            }
            return root;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetMaterials() { _shaftMat = _tipMat = _fletchMat = null; }
    }
}
