using Subject22.Items;
using Subject22.Combat;
using Subject22.Story;
using Subject22.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using Subject22.Settings;

namespace Subject22.Player
{
    /// <summary>
    /// The light the player carries (TODO P5, B3). F switches between the lights you have, then off:
    /// the electric torch (a white beam), the lantern (a warm glow all round) and the firetorch (a flickering
    /// flame, which needs the lighter). Going under water puts the flame out (light it again with F).
    /// In Act III the firetorch burns out at the cave's "torch dies" spot (story flag act3_torch_died).
    /// Step 8 adds this to the player and fills in the items.
    /// </summary>
    public class HandLight : MonoBehaviour
    {
        public enum Kind { None, Electric, Lantern, Fire }

        [SerializeField] ItemDefinition electricTorch;
        [SerializeField] ItemDefinition lantern;
        [SerializeField] ItemDefinition firetorch;
        [SerializeField] ItemDefinition lighter;
        Key key => GameSettings.KeyOf(GameAction.Light);   // Options > Controls
        [Tooltip("Story flag that burns the firetorch out (the cave's Marker_TorchDies_BearRoar).")]
        [SerializeField] string torchDiesFlag = "act3_torch_died";

        Inventory _inventory;
        FirstPersonController _fpc;
        PlayerTraversal _traversal;
        Light _beam, _glow;
        Transform _heldRoot;
        readonly GameObject[] _heldModels = new GameObject[(int)Kind.Fire + 1];
        Kind _on;

        public Kind Current => _on;
        public bool IsOn => _on != Kind.None;
        /// <summary>The item of the light that's on (null when none is).</summary>
        public ItemDefinition CurrentItem => _on == Kind.Electric ? electricTorch : _on == Kind.Lantern ? lantern : _on == Kind.Fire ? firetorch : null;

        /// <summary>Used by the world build (step 8).</summary>
        public void Configure(ItemDefinition electricTorch, ItemDefinition lantern, ItemDefinition firetorch, ItemDefinition lighter)
        {
            this.electricTorch = electricTorch;
            this.lantern = lantern;
            this.firetorch = firetorch;
            this.lighter = lighter;
        }

        void Awake()
        {
            _inventory = GetComponent<Inventory>();
            _fpc = GetComponent<FirstPersonController>();
            _traversal = GetComponent<PlayerTraversal>();
            var cam = GetComponentInChildren<Camera>();
            Transform eye = cam != null ? cam.transform : transform;
            _heldRoot = new GameObject("Held light").transform;
            _heldRoot.SetParent(eye, false);

            _beam = MakeLight(eye, "HandLight_Beam", LightType.Spot, new Vector3(0.2f, -0.15f, 0.2f));
            _beam.range = 28f;
            _beam.spotAngle = 60f;
            _beam.innerSpotAngle = 25f;
            _beam.intensity = 10f;
            _beam.color = new Color(0.95f, 0.97f, 1f);
            _glow = MakeLight(eye, "HandLight_Glow", LightType.Point, new Vector3(0.28f, 0.02f, 0.55f));   // at the torch head (play-test: it came from the body)
            Apply();
        }

        static Light MakeLight(Transform parent, string name, LightType type, Vector3 local)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            var l = go.AddComponent<Light>();
            l.type = type;
            l.shadows = LightShadows.None;
            l.enabled = false;
            return l;
        }

        void OnEnable() => StoryState.FlagSet += OnFlag;
        void OnDisable() => StoryState.FlagSet -= OnFlag;

