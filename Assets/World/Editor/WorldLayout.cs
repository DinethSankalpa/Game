using UnityEngine;

namespace Subject22.World
{
    /// <summary>
    /// One node of a cave tunnel. The node stores the FLOOR height; the tube is
    /// built around a centerline that sits above it.
    ///   floor  = p.y
    ///   ceiling= p.y + 1.72 * ry   (0.72 * ry below center + ry above center)
    /// </summary>
    public struct CaveNode
    {
        public Vector3 p;   // p.y == floor height
        public float rx;    // half width
        public float ry;    // half height (head room is 1.72 * ry)

        public CaveNode(float x, float floorY, float z, float rx, float ry)
        {
            p = new Vector3(x, floorY, z);
            this.rx = rx;
            this.ry = ry;
        }

        /// <summary>World Y of the tube centerline.</summary>
        public float CentreY => p.y + 0.72f * ry;

        /// <summary>World Y of the tunnel ceiling.</summary>
        public float CeilingY => p.y + 1.72f * ry;
    }

    /// <summary>
    /// All world-space layout values for Project "Subject 22".
    /// 1 Unity unit = 1 metre. Player eye height = 1.7 m.
    ///
    /// The coordinates in the design PDF are a guide, not a strict contract.
    /// They were inconsistent (the coordinate table rows do not line up with the
    /// zone names), so the values below are a single coherent layout that keeps
    /// every relative distance the design asks for. See Docs/WORLD_LAYOUT.md.
    /// </summary>
    public static class WorldLayout
    {
        // ------------------------------------------------------------------
        // Island 1 - the main floating island
        // ------------------------------------------------------------------
        public const float IslandSize = 600f;      // 600 m x 600 m, centred on origin
        public const float IslandMaxHeight = 135f; // highest terrain point (mountain summit plateau = 120)
        public const float IslandCornerOffset = IslandSize * 0.5f;

        /// <summary>World Y of the cloud sea plane.</summary>
        public const float CloudSeaY = -90f;

        // Water surfaces
        // B20: 7 m, where the team had moved the lake by hand (it was built at 8 m); step 8 puts the lake mesh here.
        public const float GreatLakeWaterY = 7f;
        public const float GreatLakeBedY = 0.6f;
        public const float RadPondWaterY = 10.6f;
        public const float LedgePondWaterY = 118f;
        public const float LowerLakeWaterY = GreatLakeWaterY;   // the lower lake is the east end of the mountain moat (same water as the Great Lake)
        /// <summary>
        /// The Act V flood's surface. Under chamber A (11.6), chamber B (12.5) and the tunnel by B (11.8), so the water
        /// fills only the shortcut's dip (play-test: at 13.5 it hung over those dry floors, above the player's head).
        /// </summary>
        public const float CaveFloodY = 11.2f;

        // ------------------------------------------------------------------
        // Zones / act locations (world space)
        // ------------------------------------------------------------------
        public static readonly Vector3 BunkerCenter = new Vector3(-180f, 12f, -180f);
        public const float BunkerSurfaceY = 12f;   // ground level at the hatch
        public const float BunkerFloorY = 4f;      // interior floor (8 m underground)
        public const float BunkerCeilingY = 7.5f;  // interior ceiling (3.5 m room)
        public const float BunkerRoomX = 8f;       // interior size
        public const float BunkerRoomZ = 10f;

        // Ladder shaft / hatch, in bunker-local space (offset from BunkerCenter)
        public const float BunkerShaftOffsetX = 2.6f;
        public const float BunkerShaftOffsetZ = 3.6f;
        public const float BunkerShaftSize = 1.6f;

        public static Vector3 BunkerHatchWorld => new Vector3(
            BunkerCenter.x + BunkerShaftOffsetX,
            BunkerSurfaceY,
            BunkerCenter.z + BunkerShaftOffsetZ);

