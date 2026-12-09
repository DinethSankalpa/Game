using System.Collections.Generic;
using System.Linq;
using Subject22.Items;
using Subject22.Story;
using UnityEditor;
using UnityEngine;

namespace Subject22.World
{
    /// <summary>
    /// The lighthouse isle for the new Act VII (9 Dec: a big signal fire on the gallery, no water lens). Step 6:
    /// - <see cref="Gallery"/> (before PlayableBuilder): puts the gallery markers on the real lighthouse's deck ring
    ///   (79.6 m; step 4 had left them on the lamp room's dome), so the rope, camp and toolbox follow.
    /// - <see cref="Build"/> (after it): the wire fence panels on the grey-box fence, the gate leaf with its padlock
    ///   (crowbar), the gallery interaction points, the fire pit (hidden until built) with its big fire and blazing
    ///   sound, 11 log piles (10 wood each) and 6 scrap piles (10 scrap each) across the isle that unlock once the
    ///   lamp is smashed, and the LighthouseEnding that runs it all.
    /// Models: Assets/Environment/Props (FirePit, Logs, Fence, Padlock). Safe to run again.
    /// </summary>
    public static class LighthouseBuilder
    {
        // The deck ring of Model_LightHouse_A (probed): lamp room glass at 2.8 m, rail at ~5.8 m.
        static Vector2 _c = new Vector2(425.4f, 256.6f);
        const float RIn = 2.9f, ROut = 5.6f;
        const string P = "Assets/Environment/Props/";

        static Transform Zone => GameObject.Find("Zone09_LighthouseCompound")?.transform;

        /// <summary>The far island's lighthouse, as an angle round the tower (0 = +z, clockwise).</summary>
        static float FarAngle()
        {
            var far = GameObject.Find("Distant_Lighthouse_Beacon");
            if (far == null) return 72f;
            var d = new Vector2(far.transform.position.x - _c.x, far.transform.position.z - _c.y);
            return Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;
        }

        static Vector3 Ring(float angle, float r, float up = 0f)
        {
            var p = new Vector3(_c.x + Mathf.Sin(angle * Mathf.Deg2Rad) * r, 82f, _c.y + Mathf.Cos(angle * Mathf.Deg2Rad) * r);
            float y = Physics.Raycast(p, Vector3.down, out var h, 6f, ~0, QueryTriggerInteraction.Ignore) ? h.point.y : 79.6f;
            return new Vector3(p.x, y + up, p.z);
        }

        public static string Gallery()
        {
            var z = Zone;
            var lh = z != null ? z.Find("Model_LightHouse_A") : null;
            if (z == null || lh == null) return "LighthouseBuilder: no lighthouse";
            // Last run's points, pit and sleeping bag would stop the floor rays above the deck: clear them first.
            var oldBeacon = z.Find("Lighthouse_Beacon");
            if (oldBeacon != null) Object.DestroyImmediate(oldBeacon.gameObject);
            var bedOld = z.Find("Campsite4_Bedroll")?.Find("SleepingBag");
            if (bedOld != null) Object.DestroyImmediate(bedOld.gameObject);
            // The markers' own colliders (the crate's, from the last run) would catch the floor rays too: each rebuild set
            // the crate on top of itself, a little higher every time (Verify: "not on the gallery deck"). Off while placing.
            var markers = new[] { "Pickup_Binoculars", "Campsite4_Bedroll", "Crate_10_Batteries", "SignalFire_GlassLens_Point", "Grapple_Anchor_Top" };
            var off = new System.Collections.Generic.List<Collider>();
            foreach (var n in markers)
            {
                var m = z.Find(n);
                if (m != null) foreach (var c in m.GetComponentsInChildren<Collider>()) if (c.enabled) { c.enabled = false; off.Add(c); }
            }
            Physics.SyncTransforms();
            float far = FarAngle();
            Move(z, "Pickup_Binoculars", Ring(far - 14f, 4.4f, 0.05f));
            Move(z, "Campsite4_Bedroll", Ring(far + 180f, 4.3f, 0.05f));
            Move(z, "Crate_10_Batteries", Ring(far + 240f, 4.4f, 0.05f));
            Move(z, "SignalFire_GlassLens_Point", Ring(far + 80f, 4.25f, 0f));
            Move(z, "Grapple_Anchor_Top", Ring(far - 55f, ROut - 0.1f, 1.0f));
            foreach (var c in off) c.enabled = true;
            Physics.SyncTransforms();
            return "LighthouseBuilder: gallery markers on the deck";
        }

