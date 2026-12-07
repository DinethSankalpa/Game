using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Subject22.World
{
    /// <summary>
    /// Radioactive water: effects on the main radioactive pond in front of the cave (Act III), plus a few
    /// small radioactive pools around island 1. Every pond gets:
    /// - a faint, low green fog
    /// - glowing green motes rising off the water, and small bubbles
    /// - a faint green light
    /// - a <see cref="RadiationZone"/> that hurts the player standing in the water (not on stones above it)
    /// The extra pools sit on flat, clear ground (no terrain edits, so painted terrain is kept),
    /// with a rim of stones. Runs in step 6. Safe to run again.
    /// </summary>
    public static class RadPondBuilder
    {
        public static readonly Color RadGreen = new Color(0.45f, 1f, 0.35f);

        public static void Build()
        {
            var world = GameObject.Find("World_Root");
            if (world == null) return;
            var old = world.transform.Find("Radiation");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var root = new GameObject("Radiation").transform;
            root.SetParent(world.transform, false);

            // Main pond in front of the cave entrance.
            var pond = GameObject.Find("Water_RadioactivePond");
            float mainR = 10.5f;
            var c = WorldLayout.RadPondCenter;
            var main = new GameObject("RadPond_Main").transform;
            main.SetParent(root, false);
            main.position = new Vector3(c.x, WorldLayout.RadPondWaterY, c.z);
            AddFx(main, mainR, 1f);
            AddZone(main.gameObject, mainR, WorldLayout.RadPondWaterY);

            // Extra pools.
            var terrain = GameObject.Find("Terrain_Island01")?.GetComponent<Terrain>();
            if (terrain == null) return;
            // Murky, slightly glowing green instead of the flat neon green (used by the main pond too).
            var water = WorldAssets.GetTransparent("M_Water_Radioactive", new Color(0.16f, 0.3f, 0.09f, 0.88f), 0.85f);
            water.EnableKeyword("_EMISSION");
            water.SetColor("_EmissionColor", new Color(0.05f, 0.16f, 0.03f));
            water.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(water);
            if (pond != null) pond.GetComponent<Renderer>().sharedMaterial = water;
            var placed = new List<Vector3> { c };
            int n = 0;
            foreach (var cand in Candidates())
            {
                if (n >= 4) break;
                if (!Suitable(terrain, cand, 4.5f, placed)) continue;
                float r = 3f + (n % 2) * 0.8f;
                BuildPool(root, terrain, cand, r, water, n);
                placed.Add(cand);
                n++;
            }
            Debug.Log($"RadPondBuilder: main pond FX + {n} radioactive pools.");
        }

        static IEnumerable<Vector3> Candidates()
        {
            var centres = new[] { WorldLayout.WoodsCenter, WorldLayout.TownCenter, WorldLayout.HousingAreaCenter, WorldLayout.CampCenter, WorldLayout.BunkerCenter };
            var offsets = new[] { new Vector2(28f, 22f), new Vector2(-30f, 18f), new Vector2(24f, -30f), new Vector2(-26f, -28f),
                                  new Vector2(40f, 0f), new Vector2(0f, 40f), new Vector2(-40f, 0f), new Vector2(0f, -40f) };
            // One pool per area first, then the rest.
            for (int k = 0; k < offsets.Length; k++)
                foreach (var ce in centres)
                    yield return new Vector3(ce.x + offsets[(k + (int)ce.x) & 7].x, 0f, ce.z + offsets[(k + (int)ce.x) & 7].y);
        }

        static bool Suitable(Terrain t, Vector3 p, float r, List<Vector3> placed)
        {
            foreach (var q in placed) if (Vector2.Distance(new Vector2(p.x, p.z), new Vector2(q.x, q.z)) < 45f) return false;
            if (WorldLayout.IslandEdgeDistance(p.x, p.z) < 25f) return false;
            if (Island01Builder.PathMask(p.x, p.z) > 0.05f) return false;
            float lo = float.MaxValue, hi = float.MinValue;
            for (int i = 0; i < 12; i++)
                foreach (float rr in new[] { 0f, r * 0.6f, r + 0.8f })
                {
                    var q = p + new Vector3(Mathf.Cos(i * 0.5236f), 0f, Mathf.Sin(i * 0.5236f)) * rr;
                    float h = t.SampleHeight(q) + t.transform.position.y;
                    lo = Mathf.Min(lo, h); hi = Mathf.Max(hi, h);
                }
            if (hi - lo > 0.45f) return false;
            if (lo < WorldLayout.GreatLakeWaterY + 2f) return false;
            float g = t.SampleHeight(p) + t.transform.position.y;
            if (WaterVolume.TryGetSurfaceIgnoringDepth(new Vector3(p.x, g, p.z), out _)) return false;
            // Nothing built there (buildings, props, trees with colliders).
            foreach (var col in Physics.OverlapSphere(new Vector3(p.x, g + 1.2f, p.z), r + 3f, ~0, QueryTriggerInteraction.Ignore))
                if (!(col is TerrainCollider)) return false;
            // Solid ground: not over the cave or a terrain hole.
            if (!Physics.Raycast(new Vector3(p.x, g + 5f, p.z), Vector3.down, out var hit, 10f) || !(hit.collider is TerrainCollider)) return false;
            return true;
        }

        static void BuildPool(Transform root, Terrain t, Vector3 p, float r, Material water, int i)
        {
            float top = float.MinValue;
            for (int k = 0; k < 16; k++)
                foreach (float rr in new[] { 0f, r * 0.5f, r })
                {
                    var q = p + new Vector3(Mathf.Cos(k * 0.3927f), 0f, Mathf.Sin(k * 0.3927f)) * rr;
                    top = Mathf.Max(top, t.SampleHeight(q) + t.transform.position.y);
                }
            float surface = top + 0.04f;
            var pool = new GameObject($"RadPool_{i}").transform;
            pool.SetParent(root, false);
            pool.position = new Vector3(p.x, surface, p.z);

            // The water: a thin disc, slightly oval and turned, so pools don't all look alike.
            var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disc.name = "Water_RadPool";
            Object.DestroyImmediate(disc.GetComponent<Collider>());
            disc.transform.SetParent(pool, false);
            disc.transform.localScale = new Vector3(r * 2f, 0.01f, r * 1.7f);
            disc.transform.localRotation = Quaternion.Euler(0f, i * 53f, 0f);
            disc.GetComponent<Renderer>().sharedMaterial = water;

            // A rim of stones hides where the flat water meets the ground.
            if (StoneLibrary.Available)
            {
                int stones = Mathf.RoundToInt(r * 4.5f);
                var rng = new System.Random(31 + i);
                for (int k = 0; k < stones; k++)
                {
                    float a = k / (float)stones * Mathf.PI * 2f + (float)rng.NextDouble() * 0.2f;
                    var local = Quaternion.Euler(0f, i * 53f, 0f) * new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r * 0.85f);
                    var w = pool.position + local;
                    float g = t.SampleHeight(w) + t.transform.position.y;
                    float sc = 0.7f + (float)rng.NextDouble() * 0.6f;
                    StoneLibrary.Place(StoneLibrary.SmallPrefab(k + i), StoneLibrary.SmallMaterial(k, new Color(0.55f, 0.6f, 0.5f)), pool, $"RimStone_{k}",
                        new Vector3(w.x, Mathf.Max(g, surface - 0.05f) + sc * 0.12f, w.z),
                        Quaternion.Euler((float)rng.NextDouble() * 12f - 6f, (float)rng.NextDouble() * 360f, 0f), new Vector3(sc, sc * 0.45f, sc * 0.8f));
                }
            }

            AddFx(pool, r, 0.6f);
            AddZone(pool.gameObject, r, surface);
            var zm = pool.gameObject.AddComponent<ZoneMarker>();
            zm.act = "Any"; zm.radius = r; zm.color = RadGreen;
            zm.notes = "Radioactive pool: standing in it costs health. A RadShield trinket should protect.";
        }

        static void AddZone(GameObject go, float r, float surface)
        {
            var z = go.AddComponent<RadiationZone>();
            z.radius = r;
            z.surfaceY = surface;
        }

        /// <summary>Faint low fog, rising motes, bubbles and a faint light over a pond of radius r.</summary>
        static void AddFx(Transform at, float r, float strength)
        {
            var fx = new GameObject("RadiationFX").transform;
            fx.SetParent(at, false);

            // Faint green fog hugging the water.
            var fog = CreatureLook.NewSystem(fx, "GreenGroundFog", Vector3.up * 0.35f);
            var m = fog.main;
            m.loop = true; m.prewarm = true; m.playOnAwake = true;
            m.duration = 12f;
            m.startLifetime = new ParticleSystem.MinMaxCurve(8f, 12f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.1f);
            m.startSize = new ParticleSystem.MinMaxCurve(2.2f, 4f);
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            m.startColor = new Color(RadGreen.r, RadGreen.g, RadGreen.b, 0.07f * strength + 0.03f);
            m.maxParticles = Mathf.RoundToInt(10 + r * 4f);
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = fog.emission; em.rateOverTime = 0.6f + r * 0.35f;
            var sh = fog.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = r * 0.9f; sh.rotation = new Vector3(90f, 0f, 0f);
            var vel = fog.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.05f, 0.05f); vel.y = new ParticleSystem.MinMaxCurve(0f, 0.02f); vel.z = new ParticleSystem.MinMaxCurve(-0.05f, 0.05f);
            var col = fog.colorOverLifetime; col.enabled = true; col.color = CreatureLook.Fade(0.25f, 0.7f);
            var rot = fog.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f);
            var fr = fog.GetComponent<ParticleSystemRenderer>();
            fr.sharedMaterial = CreatureLook.ParticleMaterial("M_FX_GreenFog", CreatureLook.FogTexture(), false);
            fr.maxParticleSize = 3f;
            fr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; fr.receiveShadows = false;

            // Glowing motes drifting up.
            var motes = CreatureLook.NewSystem(fx, "GreenMotes", Vector3.up * 0.2f);
            m = motes.main;
            m.loop = true; m.prewarm = true; m.playOnAwake = true;
            m.duration = 5f;
            m.startLifetime = new ParticleSystem.MinMaxCurve(3f, 5f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.2f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.08f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.8f, 2.2f, 0.6f, 0.9f), new Color(0.5f, 1.5f, 0.3f, 0.6f));
            m.maxParticles = Mathf.RoundToInt(20 + r * 8f);
            m.gravityModifier = -0.02f;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            em = motes.emission; em.rateOverTime = 3f + r * 1.5f;
            sh = motes.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = r * 0.9f; sh.rotation = new Vector3(90f, 0f, 0f);
            var noise = motes.noise; noise.enabled = true; noise.strength = 0.3f; noise.frequency = 0.5f; noise.scrollSpeed = 0.3f;
            col = motes.colorOverLifetime; col.enabled = true; col.color = CreatureLook.Fade(0.15f, 0.6f);
            var mr = motes.GetComponent<ParticleSystemRenderer>();
            mr.sharedMaterial = CreatureLook.ParticleMaterial("M_FX_GreenMote", CreatureLook.DotTexture(), true);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;

            // Bubbles popping at the surface.
            var bub = CreatureLook.NewSystem(fx, "Bubbles", Vector3.up * 0.02f);
            m = bub.main;
            m.loop = true; m.prewarm = true; m.playOnAwake = true;
            m.duration = 2f;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.15f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.14f);
            m.startColor = new Color(0.75f, 1f, 0.6f, 0.55f);
            m.maxParticles = 40;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            em = bub.emission; em.rateOverTime = 2f + r * 1.2f;
            sh = bub.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = r * 0.85f; sh.rotation = new Vector3(90f, 0f, 0f);
            var sz = bub.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.3f, 1f, 1.2f));
            col = bub.colorOverLifetime; col.enabled = true; col.color = CreatureLook.Fade(0.1f, 0.7f);
            var br = bub.GetComponent<ParticleSystemRenderer>();
            br.sharedMaterial = CreatureLook.ParticleMaterial("M_FX_Bubble", CreatureLook.DotTexture(), true);
            br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; br.receiveShadows = false;

            // Faint green light.
            var lg = new GameObject("RadGlow");
            lg.transform.SetParent(fx, false);
            lg.transform.localPosition = Vector3.up * 0.8f;
            var l = lg.AddComponent<Light>();
            l.type = LightType.Point; l.color = RadGreen; l.range = r * 1.8f; l.intensity = 0.8f * strength + 0.3f; l.shadows = LightShadows.None;
        }
    }
}
