using UnityEngine;

namespace Subject22.World
{
    /// <summary>
    /// A climbable ladder. Needs a trigger BoxCollider that covers the space the player climbs in,
    /// from the bottom floor to just above the top exit. The object's blue Z arrow points at the rungs:
    /// the player faces that way while climbing and steps off that way at the top.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public class Ladder : MonoBehaviour
    {
        BoxCollider _box;

        public BoxCollider Box => _box != null ? _box : (_box = GetComponent<BoxCollider>());
        public Vector3 Facing => Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        public float BottomY => Box.bounds.min.y;
        /// <summary>The height of the floor at the top exit (the trigger reaches 0.3 m above it).</summary>
        public float TopY => Box.bounds.max.y - 0.3f;
        /// <summary>The line the player climbs along: the trigger's centre, in world space.</summary>
        public Vector3 ClimbLine => Box.bounds.center;

        void Reset()
        {
            Box.isTrigger = true;
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.3f, 0.9f, 1f, 0.8f);
            var b = Box.bounds;
            Gizmos.DrawWireCube(b.center, b.size);
            Gizmos.DrawLine(b.center, b.center + Facing);
        }
    }
}
