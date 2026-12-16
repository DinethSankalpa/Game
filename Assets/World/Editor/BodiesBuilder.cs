using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Subject22.World
{
    /// <summary>
    /// The dead (GDD) and the generators, from the models in 3dmodels (9 Dec), built by step 6 after PlayableBuilder:
    /// - Body_ChurchGirl: the young woman, long dead, in the church bunker beside her batteries and crowbar (Act IV;
    ///   Act V buries her). Model: Assets/Characters/Aria (from Aria+Blake_Unity.zip).
    /// - Body_CaveSurvivor: the wounded survivor from the camp, dead inside the cave mouth with the lighter (Act III).
    ///   Model: Assets/Characters/Survivor (from Busy+man+fbx.rar).
    /// - Body_CampSkeleton: an old skeleton at the abandoned camp (Act II), and Body_ShoreVictim: the bear's earlier
    ///   victim on the lower shore, with the makeshift bow (Act III). Model: Assets/Characters/Skeleton.
    /// - The generator model (Assets/Environment/Generator, from Big_Generetor.rar) beside the church's solar panel,
    ///   where it runs (sound "World.Generator") once the player has started it (BunkerPower.GeneratorFlag). The
    ///   "Start the generator" point (Interact_CableConnector) is moved onto it, and the model is put under that point
    ///   so looking at the model gives the prompt (play-test: the prompt was on a black grey-box 4 m away). The camp
    ///   has none (play-test: "the generator belongs on top of the mountain").
    /// The bodies are humanoid models posed lying down (HumanPoseHandler muscles), with no Animator left on them.
    /// Safe to run again: everything it made is replaced.
    /// </summary>
    public static class BodiesBuilder
    {
        struct Body
        {
            public string name, model, near;
            public Vector3 offset;      // from the marker, world metres
            public Vector3 at;          // used when near is empty
            public float yaw;           // direction the head points (degrees)
            public bool onSide;         // curled on the side instead of on the back
            public Color tint;          // skin and cloth multiplier (the dead are paler)
        }

        static readonly Body[] Bodies =
        {
            new Body { name = "Body_ChurchGirl", model = "Assets/Characters/Aria/Aria.fbx", near = "Loot_2Batteries_Tape_Wires",
                       offset = new Vector3(-0.2f, 0f, 1.6f), yaw = 90f, tint = new Color(0.72f, 0.72f, 0.7f) },
            new Body { name = "Body_CaveSurvivor", model = "Assets/Characters/Survivor/Survivor.fbx", near = "Marker_SurvivorCorpse_Lighter",
                       offset = new Vector3(0.9f, 0f, 0.4f), yaw = 200f, tint = new Color(0.8f, 0.76f, 0.74f) },
            new Body { name = "Body_CampSkeleton", model = "Assets/Characters/Skeleton/Skeleton.fbx", near = "Generator_Broken",
                       offset = new Vector3(1.6f, 0f, 2.2f), yaw = 140f, tint = new Color(0.78f, 0.74f, 0.66f) },
            new Body { name = "Body_ShoreVictim", model = "Assets/Characters/Skeleton/Skeleton.fbx", near = "Pickup_MakeshiftBow_ShoreCorpse",
                       offset = new Vector3(0.9f, 0f, -0.6f), yaw = 30f, tint = new Color(0.7f, 0.66f, 0.6f) },
        };

        [MenuItem("Subject 22/Build Steps/Bodies and generators", false, 30)]
        public static void BuildMenu() => Debug.Log(Build());

        public static string Build()
        {
            TerrainPaintKeeper.RefreshColliders();   // terrain holes (the cave mouth) up to date before placing
            Physics.SyncTransforms();
            var made = new List<string>();
            foreach (var b in Bodies) if (PlaceBody(b)) made.Add(b.name);
            int gens = Generators();
            return $"BodiesBuilder: {made.Count} bodies ({string.Join(", ", made)}), {gens} generators";
        }

        // ---------------------------------------------------------------- bodies

        static bool PlaceBody(Body b)
        {
            var old = GameObject.Find(b.name);
            if (old != null) Object.DestroyImmediate(old);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(b.model);
            if (prefab == null) return false;
            Vector3 spot = b.at;
            Transform parent = null;
            if (!string.IsNullOrEmpty(b.near))
            {
                var m = GameObject.Find(b.near);
                if (m == null) return false;
                spot = m.transform.position + b.offset;
                parent = m.transform.parent;
            }

            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.name = b.name;
            if (parent != null) go.transform.SetParent(parent, true);
            Materials(go, b);
            Pose(go, b.onSide);
            var an = go.GetComponent<Animator>();
            if (an != null) Object.DestroyImmediate(an);   // the pose is baked into the bones; nothing animates them

            // Lie it down: head toward yaw, face up (or on the side), then rest the lowest point on the floor.
            // Rx(-90) lays a standing humanoid on its back (face up, head toward -z); turning it first about its own
            // up axis rolls it onto its side.
            float yaw = b.yaw;
            // Play-test: the cave survivor floated with a leg in the tunnel wall. In the cave he lies along the tunnel's
            // middle (away from both walls), head up the tunnel, tilted to the floor's slope.
            Vector3 along = Vector3.zero;
            if (b.name == "Body_CaveSurvivor" && TunnelMiddle(spot, out var mid, out along))
            {
                spot = mid;
                yaw = Mathf.Atan2(along.x, along.z) * Mathf.Rad2Deg;
            }
            go.transform.rotation = Quaternion.Euler(0f, yaw + 180f, 0f) * Quaternion.Euler(-90f, 0f, 0f) * Quaternion.Euler(0f, b.onSide ? 80f : 0f, 0f);
            go.transform.position = spot;
            var bounds = RenderBounds(go);
            if (along != Vector3.zero)
            {
                // Tilt head-to-feet to match the floor under the two ends.
                float half = Mathf.Max(bounds.extents.x, bounds.extents.z) * 0.8f;
                float yHead = Floor(spot + along * half), yFeet = Floor(spot - along * half);
                float pitch = Mathf.Atan2(yHead - yFeet, half * 2f) * Mathf.Rad2Deg;
                go.transform.RotateAround(bounds.center, Vector3.Cross(Vector3.up, along).normalized, -pitch);
                bounds = RenderBounds(go);
            }
            var floor = Floor(new Vector3(spot.x, spot.y, spot.z));
            go.transform.position += new Vector3(spot.x - bounds.center.x, floor - bounds.min.y + 0.01f, spot.z - bounds.center.z);
            Physics.SyncTransforms();
            var lying = RenderBounds(go);
            Debug.Log($"[World] {b.name} at {lying.center:F1}: " + (GroundProbe.Floor(lying.center, 0.2f, 3f, go.transform, out var under)
                ? $"rests on {GroundProbe.Describe(under)}, lowest point {lying.min.y - under.point.y:0.00} m above it" : "nothing below it"));
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                smr.updateWhenOffscreen = false;
                smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
            // A low box so the player and the aim ray find it, without tripping over limbs.
            bounds = RenderBounds(go);
            var col = go.AddComponent<BoxCollider>();
            col.center = go.transform.InverseTransformPoint(bounds.center);
            var size = go.transform.InverseTransformVector(new Vector3(bounds.size.x, Mathf.Min(bounds.size.y, 0.35f), bounds.size.z));
            col.size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
            GameObjectUtility.SetStaticEditorFlags(go, 0);
            return true;
        }

        /// <summary>The nearest point on the cave's main route centre line (floor height), and the tunnel direction there.</summary>
        static bool TunnelMiddle(Vector3 p, out Vector3 mid, out Vector3 along)
        {
            mid = p; along = Vector3.zero;
            var M = WorldLayout.CaveMainPath;
            float best = float.MaxValue;
            for (int i = 0; i + 1 < M.Length; i++)
            {
                Vector3 a = M[i].p, c = M[i + 1].p;
                var ab = c - a; ab.y = 0f;
                float t = Mathf.Clamp01(Vector3.Dot(new Vector3(p.x - a.x, 0f, p.z - a.z), ab) / Mathf.Max(0.01f, ab.sqrMagnitude));
                var q = Vector3.Lerp(a, c, t);
                float dd = new Vector2(q.x - p.x, q.z - p.z).magnitude;
                if (dd < best) { best = dd; mid = q; along = ab.normalized; }
            }
            return best < 8f;
        }

        /// <summary>The ground or floor under p: the highest collider hit from a little above p, else the terrain.</summary>
        static float Floor(Vector3 p)
        {
            if (GroundProbe.Floor(p, 1.2f, 4.8f, null, out var hit)) return hit.point.y;   // skips terrain holes
            float best = float.MinValue;
            foreach (var t in Terrain.activeTerrains)
            {
                var tp = t.transform.position; var ts = t.terrainData.size;
                if (p.x < tp.x || p.z < tp.z || p.x > tp.x + ts.x || p.z > tp.z + ts.z) continue;
                best = Mathf.Max(best, t.SampleHeight(p) + tp.y);
            }
            return best == float.MinValue ? p.y : best;
        }

        static Bounds RenderBounds(GameObject go)
        {
            bool any = false; var b = new Bounds(go.transform.position, Vector3.zero);
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                if (r is SkinnedMeshRenderer s) { s.updateWhenOffscreen = true; }   // bounds follow the posed bones
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            return b;
        }

        // A slack lying pose, in Unity's humanoid muscle space (-1..1): arms loose by the sides, one knee bent,
        // head rolled to one side. On the side: curled, knees drawn up.
        static void Pose(GameObject go, bool onSide)
        {
            var an = go.GetComponent<Animator>();
            if (an == null || an.avatar == null || !an.avatar.isHuman) return;
            var h = new HumanPoseHandler(an.avatar, go.transform);
            var pose = new HumanPose();
            h.GetHumanPose(ref pose);
            var names = HumanTrait.MuscleName;
            void Set(string muscle, float v)
            {
                int i = System.Array.IndexOf(names, muscle);
                if (i >= 0) pose.muscles[i] = v;
            }
            for (int i = 0; i < pose.muscles.Length; i++) pose.muscles[i] = 0f;
            Set("Left Arm Down-Up", -0.7f); Set("Right Arm Down-Up", -0.55f);
            Set("Left Arm Front-Back", 0.05f); Set("Right Arm Front-Back", 0.2f);
            Set("Left Forearm Stretch", 0.75f); Set("Right Forearm Stretch", 0.45f);
            Set("Left Upper Leg Front-Back", 0.05f); Set("Right Upper Leg Front-Back", 0.2f);
            Set("Left Upper Leg In-Out", 0.15f); Set("Right Upper Leg In-Out", 0.2f);
            Set("Left Lower Leg Stretch", 0.9f); Set("Right Lower Leg Stretch", 0.55f);
            Set("Left Foot Up-Down", -0.3f); Set("Right Foot Up-Down", -0.4f);
            Set("Head Turn Left-Right", 0.55f); Set("Head Nod Down-Up", -0.1f);
            Set("Left Hand Down-Up", 0.3f); Set("Right Hand Down-Up", 0.2f);
            foreach (var finger in new[] { "Thumb", "Index", "Middle", "Ring", "Little" })
                foreach (var side in new[] { "Left", "Right" })
                    for (int k = 1; k <= 3; k++) Set($"{side}Hand.{finger}.{k} Stretched", -0.35f);
            pose.bodyPosition = new Vector3(0f, pose.bodyPosition.y, 0f);
            pose.bodyRotation = Quaternion.identity;
            h.SetHumanPose(ref pose);
            h.Dispose();
        }

        // URP materials made from each model's own textures, matched by material name ("Std_Skin_Head" ->
        // Std_Skin_Head_Diffuse / _Normal). Hair, lashes and brows clip their alpha; eye shadow layers are hidden.
        static void Materials(GameObject go, Body b)
        {
            string texDir = Path.GetDirectoryName(b.model).Replace('\\', '/') + "/Textures/";
            var files = Directory.Exists(texDir) ? Directory.GetFiles(texDir).Where(f => !f.EndsWith(".meta")).Select(Path.GetFileName).ToArray() : new string[0];
            string model = Path.GetFileNameWithoutExtension(b.model);
            var cache = new Dictionary<string, Material>();
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                bool hide = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    string n = mats[i] != null ? mats[i].name : r.name;
                    string low = n.ToLowerInvariant();
                    if (low.Contains("occlusion") || low.Contains("tearline")) { hide = true; continue; }
                    string key = model + "_" + n;
                    if (!cache.TryGetValue(key, out var m)) cache[key] = m = Make(key, n, texDir, files, b);
                    mats[i] = m;
                }
                r.sharedMaterials = mats;
                if (hide && mats.Length == 1) r.enabled = false;
            }
        }

        static Material Make(string key, string matName, string texDir, string[] files, Body b)
        {
            string low = matName.ToLowerInvariant();
            // Name fixes for the survivor model (its texture names don't follow its material names).
            string look = low switch
            {
                "male_generic" => "young_lightskinned_female_diffuse2",
                "low-poly" => "brown_eye",
                "teeth_base" => "teeth",
                "eyebrow012" => "eyebrow012",
                "skeleton" => "skeleton_c",
                _ => low,
            };
            string Find(params string[] suffixes)
            {
                foreach (var s in suffixes)
                {
                    var f = files.FirstOrDefault(x => Path.GetFileNameWithoutExtension(x).ToLowerInvariant() == look + s);
                    if (f != null) return texDir + f;
                }
                return null;
            }
            string albedo = Find("_diffuse", "", "_diffuse2", "_base_color");
            string normal = Find("_normal", "_n") ?? (look == "skeleton_c" ? texDir + "Skeleton_n.png" : null);
            bool cut = low.Contains("hair") || low.Contains("transparency") || low.Contains("eyelash") || low.Contains("eyebrow") || low.Contains("scalp") || low == "short01";
            bool skin = low.Contains("skin") || low == "male_generic" || low == "skeleton" || low.Contains("nails");

            var mat = WorldAssets.Get("M_Body_" + key.Replace(' ', '_'), Color.white, skin ? 0.25f : 0.15f, 0f);
            var tex = albedo != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(albedo) : null;
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", skin ? b.tint : Color.Lerp(b.tint, Color.white, 0.4f));
            var nt = normal != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(normal) : null;
            if (nt != null)
            {
                var ti = AssetImporter.GetAtPath(normal) as TextureImporter;
                if (ti != null && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; ti.SaveAndReimport(); }
                mat.SetTexture("_BumpMap", nt); mat.EnableKeyword("_NORMALMAP");
            }
            else { mat.SetTexture("_BumpMap", null); mat.DisableKeyword("_NORMALMAP"); }
            mat.SetFloat("_AlphaClip", cut ? 1f : 0f);
            mat.SetFloat("_Cutoff", 0.35f);
            if (cut) { mat.EnableKeyword("_ALPHATEST_ON"); mat.SetFloat("_Cull", 0f); } else { mat.DisableKeyword("_ALPHATEST_ON"); mat.SetFloat("_Cull", 2f); }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ---------------------------------------------------------------- generators

        static int Generators()
        {
            int n = 0;
            // No generator at the abandoned camp any more (play-test): its marker stays hidden (the skeleton and the
            // scrap bag are placed by it), the model from earlier builds goes.
            var camp = GameObject.Find("Generator_Broken");
            if (camp != null)
            {
                var oldCamp = camp.transform.parent != null ? camp.transform.parent.Find("Model_Generator_Generator_Broken") : null;
                if (oldCamp != null) Object.DestroyImmediate(oldCamp.gameObject);
            }
            // The church generator beside the solar panel (Act IV): runs once started.
            var solar = GameObject.Find("SolarGenerator_CablePuzzle");
            if (solar != null && Generator(solar.transform, "Model_Generator", 2.0f, false, 200f, Subject22.World.BunkerPower.GeneratorFlag, new Vector3(-2.4f, 0f, 1.6f)))
            {
                n++;
                var model = solar.transform.parent.Find("Model_Generator_SolarGenerator_CablePuzzle");
                var point = solar.transform.Find("Interact_CableConnector");
                if (model != null && point != null)
                {
                    var b = RenderBounds(model.gameObject);
                    point.position = b.center;
                    model.SetParent(point, true);
                }
                // The solar set's grey-box battery box read as "the generator" (a black box): hidden.
                var box = solar.transform.Find("Battery_Box");
                if (box != null)
                {
                    foreach (var r in box.GetComponentsInChildren<Renderer>()) r.enabled = false;
                    foreach (var c in box.GetComponentsInChildren<Collider>()) c.enabled = false;
                }
            }
            return n;
        }

        static bool Generator(Transform host, string name, float length, bool red, float yaw, string runFlag, Vector3 offset = default)
        {
            var oldInside = host.Find(name);   // first version put it inside the (unevenly scaled) marker
            if (oldInside != null) Object.DestroyImmediate(oldInside.gameObject);
            name = name + "_" + host.name;
            foreach (var t in host.GetComponentsInChildren<Transform>(true))   // last run's, under its interact point
                if (t != null && t.name == name) Object.DestroyImmediate(t.gameObject);
            var root = host.parent != null ? host.parent : host;
            var old = root.Find(name);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Environment/Generator/Generator.fbx");
            if (prefab == null) return false;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.name = name;
            var native = go.transform.localRotation;   // the FBX root's own turn (Blender Z-up to Unity Y-up)
            go.transform.SetParent(root, false);
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * native;
            go.transform.localScale = Vector3.one;
            var mat = GeneratorMaterial(red);
            foreach (var r in go.GetComponentsInChildren<Renderer>()) r.sharedMaterial = mat;
            var b = RenderBounds(go);
            float longest = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            if (longest > 1e-4f) go.transform.localScale = Vector3.one * (length / longest) / Mathf.Max(1e-4f, root.lossyScale.x);
            b = RenderBounds(go);
            var spot = host.position + offset;
            // The host's own colliders (the "Start the generator" point's aim sphere, left where the last model stood)
            // would be found as the ground: the rebuilt generator then sat on top of it (Verify: "floats").
            var hostCols = new List<Collider>();
            foreach (var c in host.GetComponentsInChildren<Collider>()) if (c.enabled) { c.enabled = false; hostCols.Add(c); }
            Physics.SyncTransforms();
            float floor = Floor(spot);
            foreach (var c in hostCols) c.enabled = true;
            go.transform.position += new Vector3(spot.x - b.center.x, floor - b.min.y, spot.z - b.center.z);
            b = RenderBounds(go);
            var col = go.AddComponent<BoxCollider>();
            col.center = go.transform.InverseTransformPoint(b.center);
            var s = go.transform.InverseTransformVector(b.size);
            col.size = new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
            if (!string.IsNullOrEmpty(runFlag))
            {
                var snd = new GameObject("Snd_Generator");
                snd.transform.SetParent(go.transform, false);
                snd.transform.position = b.center;
                snd.AddComponent<AudioSource>();
                var loop = snd.AddComponent<Subject22.Audio.FlagLoop>();
                loop.flag = runFlag;
                loop.bankKey = "World.Generator";
            }
            return true;
        }

        static Material GeneratorMaterial(bool red)
        {
            string p = "Assets/Environment/Generator/Textures/Generator_" + (red ? "RED_" : "");
            var mat = WorldAssets.Get("M_Generator" + (red ? "_Rusty" : ""), Color.white, 0.35f, 0.6f);
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(p + "BaseColor.png"));
            var n = AssetDatabase.LoadAssetAtPath<Texture2D>(p + "Normal.png");
            if (n != null)
            {
                var ti = AssetImporter.GetAtPath(p + "Normal.png") as TextureImporter;
                if (ti != null && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; ti.SaveAndReimport(); }
                mat.SetTexture("_BumpMap", n); mat.EnableKeyword("_NORMALMAP");
            }
            var ao = AssetDatabase.LoadAssetAtPath<Texture2D>(p + "AO.png");
            if (ao != null) { mat.SetTexture("_OcclusionMap", ao); mat.EnableKeyword("_OCCLUSIONMAP"); }
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
