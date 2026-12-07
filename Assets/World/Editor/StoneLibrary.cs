using UnityEditor;
using UnityEngine;

namespace Subject22.World
{
    /// <summary>
    /// Real stone meshes from the downloaded stone packs (Assets/Environment/Stones), used to replace
    /// grey-box boxes, spheres and cylinders with rock that looks like rock.
    /// - StoneSmall a/b/c: flat slabs about 2 x 0.8 x 1.8 m (ledges, stepping stones, boulders, rock faces)
    /// - CaveRockPack1 Low1-5: spiky stalagmites 18-46 units tall (cave floors; flipped for stalactites)
    ///
    /// <see cref="Skin"/> keeps the grey-box object's collider (gameplay and the verifier still use it),
    /// hides its renderer and puts a stone visual (no collider) over it.
    /// </summary>
    public static class StoneLibrary
    {
        const string SmallDir = "Assets/Environment/Stones/StoneSmall/";
        const string CaveDir = "Assets/Environment/Stones/CaveRockPack1/";

        public static bool Available => AssetDatabase.LoadAssetAtPath<GameObject>(SmallDir + "stone_small_a_lod2.fbx") != null;
        public static bool CaveRocksAvailable => AssetDatabase.LoadAssetAtPath<GameObject>(CaveDir + "CaveRockPack1_Low1.3ds") != null;

        static readonly string[] Letters = { "a", "b", "c" };