        public static readonly Vector3 CliffEdge = Subject22.UI.AreaDiscovery.CliffLookout;
        public static readonly Vector3 TownCenter = new Vector3(-140f, 12f, -80f);
        public static readonly Vector3 WoodsCenter = new Vector3(-70f, 17f, 40f);
        public static readonly Vector3 CampCenter = new Vector3(-105f, 17f, 25f);
        public static readonly Vector3 RadPondCenter = new Vector3(-56f, 13f, 50f);   // directly in front of the cave entrance: cross it to reach the mouth
        public static readonly Vector3 GreatLakeCenter = new Vector3(50f, 8f, 108f);
        public static readonly Vector3 RockShelter = new Vector3(0.5f, 11f, 123.5f);   // in the exit notch, just outside the cave mouth
        // Mountain: summit plateau (church, church bunker, ledge pond) at Y = 120.
        // A sheer-walled massif standing in a moat (the Great Lake wraps round it),
        // so it can only be reached by boat. The west face (toward the dock) is
        // stepped: road ramps and two climb walls. The east face is the waterfall
        // cliff, climbable only in the two strips either side of the falls.
        public static readonly Vector3 MountainCenter = new Vector3(175f, 0f, 95f);
        public static readonly Vector3 SummitCenter = new Vector3(175f, 120f, 95f);
        public const float SummitY = 120f;
        public const float SummitPlateauRadius = 28f;
        public static readonly Vector3 MountainCrag = new Vector3(150f, 132f, 119f); // occluding spire
        public static readonly Vector3 LedgePondCenter = new Vector3(194f, 118f, 99f);
        public static readonly Vector3 WaterfallTop = new Vector3(203f, 118f, 99f);
        public static readonly Vector3 WaterfallBase = new Vector3(234f, 8f, 96f);
        public static readonly Vector3 LowerLakeCenter = new Vector3(245f, 8f, 95f);
        // Act VI waterfall descent (TODO W1): walkable platforms on the cliff, by the height of their top.
        public const float DescentEaglePlatformY = 95f;   // eagle fight, at least 6 x 5 m
        public const float DescentHookPlatformY = 65f;    // grappling hook pickup and the first rappel anchor, at least 4 x 4 m
        public static readonly Vector2 DescentEaglePlatformSize = new Vector2(7.5f, 6.5f);   // width along the cliff, depth out from it
        public static readonly Vector2 DescentHookPlatformSize = new Vector2(5.5f, 5f);
        public static readonly Vector2 DescentLandingSize = new Vector2(4.5f, 4.5f);       // rope 1 lands here, rope 2 starts here
        // Summit buildings (Act IV-V). Plateau ground = SummitY.
        public static readonly Vector3 ChurchCenter = new Vector3(167f, 120f, 92f);     // nave runs east-west, door faces west
        public static readonly Vector3 GraveyardCenter = new Vector3(172f, 120f, 111f);
        public static readonly Vector3 ChurchBunkerHatch = new Vector3(182f, 120f, 78f);
        public const float ChurchBunkerFloorY = 112.5f;
        // Massif + moat (see Island01Builder.MountainHeight).
        public const float MountainWestShore = 89f;     // west (route) face: shore radius
        public const float MountainSideShore = 66f;     // north / south cliffs
        public const float MountainEastShore = 56f;     // waterfall cliff
        public const float MoatBedY = 2f;
        public const float RouteSectorDeg = 180f;       // west face centre (atan2 degrees, 180 = -x)
        public const float RouteSectorHalfDeg = 34f;    // benches + ramps live within +-this (fades over 8 deg)
        // West-face benches: (riser radius, height above it). Outermost first.
        public static readonly Vector2[] MountainBenches = {
            new Vector2(89f, 30f),     // shore riser -> bench 1 (road A runs up this riser)
            new Vector2(71f, 50f),     // climb wall 1
            new Vector2(55f, 68f),     // road B runs up this riser
            new Vector2(43f, 105f),    // climb wall 2
            new Vector2(30.5f, 120f),  // road C (rock-cut steps) onto the summit plateau
        };
        // Road ramps: (riser radius the ramp is cut into, start angle, start Y, end angle, end Y).
        public static readonly Vector4[] MountainRamps = {
            new Vector4(87.2f, 193f, 9.4f, 146f),   // end Y = bench 1 (30)
            new Vector4(54.0f, 150f, 50f, 212f),    // end Y = bench 3 (68)
            new Vector4(29.9f, 214f, 105f, 150f),   // end Y = summit (120)
        };
        public static readonly float[] MountainRampEndY = { 30f, 68f, 120f };
        public const float BoatLandingDeg = 196f;       // where the boat lands, at the foot of road A
        // Climb strips: (centre angle deg, half width deg, bottom Y, top Y).
        public static readonly Vector4[] MountainClimbWalls = {
            new Vector4(176f, 8f, 30f, 50f),       // west, bench 1 -> bench 2
            new Vector4(199f, 7f, 68f, 105f),      // west, bench 3 -> bench 4
            new Vector4(-2f, 5f, 8f, 118f),        // east face, south of the waterfall
            new Vector4(18f, 5f, 8f, 118f),        // east face, north of the waterfall
        };
        // Footpaths / old roads painted on the terrain (dirt), as polylines in XZ; z = half width.
        public static readonly Vector3[][] Paths = {
            new[] { new Vector3(-176f, -175f, 1.4f), new Vector3(-205f, -184f, 1.4f), new Vector3(-238f, -187f, 1.4f) },               // bunker -> cliff edge
            new[] { new Vector3(-176f, -172f, 1.6f), new Vector3(-172f, -140f, 1.6f), new Vector3(-180f, -110f, 1.6f), new Vector3(-192f, -82f, 1.6f) }, // bunker -> town
            new[] { new Vector3(-88f, -80f, 1.6f), new Vector3(-95f, -45f, 1.6f), new Vector3(-104f, -10f, 1.6f), new Vector3(-105f, 18f, 1.6f) },     // town -> camp
            new[] { new Vector3(-100f, 30f, 1.3f), new Vector3(-82f, 34f, 1.3f), new Vector3(-66f, 33f, 1.3f), new Vector3(-58f, 38f, 1.3f) },         // camp -> pond (stones to the cave)
            new[] { new Vector3(-6f, 124f, 1.3f), new Vector3(0f, 118f, 1.3f), new Vector3(3f, 110f, 1.3f), new Vector3(5f, 104f, 1.3f) },            // cave exit -> shelter -> dock
            new[] { new Vector3(-88f, -80f, 2.4f), new Vector3(-40f, -72f, 2.4f), new Vector3(20f, -66f, 2.4f), new Vector3(70f, -78f, 2.4f), new Vector3(116f, -90f, 2.4f) }, // town -> housing (old road)
            new[] { new Vector3(204f, -90f, 1.6f), new Vector3(240f, -55f, 1.6f), new Vector3(262f, 0f, 1.6f), new Vector3(263f, 60f, 1.6f), new Vector3(262f, 120f, 1.4f), new Vector3(268f, 170f, 1.4f), new Vector3(280f, 202f, 1.4f) }, // housing -> round the moat -> bridge
        };

