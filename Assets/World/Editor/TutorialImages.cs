using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Subject22.World
{
    /// <summary>
    /// Renders the example pictures for the tutorial cards (UI/TutorialCards) from the generated world, into
    /// Assets/_Project/Resources/Tutorials/*.png (640 x 400). Each picture frames a named object: the camera tries
    /// eight sides at the given distance and height and takes the first with a clear view and its eye above ground.
    /// Run after step 6: Subject 22 > Capture Tutorial Images. Safe to run again (overwrites).
    /// </summary>
    public static class TutorialImages
    {
        const string Dir = "Assets/_Project/Resources/Tutorials/";
        const int W = 640, H = 400;

        struct Shot
        {
            public string file, target; public Vector3? at; public float dist, height, look; public bool lamp;
        }

        static Shot T(string file, string target, float dist, float height, float look = 0f, bool lamp = false) =>
            new Shot { file = file, target = target, dist = dist, height = height, look = look, lamp = lamp };
        static Shot P(string file, Vector3 at, float dist, float height, float look = 0f) =>
            new Shot { file = file, at = at, dist = dist, height = height, look = look };

        static readonly Shot[] Shots =
        {
            P("tut_woods", WorldLayout.WoodsCenter + new Vector3(12f, 0f, -14f), 14f, 1.0f, 1.2f),
            T("tut_vault", "Ruin_A", 9f, 1.6f, 0.5f),
            T("tut_cliff", "Zone_CliffEdge_ActI_Reveal", 6f, 1.7f, -1f),
            T("tut_dog", "Creature_MutatedDog", 4.5f, 1.2f, 0.3f),
            T("tut_wolf", "Creature_WhiteWolf", 5f, 1.4f, 0.4f),
            T("tut_bear", "Creature_BearBoss", 7f, 1.8f, 0.8f),
            T("tut_radpond", "Water_RadioactivePond", 14f, 4f),
            T("tut_radpool", "RadPool_0", 8f, 2.5f),
            T("tut_cave", "Marker_CaveMouth_Entrance", 9f, 1.8f),
            P("tut_lake", WorldLayout.GreatLakeCenter, 30f, 3f),
            T("tut_lake2", "Dock_Deck", 14f, 1.2f, -0.5f),
            T("tut_dock", "Dock_Deck", 9f, 2.2f),
            T("tut_boat", "Boat_ActIV", 6f, 2.4f),
            T("tut_crate", "OrganizerLootBox_0", 2.6f, 1.5f, 0f, true),
            T("tut_can", "Food_Cans", 0.9f, 0.6f, 0f, true),
            T("tut_bag", "Loot_Bag_5Scrap_15Wires", 2.5f, 1.4f, 0f, true),
            T("tut_bed", "FG_Prop_Bed_A", 3f, 1.6f, 0f, true),
            T("tut_campfire", "Campsite2_RockShelter", 7f, 2f),
            T("tut_antenna", "Interact_AntennaJunction", 4f, 1.2f),
        };

        [MenuItem("Subject 22/Capture Tutorial Images", priority = 210)]
        public static void CaptureMenu() => Debug.Log(Capture());

        public static string Capture()
        {
            Directory.CreateDirectory(Dir);
            Physics.SyncTransforms();
            var made = new List<string>();
            var missed = new List<string>();
            foreach (var s in Shots)
            {
                if (!Frame(s, out var eye, out var look)) { missed.Add(s.file); continue; }
                Render(s, eye, look);
                made.Add(s.file);
            }
            AssetDatabase.Refresh();
            foreach (var f in made)
            {
                var imp = AssetImporter.GetAtPath(Dir + f + ".png") as TextureImporter;
                if (imp == null) continue;
                imp.mipmapEnabled = false;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.npotScale = TextureImporterNPOTScale.None;
                imp.textureCompression = TextureImporterCompression.CompressedHQ;
                imp.SaveAndReimport();
            }
            return $"TutorialImages: {made.Count} pictures" + (missed.Count > 0 ? ", missing targets: " + string.Join(", ", missed) : "");
        }

        static Transform FindAny(string name)
        {
            var go = GameObject.Find(name);
            if (go != null) return go.transform;
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (t.name.StartsWith(name)) return t;
            return null;
        }

        static bool Frame(Shot s, out Vector3 eye, out Vector3 look)
        {
            eye = look = Vector3.zero;
            Bounds b;
            Transform t = null;
            if (s.at.HasValue)
            {
                var p = s.at.Value;
                p.y = Ground(p) + 0.5f;
                b = new Bounds(p, Vector3.one);
            }
            else
            {
                t = FindAny(s.target);
                if (t == null) return false;
                // Food_Cans is a group: frame its first can.
                if (t.childCount > 0 && t.GetComponent<Renderer>() == null && t.name == "Food_Cans") t = t.GetChild(0);
                b = Bounds(t);
            }
            look = b.center + Vector3.up * s.look;
            for (int k = 0; k < 8; k++)
            {
                float a = k * 45f * Mathf.Deg2Rad + 0.4f;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var e = b.center + dir * (s.dist + b.extents.magnitude * 0.5f);
                float g = Ground(e);
                e.y = Mathf.Max(b.min.y, g) + s.height;
                if (g > e.y - 0.4f) continue;   // eye under or at ground
                if (Physics.Linecast(e, look, out var hit, ~0, QueryTriggerInteraction.Ignore))
                    if (t == null || !(hit.transform == t || hit.transform.IsChildOf(t) || t.IsChildOf(hit.transform)))
                        if ((hit.point - look).magnitude > 1.2f) continue;
                eye = e;
                return true;
            }
            eye = b.center + new Vector3(s.dist, s.height + 1f, 0f);
            return true;
        }

        static float Ground(Vector3 p)
        {
            float best = float.MinValue;
            foreach (var terr in Terrain.activeTerrains)
            {
                var tp = terr.transform.position; var ts = terr.terrainData.size;
                if (p.x < tp.x || p.z < tp.z || p.x > tp.x + ts.x || p.z > tp.z + ts.z) continue;
                best = Mathf.Max(best, terr.SampleHeight(p) + tp.y);
            }
            return best == float.MinValue ? p.y - 2f : best;
        }

        static Bounds Bounds(Transform t)
        {
            // Solid renderers only: particle systems (fog, sparkles) have huge bounds.
            bool any = false;
            var b = new Bounds(t.position, Vector3.one);
            foreach (var r in t.GetComponentsInChildren<Renderer>())
            {
                if (r is ParticleSystemRenderer) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            return b;
        }

        static void Render(Shot s, Vector3 eye, Vector3 look)
        {
            var go = new GameObject("__tutcam");
            try
            {
                var cam = go.AddComponent<Camera>();
                cam.fieldOfView = 55f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 3000f;
                go.transform.position = eye;
                go.transform.LookAt(look);
                if (s.lamp)
                {
                    var l = go.AddComponent<Light>();
                    l.type = LightType.Point; l.range = 12f; l.intensity = 6f; l.color = new Color(1f, 0.9f, 0.75f); l.shadows = LightShadows.None;
                }
                var rt = new RenderTexture(W, H, 24);
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                tex.Apply();
                RenderTexture.active = null;
                cam.targetTexture = null;
                File.WriteAllBytes(Dir + s.file + ".png", tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                Object.DestroyImmediate(rt);
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
