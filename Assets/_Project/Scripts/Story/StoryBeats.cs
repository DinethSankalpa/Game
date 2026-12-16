using System.Collections.Generic;
using Subject22.Interaction;
using Subject22.Items;
using Subject22.Player;
using Subject22.UI;
using Subject22.World;
using UnityEngine;

namespace Subject22.Story
{
    /// <summary>
    /// Story beats from the 10 Dec play-test that live outside any one prop (Docs/PLAYER_TESTING_FEEDBACK.md):
    /// <list type="bullet">
    /// <item>Act IV: the connector cables lie in the church (gold sparkle); the church bunker's batteries say
    /// "we can head home now"; past the bunker's fuse box it's too dark to go on until the power is on (a veil, in
    /// LocationRestrictions); "Damn... too late." at the girl.</item>
    /// <item>Act V: fast travel to the cave-exit camp (the only place open), rain starts, sleep till morning, still
    /// raining; the cave is flooded, swim through; at home the bunker is flooded (water shown only from now on) and the
    /// hatch won't let him in; fast travel to the church bunker (burial video, FastTravelPoint); sleep.</item>
    /// <item>Act VI: wash in the ledge pond and see the lighthouse.</item>
    /// <item>Loot sparkles: gold on story loot (weapons, tools, key items, batteries), white on ordinary loot.</item>
    /// </list>
    /// Installs itself when the scene has the world; nothing for the builders to do.
    /// </summary>
    public sealed class StoryBeats : MonoBehaviour
    {
        public const string ArrivedCampFlag = "a5_arrived_camp";
        public const string BunkerFloodedFlag = "a5_bunker_flooded";
        public const string BurialFlag = "cutscene_burial_seen";
        public const string BathFlag = "a6_bathed";
        public const string BatteriesFlag = "act4_batteries_taken";

        const string SaidRain = "a5_said_rain", SaidWake = "a5_said_wake", SaidCaveFlood = "a5_said_cave_flood",
                     SaidGirl = "act4_said_girl", SaidAfterBurial = "a5_said_after_burial";

        static StoryBeats _instance;
        Transform _player;
        FirstPersonController _fpc;
        float _rainSince = -1f;
        GameObject _rain;
        AudioSource _rainAudio;
        GameObject _bunkerWater;
        Pickup _batteries;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => _instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (FindAnyObjectByType<StoryBeats>() != null || GameObject.Find("FastTravel_rock_shelter") == null) return;
            new GameObject("StoryBeats").AddComponent<StoryBeats>();
        }

        void Awake() => _instance = this;

        void Start()
        {
            _fpc = FindAnyObjectByType<FirstPersonController>();
            if (_fpc != null) _player = _fpc.transform;
            ChurchCables.Install();
            Bathe.Install();
            var b = GameObject.Find("Loot_2Batteries_Tape_Wires");
            if (b != null) _batteries = b.GetComponent<Pickup>();
            TintLootSparkles();
        }

        static bool Has(string f) => StoryState.Has(f);
        static bool Done(string step) => StoryState.Has("obj_" + step);

        // ------------------------------------------------------------------ fast travel (FastTravelPoint asks)

        /// <summary>Why the story doesn't want the player to travel to this camp now, or null.</summary>
        public static string TravelBlock(string id)
        {
            if (!LocationRestrictions.Enforced) return null;
            if (id == "bunker" && Has(BunkerFloodedFlag)) return "It's all underwater.";
            if (!ActGate.ActReached(5) || Has(BurialFlag)) return null;
            if (!Has(ArrivedCampFlag)) return id == "rock_shelter" ? null : "I should head for the camp by the cave first.";
            if (!Has(BunkerFloodedFlag)) return "Not now. I'm going home through the cave.";
            return id == "church_bunker" ? null : "The church bunker. It's all I've got left.";
        }

        // ------------------------------------------------------------------ every frame

