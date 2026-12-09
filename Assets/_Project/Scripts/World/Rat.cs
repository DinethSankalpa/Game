using UnityEngine;

namespace Subject22.World
{
    /// <summary>
    /// A rat that sits still until the player comes near, then squeaks (sound bank "World.Rat") and scurries off
    /// along the floor and out of sight (GDD Act I: "startled by squeaking rats" in the derelict building).
    /// Placed by the world build (PropsBuilder, step 6). It doesn't come back.
    /// </summary>
    public sealed class Rat : MonoBehaviour
    {
        public float startleRange = 5f;
        public float speed = 3.2f;
        public Vector3 fleeTo;   // world point it runs to (then hides)

        Transform _player;
        AudioSource _src;
        bool _fleeing;
        float _t;

        void Start()
        {
            var p = FindFirstObjectByType<Player.FirstPersonController>();
            _player = p != null ? p.transform : null;
            _src = gameObject.AddComponent<AudioSource>();
            _src.spatialBlend = 1f; _src.minDistance = 1f; _src.maxDistance = 14f; _src.playOnAwake = false;
        }

        void Update()
        {
            if (_player == null) return;
            if (!_fleeing)
            {
                if ((_player.position - transform.position).sqrMagnitude > startleRange * startleRange) return;
                _fleeing = true;
                var clip = Audio.SoundBank.Pick("World.Rat");
                if (clip != null) { _src.pitch = Random.Range(0.95f, 1.15f); _src.PlayOneShot(clip, 0.8f); }
                return;
            }
            _t += Time.deltaTime;
            var to = fleeTo - transform.position; to.y = 0f;
            if (to.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), Time.deltaTime * 12f);
                transform.position += Vector3.ClampMagnitude(to.normalized * speed * Time.deltaTime, to.magnitude);
                transform.position += Vector3.up * Mathf.Sin(_t * 40f) * 0.002f;   // a scurrying jitter
            }
            if (to.sqrMagnitude < 0.04f || _t > 4f)
            {
                foreach (var r in GetComponentsInChildren<Renderer>()) r.enabled = false;
                enabled = false;
            }
        }
    }
}
