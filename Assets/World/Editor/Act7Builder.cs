using System.Collections.Generic;
using Subject22.Interaction;
using Subject22.Items;
using Subject22.Story;
using UnityEditor;
using UnityEngine;

namespace Subject22.World
{
    /// <summary>
    /// Act VII items, run by step 8 (PlayableBuilder) after the lighthouse gate. Since 9 Dec only the port steel box is
    /// built here (the new beacon is LighthouseBuilder's fire pit); the lens-beacon code below is kept unused for now.
    /// - The port steel box (SteelBox_Gasoline_CrowbarT2) gets a lid that pries off with the Tier 2 crowbar
    ///   (flag crowbar_tier2, granted at level 7 by Experience) and gives the Gasoline Can.
    /// - Pickup_Cardboard lies on the lighthouse gallery next to the signal point.
    /// - Pickup_SpareLens lies beside the glass case in the big forgotten house (House_Large_GlassBox), where the
    ///   eagle and the two dogs are. It replaces the old "take apart the glass box" placeholder.
    /// - SignalFire_GlassLens_Point gets the LighthouseBeacon: the cracked lamp glass in a ring on a stand facing the
    ///   sea, a fire drum behind it, the flames, the beam and the cardboard shutter.
    /// Safe to run again: every piece it makes is removed and made again.
    /// </summary>
    public static class Act7Builder
    {
        public const string Tier2Flag = Subject22.Progress.Experience.CrowbarTier2Flag;

        public static void Build(List<string> report)
        {
            // 9 Dec: Act VII changed to a big signal fire on the gallery (LighthouseBuilder / LighthouseEnding, step 6):
            // no spare lens, cardboard shutter or lens beacon any more. Their pieces are cleared out; the port steel
            // box with the gasoline can stays as loot.
            var parts = new List<string>();
            parts.Add(SteelBox() ? "steel box" : "steel box MISSING");
            parts.Add(RemoveLensBeacon());
            report.Add("Act VII: " + string.Join(", ", parts));
        }

        /// <summary>Removes the lens version of the beacon (stand, ring, drum, fire, beam, shutter), the spare lens and the cardboard.</summary>
        static string RemoveLensBeacon()
        {
            int n = 0;
            foreach (var name in new[] { "Pickup_SpareLens", "Pickup_Cardboard", "Interact_DisassembleGlass" })
            {
                var go = PlayableBuilder.Find(name);
                if (go != null) { Object.DestroyImmediate(go.gameObject); n++; }
            }
            var point = PlayableBuilder.Find("SignalFire_GlassLens_Point");
            if (point != null)
            {
                for (int i = point.childCount - 1; i >= 0; i--)
                    if (point.GetChild(i).name.StartsWith("Beacon_")) { Object.DestroyImmediate(point.GetChild(i).gameObject); n++; }
                foreach (var b in point.GetComponents<MonoBehaviour>())
                    if (b != null && b.GetType().Name == "LighthouseBeacon") { Object.DestroyImmediate(b); n++; }
                foreach (var it in point.GetComponents<Interactable>()) Object.DestroyImmediate(it);
                foreach (var c in point.GetComponents<Collider>()) Object.DestroyImmediate(c);
            }
            return n > 0 ? $"lens beacon removed ({n} pieces)" : "no lens beacon";
        }

        /// <summary>Out from the lighthouse tower towards the sea, flat.</summary>
        public static Vector3 Outward(Transform point)
        {
            var compound = point.parent;
            var d = compound != null ? point.position - compound.position : Vector3.forward;
            d.y = 0f;
            return d.sqrMagnitude > 0.01f ? d.normalized : Vector3.forward;
        }

        // ------------------------------------------------------------------ the port steel box

        static bool SteelBox()
        {
            var box = PlayableBuilder.Find("SteelBox_Gasoline_CrowbarT2");
            if (box == null) return false;
            var parent = box.parent;
            var old = parent.Find("SteelBox_Lid");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            foreach (var pk in box.GetComponents<Pickup>()) Object.DestroyImmediate(pk);

            var r = box.GetComponent<Renderer>();
            var b = r != null ? r.bounds : new Bounds(box.position, new Vector3(1.2f, 0.9f, 0.8f));
            var lid = new GameObject("SteelBox_Lid");
            lid.transform.SetParent(parent, false);
            lid.transform.position = new Vector3(b.center.x, b.max.y + 0.04f, b.center.z);
            lid.transform.rotation = box.rotation;
            var size = box.lossyScale;   // the box is a scaled cube
            var slab = Piece(PrimitiveType.Cube, lid.transform, "Lid_Slab", lid.transform.position, box.rotation,
                new Vector3(size.x + 0.06f, 0.08f, size.z + 0.06f), WorldAssets.Get("M_SteelBoxLid", new Color(0.3f, 0.32f, 0.33f), 0.4f, 0.7f));
            Piece(PrimitiveType.Cube, lid.transform, "Lid_Padlock", lid.transform.position + box.rotation * new Vector3(0f, -0.18f, size.z * 0.5f + 0.05f),
                box.rotation, new Vector3(0.12f, 0.16f, 0.06f), WorldAssets.Get("M_MetalDark", new Color(0.18f, 0.18f, 0.19f), 0.35f, 0.6f));
            // The interaction collider covers the whole box, so looking at any side shows the prompt. It goes with the lid.
            var bc = lid.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, -size.y * 0.5f, 0f);
            bc.size = new Vector3(size.x + 0.1f, size.y + 0.14f, size.z + 0.1f);
            PlayableBuilder.MakePickup(lid, new[] { ("GasolineCan", 1) }, "Pry open the steel box", PlayableBuilder.StoryHold,
                Tier2Flag, "Needs a stronger crowbar (Tier 2, level 7)");
            return slab != null;
        }

