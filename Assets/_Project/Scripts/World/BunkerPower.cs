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
    /// Play-test order (VOICE_LINES A4_15-A4_23): the connector cables lie in the church; down in the dark bunker
    /// ("What is that bad smell?") they're wired to the <see cref="FuseBox"/>; the generator up top starts only once
    /// the player has been down and the box is wired; then the fuse is switched on. Until then a wall with a veil
    /// closes the corridor between the fuse box and the girl's room.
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

        [SerializeField] FuseBox electricBox;
        [Tooltip("Solid wall across the corridor between the fuse box and the girl's room, until the lights are on.")]
        [SerializeField] Collider darkBlock;
        [Tooltip("Lights that aren't the bunker's own (the daylight down the open hatch): never switched off.")]
        [SerializeField] Light[] alwaysOn = new Light[0];
        Renderer _veil;
        float _nextBlockHint;
        [Tooltip("Groups switched on with the power (e.g. the corridor lights, built switched off).")]
        [SerializeField] GameObject[] switchedOn = new GameObject[0];

        readonly List<Light> _lights = new List<Light>();
        readonly List<Renderer> _glowing = new List<Renderer>();
        MaterialPropertyBlock _dark;
        bool? _powered;

        public void Configure(FuseBox box, GameObject[] groups, Interactable generator, Collider darkBlock, Light[] alwaysOn)
        {
            electricBox = box;
            switchedOn = groups;
            this.generator = generator;
            this.darkBlock = darkBlock;
            this.alwaysOn = alwaysOn ?? new Light[0];
        }

        public Collider DarkBlock => darkBlock;

        public Interactable Generator => generator;

        public bool Powered => StoryState.Has(PowerFlag);
        public FuseBox ElectricBox => electricBox;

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
            foreach (var l in GetComponentsInChildren<Light>(true))
                if (System.Array.IndexOf(alwaysOn, l) < 0) _lights.Add(l);
            // Play-test: the way to the girl could be walked in the dark, before any of the power steps. A veil shows
            // where it's closed (the same look as the other story boundaries).
            if (darkBlock is BoxCollider bc)
                _veil = LocationVeil.Create(bc.transform, bc.center, Quaternion.Euler(0f, 90f, 0f), new Vector2(bc.size.z, bc.size.y));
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
            if (_player == null) { var p = FindAnyObjectByType<Subject22.Player.FirstPersonController>(); if (p != null) _player = p.transform; }
            if (generator != null && generator.enabled)
            {
                if (!StoryState.Has(EnteredFlag) && electricBox != null)
                {
                    if (_player == null) { var p = FindAnyObjectByType<Subject22.Player.FirstPersonController>(); if (p != null) _player = p.transform; }
                    if (_player != null)
                    {
                        var d = _player.position - electricBox.transform.position;
                        if (d.y < 1f && new Vector2(d.x, d.z).magnitude < 16f)
                        {
                            StoryState.Set(EnteredFlag);
                            Subject22.UI.ScreenUI.SayVoice("A4_18", "What is that bad smell?");
                        }
                    }
                }
                bool inside = StoryState.Has(EnteredFlag) || !ActGate.Enforced;
                bool wired = StoryState.Has(FuseBox.WiredFlag) || !ActGate.Enforced;
                generator.SetBlocked(!inside || !wired, !inside
                    ? "A generator. No line running from it... I'd better see what it's meant to power first."
                    : "Nothing's wired to it yet. The fuse box down there first.");
            }
            // Play-test: no subtitles for a long stretch here. The Act IV lines at the church and at the girl (VOICE_LINES).
            if (_player != null && Time.frameCount % 15 == 0)
            {
                if (_church == null) _church = GameObject.Find("Zone06_Church")?.transform;
                if (_girl == null) _girl = GameObject.Find("Body_ChurchGirl")?.transform;
                Line(_church, 14f, "line_a4_14", "A4_14", "A church. Up here?", true);
                Line(_girl, 3.5f, "line_a4_19", "A4_19", "Damn... too late.", on);
            }
            if (darkBlock != null)
            {
                bool closed = !on && ActGate.Enforced;
                if (darkBlock.enabled != closed) darkBlock.enabled = closed;
                if (_veil != null && _veil.enabled != closed) _veil.enabled = closed;
                if (closed && _player != null && Time.time > _nextBlockHint &&
                    darkBlock.bounds.SqrDistance(_player.position + Vector3.up) < 1.2f)
                {
                    _nextBlockHint = Time.time + 6f;
                    Subject22.UI.ScreenUI.Hint("Too dark to go any further. The fuse box needs power first.", 3f);
                }
            }
        }

        Transform _church, _girl;

        void Line(Transform at, float radius, string flag, string id, string text, bool allowed)
        {
            if (!allowed || at == null || StoryState.Has(flag)) return;
            var d = _player.position - at.position;
            if (Mathf.Abs(d.y) > 6f || new Vector2(d.x, d.z).magnitude > radius) return;
            StoryState.Set(flag);
            Subject22.UI.ScreenUI.SayVoice(id, text);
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