        void Update()
        {
            var kb = Keyboard.current;
            bool input = kb != null && (_fpc == null || _fpc.InputEnabled) && Cursor.lockState == CursorLockMode.Locked;
            if (input && kb[key].wasPressedThisFrame) Next();

            // Lost the item (dropped, used up) or the flame went under water.
            if (_on != Kind.None && !Has(_on)) Set(Kind.None, null);
            if (_on == Kind.Fire && _traversal != null && _traversal.Underwater) Set(Kind.None, "The torch hissed out.");

            if (_on == Kind.Fire)
            {
                float t = Time.time * 9f;
                // Play-test: too weak to see by. Brighter and wider, with a small flame on the head.
                _glow.intensity = 5.5f + (Mathf.PerlinNoise(t, 0.3f) - 0.5f) * 2f;
                _glow.range = 16f + (Mathf.PerlinNoise(0.7f, t) - 0.5f) * 2f;
            }
            Flame(_on == Kind.Fire);
        }

        ParticleSystem _flame;

        void Flame(bool on)
        {
            if (on && _flame == null && _glow != null)
            {
                var go = new GameObject("HandLight_Flame");
                go.transform.SetParent(_glow.transform, false);
                go.transform.localPosition = Vector3.down * 0.05f;
                _flame = go.AddComponent<ParticleSystem>();
                var m = _flame.main;
                m.startLifetime = 0.35f; m.startSpeed = 0.6f; m.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.11f);
                m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.75f, 0.25f), new Color(1f, 0.4f, 0.1f));
                m.simulationSpace = ParticleSystemSimulationSpace.World; m.maxParticles = 80;
                var em = _flame.emission; em.rateOverTime = 60f;
                var sh = _flame.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 8f; sh.radius = 0.02f;
                go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
                var col = _flame.colorOverLifetime; col.enabled = true;
                var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.3f, 0f), 1f) },
                                                  new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
                col.color = g;
                var r = go.GetComponent<ParticleSystemRenderer>();
                var mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
                mat.SetFloat("_Surface", 1f); mat.SetFloat("_Blend", 2f); mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha); mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
                mat.SetInt("_ZWrite", 0); mat.renderQueue = 3000;
                r.sharedMaterial = mat;
            }
            if (_flame != null && _flame.gameObject.activeSelf != on) _flame.gameObject.SetActive(on);
        }

        /// <summary>Same as pressing F: the next light the player has, then off (used by the inventory wheel).</summary>
        public void CycleLight() => Next();

        public bool IsLight(ItemDefinition item) =>
            item != null && (item == electricTorch || item == lantern || item == firetorch);

        public void Equip(ItemDefinition item)
        {
            if (!IsLight(item)) return;
            var kind = item == electricTorch ? Kind.Electric : item == lantern ? Kind.Lantern : Kind.Fire;
            if (_on == kind) Stow();
            else TryEquip(kind);
        }

        public void Stow() => Set(Kind.None, null);

        /// <summary>Switch to the next light the player has (in order: electric torch, lantern, firetorch), then off.</summary>
        void Next()
        {
            for (var k = _on + 1; k <= Kind.Fire; k++)
            {
                if (TryEquip(k)) return;
            }
            if (_on != Kind.None) Set(Kind.None, "Light off");
            else ScreenUI.Hint("I've nothing to light the way with.", 2.5f);
        }

        bool TryEquip(Kind kind)
        {
            if (!Has(kind)) return false;
            if (kind == Kind.Fire && (lighter == null || !_inventory.Has(lighter)))
            {
                ScreenUI.Hint("I need something to light the torch with.", 2.5f);
                return false;
            }
            Set(kind, kind == Kind.Electric ? "Electric torch on" : kind == Kind.Lantern ? "Lantern lit" : "Torch lit");
            return true;
        }

        bool Has(Kind k)
        {
            if (_inventory == null) return false;
            var item = k == Kind.Electric ? electricTorch : k == Kind.Lantern ? lantern : k == Kind.Fire ? firetorch : null;
            return item != null && _inventory.Has(item);
        }

        void Set(Kind k, string hint)
        {
            _on = k;
            Apply();
            if (!string.IsNullOrEmpty(hint)) ScreenUI.Hint(hint, 2f);
        }

        void Apply()
        {
            if (_beam == null) return;
            _beam.enabled = _on == Kind.Electric;
            _glow.enabled = _on == Kind.Lantern || _on == Kind.Fire;
            if (_on != Kind.None && _heldModels[(int)_on] == null) _heldModels[(int)_on] = BuildHeldModel(_on);
            for (int i = 1; i < _heldModels.Length; i++)
                if (_heldModels[i] != null) _heldModels[i].SetActive(i == (int)_on);
            if (_on == Kind.Lantern) { _glow.color = new Color(1f, 0.8f, 0.5f); _glow.range = 12f; _glow.intensity = 3f; }
            if (_on == Kind.Fire) _glow.color = new Color(1f, 0.6f, 0.28f);
        }

        void LateUpdate()
        {
            var bow = PlayerBow.Instance;
            bool show = _on != Kind.None && (bow == null || (!bow.Aiming && bow.Draw <= 0f));
            if (_heldRoot.gameObject.activeSelf != show) _heldRoot.gameObject.SetActive(show);
        }

        GameObject BuildHeldModel(Kind kind)
        {
            string pickupName = kind == Kind.Electric ? "Pickup_ElectricTorch_Bunker"
                : kind == Kind.Lantern ? "Pickup_Lantern" : "Pickup_Firetorch";
            var pickup = GameObject.Find(pickupName);
            if (pickup == null)
            {
                // Pickups hide once taken. Use the same visuals on both sides of the interaction.
                foreach (var candidate in FindObjectsByType<Pickup>(FindObjectsInactive.Include))
                    if (candidate.name == pickupName) { pickup = candidate.gameObject; break; }
            }

            var view = new GameObject(kind + "_View").transform;
            view.SetParent(_heldRoot, false);
            view.localPosition = new Vector3(0.24f, -0.30f, 0.47f);
            if (kind == Kind.Electric)
            {
                var model = Resources.Load<GameObject>("HeldItems/ElectricTorch");
                if (model != null)
                {
                    var mesh = model.GetComponentInChildren<MeshFilter>();
                    if (mesh != null && mesh.sharedMesh != null)
                    {
                        var body = pickup != null ? pickup.GetComponentInChildren<MeshRenderer>(true) : null;
                        AddMesh(view, mesh, body != null ? body.sharedMaterials : null,
                            new Vector3(0f, 0f, 0.09f), Quaternion.Euler(-8f, -90f, 0f), Vector3.one);
                        return view.gameObject;
                    }
                }
            }
            if (kind == Kind.Fire && pickup != null && pickup.transform.Find("PropModel") is Transform torch &&
                torch.TryGetComponent<MeshFilter>(out var fireMesh))
            {
                view.localPosition = new Vector3(0.25f, -0.47f, 0.56f);
                AddMesh(view, fireMesh, null, Vector3.zero, Quaternion.Euler(8f, 20f, -14f), Vector3.one * 0.72f);
                return view.gameObject;
            }
            if (pickup != null)
            {
                foreach (var mesh in pickup.GetComponentsInChildren<MeshFilter>(true))
                    if (mesh.sharedMesh != null)
                        AddMesh(view, mesh, null, mesh.transform.localPosition, mesh.transform.localRotation, mesh.transform.localScale);
            }
            return view.gameObject;
        }

        static void AddMesh(Transform root, MeshFilter source, Material[] materials, Vector3 position, Quaternion rotation, Vector3 scale)
        {
            var visual = new GameObject(source.sharedMesh.name);
            visual.transform.SetParent(root, false);
            visual.transform.SetLocalPositionAndRotation(position, rotation);
            visual.transform.localScale = scale;
            visual.AddComponent<MeshFilter>().sharedMesh = source.sharedMesh;
            var renderer = visual.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = materials ?? source.GetComponent<MeshRenderer>().sharedMaterials;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        void OnFlag(string flag)
        {
            if (flag != torchDiesFlag) return;
            if (_on == Kind.Fire) Set(Kind.None, null);
            if (firetorch != null && _inventory != null && _inventory.Has(firetorch)) _inventory.Remove(firetorch);
        }
    }
}
