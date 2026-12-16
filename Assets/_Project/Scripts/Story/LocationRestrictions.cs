using System;
using System.Collections.Generic;
using Subject22.Player;
using Subject22.Settings;
using Subject22.UI;
using Subject22.World;
using UnityEngine;

namespace Subject22.Story
{
    /// <summary>Story boundaries for mission sites, anchored to landmarks in the generated world.</summary>
    [DefaultExecutionOrder(500)]
    public sealed class LocationRestrictions : MonoBehaviour
    {
        sealed class Region
        {
            public Bounds Bounds;
            public bool Underground;
            public Func<bool> Unlocked;
            public string Hint;
            public Transform Veils;

            public bool Locked => Enforced && !Unlocked();
            public bool Contains(Vector3 p) => Bounds.Contains(p) && (!Underground || WorldArea.UnderTerrain(p));
        }

        readonly List<Region> _regions = new List<Region>();
        FirstPersonController _player;
        CharacterController _controller;
        ActGate[] _passages;
        Vector3 _previous;
        float _nextHint;

        public static bool Enforced => ActGate.Enforced && !DevMode.BypassLocations;

        static bool StepDone(string step) => StoryState.Has("obj_" + step);
        static bool CaveUnlocked => ActGate.ActReached(4) ||
            ActGate.ActReached(3) && (StepDone("a3_radio") || StoryState.Has(WarRadio.FlagMorse));
        static bool MountainUnlocked => ActGate.ActReached(5) ||
            ActGate.ActReached(4) && (StepDone("a4_boat") || StoryState.Has("act4_boat_boarded"));
        public static bool CanBoardBoat => !Enforced || ActGate.ActReached(5) ||
            ActGate.ActReached(4) && (StepDone("a4_shelter") || StoryState.Has("camp_rock_shelter"));

        public static bool PassageUnlocked(string name) => name switch
        {
            "ActGate_Cave_Entrance" or "ActGate_Cave_Exit" => CaveUnlocked,
            "ActGate_Mountain_RoadA" => MountainUnlocked,
            _ => true,
        };

        public static string PassageHint(string name, string fallback) =>
            name.StartsWith("ActGate_Cave_") && ActGate.ActReached(3) ? "I should answer the radio first." :
            name == "ActGate_Mountain_RoadA" && ActGate.ActReached(4) ? "I should take the boat across first." : fallback;

        void Awake()
        {
            _player = GetComponent<FirstPersonController>();
            _controller = GetComponent<CharacterController>();
            _passages = FindObjectsByType<ActGate>();
            _previous = transform.position;
            Add("Zone02_AbandonedTown", new Vector3(0f, 8f, 0f), new Vector3(113f, 60f, 58f),
                () => StepDone("a1_cliff") || ActGate.ActReached(2), "I should go to the cliff first.");
            Add("Camp_ActII", new Vector3(0f, 9f, 0f), new Vector3(33f, 50f, 34f),
                () => ActGate.ActReached(2), "I should finish checking the radio before going to the camp.");
            // The mouth colliders supply the local walls. This also catches alternate routes into the underground footprint.
            Add("Marker_CaveMouth_Entrance", new Vector3(24f, -4.7f, 42f), new Vector3(67f, 26f, 76f),
                () => CaveUnlocked, "I should finish at the camp and answer the radio first.", underground: true, showVeils: false);
            Add("Marker_FloodLine_ActV", new Vector3(0f, -4f, 0f), new Vector3(23f, 22f, 23f),
                () => ActGate.ActReached(6) || StoryState.Has("slept_a5_sleep"), "I'll come back to this passage later.", underground: true);
            Add("FastTravel_rock_shelter", Vector3.up * 3f, new Vector3(8f, 20f, 7f),
                () => StepDone("a3_exit") || ActGate.ActReached(4), "I should find my way through the cave first.");
            Add("Dock_Deck", new Vector3(2f, 1f, -1f), new Vector3(12f, 33f, 9f),
                () => CanBoardBoat, "I should make camp at the shelter before taking the boat.");
            Add("Zone06_MassiveMountain_Church_Waterfall", new Vector3(-24f, -47f, 0f), new Vector3(146f, 156f, 132f),
                () => MountainUnlocked, "I should take the boat across first.");
            Add("Zone06_ChurchBunker_Campsite3", new Vector3(0f, -7f, 0f), new Vector3(25f, 15f, 24f),
                () => StepDone("a4_church") || ActGate.ActReached(5), "I should find the church first.", underground: true);
            // Play-test: the bunker could be walked to the girl in the dark before the power was on.
            Add("Body_ChurchGirl", Vector3.zero, new Vector3(30f, 10f, 26f),
                () => StoryState.Has(World.BunkerPower.PowerFlag) || ActGate.ActReached(5), "Too dark to go any further. I need the lights on.", underground: true);
            Add("Spawn_Eagle_Descent", new Vector3(12f, -41f, -2f), new Vector3(37f, 93f, 27f),
                () => ActGate.ActReached(6), "I'm not ready to climb down the waterfall.");
            Add("Area_island2", new Vector3(8f, 45f, 0f), new Vector3(184f, 190f, 204f),
                () => ActGate.ActReached(7), "There's still too much to do before crossing.");
            Add("Zone07_UnexploredHousing", Vector3.up * 9f, new Vector3(68f, 60f, 55f),
                () => ActGate.ActReached(7), "I'll come back to these houses later.");
            Add("Area_lighthouse", Vector3.up * 20f, new Vector3(21f, 56f, 21f),
                () => StoryState.Has(LighthouseEnding.GateOpen) || StepDone("a7_gate"), "I should pry open the lighthouse gate first.");
        }

