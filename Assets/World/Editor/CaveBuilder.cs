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
            BuildShortcutBlocker(root.transform, rock);

            // Caps over the junction chambers hide the seams where tunnels meet.
            foreach (var ch in new[] { WorldLayout.CaveMainPath[0], WorldLayout.CaveMainPath[WorldLayout.CaveMainPath.Length - 1] })
            {
                var cap = WorldAssets.Box(root.transform, "Cave_ChamberCeilingCap", Vector3.zero, new Vector3(15f, 1.2f, 15f), rock, true);
                cap.transform.position = new Vector3(ch.p.x, ch.CeilingY + 0.9f, ch.p.z);
            }
            return root;
        }

        // ------------------------------------------------------------------
        // Tunnel mesh
        // ------------------------------------------------------------------

        private static void BuildTunnel(Transform parent, string name, CaveNode[] nodes, Material mat, string note)
        {
            var centres = new List<Vector3>();
            var halfWidths = new List<float>();
            var halfHeights = new List<float>();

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

                for (int i = 0; i < RingVertices; i++)
                {
                    float a = Mathf.PI * 2f * i / RingVertices;
                    float cx = Mathf.Cos(a);
                    float sy = Mathf.Sin(a);

                    // Flatten the bottom of the profile so the player walks on a floor.
                    float py = sy < -0.55f ? -0.72f : sy;

                    // Break up the surface so it reads as rock rather than a pipe.
                    float rough = 1f + (Mathf.PerlinNoise(i * 0.61f + 7.3f, s * 0.27f + 2.1f) - 0.5f) * 0.22f;
                    rough = Mathf.Clamp(rough, 0.78f, 1.22f);

                    Vector3 offset = right * (cx * rx * rough) + up * (py * ry * rough);
                    verts.Add(centre + offset);
                    uvs.Add(new Vector2(i / (float)RingVertices * 3f, travelled * 0.18f));
                }
            }

            for (int s = 0; s < centres.Count - 1; s++)
            {
                int rowA = s * RingVertices;
                int rowB = (s + 1) * RingVertices;
                for (int i = 0; i < RingVertices; i++)
                {
                    int i2 = (i + 1) % RingVertices;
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

            var mesh = new Mesh { name = name + "_Mesh" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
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
                p.y = WorldLayout.RadPondWaterY - 0.6f;
                float d = 1.6f + (i % 3) * 0.35f;
                var s = WorldAssets.Cylinder(stones, $"Stone_{i}", Vector3.zero, new Vector3(d, 0.75f, d * 0.85f), stoneMat, true);
                s.transform.position = p;
                s.transform.rotation = Quaternion.Euler(0f, i * 37f, 0f);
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
            WorldAssets.Box(overhang, "Overhang_Slab", new Vector3(0f, 0f, 0f), new Vector3(10f, 2.4f, 9f), rock)
                .transform.localRotation = Quaternion.Euler(-4f, 0f, 3f);
            WorldAssets.Box(overhang, "Overhang_Lip", new Vector3(0.8f, -0.4f, 2.6f), new Vector3(7f, 1.6f, 3f), rock)
                .transform.localRotation = Quaternion.Euler(6f, 8f, -5f);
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
        }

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
                var b = WorldAssets.Sphere(boulders, $"Boulder_{i}", offset + Vector3.up * 0.6f,
                    new Vector3(scale, scale * 0.75f, scale * 1.1f), rock);
                b.transform.localRotation = Quaternion.Euler(i * 23f, i * 41f, i * 17f);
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
            AddMarker(markers, "Marker_Shortcut_RubbleBlocker_ActIII", S[1].p + Vector3.up * 1.2f);
            AddMarker(markers, "Marker_FloodLine_ActV", new Vector3(S[3].p.x, WorldLayout.CaveFloodY, S[3].p.z));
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
                float py = (float)(rng.NextDouble() * 1.9);
                var twig = WorldAssets.Box(brambles, $"Bramble_{i:00}",
                    new Vector3(px, py, pz),
                    new Vector3(0.12f, 1.6f + (float)rng.NextDouble() * 1.2f, 0.12f),
                    brambleMat, false);
                twig.transform.localRotation = Quaternion.Euler(
                    (float)rng.NextDouble() * 40f - 20f,
                    (float)rng.NextDouble() * 180f,
                    (float)rng.NextDouble() * 40f - 20f);
            }
        }

        /// <summary>
        /// Rock-fall that seals the shortcut from chamber A during Act III, so the
        /// player has to take the main route. Story code disables it for Act V.
        /// </summary>
        private static void BuildShortcutBlocker(Transform root, Material rock)
        {
            var S = WorldLayout.CaveShortcut;
            var blocker = new GameObject("Shortcut_RubbleBlocker_ActIII").transform;
            blocker.SetParent(root, false);
            blocker.position = S[1].p;
            var d = S[2].p - S[0].p; d.y = 0f;
            blocker.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
            var wall = WorldAssets.Box(blocker, "Rubble_Collider", new Vector3(0f, 2.2f, 0f), new Vector3(6.5f, 4.6f, 1.6f), rock);
            wall.GetComponent<MeshRenderer>().enabled = false;
            for (int i = 0; i < 9; i++)
            {
                float sc = 1.1f + (i % 3) * 0.5f;
                var b = WorldAssets.Sphere(blocker, "Rubble_" + i,
                    new Vector3((i % 3 - 1) * 1.9f, 0.5f + (i / 3) * 1.25f, (i % 2) * 0.5f - 0.25f),
                    new Vector3(sc * 1.3f, sc, sc * 1.1f), rock);
                b.transform.localRotation = Quaternion.Euler(i * 31f, i * 47f, i * 13f);
            }
        }

        private static void AddMarker(Transform parent, string name, Vector3 worldPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
        }
    }
}
