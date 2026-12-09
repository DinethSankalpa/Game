using Subject22.Player;
using UnityEngine;

namespace Subject22.World
{
    /// <summary>
    /// A radioactive pond or puddle. Standing in the water (feet at or below the surface, inside the radius)
    /// costs health every second through <see cref="Survivor.Damage"/>. Standing on stepping stones above
    /// the water is safe, and so is walking round the edge. The first time, a hint warns the player.
    /// Placed by the world build (step 6, RadPondBuilder).
    /// </summary>
    public class RadiationZone : MonoBehaviour
    {
        [Tooltip("Radius of the water, in metres, around this object's position.")]
        public float radius = 6f;
        [Tooltip("World height of the water surface.")]
        public float surfaceY;
        [Tooltip("Health lost per second while standing in the water.")]
        public float damagePerSecond = 4f;

        static bool _warned;
        /// <summary>When the player was last in radioactive water (tutorial cards use it).</summary>
        public static float LastExposure { get; private set; } = -99f;

        Survivor _survivor;
        Transform _player;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _warned = false; LastExposure = -99f; }   // domain reload is off

        void Update()
        {
            if (_player == null)
            {
                var p = GameObject.FindWithTag("Player");
                if (p == null) return;
                _player = p.transform;
                _survivor = p.GetComponent<Survivor>();
            }

            Vector3 d = _player.position - transform.position;
            d.y = 0f;
            bool inWater = d.sqrMagnitude < radius * radius && _player.position.y < surfaceY + 0.05f && _player.position.y > surfaceY - 3f;
            if (!inWater) return;
            LastExposure = Time.time;

            if (!_warned)
            {
                _warned = true;
                UI.ScreenUI.Hint("This water is radioactive. Get out!", 3f);
            }
            if (_survivor != null) _survivor.Damage(damagePerSecond * Time.deltaTime, "the radioactive water poisoned you");
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.4f, 1f, 0.3f, 0.6f);
            Gizmos.DrawWireSphere(new Vector3(transform.position.x, surfaceY, transform.position.z), radius);
        }
    }
}