        public static readonly Vector3 HousingAreaCenter = new Vector3(160f, 16f, -90f);

        // East rim, north of the lower lake: the bridge to island 2 starts here.
        public static readonly Vector3 BridgeAnchor = new Vector3(282f, 13f, 205f);

        // ------------------------------------------------------------------
        // Island 2 - the lighthouse island (the user's lifted rock chunk)
        // Sits east-north-east (~57 deg bearing from the bunker), behind the
        // mountain as seen from the bunker / town / woods, and slightly higher
        // than island 1 so it reads as a separate lifted piece of earth.
        // ------------------------------------------------------------------
        // NOTE (scale): the organizer bridge model (Assets/MustUse/Bridge) is one
        // ~11 m segment. Rather than stretch it, island 2 was moved 48 m closer
        // (x 440 -> 392) so the gap is ~20 m = 2 chained segments. The spec's
        // 55 m bridge would need 5 segments; move island 2 back east if you
        // want the longer crossing (everything on island 2 follows this value).
        public static readonly Vector3 Island2Center = new Vector3(392f, 20f, 215f);
        public const float Island2Size = 200f;          // terrain footprint
        public const float Island2Radius = 90f;         // usable round-ish top
        public const float Island2BaseY = 20f;          // port / bridge level
        public static readonly Vector3 Island2BridgeEnd = new Vector3(318f, 14f, 209f);   // flat landing just inside island 2's west rim
        public static readonly Vector3 PortCenter = new Vector3(372f, 20f, 150f);
        public static readonly Vector3 LighthouseCenter = new Vector3(427f, 46f, 255f);
        public const float LighthouseHeight = 23f;      // top gallery ~ Y 69

        // Island 3 - visual backdrop only.
        public static readonly Vector3 Island3Center = new Vector3(1180f, 35f, 520f);
        public static readonly Vector3 Island3Lighthouse = new Vector3(1140f, 65f, 490f);

        // ------------------------------------------------------------------
        // Cavern system - shared entrance / exit + two routes
        // ------------------------------------------------------------------
        // Both routes start at chamber A and end at chamber B, so the player
        // always re-enters the same place and always comes out at the same mouth.
        public static readonly Vector3 CaveChamberA = new Vector3(-48f, 11.6f, 92f);
        public static readonly Vector3 CaveChamberB = new Vector3(-11f, 12.5f, 131f);
        public static readonly Vector3 CaveEntranceMouth = new Vector3(-55f, 11f, 70f);
        public static readonly Vector3 CaveExitMouth = new Vector3(-5f, 10.8f, 127f);