        // ------------------------------------------------------------------ the spare lens in the forgotten houses

        static bool SpareLens()
        {
            var house = PlayableBuilder.Find("House_Large_GlassBox");
            if (house == null) return false;
            // The old placeholder: "take apart the glass box" (a water lens). The GDD now has an intact spare lens here.
            var oldPoint = PlayableBuilder.FindUnder(house, "Interact_DisassembleGlass");
            if (oldPoint != null) Object.DestroyImmediate(oldPoint.gameObject);
            var old = PlayableBuilder.FindUnder(house, "Pickup_SpareLens");
            if (old != null) Object.DestroyImmediate(old.gameObject);

            var glass = PlayableBuilder.FindUnder(house, "GlassBox_2.5x2");
            var at = glass != null ? glass.position + house.right * 1.9f : house.position;
            var marker = new GameObject("Pickup_SpareLens");
            marker.transform.SetParent(house, true);
            var floor = PlayableBuilder.Ground(new Vector3(at.x, (glass != null ? glass.position.y : at.y) + 0.5f, at.z), 0.2f, 3f);
            marker.transform.position = floor;
            var zm = marker.AddComponent<ZoneMarker>();
            zm.act = "Act VII";
            zm.radius = 1f;
            zm.notes = "Act VII: the intact spare beacon lens, wrapped in cloth. 'Same ring. Should fit.'";
            zm.color = new Color(1f, 0.3f, 0.8f, 0.9f);
            // Wrapped in sacking, lying flat on a low crate.
            var crate = Piece(PrimitiveType.Cube, marker.transform, "Lens_Crate", floor + Vector3.up * 0.2f, Quaternion.Euler(0f, 20f, 0f),
                new Vector3(0.9f, 0.4f, 0.9f), WorldAssets.Get("M_WoodOld", new Color(0.36f, 0.27f, 0.18f)));
            Piece(PrimitiveType.Cylinder, marker.transform, "Lens_Wrap", floor + Vector3.up * 0.45f, Quaternion.identity,
                new Vector3(0.72f, 0.05f, 0.72f), WorldAssets.Get("M_Sacking", new Color(0.55f, 0.48f, 0.36f)));
            Piece(PrimitiveType.Cylinder, marker.transform, "Lens_Glass", floor + Vector3.up * 0.5f, Quaternion.identity,
                new Vector3(0.6f, 0.04f, 0.6f), LensGlass());
            var bc = marker.AddComponent<BoxCollider>();
            bc.center = marker.transform.InverseTransformPoint(floor + Vector3.up * 0.3f);
            bc.size = new Vector3(0.95f, 0.6f, 0.95f);
            PlayableBuilder.MakePickup(marker, new[] { ("SpareLens", 1) }, "Take the spare lens", PlayableBuilder.StoryHold);
            return crate != null;
        }

        // ------------------------------------------------------------------ the cardboard on the gallery

