using UnityEditor;
using UnityEngine;

namespace Subject22.World
{
    /// <summary>
    /// Zone 1 - Starting Underground Bunker.
    /// World position = WorldLayout.BunkerCenter. The room is buried 8 m down:
    ///   interior floor  4.0 m, ceiling 7.5 m, ground/hatch 12.0 m.
    /// A ladder shaft runs through the ceiling up to a hatch flush with the ground.
    /// </summary>
    public static class BunkerBuilder
    {
        // Bunker-local Y values (world Y minus BunkerCenter.y)
        private const float FloorY = WorldLayout.BunkerFloorY - WorldLayout.BunkerSurfaceY;   // -8
        private const float CeilY = WorldLayout.BunkerCeilingY - WorldLayout.BunkerSurfaceY;  // -4.5
        private const float GroundY = 0f;

        public static GameObject Build(Transform zonesRoot)
        {
            var root = new GameObject("Zone01_StartingBunker");
            root.transform.SetParent(zonesRoot, false);
            root.transform.position = WorldLayout.BunkerCenter;

            var zone = root.AddComponent<ZoneMarker>();
            zone.act = "Act I"; zone.radius = 18f;

            var concrete = WorldAssets.Get("M_Concrete", new Color(0.40f, 0.39f, 0.36f), 0.1f);
            var concreteDark = WorldAssets.Get("M_ConcreteDark", new Color(0.26f, 0.26f, 0.25f), 0.08f);
            var metal = WorldAssets.Get("M_MetalDark", new Color(0.20f, 0.22f, 0.22f), 0.45f, 0.7f);
            var wood = WorldAssets.Get("M_WoodOld", new Color(0.35f, 0.25f, 0.16f), 0.1f);
            var fabric = WorldAssets.Get("M_Bedding", new Color(0.32f, 0.34f, 0.30f), 0.05f);
            var lampMat = WorldAssets.Get("M_LampGreen", new Color(0.45f, 0.95f, 0.55f), 0.6f);

            var shell = new GameObject("Bunker_Shell").transform;
            shell.SetParent(root.transform, false);

            // ---- floor & walls --------------------------------------------
            WorldAssets.Box(shell, "Floor", new Vector3(0f, FloorY - 0.2f, 0f), new Vector3(8.8f, 0.4f, 10.8f), concrete);
            WorldAssets.Box(shell, "Wall_West", new Vector3(-4.2f, (FloorY + CeilY) * 0.5f, 0f), new Vector3(0.4f, 3.5f, 10.8f), concrete);
            WorldAssets.Box(shell, "Wall_East", new Vector3(4.2f, (FloorY + CeilY) * 0.5f, 0f), new Vector3(0.4f, 3.5f, 10.8f), concrete);
            WorldAssets.Box(shell, "Wall_South", new Vector3(0f, (FloorY + CeilY) * 0.5f, -5.2f), new Vector3(8.8f, 3.5f, 0.4f), concrete);
            WorldAssets.Box(shell, "Wall_North", new Vector3(0f, (FloorY + CeilY) * 0.5f, 5.2f), new Vector3(8.8f, 3.5f, 0.4f), concrete);

            // ---- ceiling with ladder-shaft opening -------------------------
            const float sx = WorldLayout.BunkerShaftOffsetX;   // 2.6
            const float sz = WorldLayout.BunkerShaftOffsetZ;   // 3.6
            const float sh = WorldLayout.BunkerShaftSize * 0.5f; // 0.8
            float ceilCentre = CeilY - 0.2f;

            WorldAssets.Box(shell, "Ceiling_A", new Vector3((-4.4f + (sx - sh)) * 0.5f, ceilCentre, 0f),
                new Vector3(sx - sh + 4.4f, 0.4f, 10.8f), concrete);
            WorldAssets.Box(shell, "Ceiling_B", new Vector3((sx + sh + 4.4f) * 0.5f, ceilCentre, 0f),
                new Vector3(4.4f - (sx + sh), 0.4f, 10.8f), concrete);
            WorldAssets.Box(shell, "Ceiling_C", new Vector3(sx, ceilCentre, (-5.4f + (sz - sh)) * 0.5f),
                new Vector3(sh * 2f, 0.4f, sz - sh + 5.4f), concrete);
            WorldAssets.Box(shell, "Ceiling_D", new Vector3(sx, ceilCentre, (sz + sh + 5.4f) * 0.5f),
                new Vector3(sh * 2f, 0.4f, 5.4f - (sz + sh)), concrete);

            // ---- ladder shaft up to the hatch ------------------------------
            var shaft = new GameObject("Bunker_LadderShaft").transform;
            shaft.SetParent(root.transform, false);
            float shaftHeight = GroundY - CeilY;            // 4.5
            float shaftCentreY = (GroundY + CeilY) * 0.5f;  // -2.25

            WorldAssets.Box(shaft, "Shaft_W", new Vector3(sx - sh - 0.15f, shaftCentreY, sz), new Vector3(0.3f, shaftHeight, sh * 2f + 0.6f), concreteDark);
            WorldAssets.Box(shaft, "Shaft_E", new Vector3(sx + sh + 0.15f, shaftCentreY, sz), new Vector3(0.3f, shaftHeight, sh * 2f + 0.6f), concreteDark);
            WorldAssets.Box(shaft, "Shaft_S", new Vector3(sx, shaftCentreY, sz - sh - 0.15f), new Vector3(sh * 2f + 0.6f, shaftHeight, 0.3f), concreteDark);
            WorldAssets.Box(shaft, "Shaft_N", new Vector3(sx, shaftCentreY, sz + sh + 0.15f), new Vector3(sh * 2f + 0.6f, shaftHeight, 0.3f), concreteDark);

            // Hatch frame + lid, flush with the ground.
            WorldAssets.Box(shaft, "HatchFrame_A", new Vector3(sx, 0.06f, sz - sh - 0.1f), new Vector3(sh * 2f + 0.4f, 0.12f, 0.2f), metal);
            WorldAssets.Box(shaft, "HatchFrame_B", new Vector3(sx, 0.06f, sz + sh + 0.1f), new Vector3(sh * 2f + 0.4f, 0.12f, 0.2f), metal);
            WorldAssets.Box(shaft, "HatchFrame_C", new Vector3(sx - sh - 0.1f, 0.06f, sz), new Vector3(0.2f, 0.12f, sh * 2f + 0.4f), metal);
            WorldAssets.Box(shaft, "HatchFrame_D", new Vector3(sx + sh + 0.1f, 0.06f, sz), new Vector3(0.2f, 0.12f, sh * 2f + 0.4f), metal);

            var lid = WorldAssets.Box(shaft, "Hatch_Lid", new Vector3(sx, 0.14f, sz), new Vector3(sh * 2f + 0.1f, 0.12f, sh * 2f + 0.1f), metal);
            lid.transform.localRotation = Quaternion.Euler(0f, 0f, 4f);
            WorldAssets.Cylinder(shaft, "Hatch_Handle", new Vector3(sx + 0.45f, 0.24f, sz), new Vector3(0.05f, 0.16f, 0.05f), metal)
                .transform.localRotation = Quaternion.Euler(0f, 0f, 90f);

            // ---- ladder ----------------------------------------------------
            var ladder = new GameObject("Bunker_Ladder").transform;
            ladder.SetParent(root.transform, false);
            float railTop = GroundY - 0.1f, railBottom = FloorY + 0.05f;
            float railHeight = railTop - railBottom;
            float railY = (railTop + railBottom) * 0.5f;
            WorldAssets.Box(ladder, "Ladder_Rail_A", new Vector3(sx - sh + 0.12f, railY, sz - 0.6f), new Vector3(0.07f, railHeight, 0.07f), metal);
            WorldAssets.Box(ladder, "Ladder_Rail_B", new Vector3(sx - sh + 0.12f, railY, sz + 0.6f), new Vector3(0.07f, railHeight, 0.07f), metal);

            int rungCount = Mathf.FloorToInt(railHeight / 0.3f);
            for (int i = 0; i < rungCount; i++)
            {
                float y = railBottom + 0.2f + i * 0.3f;
                WorldAssets.Box(ladder, $"Ladder_Rung_{i:00}", new Vector3(sx - sh + 0.12f, y, sz), new Vector3(0.06f, 0.05f, 1.25f), metal);
            }

            // ---- interior props --------------------------------------------
            var props = new GameObject("Bunker_Props").transform;
            props.SetParent(root.transform, false);

            // Bunk bed (west wall).
            var bed = new GameObject("Prop_BunkBed").transform;
            bed.SetParent(props, false);
            bed.localPosition = new Vector3(-3.2f, FloorY, -3.2f);
            WorldAssets.Box(bed, "Bed_Frame", new Vector3(0f, 0.42f, 0f), new Vector3(1.0f, 0.1f, 2.1f), metal);
            WorldAssets.Box(bed, "Bed_Mattress", new Vector3(0f, 0.56f, 0f), new Vector3(0.95f, 0.18f, 2.0f), fabric);
            WorldAssets.Box(bed, "Bed_Pillow", new Vector3(0f, 0.7f, 0.8f), new Vector3(0.8f, 0.12f, 0.45f), fabric);
            WorldAssets.Box(bed, "Bed_Headboard", new Vector3(0f, 0.75f, -1.05f), new Vector3(1.0f, 0.7f, 0.08f), metal);
            for (int i = 0; i < 4; i++)
            {
                float px = (i % 2 == 0) ? -0.42f : 0.42f;
                float pz = (i < 2) ? -1.0f : 1.0f;
                WorldAssets.Box(bed, $"Bed_Leg_{i}", new Vector3(px, 0.2f, pz), new Vector3(0.06f, 0.4f, 0.06f), metal);
            }

            // War radio table (west of centre).
            var radio = new GameObject("Prop_WarRadio").transform;
            radio.SetParent(props, false);
            radio.localPosition = new Vector3(-3.0f, FloorY, 1.0f);
            WorldAssets.Box(radio, "Radio_Table", new Vector3(0f, 0.78f, 0f), new Vector3(1.8f, 0.08f, 0.85f), wood);
            WorldAssets.Box(radio, "Radio_Table_Leg_A", new Vector3(-0.8f, 0.4f, -0.35f), new Vector3(0.08f, 0.8f, 0.08f), wood);
            WorldAssets.Box(radio, "Radio_Table_Leg_B", new Vector3(0.8f, 0.4f, -0.35f), new Vector3(0.08f, 0.8f, 0.08f), wood);
            WorldAssets.Box(radio, "Radio_Table_Leg_C", new Vector3(-0.8f, 0.4f, 0.35f), new Vector3(0.08f, 0.8f, 0.08f), wood);
            WorldAssets.Box(radio, "Radio_Table_Leg_D", new Vector3(0.8f, 0.4f, 0.35f), new Vector3(0.08f, 0.8f, 0.08f), wood);
            WorldAssets.Box(radio, "WarRadio_Body", new Vector3(-0.15f, 0.98f, 0f), new Vector3(0.62f, 0.36f, 0.34f), metal);
            WorldAssets.Box(radio, "WarRadio_Panel", new Vector3(-0.15f, 0.98f, 0.18f), new Vector3(0.5f, 0.26f, 0.03f), concreteDark);
            for (int i = 0; i < 2; i++)
            {
                var knob = WorldAssets.Cylinder(radio, $"WarRadio_Knob_{i}", new Vector3(-0.32f + i * 0.16f, 0.9f, 0.2f), new Vector3(0.09f, 0.030f, 0.09f), metal);
                knob.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            }
            WorldAssets.Cylinder(radio, "WarRadio_Antenna", new Vector3(0.08f, 1.45f, 0f), new Vector3(0.02f, 0.55f, 0.02f), metal)
                .transform.localRotation = Quaternion.Euler(0f, 0f, 12f);

            // Antenna junction panel on the east wall.
            WorldAssets.Box(props, "Antenna_JunctionBox", new Vector3(4.0f, FloorY + 3.0f, 2.0f), new Vector3(0.12f, 0.55f, 0.75f), metal);
            WorldAssets.Cylinder(props, "Antenna_Conduit", new Vector3(4.0f, FloorY + 3.0f, 1.5f), new Vector3(0.05f, 0.3f, 0.05f), metal)
                .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            // Kitchen counter with cans.
            WorldAssets.Box(props, "Prop_Counter", new Vector3(1.6f, FloorY + 0.45f, -4.6f), new Vector3(3.2f, 0.9f, 0.7f), concreteDark);
            for (int i = 0; i < 3; i++)
                WorldAssets.Cylinder(props, $"Prop_Can_{i}", new Vector3(1.0f + i * 0.3f, FloorY + 1.0f, -4.6f), new Vector3(0.09f, 0.11f, 0.09f), metal);

            // Sink + fogged mirror on the south wall.
            WorldAssets.Box(props, "Prop_Sink", new Vector3(-1.6f, FloorY + 0.45f, -4.75f), new Vector3(1.0f, 0.9f, 0.55f), concrete);
            WorldAssets.Box(props, "Prop_Mirror", new Vector3(-1.6f, FloorY + 2.0f, -4.98f), new Vector3(0.9f, 1.1f, 0.04f),
                WorldAssets.Get("M_Mirror", new Color(0.62f, 0.66f, 0.68f), 0.85f, 0.6f));

            // Weapon / backpack table.
            var wtable = new GameObject("Prop_WeaponTable").transform;
            wtable.SetParent(props, false);
            wtable.localPosition = new Vector3(2.9f, FloorY, -2.2f);
            WorldAssets.Box(wtable, "WeaponTable_Top", new Vector3(0f, 0.78f, 0f), new Vector3(1.4f, 0.08f, 0.8f), wood);
            WorldAssets.Box(wtable, "WeaponTable_Leg_A", new Vector3(-0.6f, 0.4f, -0.3f), new Vector3(0.07f, 0.8f, 0.07f), wood);
            WorldAssets.Box(wtable, "WeaponTable_Leg_B", new Vector3(0.6f, 0.4f, -0.3f), new Vector3(0.07f, 0.8f, 0.07f), wood);
            WorldAssets.Box(wtable, "WeaponTable_Leg_C", new Vector3(-0.6f, 0.4f, 0.3f), new Vector3(0.07f, 0.8f, 0.07f), wood);
            WorldAssets.Box(wtable, "WeaponTable_Leg_D", new Vector3(0.6f, 0.4f, 0.3f), new Vector3(0.07f, 0.8f, 0.07f), wood);
            WorldAssets.Box(wtable, "Prop_Backpack", new Vector3(-0.3f, 0.95f, 0f), new Vector3(0.4f, 0.45f, 0.25f), fabric);

            // Bedside lamp (the green glow from the prologue).
            WorldAssets.Cylinder(props, "Prop_GreenLamp_Base", new Vector3(-3.2f, FloorY + 0.06f, -2.2f), new Vector3(0.09f, 0.06f, 0.09f), metal);
            WorldAssets.Cylinder(props, "Prop_GreenLamp_Stem", new Vector3(-3.2f, FloorY + 0.3f, -2.2f), new Vector3(0.03f, 0.24f, 0.03f), metal);
            WorldAssets.Sphere(props, "Prop_GreenLamp_Shade", new Vector3(-3.2f, FloorY + 0.55f, -2.2f), Vector3.one * 0.28f, lampMat);

            // ---- lighting ---------------------------------------------------
            var lightRoot = new GameObject("Bunker_Lights").transform;
            lightRoot.SetParent(root.transform, false);

            var green = new GameObject("Light_BedLamp_Green");
            green.transform.SetParent(lightRoot, false);
            green.transform.localPosition = new Vector3(-3.2f, FloorY + 0.75f, -2.2f);
            var gl = green.AddComponent<Light>();
            gl.type = LightType.Point;
            gl.color = new Color(0.55f, 1f, 0.68f);
            gl.intensity = 2.2f;
            gl.range = 7f;
            gl.shadows = LightShadows.Soft;

            var ceilingLight = new GameObject("Light_Ceiling_Warm");
            ceilingLight.transform.SetParent(lightRoot, false);
            ceilingLight.transform.localPosition = new Vector3(0.4f, CeilY - 0.35f, -0.5f);
            var cl = ceilingLight.AddComponent<Light>();
            cl.type = LightType.Point;
            cl.color = new Color(1f, 0.86f, 0.66f);
            cl.intensity = 1.4f;
            cl.range = 9f;

            // ---- allies for the level designer ------------------------------
            var markers = new GameObject("Bunker_Markers").transform;
            markers.SetParent(root.transform, false);
            AddMarker(markers, "Marker_Spawn_Bed", new Vector3(-1.6f, FloorY + 1.7f, -3.2f));
            AddMarker(markers, "Marker_Radio", new Vector3(-3.0f, FloorY + 1.4f, 1.0f));
            AddMarker(markers, "Marker_Hatch_Exit", new Vector3(WorldLayout.BunkerShaftOffsetX, GroundY + 1.6f, WorldLayout.BunkerShaftOffsetZ));

            return root;
        }

        private static void AddMarker(Transform parent, string name, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
        }
    }
}