        /// <summary>Shared entrance tunnel: cave mouth -> chamber A.</summary>
        public static readonly CaveNode[] CaveEntry = {
            new CaveNode(-55f, 11.0f, 70f, 2.2f, 2.4f),
            new CaveNode(-55f, 11.2f, 78f, 2.5f, 2.5f),
            new CaveNode(-52f, 11.4f, 85f, 3.0f, 2.6f),
            new CaveNode(-48f, 11.6f, 92f, 5.6f, 3.2f),   // chamber A
        };

        /// <summary>
        /// Act III main route (~95 m): leaves chamber A heading north-north-west,
        /// swings round the north side and comes into chamber B from the north.
        /// Corpse + lighter, bramble barrier (torch puzzle), crouch gap, two ledges.
        /// Index reference: 2 = corpse, 3 = brambles, 4-5 = crouch gap, 7 = ledge 1, 9 = ledge 2.
        /// </summary>
        public static readonly CaveNode[] CaveMainPath = {
            new CaveNode(-48f, 11.6f, 92f, 5.6f, 3.2f),    // chamber A
            new CaveNode(-54f, 11.8f, 101f, 3.2f, 2.8f),
            new CaveNode(-56f, 12.0f, 111f, 3.6f, 3.0f),   // survivor corpse (lighter)
            new CaveNode(-52f, 12.2f, 119f, 2.6f, 2.4f),   // bramble barrier (burn with firetorch)
            new CaveNode(-47f, 12.2f, 125f, 2.2f, 0.62f),  // crouch gap (1.07 m head room)
            new CaveNode(-42f, 12.2f, 129f, 2.2f, 0.62f),
            new CaveNode(-37f, 12.4f, 133f, 3.0f, 2.8f),
            new CaveNode(-31f, 13.6f, 138f, 3.2f, 2.8f),   // ledge 1 (+1.2 m)
            new CaveNode(-25f, 13.6f, 141f, 3.2f, 2.8f),
            new CaveNode(-19f, 14.8f, 141f, 3.2f, 2.8f),   // ledge 2 (+1.2 m)
            new CaveNode(-14f, 13.6f, 137f, 3.2f, 2.8f),   // torch dies here, bear roar
            new CaveNode(-11f, 12.5f, 131f, 5.6f, 3.2f),   // chamber B
        };

        /// <summary>
        /// Act V shortcut (~55 m): leaves chamber A heading east-north-east and runs
        /// straight to chamber B. The middle dips ~5 m, so when FloodWater_Cave_ActV
        /// (Y 11.2) is enabled it is a swim with a ~9 m dive under the rock. Played B -> A in Act V.
        /// It leaves chamber A from a shelf 3 m up behind a sheer lip, so it can't be entered from
        /// chamber A in Act III; in Act V the player drops off the shelf into chamber A.
        /// </summary>
        public static readonly CaveNode[] CaveShortcut = {
            new CaveNode(-48f, 11.6f, 92f, 5.6f, 3.2f),    // chamber A
            new CaveNode(-42f, 15.2f, 95f, 2.8f, 2.3f),    // high shelf, 3.6 m above chamber A: a ~2.9 m rock lip (Shortcut_HighLip) faces the chamber
            new CaveNode(-38f, 14.4f, 97.5f, 2.6f, 2.2f),  // shelf end, the tunnel starts down
            new CaveNode(-33f, 10.0f, 102f, 2.6f, 2.2f),   // water line
            new CaveNode(-28f, 7.0f, 108f, 2.6f, 2.2f),    // fully submerged
            new CaveNode(-23f, 7.2f, 114f, 2.6f, 2.2f),    // fully submerged
            new CaveNode(-18f, 9.8f, 120f, 2.8f, 2.4f),
            new CaveNode(-14f, 11.8f, 126f, 3.0f, 2.6f),
            new CaveNode(-11f, 12.5f, 131f, 5.6f, 3.2f),   // chamber B
        };

        /// <summary>Shared exit tunnel: chamber B -> lake-side cave mouth.</summary>
        public static readonly CaveNode[] CaveExit = {
            new CaveNode(-11f, 12.5f, 131f, 5.6f, 3.2f),   // chamber B
            new CaveNode(-8f, 11.8f, 129f, 3.0f, 2.6f),
            new CaveNode(-5f, 10.8f, 127f, 2.2f, 2.4f),    // mouth
        };

        public static readonly CaveNode[][] CaveTunnels = { CaveEntry, CaveMainPath, CaveShortcut };