        /// <summary>Slab stone a, b or c (index wraps). Tint darkens or warms it to sit with the island rock.</summary>
        public static Material SmallMaterial(int i, Color? tint = null)
        {
            string l = Letters[Mod(i, 3)];
            string name = "M_Stone_" + l.ToUpperInvariant() + (tint.HasValue ? "_Dark" : "");
            var mat = WorldAssets.Get(name, tint ?? Color.white, 0.12f);
            SetTex(mat, "_BaseMap", SmallDir + "Textures/stone_small_" + l + "_albedo.png");
            SetTex(mat, "_BumpMap", SmallDir + "Textures/stone_small_" + l + "_normal.png", "_NORMALMAP");
            SetTex(mat, "_OcclusionMap", SmallDir + "Textures/stone_small_" + l + "_ao.png", "_OCCLUSIONMAP");
            mat.SetColor("_BaseColor", tint ?? Color.white);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        public static Material CaveMaterial()
        {
            var mat = WorldAssets.Get("M_CaveRockPack", new Color(0.8f, 0.76f, 0.72f), 0.22f);
            SetTex(mat, "_BaseMap", CaveDir + "Textures/CaveRockPack1_Base_BaseColor.png");
            SetTex(mat, "_BumpMap", CaveDir + "Textures/CaveRockPack1_Base_Normal.png", "_NORMALMAP");
            SetTex(mat, "_OcclusionMap", CaveDir + "Textures/CaveRockPack1_Base_AO.png", "_OCCLUSIONMAP");
            EditorUtility.SetDirty(mat);
            return mat;
        }

        public static GameObject SmallPrefab(int i) => AssetDatabase.LoadAssetAtPath<GameObject>(SmallDir + "stone_small_" + Letters[Mod(i, 3)] + "_lod2.fbx");
        public static GameObject CavePrefab(int i) => AssetDatabase.LoadAssetAtPath<GameObject>(CaveDir + "CaveRockPack1_Low" + (Mod(i, 5) + 1) + ".3ds");

        /// <summary>
        /// Places a prefab so its rendered bounds (in its own axes) are <paramref name="size"/> and centred on
        /// <paramref name="centre"/>, turned by <paramref name="rotation"/>. No colliders.
        /// </summary>
        public static GameObject Place(GameObject prefab, Material mat, Transform parent, string name, Vector3 centre, Quaternion rotation, Vector3 size, bool collide = false)
        {
            if (prefab == null) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = name;
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            go.transform.localScale = Vector3.one;
            foreach (var c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            foreach (var r in go.GetComponentsInChildren<Renderer>()) r.sharedMaterial = mat;
            var b = RenderBounds(go);
            if (b.size.x < 1e-4f || b.size.y < 1e-4f || b.size.z < 1e-4f) return go;
            // Measured at the origin with no rotation, so these are the prefab's own axes.
            var s = new Vector3(size.x / b.size.x, size.y / b.size.y, size.z / b.size.z);
            go.transform.localScale = s;
            go.transform.rotation = rotation;
            go.transform.position = centre - rotation * Vector3.Scale(b.center, s);
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
            // Solid stones (e.g. round the cave mouths) get a collider shaped like the mesh.
            if (collide)
                foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
                    if (mf.sharedMesh != null) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
            return go;
        }

        /// <summary>
        /// Replaces the look of a grey-box Cube/Sphere/Cylinder with a slab stone. The original keeps its
        /// collider and name; only its renderer is turned off. The stone goes under <paramref name="visualParent"/>
        /// (default: the original's parent), so groups that the verifier counts don't gain extra children.
        /// </summary>
        /// <param name="grow">How much bigger than the grey box the stone is (it should swallow the box's corners).</param>
        /// <param name="topAlign">Keep the stone's top level with the box's top (ledges, stepping stones).</param>
        public static GameObject Skin(GameObject box, int seed, float grow = 1.15f, bool topAlign = false, Transform visualParent = null, Color? tint = null, bool collide = false)
        {
            if (box == null || !Available) return null;
            var mr = box.GetComponent<MeshRenderer>();
            var mf = box.GetComponent<MeshFilter>();
            if (mr == null || mf == null || mf.sharedMesh == null) return null;

            // The primitive's size along its own axes (primitives are unit-sized meshes scaled by the transform).
            var local = mf.sharedMesh.bounds;
            var size = Vector3.Scale(local.size, box.transform.lossyScale);
            var centre = box.transform.TransformPoint(local.center);

            var rot = box.transform.rotation * Quaternion.Euler(0f, (seed % 2) * 180f, 0f);
            var target = new Vector3(size.x * grow, size.y * (topAlign ? 1.25f : grow), size.z * grow);
            if (topAlign)
            {
                // Same top, a little deeper so the stone looks set into the ground or the wall.
                float top = centre.y + size.y * 0.5f;
                centre.y = top + 0.02f - target.y * 0.5f;
            }
            var stone = Place(SmallPrefab(seed), SmallMaterial(seed, tint), visualParent != null ? visualParent : box.transform.parent,
                box.name + "_Stone", centre, rot, target, collide);
            if (stone != null) mr.enabled = false;
            return stone;
        }

        /// <summary>A rough pile of slab stones covering a rectangle (e.g. a cave-mouth frame face).</summary>
        public static void Pile(Transform parent, string name, Vector3 centre, Quaternion rot, Vector2 area, float stoneSize, int seed, float depth, Color? tint = null, bool collide = false)
        {
            if (!Available) return;
            var g = new GameObject(name).transform;
            g.SetParent(parent, true);
            int nx = Mathf.Max(1, Mathf.CeilToInt(area.x / (stoneSize * 0.7f)));
            int ny = Mathf.Max(1, Mathf.CeilToInt(area.y / (stoneSize * 0.55f)));
            var rng = new System.Random(seed);
            for (int iy = 0; iy < ny; iy++)
                for (int ix = 0; ix < nx; ix++)
                {
                    float fx = (nx == 1 ? 0.5f : ix / (float)(nx - 1)) - 0.5f;
                    float fy = (ny == 1 ? 0.5f : iy / (float)(ny - 1)) - 0.5f;
                    var local = new Vector3(fx * area.x + (float)(rng.NextDouble() - 0.5) * stoneSize * 0.3f,
                                            fy * area.y + (float)(rng.NextDouble() - 0.5) * stoneSize * 0.25f,
                                            (float)rng.NextDouble() * depth * 0.4f);
                    float sc = stoneSize * (0.8f + (float)rng.NextDouble() * 0.5f);
                    var r = rot * Quaternion.Euler((float)rng.NextDouble() * 30f - 15f + 90f, (float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 30f - 15f);
                    Place(SmallPrefab(ix + iy * 7 + seed), SmallMaterial(ix + iy + seed, tint), g, $"PileStone_{iy}_{ix}",
                        centre + rot * local, r, new Vector3(sc, sc * 0.55f, sc * 0.85f), collide);
                }
        }

        public static Bounds RenderBounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        static void SetTex(Material m, string prop, string path, string keyword = null)
        {
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (t == null || !m.HasProperty(prop)) return;
            m.SetTexture(prop, t);
            if (keyword != null) m.EnableKeyword(keyword);
        }

        static int Mod(int a, int n) => ((a % n) + n) % n;
    }
}