        static bool Cardboard(Transform point, Vector3 d, Vector3 drumAt)
        {
            var compound = point.parent;
            var old = compound.Find("Pickup_Cardboard");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var side = Vector3.Cross(Vector3.up, d);
            // Beside the fire drum, which stands on the gallery floor: start 0.9 m to its side and move back towards
            // it until there's floor (the model's gallery floor doesn't reach the same distance all round).
            var floor = FloorToward(point, drumAt + side * 0.9f, -side, point.position.y - 0.5f, 0.9f);
            var marker = new GameObject("Pickup_Cardboard");
            marker.transform.SetParent(compound, true);
            marker.transform.position = floor;
            var zm = marker.AddComponent<ZoneMarker>();
            zm.act = "Act VII";
            zm.radius = 1f;
            zm.notes = "Act VII: cardboard for the signal shutter.";
            zm.color = new Color(1f, 0.3f, 0.8f, 0.9f);
            var mat = CardboardMat();
            Piece(PrimitiveType.Cube, marker.transform, "Cardboard_Sheet_A", floor + Vector3.up * 0.02f, Quaternion.LookRotation(d) * Quaternion.Euler(0f, 12f, 0f),
                new Vector3(0.8f, 0.025f, 0.6f), mat);
            Piece(PrimitiveType.Cube, marker.transform, "Cardboard_Sheet_B", floor + Vector3.up * 0.045f, Quaternion.LookRotation(d) * Quaternion.Euler(0f, -9f, 0f),
                new Vector3(0.7f, 0.025f, 0.55f), mat);
            var bc = marker.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, 0.12f, 0f);
            bc.size = new Vector3(0.9f, 0.25f, 0.9f);
            PlayableBuilder.MakePickup(marker, new[] { ("Cardboard", 1) }, "Take the cardboard", PlayableBuilder.StoryHold);
            return true;
        }

        // ------------------------------------------------------------------ the beacon

        static Vector3 Beacon(Transform point, Vector3 d)
        {
            for (int i = point.childCount - 1; i >= 0; i--)
                if (point.GetChild(i).name.StartsWith("Beacon_")) Object.DestroyImmediate(point.GetChild(i).gameObject);
            foreach (var it in point.GetComponents<Interactable>()) Object.DestroyImmediate(it);
            foreach (var c in point.GetComponents<Collider>()) Object.DestroyImmediate(c);

            var metal = WorldAssets.Get("M_MetalDark", new Color(0.18f, 0.18f, 0.19f), 0.35f, 0.6f);
            var brass = WorldAssets.Get("M_BeaconBrass", new Color(0.55f, 0.42f, 0.2f), 0.5f, 0.8f);
            var face = Quaternion.LookRotation(d);
            var edgeOn = Quaternion.FromToRotation(Vector3.up, d);   // a cylinder's flat faces turned to face the sea
            // The stand goes as far out as the gallery floor allows (it shines out to sea), the drum 0.8 m behind it.
            float gy = point.position.y - 0.5f;
            var standAt = FloorToward(point, point.position + d * 0.55f, -d, gy);
            var drumAt = FloorToward(point, standAt - d * 0.8f, d, gy);
            var lampAt = standAt + Vector3.up * 1.0f;

            // The lamp: a stand with a brass ring, the cracked old glass in it.
            Piece(PrimitiveType.Cube, point, "Beacon_Stand", standAt + Vector3.up * 0.32f, face, new Vector3(0.14f, 0.64f, 0.14f), metal);
            // An open brass ring round the glass (12 short segments), so the fire shows through the lens.
            var ring = new GameObject("Beacon_Ring");
            ring.transform.SetParent(point, false);
            ring.transform.position = lampAt;
            for (int i = 0; i < 12; i++)
            {
                var spoke = Quaternion.AngleAxis(i * 30f, d);
                var radial = spoke * Vector3.up;
                Piece(PrimitiveType.Cube, ring.transform, "Seg_" + i, lampAt + radial * 0.44f, Quaternion.LookRotation(d, radial),
                    new Vector3(0.25f, 0.06f, 0.1f), brass);
            }
            Piece(PrimitiveType.Cylinder, point, "Beacon_CrackedGlass", lampAt + d * 0.01f, edgeOn, new Vector3(0.8f, 0.05f, 0.8f),
                WorldAssets.GetTransparent("M_BeaconCrackedGlass", new Color(0.62f, 0.66f, 0.62f, 0.55f), 0.3f));
            var lens = Piece(PrimitiveType.Cylinder, point, "Beacon_Lens", lampAt + d * 0.01f, edgeOn, new Vector3(0.8f, 0.07f, 0.8f), LensGlass());
            var shards = Shards(point, lampAt);

            // The fire drum behind it, the logs and flames inside.
            Piece(PrimitiveType.Cylinder, point, "Beacon_FireDrum", drumAt + Vector3.up * 0.3f, Quaternion.identity, new Vector3(0.62f, 0.3f, 0.62f), metal);
            var fire = new GameObject("Beacon_Fire");
            fire.transform.SetParent(point, false);
            fire.transform.position = drumAt + Vector3.up * 0.6f;
            var wood = WorldAssets.Get("M_WoodOld", new Color(0.36f, 0.27f, 0.18f));
            for (int i = 0; i < 4; i++)
                Piece(PrimitiveType.Cube, fire.transform, "Log_" + i, drumAt + Vector3.up * 0.62f, Quaternion.Euler(0f, i * 45f, 25f),
                    new Vector3(0.55f, 0.08f, 0.08f), wood);
            CampfireBuilder.AddFlames(fire.transform, drumAt + Vector3.up * 0.62f, 1.3f);

            // The beam out through the lens.
            var beamGo = new GameObject("Beacon_Beam");
            beamGo.transform.SetParent(point, false);
            beamGo.transform.position = lampAt + d * 0.1f;
            beamGo.transform.rotation = Quaternion.LookRotation((d - Vector3.up * 0.04f).normalized);
            var beam = beamGo.AddComponent<Light>();
            beam.type = LightType.Spot;
            beam.color = new Color(1f, 0.8f, 0.5f);
            beam.range = 160f;
            beam.spotAngle = 20f;
            beam.innerSpotAngle = 8f;
            beam.intensity = 40f;
            beam.shadows = LightShadows.None;
            beam.enabled = false;

            // The cardboard shutter, held over the lens while signalling.
            var shutter = Piece(PrimitiveType.Cube, point, "Beacon_Shutter", lampAt + d * 0.16f, face, new Vector3(0.95f, 0.95f, 0.03f), CardboardMat());

            // One collider for the whole beacon: look at any part of it.
            var bc = point.gameObject.AddComponent<BoxCollider>();
            var mid = (standAt + drumAt) * 0.5f;
            bc.center = point.InverseTransformPoint(mid + Vector3.up * 0.7f);
            bc.size = new Vector3(1.1f, 1.4f, 1.1f + Vector3.Distance(standAt, drumAt));

            var beacon = PlayableBuilder.GetOrAdd<LighthouseBeacon>(point.gameObject);
            beacon.Configure(PlayableBuilder.Item("SpareLens"), PlayableBuilder.Item("Wood"), PlayableBuilder.Item("GasolineCan"),
                PlayableBuilder.Item("Cardboard"), point.Find("Beacon_CrackedGlass").gameObject, shards, lens, fire, beam, shutter);
            EditorUtility.SetDirty(beacon);
            lens.SetActive(false);
            fire.SetActive(false);
            shutter.SetActive(false);
            return drumAt;
        }

        static ParticleSystem Shards(Transform parent, Vector3 at)
        {
            var ps = CreatureLook.NewSystem(parent, "Beacon_Shards", Vector3.zero);
            ps.transform.position = at;
            var m = ps.main;
            m.loop = false; m.playOnAwake = false; m.duration = 0.5f;
            m.startLifetime = new ParticleSystem.MinMaxCurve(1.0f, 1.8f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 3.2f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.09f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.85f, 0.95f, 1f, 0.9f), new Color(0.6f, 0.7f, 0.7f, 0.8f));
            m.gravityModifier = 1.4f; m.maxParticles = 80; m.simulationSpace = ParticleSystemSimulationSpace.World;
            var e = ps.emission; e.rateOverTime = 0f; e.SetBursts(new[] { new ParticleSystem.Burst(0f, 60) });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.35f;
            var col = ps.collision; col.enabled = true; col.type = ParticleSystemCollisionType.World; col.bounce = 0.2f; col.dampen = 0.6f;
            var pr = ps.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = CreatureLook.ParticleMaterial("M_FX_GlassShard", CreatureLook.DotTexture(), false);
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return ps;
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>The floor under p (within 0.8 m of the gallery height), or, stepping 10 cm at a time along `step`
        /// for up to 2.5 m, the first spot that has one. Ignores the beacon's own collider.</summary>
        static Vector3 FloorToward(Transform ignore, Vector3 p, Vector3 step, float floorY, float maxStep = 2.5f)
        {
            Physics.SyncTransforms();
            for (int i = 0; i <= Mathf.RoundToInt(maxStep * 10f); i++)
            {
                var q = p + step * (0.1f * i);
                float best = float.MaxValue;
                Vector3 hit = q;
                foreach (var h in Physics.RaycastAll(new Vector3(q.x, floorY + 0.8f, q.z), Vector3.down, 1.6f, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (h.collider.transform.IsChildOf(ignore) || h.collider.GetComponentInParent<Pickup>() != null) continue;
                    if (h.distance < best) { best = h.distance; hit = h.point; }
                }
                if (best < float.MaxValue) return hit;
            }
            Debug.LogWarning($"Act7Builder: no gallery floor near {p}");
            return new Vector3(p.x, floorY, p.z);
        }

        static Material LensGlass() => WorldAssets.GetTransparent("M_BeaconLens", new Color(0.78f, 0.92f, 0.98f, 0.4f), 0.95f);

        static Material CardboardMat() => WorldAssets.Get("M_Cardboard", new Color(0.6f, 0.46f, 0.3f), 0.05f);

        /// <summary>A primitive without a collider, placed in world space under the parent.</summary>
        static GameObject Piece(PrimitiveType type, Transform parent, string name, Vector3 pos, Quaternion rot, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = rot;
            var ps = parent.lossyScale;
            go.transform.localScale = new Vector3(scale.x / Mathf.Max(0.001f, ps.x), scale.y / Mathf.Max(0.001f, ps.y), scale.z / Mathf.Max(0.001f, ps.z));
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }
    }
}
