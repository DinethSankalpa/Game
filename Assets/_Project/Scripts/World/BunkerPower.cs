using System.Collections.Generic;
using Subject22.Interaction;
using Subject22.Story;
using UnityEngine;

namespace Subject22.World
{
    /// <summary>
    /// The church (summit) bunker has no light until it is powered (playtest): every light in it (the caged bulbs,
    /// the corridor lights and the glowsticks' glow) is off until the player has started the generator up top
    /// ("Start the generator", sets <see cref="GeneratorFlag"/>) and then wired the electric box inside
    /// ("Wire up the electric box", sets <see cref="PowerFlag"/>). The box says it has no power until the
    /// generator runs. Developer mode (pause menu) lets the box be wired without the generator.
    /// The generator itself won't start until the player has been down in the bunker (play-test: it could be started
    /// first): <see cref="EnteredFlag"/> is set the first time they're below the hatch, near the electric box.
    /// The full cable puzzle (carry the cable from the generator, about 25 m) is TODO P4.
    /// Sits on Zone06_ChurchBunker_Campsite3; placed by Subject 22 > Build Steps > 8.
    /// </summary>
    public sealed class BunkerPower : MonoBehaviour
    {
        public const string GeneratorFlag = "church_generator_on";
        public const string PowerFlag = "church_bunker_power";
        public const string EnteredFlag = "church_bunker_entered";

        [SerializeField] Interactable generator;
        Transform _player;

        [SerializeField] Interactable electricBox;
        [Tooltip("Groups switched on with the power (e.g. the corridor lights, built switched off).")]
        [SerializeField] GameObject[] switchedOn = new GameObject[0];

        readonly List<Light> _lights = new List<Light>();
        readonly List<Renderer> _glowing = new List<Renderer>();
        MaterialPropertyBlock _dark;
        bool? _powered;

        public void Configure(Interactable box, GameObject[] groups, Interactable generator = null)
        {
            electricBox = box;
            switchedOn = groups;
            this.generator = generator;
        }

        public Interactable Generator => generator;

        public bool Powered => StoryState.Has(PowerFlag);
        public Interactable ElectricBox => electricBox;

        void Start()
        {
            // The corridor lights are built with each light's object switched off: switch them on here, and let the
            // group (and each Light's enabled) follow the power from now on.
            foreach (var g in switchedOn)
            {
                if (g == null) continue;
                g.SetActive(true);
                foreach (var l in g.GetComponentsInChildren<Light>(true)) l.gameObject.SetActive(true);
            }
            foreach (var l in GetComponentsInChildren<Light>(true)) _lights.Add(l);
            // Emissive bits (bulb glass, glowsticks): darkened with a property block while there's no power.
            foreach (var r in GetComponentsInChildren<Renderer>(true))
                foreach (var m in r.sharedMaterials)
                    if (m != null && m.IsKeywordEnabled("_EMISSION")) { _glowing.Add(r); break; }
            _dark = new MaterialPropertyBlock();
            _dark.SetColor("_EmissionColor", Color.black);
            Apply(Powered);
        }

        void Update()
        {
            bool on = Powered;
            if (_powered != on) Apply(on);
            if (!StoryState.Has(EnteredFlag) && electricBox != null)
            {
                if (_player == null) { var p = FindAnyObjectByType<Subject22.Player.FirstPersonController>(); if (p != null) _player = p.transform; }
                if (_player != null)
                {
                    var d = _player.position - electricBox.transform.position;
                    if (d.y < 1f && new Vector2(d.x, d.z).magnitude < 16f)
                    {
                        StoryState.Set(EnteredFlag);
                        Subject22.UI.ScreenUI.Say(new[] { "Hello? Anyone inside?", "What is that bad smell?" });
                    }
                }
            }
        }

        // ------------------------------------------------------------------ the power order (play-test 10 Dec)
        // Dark bunker and the smell → wire the church's cables to the fuse box → up top, connect the cable to the
        // generator and start it → back down, switch the fuse box on → light. The fuse box and the generator are
        // Interactables whose flags are PowerFlag and GeneratorFlag; Interactable asks these for prompt and use.

        public const string WiredFlag = "church_fusebox_wired";
        static bool Has(string f) => StoryState.Has(f);

        static bool HasCables(Subject22.Items.Inventory bag)
        {
            if (bag == null) return false;
            foreach (var kv in bag.Items) if (kv.Key != null && kv.Key.name == "ConnectorCables" && kv.Value > 0) return true;
            return false;
        }

        public static string BoxPrompt(PlayerInteractor who) =>
            !Has(WiredFlag) ? (HasCables(who != null ? who.Inventory : null) ? "Wire the cables to the fuse box" : "A fuse box. No cable to it. There were cables in the church.")
            : !Has(GeneratorFlag) ? "No power. The generator up top isn't running."
            : !Has(PowerFlag) ? "Switch on the fuse box" : "";

        public static bool CanUseBox(PlayerInteractor who) =>
            !Has(WiredFlag) ? HasCables(who != null ? who.Inventory : null) : Has(GeneratorFlag) && !Has(PowerFlag);

        public static void UseBox(PlayerInteractor who)
        {
            if (!CanUseBox(who)) return;
            if (!Has(WiredFlag))
            {
                var bag = who != null ? who.Inventory : null;
                if (bag != null)
                    foreach (var kv in new List<KeyValuePair<Subject22.Items.ItemDefinition, int>>(bag.Items))
                        if (kv.Key != null && kv.Key.name == "ConnectorCables") bag.Remove(kv.Key, kv.Value);
                StoryState.Set(WiredFlag);
                Subject22.UI.ScreenUI.Say(new[] { "That's this end. Now the generator up top." });
                return;
            }
            StoryState.Set(PowerFlag);
            Subject22.UI.ScreenUI.Say(new[] { "Lights. Finally." });
        }

        public static string GeneratorPrompt() =>
            Has(GeneratorFlag) ? "" : Has(WiredFlag) ? "Connect the cable and start the generator"
            : "A generator. No line running from it. I'd better see what it's meant to power first.";

        public static bool CanUseGenerator() => Has(WiredFlag) && !Has(GeneratorFlag);

        public static void UseGenerator()
        {
            if (!CanUseGenerator()) return;
            StoryState.Set(GeneratorFlag);
            Subject22.UI.ScreenUI.Say(new[] { "Come on... start. ...There we go.", "Now the fuse box down below." });
        }

        void Apply(bool on)
        {
            _powered = on;
            foreach (var g in switchedOn) if (g != null) g.SetActive(on);
            foreach (var l in _lights) if (l != null) l.enabled = on;
            foreach (var r in _glowing)
            {
                if (r == null) continue;
                if (on) r.SetPropertyBlock(null); else r.SetPropertyBlock(_dark);
            }
        }
    }
}