        void Update()
        {
            if (_player == null || CutsceneVideo.Active || StartMenu.Active) return;
            Vector3 p = _player.position;

            // Act I: the machete only comes from the metal box by the dog (play-test: a continued save had it early).
            if (LocationRestrictions.Enforced && !ActGate.ActReached(2) && !Has(MacheteBox.Flag) && Time.frameCount % 30 == 0) GuardMachete();

            // Act IV: the batteries in the church bunker.
            if (_batteries != null && _batteries.Taken && !Has(BatteriesFlag))
            {
                StoryState.Set(BatteriesFlag);
                ScreenUI.Say(new[] { "Batteries... and they're good. We can head home now. The radio gets another chance." });
            }
            // Act IV: the girl, once there's light.
            if (!Has(SaidGirl) && Has(BunkerPower.PowerFlag) && Near("Body_ChurchGirl", 7f))
            {
                StoryState.Set(SaidGirl);
                ScreenUI.Say(new[] { "Damn... too late." });
            }

            // Act V: arriving at the cave-exit camp (by fast travel or on foot), then the rain.
            if (ActGate.ActReached(5) && !Has(ArrivedCampFlag) && Near("FastTravel_rock_shelter", 14f))
            {
                StoryState.Set(ArrivedCampFlag);
                _rainSince = Time.time;
            }
            if (Has(ArrivedCampFlag) && !Has(SaidRain) && (_rainSince < 0f || Time.time - _rainSince > 4f))
            {
                StoryState.Set(SaidRain);
                ScreenUI.Say(new[] { "Great. Rain.", "Nothing to do but wait it out. Sleep." });
            }
            Rain(Has(SaidRain) && !Has(SaidAfterBurial));
            if (Has("slept_a5_sleep") && !Has(SaidWake))
            {
                StoryState.Set(SaidWake);
                ScreenUI.Say(new[] { "Still pouring." });
            }
            if (Has("slept_a5_sleep") && !Has(SaidCaveFlood) && Near("Marker_FloodLine_ActV", 18f))
            {
                StoryState.Set(SaidCaveFlood);
                ScreenUI.Say(new[] { "The cave's flooded. ...Then I swim." });
            }

            // Act V: home, flooded.
            if (Done("a5_flood") && !Has(BunkerFloodedFlag) && NearHatch(3f)) FloodedHome();
            if (Has(BunkerFloodedFlag)) ShowBunkerWater();

            // Act V: after the burial (the video plays on arrival at the church bunker, FastTravelPoint).
            if (Has(BurialFlag))
            {
                var girl = GameObject.Find("Body_ChurchGirl");
                if (girl != null) girl.SetActive(false);
                if (!Has(SaidAfterBurial)) { StoryState.Set(SaidAfterBurial); ScreenUI.Say(new[] { "Tomorrow. ...Just get through tonight." }); }
            }
        }

        void GuardMachete()
        {
            var bag = _player.GetComponent<Inventory>();
            var machete = ItemCatalog.Find("MacheteKnife");
            if (bag == null || machete == null || !bag.Has(machete)) return;
            bag.Remove(machete, bag.Count(machete));
            var knife = ItemCatalog.Find("RustyKnife");
            if (knife != null && !bag.Has(knife)) bag.Add(knife);
        }

        bool Near(string name, float radius)
        {
            var go = GameObject.Find(name);
            if (go == null) return false;
            var d = _player.position - go.transform.position;
            return Mathf.Abs(d.y) < 12f && new Vector2(d.x, d.z).magnitude < radius;
        }

        static Openable StartHatch()
        {
            var bunker = GameObject.Find("Zone01_StartingBunker");
            if (bunker == null) return null;
            foreach (var o in bunker.GetComponentsInChildren<Openable>(true))
                if (o.transform.parent != null && o.transform.parent.name == "Bunker_LadderShaft") return o;
            return null;
        }

        bool NearHatch(float r)
        {
            var h = StartHatch();
            if (h == null) return false;
            var d = _player.position - h.transform.position;
            return d.y > -0.8f && d.y < 3f && new Vector2(d.x, d.z).magnitude < r;
        }

        void FloodedHome()
        {
            StoryState.Set(BunkerFloodedFlag);
            var h = StartHatch();
            if (h != null) { h.Open(); h.SetLocked(true, "It's all underwater."); }
            ShowBunkerWater();
            ScreenUI.Say(new[]
            {
                "Nooo! Everything's underwater... Oh shit, the radio!! I can't reach anyone. I'm stuck on this damn island... shit.",
                "...The church bunker. It's all I've got left.",
            });
        }

        /// <summary>Water filling the starting bunker: made only from the flood on (play-test: no water before).</summary>
        void ShowBunkerWater()
        {
            if (_bunkerWater != null) return;
            var h = StartHatch();
            var radio = GameObject.Find("Prop_WarRadio");
            if (h == null || radio == null) return;
            var flood = FindAnyObjectByType<CaveFlood>(FindObjectsInactive.Include);
            Material mat = null;
            if (flood != null && flood.Water != null && flood.Water.GetComponent<Renderer>() != null) mat = flood.Water.GetComponent<Renderer>().sharedMaterial;
            _bunkerWater = new GameObject("Bunker_FloodWater");
            // One sheet in the shaft just under the hatch, one over the whole room (the room is full to the ceiling).
            Sheet(_bunkerWater.transform, new Vector3(h.transform.position.x, h.transform.position.y - 0.9f, h.transform.position.z), 4f, mat);
            Sheet(_bunkerWater.transform, radio.transform.position + Vector3.up * 2.4f, 24f, mat);
            var h2 = StartHatch();
            if (h2 != null) h2.SetLocked(true, "It's all underwater.");
        }

