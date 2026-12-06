using UnityEngine;

namespace Subject22.World
{
    /// <summary>
    /// Designer label for an act zone. Draws a wire circle in the Scene view so
    /// the scale of each area is easy to judge while dressing it.
    /// </summary>
    [DisallowMultipleComponent]
    public class ZoneMarker : MonoBehaviour
    {
        public string act = "";
        public string notes = "";
        public float radius = 20f;
        public Color color = new Color(1f, 0.6f, 0.2f, 0.85f);

        private void OnDrawGizmos()
        {
            Gizmos.color = color;
            Gizmos.DrawWireSphere(transform.position, 0.6f);
            Gizmos.DrawWireSphere(transform.position, radius);

            Gizmos.color = new Color(color.r, color.g, color.b, 0.25f);
            Gizmos.DrawLine(transform.position, transform.position + Vector3.forward * radius);
        }
    }
}
