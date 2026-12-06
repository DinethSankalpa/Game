using UnityEngine;

namespace Subject22.World
{
    /// <summary>Slowly scrolls a cloud layer's texture (cloud sea floor, cirrus) so the sky is never frozen.</summary>
    public class CloudScroll : MonoBehaviour
    {
        public Vector2 speed = new Vector2(0.001f, 0.0004f);
        private Material _mat;
        private Vector2 _offset;

        private void Start()
        {
            var r = GetComponent<Renderer>();
            if (r != null) _mat = r.material;   // per-instance copy at runtime, the asset stays untouched
        }

        private void OnDestroy() { if (_mat) Destroy(_mat); }

        private void Update()
        {
            if (_mat == null) return;
            _offset += speed * Time.deltaTime;
            _mat.SetTextureOffset("_BaseMap", _offset);
        }
    }
}

