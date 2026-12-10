using UnityEngine;
using UnityEngine.Rendering;

namespace Subject22.Story
{
    static class LocationVeil
    {
        static Material _material;
        static Mesh _quad;
        static readonly int VeilSize = Shader.PropertyToID("_VeilSize");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            if (_material != null) Object.Destroy(_material);
            if (_quad != null) Object.Destroy(_quad);
            _material = null;
            _quad = null;
        }

        public static Renderer Create(Transform parent, Vector3 position, Quaternion rotation, Vector2 size)
        {
            if (_material == null)
            {
                var shader = Resources.Load<Shader>("Story/LocationVeil");
                if (shader == null) return null;
                _material = new Material(shader);
                _quad = new Mesh { name = "Location veil" };
                _quad.vertices = new[]
                {
                    new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f),
                    new Vector3(0.5f, 0.5f), new Vector3(-0.5f, 0.5f),
                };
                _quad.uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up };
                _quad.triangles = new[] { 0, 1, 2, 0, 2, 3 };
                _quad.RecalculateBounds();
            }
            var go = new GameObject("Veil");
            go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(position, rotation);
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            go.AddComponent<MeshFilter>().sharedMesh = _quad;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var properties = new MaterialPropertyBlock();
            properties.SetVector(VeilSize, new Vector4(size.x, size.y, 0f, 0f));
            renderer.SetPropertyBlock(properties);
            return renderer;
        }
    }
}