        static void Move(Transform z, string name, Vector3 at)
        {
            var m = z.Find(name);
            if (m != null) m.position = at;
        }

        public static string Build()
        {
            var z = Zone;
            if (z == null) return "LighthouseBuilder: no lighthouse";
            Physics.SyncTransforms();
            var old = z.Find("Lighthouse_Beacon");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var root = new GameObject("Lighthouse_Beacon").transform;
            root.SetParent(z, true);
            var end = root.gameObject.AddComponent<LighthouseEnding>();

            int fences = Fence(z);
            Gate(z, root, end);
            float far = FarAngle();
            end.scopePoint = Point(root, "Point_Binoculars", Ring(far, ROut - 0.3f, 1.2f), 0.35f);
            end.lampPoint = Point(root, "Point_Lamp", Ring(far + 20f, RIn + 0.15f, 1.3f), 0.4f);
            // The sleep point at the bag's head (the camp's fast-travel arrival is the bedroll spot itself).
            end.bedPoint = z.Find("Campsite4_Bedroll") is Transform bed
                ? Point(root, "Point_Sleep", Ring(far + 180f - 14f, 4.3f, 0.25f), 0.3f) : null;
            var pitAt = z.Find("SignalFire_GlassLens_Point")?.position ?? Ring(far + 80f, 4.25f);
            end.pitPoint = Point(root, "Point_FirePit", pitAt + Vector3.up * 0.4f, 0.6f);
            Pit(root, end, pitAt);
            LampShards(root, end, Ring(far + 20f, RIn + 0.3f, 1.6f));

            var far3 = GameObject.Find("Distant_Lighthouse_Beacon");
            end.farBeacon = far3 != null ? far3.GetComponent<BeaconBlink>() : null;
            if (end.farBeacon != null) { end.farBeacon.enabledOnStart = false; EditorUtility.SetDirty(end.farBeacon); }
            end.wood = Item("Wood"); end.scrap = Item("ScrapMetal"); end.lighter = Item("Lighter");
            end.crowbar = Item("Crowbar"); end.binoculars = Item("Binoculars");
            var sfx = new GameObject("Sfx").AddComponent<AudioSource>();
            sfx.transform.SetParent(root, false); sfx.spatialBlend = 0f; sfx.playOnAwake = false;
            end.sfx = sfx;

            Heli(root, end);
            int piles = Piles(z);
            EditorUtility.SetDirty(end);
            return $"LighthouseBuilder: {fences} fence panels, gate + padlock, gallery points, fire pit, {piles} wood/scrap piles";
        }

        static ItemDefinition Item(string asset) => AssetDatabase.LoadAssetAtPath<ItemDefinition>("Assets/_Project/Data/Items/" + asset + ".asset");

        static Transform Point(Transform root, string name, Vector3 at, float radius)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.position = at;
            var c = go.AddComponent<SphereCollider>();
            c.radius = radius;   // solid (the interaction ray ignores triggers); small enough not to block the deck
            return go.transform;
        }

        // ---------------------------------------------------------------- fence and gate