        /// <summary>True if the point is on the shortcut only (for the flood plane bounds).</summary>
        public static readonly Vector3 CaveFloodCenter = new Vector3(-27f, CaveFloodY, 110f);
        public static readonly Vector3 CaveFloodSize = new Vector3(22f, 1f, 26f);

        // ------------------------------------------------------------------
        // Geometry helpers
        // ------------------------------------------------------------------

        /// <summary>Rounded-square radius of the island footprint (0 at centre, ~300 at the rim).</summary>
        public static float IslandRadius(float x, float z)
        {
            const float n = 4.5f;   // < 6 = rounder, less like a square tile
            float a = Mathf.Pow(Mathf.Abs(x / IslandCornerOffset), n);
            float b = Mathf.Pow(Mathf.Abs(z / IslandCornerOffset), n);
            return Mathf.Pow(a + b, 1f / n) * IslandCornerOffset;
        }

        /// <summary>
        /// Rounded-square radius at which island 1's ground ends, for a direction
        /// (radians, atan2(z, x)). Noisy so the rim reads as broken-off rock,
        /// not a tile edge.
        /// </summary>
        public static float IslandEdgeRadius(float angle)
        {
            float u = angle / (2f * Mathf.PI) + 0.5f; // 0..1
            // Periodic noise: sample on a circle so 0 and 2pi match.
            float cx = Mathf.Cos(angle), sz = Mathf.Sin(angle);
            float n1 = Mathf.PerlinNoise(cx * 1.6f + 40f, sz * 1.6f + 40f);
            float n2 = Mathf.PerlinNoise(cx * 5.2f + 90f, sz * 5.2f + 13f);
            float n3 = Mathf.PerlinNoise(cx * 13f + 7f, sz * 13f + 61f);
            _ = u;
            float r = 276f + (n1 - 0.5f) * 34f + (n2 - 0.5f) * 18f + (n3 - 0.5f) * 6f;
            // Rock headland where the organizer bridge starts (toward island 2).
            float da = Mathf.DeltaAngle(angle * Mathf.Rad2Deg, BridgeHeadlandAngleDeg) * Mathf.Deg2Rad;
            r += BridgeHeadlandLength * Mathf.Exp(-(da / 0.075f) * (da / 0.075f));
            return r;
        }

        /// <summary>Direction (deg, atan2(z, x)) and reach of the bridge headland on island 1's rim.</summary>
        public const float BridgeHeadlandAngleDeg = 36f;
        public const float BridgeHeadlandLength = 40f;

        /// <summary>Distance inside the island 1 rim (positive = inside, negative = off the edge).</summary>
        public static float IslandEdgeDistance(float x, float z)
        {
            return IslandEdgeRadius(Mathf.Atan2(z, x)) - IslandRadius(x, z);
        }

        public static float Smooth(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        /// <summary>1 inside the circle, fading to 0 over `feather` metres.</summary>
        public static float CircleMask(float x, float z, float cx, float cz, float radius, float feather)
        {
            float d = Vector2.Distance(new Vector2(x, z), new Vector2(cx, cz));
            return 1f - Smooth(radius, radius + feather, d);
        }

        /// <summary>1 inside the rectangle (full width/height), fading out over `feather`.</summary>
        public static float RectMask(float x, float z, float cx, float cz, float width, float height, float feather)
        {
            float dx = Mathf.Abs(x - cx) - width * 0.5f;
            float dz = Mathf.Abs(z - cz) - height * 0.5f;
            float d = Mathf.Max(dx, dz);
            return 1f - Smooth(0f, feather, d);
        }

        /// <summary>1 inside the ellipse, fading out over the outer 40%.</summary>
        public static float EllipseMask(float x, float z, float cx, float cz, float rx, float rz, float feather)
        {
            float nx = (x - cx) / rx;
            float nz = (z - cz) / rz;
            float d = Mathf.Sqrt(nx * nx + nz * nz);
            return 1f - Smooth(1f - feather, 1f, d);
        }

        public static float DistanceToSegmentXZ(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector2 ap = new Vector2(p.x - a.x, p.z - a.z);
            Vector2 ab = new Vector2(b.x - a.x, b.z - a.z);
            float len2 = ab.sqrMagnitude;
            float t = len2 <= 0.0001f ? 0f : Mathf.Clamp01(Vector2.Dot(ap, ab) / len2);
            Vector2 closest = new Vector2(a.x, a.z) + ab * t;
            return Vector2.Distance(new Vector2(p.x, p.z), closest);
        }
    }
}
