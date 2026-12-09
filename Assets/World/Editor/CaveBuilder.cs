using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Subject22.World
{
    /// <summary>
    /// Zone 4 - Cavern System.
    ///
    /// Structure (this is what makes "two paths, same start, same end" work):
    ///
    ///   cave mouth ---- entry tunnel ---- [chamber A] ==== main route (Act III) ==== [chamber B] ---- exit tunnel ---- lake shore
    ///                                        [chamber A] ==== shortcut (Act V)   ==== [chamber B]
    ///
    /// Both routes are built from the same node arrays, so their first and last
    /// nodes are literally the same coordinates - the tunnels merge seamlessly.
    /// </summary>
    public static class CaveBuilder
    {
        private const int RingVertices = 24;
        private const int SamplesPerSegment = 7;

        public static GameObject Build(Transform zonesRoot)
        {
            var root = new GameObject("Zone04_CavernSystem");
            root.transform.SetParent(zonesRoot, false);
            root.transform.position = new Vector3(-30f, 12f, 110f);

            var zone = root.AddComponent<ZoneMarker>();
            zone.act = "Acts III & V"; zone.radius = 55f;

            var rock = WorldAssets.Get("M_CaveRock", new Color(0.36f, 0.33f, 0.30f), 0.12f);
            var rockOuter = WorldAssets.Get("M_CaveRockOuter", new Color(0.55f, 0.5f, 0.45f), 0.05f);
            var src = Island01Builder.RockMaterial();
            foreach (var m in new[] { rock, rockOuter })
            {
                m.SetTexture("_BaseMap", src.GetTexture("_BaseMap"));
                m.SetTexture("_BumpMap", src.GetTexture("_BumpMap"));
                m.EnableKeyword("_NORMALMAP");
                m.SetTextureScale("_BaseMap", new Vector2(1f, 1f));
                EditorUtility.SetDirty(m);
            }

            var tunnels = new GameObject("Cave_Tunnels").transform;
            tunnels.SetParent(root.transform, false);

            _tubes.Clear();
            foreach (var (tn, tnodes) in new[] { ("Cave_Shared_Entry", WorldLayout.CaveEntry), ("Cave_Path_Main_ActIII", WorldLayout.CaveMainPath),
                                                 ("Cave_Path_Shortcut_ActV", WorldLayout.CaveShortcut), ("Cave_Shared_Exit", WorldLayout.CaveExit) })
            {
                Sample(tnodes, out var tc, out var trx, out var trY);
                _tubes.Add(new Tube { name = tn, c = tc, rx = trx, ry = trY });
            }
            BuildTunnel(tunnels, "Cave_Shared_Entry", WorldLayout.CaveEntry, rock,
                "Entrance mouth -> chamber A (shared by both routes)");
            BuildTunnel(tunnels, "Cave_Path_Main_ActIII", WorldLayout.CaveMainPath, rock,
                "Act III main route: winding tunnel, crouch gap, two climbing ledges");
            BuildTunnel(tunnels, "Cave_Path_Shortcut_ActV", WorldLayout.CaveShortcut, rock,
                "Act V shortcut: shorter, dips under the flood line (swim section)");
            BuildTunnel(tunnels, "Cave_Shared_Exit", WorldLayout.CaveExit, rock,
                "Chamber B -> lake-side mouth (shared by both routes)");

            BuildMouths(root.transform, rockOuter);
            BuildMarkers(root.transform);
            BuildShortcutHighLip(root.transform, rock);

            // Caps over the junction chambers hide the seams where tunnels meet.
            foreach (var ch in new[] { WorldLayout.CaveMainPath[0], WorldLayout.CaveMainPath[WorldLayout.CaveMainPath.Length - 1] })
            {
                var cap = WorldAssets.Box(root.transform, "Cave_ChamberCeilingCap", Vector3.zero, new Vector3(15f, 1.2f, 15f), rock, true);
                cap.transform.position = new Vector3(ch.p.x, ch.CeilingY + 0.9f, ch.p.z);
            }
            Physics.SyncTransforms();
            BuildCaveDressing(root.transform);
            return root;
        }

        // ------------------------------------------------------------------
        // Tunnel mesh
        // ------------------------------------------------------------------

        /// <summary>The tunnel's centre line and radii, sampled along the node spline (shared by the mesh and the junction cut).</summary>
        private static void Sample(CaveNode[] nodes, out List<Vector3> centres, out List<float> halfWidths, out List<float> halfHeights)
        {
            centres = new List<Vector3>();
            halfWidths = new List<float>();
            halfHeights = new List<float>();

            for (int i = 0; i < nodes.Length - 1; i++)
            {
                Vector3 p0 = nodes[Mathf.Max(i - 1, 0)].p;
                Vector3 p1 = nodes[i].p;
                Vector3 p2 = nodes[i + 1].p;
                Vector3 p3 = nodes[Mathf.Min(i + 2, nodes.Length - 1)].p;

                Vector3 c0 = new Vector3(p0.x, nodes[Mathf.Max(i - 1, 0)].CentreY, p0.z);
                Vector3 c1 = new Vector3(p1.x, nodes[i].CentreY, p1.z);
                Vector3 c2 = new Vector3(p2.x, nodes[i + 1].CentreY, p2.z);
                Vector3 c3 = new Vector3(p3.x, nodes[Mathf.Min(i + 2, nodes.Length - 1)].CentreY, p3.z);

                int steps = SamplesPerSegment;
                for (int s = 0; s < steps; s++)
                {
                    float t = s / (float)steps;
                    centres.Add(CatmullRom(c0, c1, c2, c3, t));

                    // Smooth the radius change so ledges read as slopes, not steps.
                    float smooth = t * t * (3f - 2f * t);
                    halfWidths.Add(Mathf.Lerp(nodes[i].rx, nodes[i + 1].rx, smooth));
                    halfHeights.Add(Mathf.Lerp(nodes[i].ry, nodes[i + 1].ry, smooth));
                }
            }

            var last = nodes[nodes.Length - 1];
            centres.Add(new Vector3(last.p.x, last.CentreY, last.p.z));
            halfWidths.Add(last.rx);
            halfHeights.Add(last.ry);
        }

        /// <summary>The other tunnels, so each tunnel can cut away the parts of its wall that stand inside another.</summary>
        private class Tube { public string name; public List<Vector3> c; public List<float> rx, ry; }
        private static readonly List<Tube> _tubes = new List<Tube>();

        /// <summary>
        /// True if p is well inside another tunnel's open space. Tunnels are separate tubes, so where they
        /// meet (chambers A and B) one tube's wall used to cut straight through the other's space: a flat
        /// "plane" across the shortcut and the exit, seen only from inside. Those triangles are dropped,
        /// which joins the tubes into one open space. 0.8 of the radius keeps a margin, so no holes open to the rock.
        /// </summary>
        private static bool InsideOtherTube(Vector3 p, string self)
        {
            foreach (var t in _tubes)
            {
                if (t.name == self) continue;
                for (int i = 0; i < t.c.Count; i++)
                {
                    Vector3 prev = t.c[Mathf.Max(i - 1, 0)], next = t.c[Mathf.Min(i + 1, t.c.Count - 1)];
                    Vector3 tan = (next - prev).normalized;
                    if (tan.sqrMagnitude < 0.001f) continue;
                    Vector3 d = p - t.c[i];
                    float along = Vector3.Dot(d, tan);
                    float half = Mathf.Max(Vector3.Distance(prev, next) * 0.5f, 0.3f) * 0.55f;
                    if (Mathf.Abs(along) > half) continue;
                    Vector3 right = Vector3.Cross(Vector3.up, tan).normalized;
                    Vector3 up = Vector3.Cross(tan, right).normalized;
                    float x = Vector3.Dot(d, right) / t.rx[i];
                    float y = Vector3.Dot(d, up) / t.ry[i];
                    if (y > -0.72f * 0.8f && x * x + y * y < 0.8f * 0.8f) return true;
                }
            }
            return false;
        }

        private static void BuildTunnel(Transform parent, string name, CaveNode[] nodes, Material mat, string note)
        {
            Sample(nodes, out var centres, out var halfWidths, out var halfHeights);

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            float travelled = 0f;
            for (int s = 0; s < centres.Count; s++)
            {
                Vector3 centre = centres[s];
                Vector3 prev = centres[Mathf.Max(s - 1, 0)];
                Vector3 next = centres[Mathf.Min(s + 1, centres.Count - 1)];
                Vector3 tangent = (next - prev).normalized;
                if (tangent.sqrMagnitude < 0.001f) tangent = Vector3.forward;

                Vector3 right = Vector3.Cross(Vector3.up, tangent).normalized;
                if (right.sqrMagnitude < 0.001f) right = Vector3.right;
                Vector3 up = Vector3.Cross(tangent, right).normalized;

                if (s > 0) travelled += Vector3.Distance(centres[s - 1], centres[s]);

                float rx = halfWidths[s];
                float ry = halfHeights[s];

                // One extra column per ring repeats column 0 with u = 3, so the texture doesn't wrap
                // backwards across one strip (that strip looked like a stretched wooden plank).
                for (int i = 0; i <= RingVertices; i++)
                {
                    int iw = i % RingVertices;
                    float a = Mathf.PI * 2f * iw / RingVertices;
                    float cx = Mathf.Cos(a);
                    float sy = Mathf.Sin(a);

                    // Flatten the bottom of the profile so the player walks on a floor.
                    float py = sy < -0.55f ? -0.72f : sy;

                    // Break up the surface so it reads as rock rather than a pipe.
                    float rough = 1f + (Mathf.PerlinNoise(iw * 0.61f + 7.3f, s * 0.27f + 2.1f) - 0.5f) * 0.22f;
                    rough = Mathf.Clamp(rough, 0.78f, 1.22f);

                    Vector3 offset = right * (cx * rx * rough) + up * (py * ry * rough);
                    verts.Add(centre + offset);
                    uvs.Add(new Vector2(i / (float)RingVertices * 3f, travelled * 0.18f));
                }
            }

            const int stride = RingVertices + 1;
            for (int s = 0; s < centres.Count - 1; s++)
            {
                int rowA = s * stride;
                int rowB = (s + 1) * stride;
                for (int i = 0; i < RingVertices; i++)
                {
                    int i2 = i + 1;
                    int a = rowA + i, b = rowA + i2, c = rowB + i, d = rowB + i2;
                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(b); tris.Add(c); tris.Add(d);
                }
            }

            // We look at the tunnel from the inside, so the normals must point in.
            Vector3 vert0 = verts[tris[0]], vert1 = verts[tris[1]], vert2 = verts[tris[2]];
            Vector3 normal = Vector3.Cross(vert1 - vert0, vert2 - vert0).normalized;
            Vector3 axis = centres[0];
            if (Vector3.Dot(normal, axis - vert0) < 0f)
            {
                for (int i = 0; i < tris.Count; i += 3)
                {
                    int tmp = tris[i + 1]; tris[i + 1] = tris[i + 2]; tris[i + 2] = tmp;
                }
            }

            // Drop wall triangles standing inside another tunnel (the junction "planes").
            var kept = new List<int>(tris.Count);
            for (int i = 0; i < tris.Count; i += 3)
            {
                var cen = (verts[tris[i]] + verts[tris[i + 1]] + verts[tris[i + 2]]) / 3f;
                if (InsideOtherTube(cen, name)) continue;
                kept.Add(tris[i]); kept.Add(tris[i + 1]); kept.Add(tris[i + 2]);
            }
            tris = kept;

            var mesh = new Mesh { name = name + "_Mesh" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            // Share the normal across the duplicated seam column so the lighting has no line there.
            var normals = mesh.normals;
            for (int r0 = 0; r0 + RingVertices < normals.Length; r0 += stride)
            {
                var n = (normals[r0] + normals[r0 + RingVertices]).normalized;
                normals[r0] = n; normals[r0 + RingVertices] = n;
            }
            mesh.normals = normals;
            mesh.RecalculateBounds();

            string folder = "Assets/World/Terrain";
            WorldAssets.EnsureFolder(folder);
            string meshPath = $"{folder}/{name}_Mesh.asset";
            if (AssetDatabase.LoadAssetAtPath<Mesh>(meshPath) != null) AssetDatabase.DeleteAsset(meshPath);
            AssetDatabase.CreateAsset(mesh, meshPath);

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = Vector3.zero;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;

            var info = go.AddComponent<CaveTunnelInfo>();
            info.note = note;
        }

        private static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t;
            float t3 = t2 * t;
            return 0.5f * ((2f * p1) + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }

        // ------------------------------------------------------------------
        // Cave mouths + overhangs
        // ------------------------------------------------------------------

        private static void BuildMouths(Transform root, Material rock)
        {
            var mouths = new GameObject("Cave_Mouths").transform;
            mouths.SetParent(root, false);

            // --- entrance (radioactive pond side) ---
            BuildPortal(mouths, "CaveMouth_Entrance", WorldLayout.CaveEntranceMouth, new Vector3(0f, 0f, -1f), rock, 6.5f);
            BuildPortalFrame(mouths, "CaveMouth_Entrance_Frame", WorldLayout.CaveEntry[1], WorldLayout.CaveEntry[0], rock);

            // --- exit (lake side) + bear ambush overhang ---
            BuildPortal(mouths, "CaveMouth_Exit", WorldLayout.CaveExitMouth, new Vector3(1f, 0f, -0.2f), rock, 6f);
            BuildPortalFrame(mouths, "CaveMouth_Exit_Frame", WorldLayout.CaveExit[1], WorldLayout.CaveExit[2], rock);

            // --- radioactive pond stepping stones (Act III), south shore -> entrance ---
            var stones = new GameObject("RadPond_SteppingStones").transform;
            stones.SetParent(mouths, false);
            var rp = WorldLayout.RadPondCenter;
            var stoneMat = WorldAssets.Get("M_SteppingStone", new Color(0.33f, 0.31f, 0.27f), 0.1f);
            Vector3 from = new Vector3(rp.x - 2f, 0f, rp.z - 13f);
            Vector3 to = new Vector3(WorldLayout.CaveEntranceMouth.x, 0f, rp.z + 12.5f);
            const int count = 8;
            for (int i = 0; i < count; i++)
            {
                float t = (i + 0.5f) / count;
                Vector3 p = Vector3.Lerp(from, to, t);
                p.x += Mathf.Sin(i * 1.9f) * 2.2f;            // zig-zag, gaps 2.5-3.5 m
                // Cylinder primitives are 2 units tall, so the top is 0.75 m above the centre: ~0.35 m above
                // the water (they used to sit only 0.15 m out of it).
                p.y = WorldLayout.RadPondWaterY - 0.4f;
                float d = 1.6f + (i % 3) * 0.35f;
                var s = WorldAssets.Cylinder(stones, $"Stone_{i}", Vector3.zero, new Vector3(d, 0.75f, d * 0.85f), stoneMat, true);
                s.transform.position = p;
                s.transform.rotation = Quaternion.Euler(0f, i * 37f, 0f);
                StoneLibrary.Skin(s, i, 1.12f, true, null, null, true);   // solid: the stone you see is what you stand on
            }

            // Rock ledge jutting out of the cliff ~6 m above the exit mouth:
            // the bear's ambush spot (Act III).
            var exitIn = WorldLayout.CaveExit[1].p;
            var exitMouth = WorldLayout.CaveExitMouth;
            Vector3 outDir = exitMouth - exitIn; outDir.y = 0f; outDir.Normalize();
            var overhang = new GameObject("CaveExit_BearOverhang").transform;
            overhang.SetParent(mouths, false);
            overhang.position = exitMouth + Vector3.up * 7.6f + outDir * 5.2f;   // back edge just outside the mouth, never inside the tunnel
            overhang.rotation = Quaternion.LookRotation(outDir, Vector3.up);
            var slab = WorldAssets.Box(overhang, "Overhang_Slab", new Vector3(0f, 0f, 0f), new Vector3(10f, 2.4f, 9f), rock);
            slab.transform.localRotation = Quaternion.Euler(-4f, 0f, 3f);
            var lipRock = WorldAssets.Box(overhang, "Overhang_Lip", new Vector3(0.8f, -0.4f, 2.6f), new Vector3(7f, 1.6f, 3f), rock);
            lipRock.transform.localRotation = Quaternion.Euler(6f, 8f, -5f);
            StoneLibrary.Skin(slab, 1, 1.08f, true, null, CaveTint, true);
            StoneLibrary.Skin(lipRock, 2, 1.12f, false, null, CaveTint, true);
            var spawn = new GameObject("Spawn_BearBoss_Ambush");
            spawn.transform.SetParent(overhang, false);
            spawn.transform.localPosition = new Vector3(0f, 1.4f, 0f);
        }

        /// <summary>
        /// Rock frame round a cave mouth: a lintel over the tunnel and a pillar each
        /// side, reaching back into the hill. Closes the gap the terrain holes leave
        /// above and beside the tunnel where it breaks out of the cliff.
        /// Named Cave_* so it counts as cave rock.
        /// </summary>
        private static void BuildPortalFrame(Transform parent, string name, CaveNode inner, CaveNode mouth, Material rock)
        {
            Vector3 o = mouth.p - inner.p; o.y = 0f; o.Normalize();
            var frame = new GameObject(name).transform;
            frame.SetParent(parent, false);
            frame.position = mouth.p;
            frame.rotation = Quaternion.LookRotation(o, Vector3.up);

            const float depth = 5f;          // how far into the hill
            const float top = 18f;           // reaches well above the cliff cut
            float ceil = mouth.CeilingY - mouth.p.y;
            float halfW = mouth.rx;
            float zc = -depth * 0.5f + 0.4f; // front face 0.4 m proud of the mouth plane

            var lintel = WorldAssets.Box(frame, "Cave_PortalLintel", Vector3.zero, new Vector3(halfW * 2f + 4f, top - ceil + 0.3f, depth), rock, true);
            lintel.transform.localPosition = new Vector3(0f, ceil - 0.3f + (top - ceil + 0.3f) * 0.5f, zc);
            lintel.transform.localRotation = Quaternion.identity;
            for (int side = -1; side <= 1; side += 2)
            {
                var pillar = WorldAssets.Box(frame, side < 0 ? "Cave_PortalPillar_L" : "Cave_PortalPillar_R", Vector3.zero,
                    new Vector3(2.4f, top + 1f, depth), rock, true);
                pillar.transform.localPosition = new Vector3(side * (halfW - 0.15f + 1.2f), (top + 1f) * 0.5f - 1f, zc);
                pillar.transform.localRotation = Quaternion.Euler(0f, 0f, side * 3f);
            }

            // Cover the square frame faces with a rough pile of real stones, so the mouth reads as a rock arch.
            var face = Quaternion.LookRotation(o, Vector3.up);
            float faceZ = zc + depth * 0.5f;
            StoneLibrary.Pile(frame, "Stones_Lintel", frame.TransformPoint(new Vector3(0f, ceil + 2.0f, faceZ)), face,
                new Vector2(halfW * 2f + 5f, 4.6f), 2.0f, 11, 1.2f, CaveTint, true);
            for (int side = -1; side <= 1; side += 2)
                StoneLibrary.Pile(frame, side < 0 ? "Stones_PillarL" : "Stones_PillarR",
                    frame.TransformPoint(new Vector3(side * (halfW + 1.25f), ceil * 0.5f, faceZ)), face,
                    new Vector2(2.6f, ceil + 0.6f), 1.7f, 23 + side, 1.0f, CaveTint, true);
        }

        /// <summary>The cave-exit camp (campfire at RockShelter, bedroll 1.5 m right, 3.5 m back): kept clear of boulders.</summary>
        public static Vector2 CampClear => new Vector2(WorldLayout.RockShelter.x + 0.75f, WorldLayout.RockShelter.z - 1.75f);
        public const float CampClearRadius = 3f;

        private static void BuildPortal(Transform parent, string name, Vector3 mouth, Vector3 outward, Material rock, float length)
        {
            var portal = new GameObject(name).transform;
            portal.SetParent(parent, false);
            portal.position = mouth;

            var forward = new Vector3(outward.x, 0f, outward.z).normalized;
            var right = Vector3.Cross(Vector3.up, forward).normalized;
            var centre = mouth + forward * (length * 0.35f);

            // Boulders scattered around the opening.
            var boulders = new GameObject("Mouth_Boulders").transform;
            boulders.SetParent(portal, false);
            for (int i = 0; i < 7; i++)
            {
                // Scattered in front of the mouth only (never inside the tunnel).
                float side = (i % 2 == 0 ? -1f : 1f) * (3.6f + (i % 3) * 0.9f);
                Vector3 offset = right * side + forward * (2.5f + i * 1.6f);
                float scale = 1.6f + (i % 3) * 0.9f;
                // Not in the cave-exit camp between its campfire and the bedroll (play-test: a stone sat between them).
                var at = mouth + offset;
                if (Vector2.Distance(new Vector2(at.x, at.z), CampClear) < CampClearRadius) continue;
                var b = WorldAssets.Sphere(boulders, $"Boulder_{i}", offset + Vector3.up * 0.6f,
                    new Vector3(scale, scale * 0.75f, scale * 1.1f), rock);
                b.transform.localRotation = Quaternion.Euler(i * 23f, i * 41f, i * 17f);
                StoneLibrary.Skin(b, i + 3, 1.1f, false, null, CaveTint, true);
            }
        }

        // ------------------------------------------------------------------
        // Design markers
        // ------------------------------------------------------------------

        private static void BuildMarkers(Transform root)
        {
            var markers = new GameObject("Cave_Markers").transform;
            markers.SetParent(root, false);

            AddMarker(markers, "Marker_CaveMouth_Entrance", WorldLayout.CaveEntranceMouth + Vector3.up * 1.7f);
            AddMarker(markers, "Marker_ChamberA_Junction", WorldLayout.CaveChamberA + Vector3.up * 1.7f);
            var M = WorldLayout.CaveMainPath;
            var S = WorldLayout.CaveShortcut;
            AddMarker(markers, "Marker_SurvivorCorpse_Lighter", M[2].p + Vector3.up * 0.4f);
            AddMarker(markers, "Marker_TorchPuzzle_Brambles", M[3].p + Vector3.up * 1.2f);
            AddMarker(markers, "Marker_CrouchGap_MainRoute", Vector3.Lerp(M[4].p, M[5].p, 0.5f) + Vector3.up * 0.6f);
            AddMarker(markers, "Marker_LedgeClimb_1", M[7].p + Vector3.up * 1.7f);
            AddMarker(markers, "Marker_LedgeClimb_2", M[9].p + Vector3.up * 1.7f);
            AddMarker(markers, "Marker_TorchDies_BearRoar", M[10].p + Vector3.up * 1.7f);
            AddMarker(markers, "Marker_Shortcut_HighLip", S[1].p + Vector3.up * 1.2f);
            AddMarker(markers, "Marker_FloodLine_ActV", new Vector3(S[4].p.x, WorldLayout.CaveFloodY, S[4].p.z));
            AddMarker(markers, "Marker_ChamberB_Junction", WorldLayout.CaveChamberB + Vector3.up * 1.7f);
            AddMarker(markers, "Marker_CaveMouth_Exit_BearAmbush", WorldLayout.CaveExitMouth + Vector3.up * 1.7f);

            // Flammable bramble barrier prop on the main route (visual only - add
            // your burn script; no collider so it can never soft-lock the route).
            var brambles = new GameObject("Prop_BrambleBarrier").transform;
            brambles.SetParent(root.transform, false);
            brambles.position = WorldLayout.CaveMainPath[3].p;
            {
                var d = WorldLayout.CaveMainPath[4].p - WorldLayout.CaveMainPath[2].p; d.y = 0f;
                brambles.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
            }
            var brambleMat = WorldAssets.Get("M_Brambles", new Color(0.19f, 0.16f, 0.10f), 0.05f);
            var rng = new System.Random(7);
            for (int i = 0; i < 14; i++)
            {
                float px = (float)(rng.NextDouble() * 5.0 - 2.5);
                float pz = (float)(rng.NextDouble() * 2.0 - 1.0);
                // Rooted on the floor (they used to hang at random heights and looked like floating sticks).
                float h = 1.4f + (float)rng.NextDouble() * 1.2f;
                var twig = WorldAssets.Box(brambles, $"Bramble_{i:00}",
                    new Vector3(px, h * 0.5f - 0.08f, pz),
                    new Vector3(0.1f, h, 0.1f),
                    brambleMat, false);
                twig.transform.localRotation = Quaternion.Euler(
                    (float)rng.NextDouble() * 40f - 20f,
                    (float)rng.NextDouble() * 180f,
                    (float)rng.NextDouble() * 40f - 20f);
            }
        }

        /// <summary>Darker stone tint so the slab stones sit with the cave rock.</summary>
        private static readonly Color CaveTint = new Color(0.62f, 0.58f, 0.54f);

        /// <summary>
        /// The shortcut leaves chamber A from a shelf 3 m up (see WorldLayout.CaveShortcut[1]). This rock lip
        /// fills the ramp the tunnel spline would otherwise make, leaving a 2.7 m face towards chamber A:
        /// higher than a jump (1.1 m) or a mantle (2.1 m), so in Act III the player can only take the main route.
        /// In Act V the player comes the other way (chamber B -> A) and drops off the shelf into chamber A.
        /// Replaces the old rubble blocker. The collider is named Cave_* so it counts as cave rock.
        /// </summary>
        private static void BuildShortcutHighLip(Transform root, Material rock)
        {
            var S = WorldLayout.CaveShortcut;
            Vector3 a = S[0].p, b = S[1].p;
            Vector3 dir = b - a; dir.y = 0f;
            float len = dir.magnitude; dir /= len;
            const float front = 1.0f;                  // face distance from chamber A's centre (the tunnel floor starts rising here)
            float back = len - 0.4f;
            float top = b.y - 0.3f;                     // just under the shelf floor (a small step up at the back)
            float bottomY = a.y - 1f;

            var lip = new GameObject("Shortcut_HighLip").transform;
            lip.SetParent(root, false);
            lip.position = new Vector3(a.x, a.y, a.z) + dir * front;
            lip.rotation = Quaternion.LookRotation(dir, Vector3.up);

            float h = top - bottomY, d = back - front;
            var block = WorldAssets.Box(lip, "Cave_ShortcutLip", new Vector3(0f, bottomY - a.y + h * 0.5f, d * 0.5f), new Vector3(7f, h, d), rock, true);

            // Stones over the face and both sides, so it reads as a rock step and not a box.
            float faceH = top - a.y;
            var towardChamber = Quaternion.LookRotation(-dir, Vector3.up);
            StoneLibrary.Pile(lip, "Stones_LipFace", lip.TransformPoint(new Vector3(0f, faceH * 0.5f, -0.15f)), towardChamber,
                new Vector2(7.4f, faceH + 0.4f), 1.6f, 41, 0.8f, CaveTint);
            for (int side = -1; side <= 1; side += 2)
            {
                var sideRot = Quaternion.LookRotation(lip.right * side, Vector3.up);
                StoneLibrary.Pile(lip, side < 0 ? "Stones_LipSideL" : "Stones_LipSideR",
                    lip.TransformPoint(new Vector3(side * 3.6f, faceH * 0.5f, d * 0.5f)), sideRot,
                    new Vector2(d, faceH + 0.4f), 1.6f, 50 + side, 0.6f, CaveTint);
            }
        }

        /// <summary>
        /// Stalagmites at the foot of the tunnel walls, stalactites on the ceiling and loose stones,
        /// from the cave rock pack. Kept to the sides (never in the walking line), and away from the
        /// mouths, the crouch gap and the shortcut lip. No colliders.
        /// </summary>
        private static void BuildCaveDressing(Transform root)
        {
            if (!StoneLibrary.CaveRocksAvailable) return;
            var g = new GameObject("Cave_Dressing").transform;
            g.SetParent(root, false);
            var caveMat = StoneLibrary.CaveMaterial();
            int n = 0;
            var rng = new System.Random(5);

            bool OnCave(RaycastHit h) => h.collider.name.StartsWith("Cave_Path") || h.collider.name.StartsWith("Cave_Shared");

            void Along(CaveNode[] nodes, int skipStart, int skipEnd, System.Func<int, bool> skipNode)
            {
                for (int i = skipStart; i < nodes.Length - 1 - skipEnd; i++)
                {
                    if (skipNode(i) || skipNode(i + 1)) continue;
                    var p0 = new Vector3(nodes[i].p.x, nodes[i].CentreY, nodes[i].p.z);
                    var p1 = new Vector3(nodes[i + 1].p.x, nodes[i + 1].CentreY, nodes[i + 1].p.z);
                    var fwd = p1 - p0; fwd.y = 0f;
                    float segLen = fwd.magnitude;
                    if (segLen < 0.5f) continue;
                    fwd /= segLen;
                    var right = Vector3.Cross(Vector3.up, fwd);
                    for (float t = 1.2f; t < segLen - 0.8f; t += 2.6f)
                    {
                        var c = Vector3.Lerp(p0, p1, t / segLen);
                        float side = ((n + i) % 2 == 0) ? 1f : -1f;

                        // Stalagmite where the floor meets the wall.
                        if (Physics.Raycast(c, (right * side * 0.85f + Vector3.down * 0.55f).normalized, out var w, 8f) && OnCave(w))
                        {
                            float hgt = 0.7f + (float)rng.NextDouble() * 1.1f;
                            var pos = w.point - right * side * 0.25f;
                            if (Physics.Raycast(pos + Vector3.up * 1.5f, Vector3.down, out var fl, 4f) && OnCave(fl)) pos = fl.point;
                            var rot = Quaternion.Euler((float)rng.NextDouble() * 10f - 5f, (float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 10f - 5f);
                            StoneLibrary.Place(StoneLibrary.CavePrefab(n), caveMat, g, $"Stalagmite_{n}", pos + Vector3.up * (hgt * 0.45f), rot,
                                new Vector3(hgt * 0.45f, hgt, hgt * 0.4f));
                        }
                        // Stalactite hanging from the ceiling, on the other side.
                        if (n % 2 == 0 && Physics.Raycast(c, (-right * side * 0.5f + Vector3.up).normalized, out var ceil, 8f) && OnCave(ceil))
                        {
                            float hgt = 0.5f + (float)rng.NextDouble() * 0.8f;
                            var rot = Quaternion.Euler(180f + (float)rng.NextDouble() * 8f - 4f, (float)rng.NextDouble() * 360f, 0f);
                            StoneLibrary.Place(StoneLibrary.CavePrefab(n + 2), caveMat, g, $"Stalactite_{n}", ceil.point + Vector3.down * (hgt * 0.4f), rot,
                                new Vector3(hgt * 0.4f, hgt, hgt * 0.35f));
                        }
                        // A few loose stones on the floor by the wall.
                        if (StoneLibrary.Available && Physics.Raycast(c, (-right * side * 0.7f + Vector3.down).normalized, out var fl2, 8f) && OnCave(fl2))
                        {
                            float sc = 0.3f + (float)rng.NextDouble() * 0.35f;
                            StoneLibrary.Place(StoneLibrary.SmallPrefab(n), StoneLibrary.SmallMaterial(n, CaveTint), g, $"LooseStone_{n}",
                                fl2.point - right * side * -0.3f + Vector3.up * sc * 0.15f,
                                Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f), new Vector3(sc, sc * 0.4f, sc * 0.8f));
                        }
                        n++;
                    }
                }
            }

            var M = WorldLayout.CaveMainPath;
            Along(WorldLayout.CaveEntry, 1, 0, i => false);
            Along(M, 0, 0, i => i == 4 || i == 5);          // crouch gap stays clear
            Along(WorldLayout.CaveShortcut, 1, 0, i => i <= 1); // keep the lip and shelf clear
            Along(WorldLayout.CaveExit, 0, 1, i => false);
        }

        private static void AddMarker(Transform parent, string name, Vector3 worldPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
        }
    }
}