        void Add(string landmark, Vector3 offset, Vector3 size, Func<bool> unlocked, string hint,
            bool underground = false, bool showVeils = true)
        {
            var anchor = GameObject.Find(landmark);
            if (anchor == null) return;
            var region = new Region
            {
                Bounds = new Bounds(anchor.transform.position + offset, size),
                Underground = underground,
                Unlocked = unlocked,
                Hint = hint,
            };
            _regions.Add(region);
            if (!showVeils) return;
            var root = new GameObject("Location veil - " + landmark).transform;
            root.position = region.Bounds.center;
            region.Veils = root;
            var extents = size * 0.5f;
            LocationVeil.Create(root, Vector3.forward * extents.z, Quaternion.identity, new Vector2(size.x, size.y));
            LocationVeil.Create(root, Vector3.back * extents.z, Quaternion.identity, new Vector2(size.x, size.y));
            LocationVeil.Create(root, Vector3.right * extents.x, Quaternion.Euler(0f, 90f, 0f), new Vector2(size.z, size.y));
            LocationVeil.Create(root, Vector3.left * extents.x, Quaternion.Euler(0f, 90f, 0f), new Vector2(size.z, size.y));
            if (underground) return;
            LocationVeil.Create(root, Vector3.up * extents.y, Quaternion.Euler(90f, 0f, 0f), new Vector2(size.x, size.z));
            LocationVeil.Create(root, Vector3.down * extents.y, Quaternion.Euler(90f, 0f, 0f), new Vector2(size.x, size.z));
        }

        void OnDestroy()
        {
            foreach (var region in _regions)
                if (region.Veils != null) Destroy(region.Veils.gameObject);
        }

        public string DestinationBlock(Vector3 point)
        {
            foreach (var region in _regions)
                if (region.Locked && region.Contains(point)) return region.Hint;
            return null;
        }

        public bool CanDiscover(WorldArea area, Vector3 point)
        {
            if (!Enforced) return true;
            if (area.Id == "island2" || area.Id == "port" || area.Id == "lighthouse")
                return ActGate.ActReached(7);
            if (area.Id != "cave") return true;
            if (!CaveUnlocked) return false;
            foreach (var gate in _passages)
            {
                if (gate == null || !gate.name.StartsWith("ActGate_Cave_")) continue;
                if (Vector3.Dot(point - gate.transform.position, gate.transform.forward) < 0.3f) return false;
            }
            return true;
        }

        public bool CanTeleport(Vector3 point)
        {
            if ((point - transform.position).sqrMagnitude < 0.01f) return true;
            var blocked = DestinationBlock(point);
            if (blocked == null) return true;
            ShowHint(blocked);
            return false;
        }

        public void Arrived(Vector3 point) => _previous = point;

        void LateUpdate()
        {
            var point = transform.position;
            // Play-test: on the boat, a push-back left the player behind and the boat rowed on alone.
            if (Subject22.World.Boat.Riding) { _previous = point; return; }
            var movement = point - _previous;
            float distance = movement.magnitude;
            float allowed = distance;
            string hint = null;
            foreach (var region in _regions)
            {
                bool locked = region.Locked;
                if (region.Veils != null)
                {
                    bool visible = locked && region.Bounds.SqrDistance(point) < 18f * 18f &&
                        (!region.Underground || WorldArea.UnderTerrain(point));
                    if (region.Veils.gameObject.activeSelf != visible) region.Veils.gameObject.SetActive(visible);
                }
                // Let a player already inside leave after a developer override is turned off.
                if (!locked || distance < 0.001f || region.Contains(_previous)) continue;
                float entry;
                if (region.Underground)
                {
                    if (!region.Contains(point)) continue;
                    entry = 0f;
                }
                else if (!region.Bounds.IntersectRay(new Ray(_previous, movement / distance), out entry) || entry >= allowed) continue;
                allowed = Mathf.Max(0f, entry - 0.035f);
                hint = region.Hint;
            }
            if (distance >= 0.001f)
                foreach (var gate in _passages)
                {
                    if (gate == null || !gate.BlocksCrossing(_previous, point, out float fraction) || fraction * distance >= allowed) continue;
                    allowed = Mathf.Max(0f, fraction * distance - 0.035f);
                    hint = PassageHint(gate.name, gate.Message);
                }
            if (hint != null)
            {
                point = _previous + movement * (allowed / distance);
                bool controllerEnabled = _controller.enabled;
                _controller.enabled = false;
                transform.position = point;
                _controller.enabled = controllerEnabled;
                _player.ClearVelocity();
                ShowHint(hint);
            }
            _previous = point;
        }

        void ShowHint(string message)
        {
            if (Time.unscaledTime < _nextHint || StartMenu.Active) return;
            _nextHint = Time.unscaledTime + 2.5f;
            ScreenUI.Hint(message, 3f);
        }
    }
}