        static GameObject Model(string path, Transform parent, string name)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.name = name;
            // Never keep a model's own lights or cameras (the log pile came with a 100000-lux sun).
            foreach (var l in go.GetComponentsInChildren<Light>(true)) Object.DestroyImmediate(l.gameObject);
            foreach (var c in go.GetComponentsInChildren<Camera>(true)) Object.DestroyImmediate(c.gameObject);
            // The log model holds a high- and a low-detail copy on top of each other: keep the low one.
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                if (r.sharedMaterials.Any(m => m != null && m.name.EndsWith("_HP"))) Object.DestroyImmediate(r.gameObject);
            var native = go.transform.localRotation;
            go.transform.SetParent(parent, false);
            go.transform.localRotation = native;
            return go;
        }

        static Material FenceMat()
        {
            var m = WorldAssets.Get("M_Prop_WireFence", Color.white, 0.3f, 0.6f);
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(P + "Fence/WireFence_BaseColorAlpha.png"));
            Normal(m, P + "Fence/WireFence_Normal.png");
            m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", 0.4f); m.EnableKeyword("_ALPHATEST_ON"); m.SetFloat("_Cull", 0f);
            EditorUtility.SetDirty(m);
            return m;
        }

        static void Normal(Material m, string path)
        {
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (t == null) return;
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti != null && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; ti.SaveAndReimport(); }
            m.SetTexture("_BumpMap", t); m.EnableKeyword("_NORMALMAP");
        }

        /// <summary>A wire fence panel (the model is 13.6 x 5 m, long along x) stretched over a grey-box segment.</summary>
        static GameObject Panel(Transform parent, string name, Vector3 centre, Vector3 along, float length, float height, float groundY, Material mat)
        {
            var go = Model(P + "Fence/WireFence.fbx", parent, name);
            if (go == null) return null;
            foreach (var r in go.GetComponentsInChildren<Renderer>()) { r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
            go.transform.rotation = Quaternion.LookRotation(Vector3.Cross(along, Vector3.up), Vector3.up);
            go.transform.localScale = new Vector3(length / 13.6f, height / 5.02f, 1f);
            var b = PrefabDressing.Bounds(go);
            go.transform.position += new Vector3(centre.x - b.center.x, groundY - b.min.y, centre.z - b.center.z);
            return go;
        }

        static int Fence(Transform z)
        {
            var mat = FenceMat();
            int n = 0;
            foreach (Transform seg in z)
            {
                if (!seg.name.StartsWith("Fence_")) continue;
                var old = seg.Find("Model");
                if (old != null) Object.DestroyImmediate(old.gameObject);
                var mr = seg.GetComponent<MeshRenderer>();
                if (mr == null) continue;
                mr.enabled = false;   // keep the grey box's collider as the fence's
                var along = seg.right; along.y = 0f; along.Normalize();
                float len = seg.lossyScale.x;
                var p = Panel(seg, "Model", seg.position, along, len + 0.15f, 2.4f, seg.GetComponent<Renderer>().bounds.min.y, mat);
                if (p != null) n++;
            }
            return n;
        }

        static void Gate(Transform z, Transform root, LighthouseEnding end)
        {
            var gate = z.Find("Gate_Locked_CrowbarT1");
            if (gate == null) return;
            // The double gate step 8 builds (PlayableBuilder.AddLighthouseGate: crowbar, flag act7_lighthouse_gate_open)
            // is the real gate: only hang the padlock where its two leaves meet, on the right leaf so it swings with it.
            var right = z.Find("Gate_Hinge_R");
            if (right != null)
            {
                var oldLock = right.Find("Padlock");
                if (oldLock != null) Object.DestroyImmediate(oldLock.gameObject);
                var outward2 = gate.position - z.position; outward2.y = 0f; outward2.Normalize();
                var ground2 = gate.position.y - gate.lossyScale.y * 0.5f;
                var at2 = new Vector3(gate.position.x, ground2 + 1.05f, gate.position.z) + outward2 * 0.12f
                        + (right.position - gate.position).normalized * 0.18f;
                end.padlock = Padlock(right, at2, outward2);
                end.gateLeaf = null; end.gatePoint = null;
                return;
            }
            var mr = gate.GetComponent<MeshRenderer>(); if (mr != null) mr.enabled = false;
            var col = gate.GetComponent<Collider>(); if (col != null) col.enabled = false;   // the leaf blocks instead
            var along = gate.right; along.y = 0f; along.Normalize();
            float len = gate.lossyScale.x, groundY = mr != null ? mr.bounds.min.y : gate.position.y - 1.2f;
            // The hinge at one end; the leaf hangs from it.
            var hinge = new GameObject("Gate_Hinge").transform;
            hinge.SetParent(root, false);
            hinge.position = new Vector3(gate.position.x, groundY, gate.position.z) - along * len * 0.5f;
            hinge.rotation = Quaternion.LookRotation(along, Vector3.up);
            var leaf = Panel(hinge, "Gate_Leaf", new Vector3(gate.position.x, 0f, gate.position.z), along, len - 0.1f, 2.3f, groundY, FenceMat());
            if (leaf != null)
            {
                var b = PrefabDressing.Bounds(leaf);
                var bc = leaf.AddComponent<BoxCollider>();
                bc.center = leaf.transform.InverseTransformPoint(b.center);
                var s = leaf.transform.InverseTransformVector(new Vector3(b.size.x, b.size.y, Mathf.Max(b.size.z, 0.2f)));
                bc.size = new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Max(Mathf.Abs(s.z), 0.2f));
            }
            end.gateLeaf = hinge;
            // The padlock on the free end, at waist height, on the outside.
            var outward = Vector3.Cross(along, Vector3.up);
            if (Vector3.Dot(outward, gate.position - z.position) < 0f) outward = -outward;
            var lockAt = hinge.position + along * (len - 0.25f) + Vector3.up * 1.05f + outward * 0.12f;
            end.padlock = Padlock(hinge, lockAt, outward);
            end.gatePoint = Point(hinge, "Point_Padlock", lockAt + outward * 0.15f, 0.35f);
        }

        static Transform Padlock(Transform parent, Vector3 at, Vector3 outward)
        {
            var pl = Model(P + "Padlock/Padlock.fbx", parent, "Padlock");
            if (pl == null) return null;
            var m = WorldAssets.Get("M_Prop_Padlock", Color.white, 0.5f, 0.9f);
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(P + "Padlock/Padlock_AlbedoTransparency.png"));
            Normal(m, P + "Padlock/Padlock_Normal.png");
            EditorUtility.SetDirty(m);
            foreach (var r in pl.GetComponentsInChildren<Renderer>()) r.sharedMaterial = m;
            pl.transform.localScale = Vector3.one * 2.2f / Mathf.Max(1e-4f, parent.lossyScale.x);   // a big shackle on a big gate
            pl.transform.rotation = Quaternion.LookRotation(outward, Vector3.up) * pl.transform.localRotation;
            pl.transform.position = at;
            return pl.transform;
        }

        // ---------------------------------------------------------------- the fire pit

        static void Pit(Transform root, LighthouseEnding end, Vector3 at)
        {
            var holder = new GameObject("FirePit").transform;
            holder.SetParent(root, false);
            holder.position = at;
            var pit = Model(P + "FirePit/FirePit.fbx", holder, "FirePit_Model");
            if (pit != null)
            {
                var m = WorldAssets.Get("M_Prop_FirePit", Color.white, 0.2f, 0.3f);
                m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(P + "FirePit/FirePit_BaseColor.jpg"));
                EditorUtility.SetDirty(m);
                foreach (var r in pit.GetComponentsInChildren<Renderer>()) r.sharedMaterial = m;
                var b = PrefabDressing.Bounds(pit);
                float s = 1.8f / Mathf.Max(b.size.x, b.size.z);
                pit.transform.localScale = pit.transform.localScale * s;
                b = PrefabDressing.Bounds(pit);
                pit.transform.position += new Vector3(at.x - b.center.x, at.y - b.min.y, at.z - b.center.z);
                b = PrefabDressing.Bounds(pit);
                var c = pit.AddComponent<BoxCollider>();
                c.center = pit.transform.InverseTransformPoint(b.center);
                var sz = pit.transform.InverseTransformVector(b.size);
                c.size = new Vector3(Mathf.Abs(sz.x), Mathf.Abs(sz.y), Mathf.Abs(sz.z));
                // Firewood leaning together in the pit, ready to light.
                Firewood(holder, new Vector3(at.x, b.min.y + 0.1f, at.z), true);
            }
            end.pit = holder.gameObject;

            // The fire: the campfire's flames and embers, a lot bigger, a strong flickering light, the blazing sound.
            var fire = new GameObject("Fire").transform;
            fire.SetParent(holder, false);
            fire.position = at + Vector3.up * 0.3f;
            var flames = CreatureLook.NewSystem(fire, "Flames", Vector3.zero);
            flames.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);   // a cone pointing up: the flames rise, they don't spread
            var fm = flames.main;
            fm.loop = true; fm.prewarm = true; fm.playOnAwake = true; fm.duration = 2f;
            fm.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.6f);
            fm.startSpeed = new ParticleSystem.MinMaxCurve(1.6f, 3.2f);
            fm.startSize = new ParticleSystem.MinMaxCurve(0.7f, 1.5f);
            fm.startRotation = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
            fm.startColor = new ParticleSystem.MinMaxGradient(new Color(1.5f, 0.95f, 0.5f, 0.95f), new Color(1.3f, 0.55f, 0.2f, 0.85f));
            fm.maxParticles = 160; fm.simulationSpace = ParticleSystemSimulationSpace.World;
            var fe = flames.emission; fe.rateOverTime = 70f;
            var fs = flames.shape; fs.shapeType = ParticleSystemShapeType.Cone; fs.angle = 8f; fs.radius = 0.38f;
            var fz = flames.sizeOverLifetime; fz.enabled = true; fz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.15f));
            var fc = flames.colorOverLifetime; fc.enabled = true; fc.color = CreatureLook.Fade(0.08f, 0.55f);
            var fr = flames.GetComponent<ParticleSystemRenderer>();
            fr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/World/FX/M_FX_CampfireFlames.mat")
                                ?? CreatureLook.ParticleMaterial("M_FX_BigFire", CreatureLook.FogTexture(), true);
            fr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var embers = CreatureLook.NewSystem(fire, "Embers", Vector3.up * 0.4f);
            embers.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var em = embers.main;
            em.loop = true; em.prewarm = true; em.playOnAwake = true;
            em.startLifetime = new ParticleSystem.MinMaxCurve(2f, 4f);
            em.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 3.5f);
            em.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.07f);
            em.startColor = new ParticleSystem.MinMaxGradient(new Color(2.4f, 1.1f, 0.3f), new Color(2f, 0.6f, 0.15f));
            em.gravityModifier = -0.12f; em.maxParticles = 200; em.simulationSpace = ParticleSystemSimulationSpace.World;
            var ee = embers.emission; ee.rateOverTime = 50f;
            var es = embers.shape; es.shapeType = ParticleSystemShapeType.Cone; es.angle = 20f; es.radius = 0.4f;
            var ec = embers.colorOverLifetime; ec.enabled = true; ec.color = CreatureLook.Fade(0.05f, 0.5f);
            var er = embers.GetComponent<ParticleSystemRenderer>();
            er.sharedMaterial = CreatureLook.ParticleMaterial("M_FX_Ember", CreatureLook.DotTexture(), true);
            er.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var smoke = CreatureLook.NewSystem(fire, "Smoke", Vector3.up * 2.2f);
            var sm = smoke.main;
            sm.loop = true; sm.prewarm = true; sm.playOnAwake = true;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(5f, 8f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 3f);
            sm.startSize = new ParticleSystem.MinMaxCurve(2f, 4f);
            sm.startColor = new Color(0.18f, 0.17f, 0.16f, 0.45f);
            sm.maxParticles = 80; sm.simulationSpace = ParticleSystemSimulationSpace.World;
            var se = smoke.emission; se.rateOverTime = 8f;
            var sz2 = smoke.sizeOverLifetime; sz2.enabled = true; sz2.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.4f));
            var sc = smoke.colorOverLifetime; sc.enabled = true; sc.color = CreatureLook.Fade(0.1f, 0.4f);
            var sr = smoke.GetComponent<ParticleSystemRenderer>();
            sr.sharedMaterial = CreatureLook.ParticleMaterial("M_FX_FogPuff", CreatureLook.FogTexture(), false);
            sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var lg = new GameObject("FireLight");
            lg.transform.SetParent(fire, false);
            lg.transform.localPosition = Vector3.up * 1.2f;
            var l = lg.AddComponent<Light>();
            l.type = LightType.Point; l.color = new Color(1f, 0.55f, 0.22f); l.range = 40f; l.intensity = 8f; l.shadows = LightShadows.Soft;
            lg.AddComponent<FireFlicker>();

            var snd = new GameObject("Snd_Fire");
            snd.transform.SetParent(fire, false);
            var a = snd.AddComponent<AudioSource>();
            a.loop = true; a.playOnAwake = false; a.spatialBlend = 1f; a.minDistance = 3f; a.maxDistance = 60f;
            a.rolloffMode = AudioRolloffMode.Linear; a.volume = 0.9f;
            a.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Sounds/Fire_Blazing.mp3");
            end.fireAudio = a;
            fire.gameObject.SetActive(false);
            end.fire = fire.gameObject;
            holder.gameObject.SetActive(false);   // built in Act VII
        }

        /// <summary>
        /// Firewood: split logs stacked in a low pile (3-2-1) on the ground, or leaning together like a tepee in the
        /// fire pit. Plain cylinders with a bark colour; the downloaded "well logs" model read as a building.
        /// </summary>
        static void Firewood(Transform parent, Vector3 at, bool tepee)
        {
            var bark = WorldAssets.Get("M_Prop_Firewood", new Color(0.33f, 0.23f, 0.15f), 0.1f, 0f);
            var root = new GameObject("Firewood").transform;
            root.SetParent(parent, true);
            root.position = at;
            root.rotation = Quaternion.Euler(0f, at.x * 13f % 360f, 0f);
            void Log(Vector3 local, Vector3 euler, float length, float radius)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Object.DestroyImmediate(g.GetComponent<Collider>());
                g.name = "Log";
                g.transform.SetParent(root, false);
                g.transform.localPosition = local;
                g.transform.localRotation = Quaternion.Euler(euler);
                g.transform.localScale = new Vector3(radius * 2f, length * 0.5f, radius * 2f);
                g.GetComponent<Renderer>().sharedMaterial = bark;
            }
            if (tepee)
            {
                for (int k = 0; k < 7; k++)
                {
                    float a = k / 7f * 360f;
                    var dir = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
                    Log(dir * 0.22f + Vector3.up * 0.32f, Quaternion.LookRotation(dir).eulerAngles + new Vector3(-62f + 90f, 0f, 0f), 0.75f, 0.06f);
                }
                return;
            }
            int[] rows = { 3, 2, 1 };
            float r = 0.11f;
            for (int row = 0; row < rows.Length; row++)
                for (int k = 0; k < rows[row]; k++)
                {
                    float x = (k - (rows[row] - 1) * 0.5f) * r * 2.05f;
                    Log(new Vector3(x, r + row * r * 1.75f, 0f), new Vector3(90f, (k * 7f) % 10f - 5f, 0f), 1.2f + (k % 2) * 0.1f, r);
                }
        }

        /// <summary>
        /// The rescue helicopter (3dmodels/PZL_W3_Sokol_.fbx): rescue red and white, scaled to a real Sokol (15 m rotor),
        /// rotors on pivots at their centres so they spin true, a searchlight, the far and near rotor sounds.
        /// Hidden until LighthouseEnding flies it in.
        /// </summary>
        static void Heli(Transform root, LighthouseEnding end)
        {
            var go = Model(P + "Helicopter/Helicopter.fbx", root, "Rescue_Helicopter");
            if (go == null) return;
            foreach (Transform t in go.transform.Cast<Transform>().ToArray())
                if (t.name == "podloze" || t.name == "Camera") Object.DestroyImmediate(t.gameObject);   // its ground plane and camera
            var col = new Dictionary<string, Material>
            {
                { "standard", WorldAssets.Get("M_Heli_White", new Color(0.86f, 0.86f, 0.83f), 0.45f, 0.1f) },
                { "white", WorldAssets.Get("M_Heli_White", new Color(0.86f, 0.86f, 0.83f), 0.45f, 0.1f) },
                { "red", WorldAssets.Get("M_Heli_Red", new Color(0.72f, 0.08f, 0.06f), 0.5f, 0.1f) },
                { "yellow", WorldAssets.Get("M_Heli_Yellow", new Color(0.92f, 0.72f, 0.08f), 0.5f, 0.1f) },
                { "metalic", WorldAssets.Get("M_Heli_Metal", new Color(0.45f, 0.46f, 0.47f), 0.6f, 0.85f) },
                { "ruibber", WorldAssets.Get("M_Heli_Rubber", new Color(0.08f, 0.08f, 0.08f), 0.2f, 0f) },
                { "lit", WorldAssets.Get("M_Heli_Grey", new Color(0.3f, 0.31f, 0.32f), 0.4f, 0.4f) },
            };
            var glass = WorldAssets.Get("M_Heli_Glass", new Color(0.08f, 0.1f, 0.12f), 0.95f, 0.2f);
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    string n = mats[i] != null ? mats[i].name.ToLowerInvariant() : "";
                    mats[i] = col.TryGetValue(n, out var m) ? m : n.StartsWith("material") ? glass : col["lit"];
                }
                r.sharedMaterials = mats;
            }
            go.transform.localScale *= 1.8f;
            var heli = go.AddComponent<Helicopter>();
            // Rotors: the main one is the 8.5 m flat disc "Plane"; the tail one the small upright disc "Circle.004".
            heli.mainRotor = Pivot(go.transform.Find("Plane"), out heli.mainAxis);
            heli.tailRotor = Pivot(go.transform.Find("Circle.004"), out heli.tailAxis);

            var b = PrefabDressing.Bounds(go);
            var light = new GameObject("Searchlight").AddComponent<Light>();
            light.transform.SetParent(go.transform, true);
            light.transform.position = new Vector3(b.center.x, b.min.y + 0.3f, b.center.z) + go.transform.forward * b.extents.z * 0.6f;
            light.transform.rotation = Quaternion.LookRotation(go.transform.forward + Vector3.down * 0.6f);
            light.type = LightType.Spot; light.spotAngle = 28f; light.range = 80f; light.intensity = 30f; light.color = new Color(1f, 0.97f, 0.9f);
            light.shadows = LightShadows.None;

            AudioSource Src(string name, string clip, bool spatial)
            {
                var a = new GameObject(name).AddComponent<AudioSource>();
                a.transform.SetParent(spatial ? go.transform : root, false);
                a.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Sounds/" + clip);
                a.loop = true; a.playOnAwake = false; a.spatialBlend = spatial ? 1f : 0f;
                a.minDistance = 15f; a.maxDistance = 400f; a.rolloffMode = AudioRolloffMode.Linear; a.dopplerLevel = 0.3f;
                return a;
            }
            end.heliNear = Src("Snd_HeliNear", "Heli_Near.mp3", true);
            end.heliFar = Src("Snd_HeliFar", "Heli_Far.mp3", false);
            end.heli = heli;
            go.SetActive(false);
        }

        /// <summary>Puts a rotor under a pivot at the centre of its mesh; the spin axis is the disc's thin side.</summary>
        static Transform Pivot(Transform rotor, out Vector3 axis)
        {
            axis = Vector3.up;
            if (rotor == null) return null;
            var r = rotor.GetComponent<Renderer>();
            if (r == null) return rotor;
            var b = r.bounds;
            var pivot = new GameObject(rotor.name + "_Pivot").transform;
            pivot.SetParent(rotor.parent, false);
            pivot.position = b.center;
            pivot.rotation = rotor.parent.rotation;
            rotor.SetParent(pivot, true);
            var s = b.size;
            axis = s.y <= s.x && s.y <= s.z ? Vector3.up : s.x <= s.z ? Vector3.right : Vector3.forward;
            axis = pivot.InverseTransformDirection(axis);
            return pivot;
        }

        static void LampShards(Transform root, LighthouseEnding end, Vector3 at)
        {
            var ps = CreatureLook.NewSystem(root, "Lamp_Shards", Vector3.zero);
            ps.transform.position = at;
            var m = ps.main;
            m.loop = false; m.playOnAwake = false; m.duration = 0.3f;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(2f, 5f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.12f);
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            m.startColor = new Color(0.85f, 0.95f, 1f, 0.9f);
            m.gravityModifier = 1.2f; m.maxParticles = 120; m.simulationSpace = ParticleSystemSimulationSpace.World;
            var e = ps.emission; e.rateOverTime = 0f; e.SetBursts(new[] { new ParticleSystem.Burst(0f, 90) });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.5f;
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = CreatureLook.ParticleMaterial("M_FX_GlassShard", CreatureLook.DotTexture(), true);
            end.lampShards = ps;
        }

        // ---------------------------------------------------------------- wood and scrap

        static int Piles(Transform z)
        {
            var old = z.Find("Beacon_Materials");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var root = new GameObject("Beacon_Materials").transform;
            root.SetParent(z, true);
            var wood = Item("Wood"); var scrap = Item("ScrapMetal");
            var t2 = GameObject.Find("Terrain_Island02")?.GetComponent<Terrain>();
            // Spread over the isle: round the lighthouse, along the track, the port and the houses (the dangers).
            var spots = new List<Vector3>();
            foreach (var name in new[] { "Zone09_LighthouseCompound", "Zone08_AbandonedPort", "Zone07_UnexploredHousing" })
            {
                var g = GameObject.Find(name);
                if (g == null) continue;
                int count = name.StartsWith("Zone09") ? 36 : 24;   // more spots than piles: some are under roofs
                for (int i = 0; i < count; i++)
                {
                    float a = (i * 137.5f + name.Length * 23f) * Mathf.Deg2Rad;
                    float r = name.StartsWith("Zone09") ? 18f + 5f * (i % 5) : 10f + 5f * (i % 5);
                    spots.Add(g.transform.position + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r));
                }
            }
            int n = 0, w = 0, s = 0;
            for (int i = 0; i < spots.Count; i++)
            {
                // 6 scrap piles (60 scrap, 50 needed) and 11 wood piles (110 wood: 60 + 20 + 20 needed).
                if (w >= 11 && s >= 6) break;
                bool isWood = s >= 6 || (w < 11 && i % 3 != 2);
                var p = spots[i];
                if (t2 == null) break;
                // On the open ground: the terrain, with nothing built over or around the spot (no roofs, no walls).
                Vector3 ground = new Vector3(p.x, t2.SampleHeight(p) + t2.transform.position.y, p.z);
                if (ground.y < 10f) continue;   // off the isle's edge
                if (Physics.Raycast(ground + Vector3.up * 0.3f, Vector3.up, 30f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (Physics.CheckBox(ground + Vector3.up * 1.3f, new Vector3(0.7f, 0.5f, 0.7f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)) continue;
                var go = new GameObject(isWood ? $"Pile_Wood_{w}" : $"Pile_Scrap_{s}");
                go.transform.SetParent(root, false);
                go.transform.position = ground;
                go.transform.rotation = Quaternion.Euler(0f, i * 53f, 0f);
                if (isWood)
                {
                    Firewood(go.transform, ground, false);
                    w++;
                }
                else
                {
                    // One of the four pieces in the scrap pack (from 3dmodels/fbx.rar), the pack's ground plane dropped.
                    var pack = Model(P + "Scrap/ScrapPack.fbx", go.transform, "Model");
                    if (pack != null)
                    {
                        var pieces = pack.GetComponentsInChildren<Renderer>().Where(r => r.name != "Plane").OrderBy(r => r.name).ToArray();
                        var keep = pieces.Length > 0 ? pieces[s % pieces.Length] : null;
                        foreach (var r in pack.GetComponentsInChildren<Renderer>())
                            if (r != keep) Object.DestroyImmediate(r.gameObject);
                        if (keep != null)
                        {
                            int k = System.Array.IndexOf(pieces, keep) + 1;
                            var m = WorldAssets.Get("M_Prop_Scrap_" + k, Color.white, 0.3f, 0.6f);
                            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(P + "Scrap/Scrap_" + k + ".jpg"));
                            EditorUtility.SetDirty(m);
                            keep.sharedMaterial = m;
                        }
                        var b = PrefabDressing.Bounds(pack);
                        pack.transform.localScale *= 1.2f / Mathf.Max(b.size.x, b.size.z);
                        b = PrefabDressing.Bounds(pack);
                        pack.transform.position += new Vector3(ground.x - b.center.x, ground.y - b.min.y, ground.z - b.center.z);
                    }
                    s++;
                }
                var col = go.AddComponent<BoxCollider>();
                col.center = new Vector3(0f, 0.25f, 0f); col.size = new Vector3(1.2f, 0.5f, 1.2f);
                var pick = go.AddComponent<Pickup>();
                // Locked (Pickup.requiresFlag) until the lamp is smashed: before that there's no reason to haul wood.
                var so = new SerializedObject(pick);
                var list = so.FindProperty("items");
                list.arraySize = 1;
                list.GetArrayElementAtIndex(0).FindPropertyRelative("item").objectReferenceValue = isWood ? wood : scrap;
                list.GetArrayElementAtIndex(0).FindPropertyRelative("amount").intValue = 10;
                so.FindProperty("customPrompt").stringValue = isWood ? "Take the wood" : "Take the scrap metal";
                so.FindProperty("holdDuration").floatValue = 0.8f;
                so.FindProperty("requiresFlag").stringValue = LighthouseEnding.LampSmashed;
                so.FindProperty("lockedPrompt").stringValue = "Wood and scrap. Nothing I need yet";
                so.ApplyModifiedPropertiesWithoutUndo();
                n++;
            }
            return n;
        }
    }
}