        static void Sheet(Transform parent, Vector3 at, float size, Material mat)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Plane);
            q.name = "Water";
            Destroy(q.GetComponent<Collider>());
            q.transform.SetParent(parent, false);
            q.transform.position = at;
            q.transform.localScale = new Vector3(size / 10f, 1f, size / 10f);
            var r = q.GetComponent<Renderer>();
            if (mat != null) r.sharedMaterial = mat;
            else r.material.color = new Color(0.12f, 0.2f, 0.16f, 0.85f);
        }

        // ------------------------------------------------------------------ rain

        void Rain(bool on)
        {
            if (on && _rain == null)
            {
                _rain = new GameObject("Rain");
                var ps = _rain.AddComponent<ParticleSystem>();
                var main = ps.main;
                main.startLifetime = 1.1f;
                main.startSpeed = 18f;
                main.startSize3D = true;
                main.startSizeX = 0.025f; main.startSizeY = 0.5f; main.startSizeZ = 0.025f;
                main.startColor = new Color(0.75f, 0.8f, 0.85f, 0.45f);
                main.maxParticles = 4000;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                var em = ps.emission; em.rateOverTime = 2600f;
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(40f, 1f, 40f);
                _rain.transform.rotation = Quaternion.Euler(90f, 0f, 0f);   // emit downwards
                var r = _rain.GetComponent<ParticleSystemRenderer>();
                r.renderMode = ParticleSystemRenderMode.Stretch;
                r.lengthScale = 2.5f;
                var m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
                m.SetColor("_BaseColor", new Color(0.8f, 0.85f, 0.9f, 0.35f));
                m.SetFloat("_Surface", 1f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.renderQueue = 3000;
                r.sharedMaterial = m;
                var c = ps.collision; c.enabled = true; c.type = ParticleSystemCollisionType.World; c.lifetimeLoss = 1f; c.quality = ParticleSystemCollisionQuality.Low;
                _rainAudio = _rain.AddComponent<AudioSource>();
                _rainAudio.clip = Subject22.Audio.SoundBank.Pick("Amb.Rain");
                _rainAudio.loop = true; _rainAudio.spatialBlend = 0f; _rainAudio.volume = 0.55f;
                if (_rainAudio.clip != null) _rainAudio.Play();
            }
            else if (!on && _rain != null) { Destroy(_rain); _rain = null; }
            if (_rain != null)
            {
                // Over the player, and quiet underground (the cave, the bunkers).
                _rain.transform.position = _player.position + Vector3.up * 14f;
                bool under = WorldArea.UnderTerrain(_player.position + Vector3.up);
                var em = _rain.GetComponent<ParticleSystem>().emission;
                em.enabled = !under;
                if (_rainAudio != null) _rainAudio.volume = Mathf.MoveTowards(_rainAudio.volume, under ? 0.15f : 0.55f, Time.deltaTime);
            }
        }

        // ------------------------------------------------------------------ loot sparkle colours

        static void TintLootSparkles()
        {
            foreach (var ps in FindObjectsByType<ParticleSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (ps.transform.parent == null || ps.transform.parent.name != "LootSparkle") continue;
                var pickup = ps.GetComponentInParent<Pickup>();
                bool story = pickup != null && IsStoryLoot(pickup);
                var main = ps.main;
                main.startColor = story
                    ? new ParticleSystem.MinMaxGradient(new Color(2.2f, 1.6f, 0.6f, 0.9f), new Color(1.6f, 1.1f, 0.4f, 0.7f))
                    : new ParticleSystem.MinMaxGradient(new Color(1.5f, 1.5f, 1.55f, 0.7f), new Color(1.1f, 1.1f, 1.2f, 0.5f));
                var light = ps.transform.parent.GetComponentInChildren<Light>(true);
                if (light != null) light.color = story ? new Color(1f, 0.8f, 0.45f) : new Color(0.85f, 0.9f, 1f);
            }
        }

        static bool IsStoryLoot(Pickup p)
        {
            foreach (var a in p.Items)
            {
                if (a.item == null) continue;
                var c = a.item.Category;
                if (c == ItemCategory.Weapon || c == ItemCategory.KeyItem || c == ItemCategory.Trinket || a.item.name == "Battery") return true;
            }
            return false;
        }
    }

    /// <summary>The connector cables, lying in the church (play-test: they were lost). Hold E to take them.</summary>
    public sealed class ChurchCables : MonoBehaviour, IInteractable
    {
        public static void Install()
        {
            if (GameObject.Find("Pickup_ConnectorCables") != null) return;
            var church = GameObject.Find("Zone06_Church");
            if (church == null) return;
            var go = new GameObject("Pickup_ConnectorCables");
            go.transform.SetParent(church.transform, true);
            // On the church floor, off-centre between the pews.
            Vector3 p = church.transform.position + church.transform.right * 1.5f;
            if (Physics.Raycast(p + Vector3.up * 6f, Vector3.down, out var hit, 12f, ~0, QueryTriggerInteraction.Ignore)) p = hit.point;
            go.transform.position = p;
            go.AddComponent<ChurchCables>();
        }

        ParticleSystem _glow;

        void Start()
        {
            if (StoryState.Has(BunkerPower.WiredFlag) || Has()) { gameObject.SetActive(false); return; }
            var black = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.05f, 0.05f, 0.05f) };
            for (int i = 0; i < 4; i++)
            {
                // A coil: flat rings stacked a little off each other.
                var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Destroy(ring.GetComponent<Collider>());
                ring.transform.SetParent(transform, false);
                ring.transform.localPosition = new Vector3(i * 0.03f, 0.03f + i * 0.04f, 0f);
                ring.transform.localScale = new Vector3(0.6f - i * 0.04f, 0.02f, 0.6f - i * 0.04f);
                ring.GetComponent<Renderer>().sharedMaterial = black;
            }
            var col = gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.15f, 0f);
            col.size = new Vector3(0.8f, 0.3f, 0.8f);
            _glow = MacheteBox.GoldGlow(transform, new Vector3(0.6f, 0.1f, 0.6f));
        }

        bool Has()
        {
            var fpc = FindAnyObjectByType<FirstPersonController>();
            var bag = fpc != null ? fpc.GetComponent<Inventory>() : null;
            if (bag == null) return false;
            foreach (var kv in bag.Items) if (kv.Key != null && kv.Key.name == "ConnectorCables" && kv.Value > 0) return true;
            return false;
        }

        public float HoldDuration => 0.75f;
        public string GetPrompt(PlayerInteractor interactor) => "Take the cables";
        public bool CanInteract(PlayerInteractor interactor) => interactor != null && interactor.Inventory != null;

        public void Interact(PlayerInteractor interactor)
        {
            var cables = ItemCatalog.Find("ConnectorCables");
            if (cables != null) interactor.Inventory.Add(cables);
            ScreenUI.Say(new[] { "Cables. Long enough to run power somewhere." });
            gameObject.SetActive(false);
        }
    }

    /// <summary>Act VI: wash in the ledge pond by the waterfall, then the lighthouse is seen far off.</summary>
    public sealed class Bathe : MonoBehaviour, IInteractable
    {
        public static void Install()
        {
            var pond = GameObject.Find("Water_LedgePond");
            if (pond == null || pond.GetComponentInChildren<Bathe>() != null) return;
            var r = pond.GetComponent<Renderer>();
            var b = r != null ? r.bounds : new Bounds(pond.transform.position, new Vector3(6f, 0.2f, 6f));
            var go = new GameObject("Interact_Bathe");
            go.transform.SetParent(pond.transform, true);
            go.transform.position = new Vector3(b.center.x, b.max.y, b.center.z);
            var col = go.AddComponent<BoxCollider>();
            col.isTrigger = false;
            col.size = new Vector3(Mathf.Max(2f, b.size.x), 0.3f, Mathf.Max(2f, b.size.z));
            go.AddComponent<Bathe>();
        }

        bool _busy;

        static bool Ready()
        {
            var cur = Subject22.Progress.Objectives.Current;
            return !StoryState.Has(StoryBeats.BathFlag) &&
                   (!ActGate.Enforced || (cur.HasValue && cur.Value.id == "a6_bath"));
        }

        public float HoldDuration => 1f;
        public string GetPrompt(PlayerInteractor interactor) => Ready() ? "Wash in the pond" : "";
        public bool CanInteract(PlayerInteractor interactor) => !_busy && Ready();

        public void Interact(PlayerInteractor interactor)
        {
            if (!CanInteract(interactor)) return;
            _busy = true;
            var fpc = interactor.GetComponent<FirstPersonController>();
            ScreenUI.FadeThrough(Color.black, 0.6f, () =>
            {
                // Face the lighthouse on the second island.
                var target = GameObject.Find("Area_lighthouse") ?? GameObject.Find("Lighthouse");
                if (fpc != null && target != null)
                {
                    var d = target.transform.position - fpc.transform.position; d.y = 0f;
                    fpc.Teleport(fpc.transform.position, Quaternion.LookRotation(d).eulerAngles.y);
                }
                ScreenUI.Say(new[]
                {
                    "Ten years of dirt.",
                    "Wait... is that a lighthouse? On another island. Someone built that. Maybe someone's still there.",
                    "Nothing keeping me here now. Down the waterfall.",
                });
                StoryState.Set(StoryBeats.BathFlag);
                _busy = false;
            }, 1f, 1.2f);
        }
    }
}
