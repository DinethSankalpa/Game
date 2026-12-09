using Subject22.Items;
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

            _beam = MakeLight(eye, "HandLight_Beam", LightType.Spot, new Vector3(0.2f, -0.15f, 0.2f));
            _beam.range = 28f;
            _beam.spotAngle = 60f;
            _beam.innerSpotAngle = 25f;
            _beam.intensity = 10f;
            _beam.color = new Color(0.95f, 0.97f, 1f);
            _glow = MakeLight(eye, "HandLight_Glow", LightType.Point, new Vector3(0.3f, -0.3f, 0.45f));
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
                _glow.intensity = 2.4f + (Mathf.PerlinNoise(t, 0.3f) - 0.5f) * 1.2f;
                _glow.range = 9f + (Mathf.PerlinNoise(0.7f, t) - 0.5f) * 1.5f;
            }
        }

        /// <summary>Same as pressing F: the next light the player has, then off (used by the inventory wheel).</summary>
        public void CycleLight() => Next();

        /// <summary>Switch to the next light the player has (in order: electric torch, lantern, firetorch), then off.</summary>
        void Next()
        {
            for (var k = _on + 1; k <= Kind.Fire; k++)
            {
                if (!Has(k)) continue;
                if (k == Kind.Fire && (lighter == null || _inventory == null || !_inventory.Has(lighter)))
                {
                    ScreenUI.Hint("I need something to light the torch with.", 2.5f);
                    continue;
                }
                Set(k, k == Kind.Electric ? "Electric torch on (F)" : k == Kind.Lantern ? "Lantern lit (F)" : "Torch lit (F)");
                return;
            }
            if (_on != Kind.None) Set(Kind.None, "Light off");
            else ScreenUI.Hint("I've nothing to light the way with.", 2.5f);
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
            if (_on == Kind.Lantern) { _glow.color = new Color(1f, 0.8f, 0.5f); _glow.range = 12f; _glow.intensity = 3f; }
            if (_on == Kind.Fire) _glow.color = new Color(1f, 0.6f, 0.28f);
        }

        void OnFlag(string flag)
        {
            if (flag != torchDiesFlag) return;
            if (_on == Kind.Fire) Set(Kind.None, null);
            if (firetorch != null && _inventory != null && _inventory.Has(firetorch)) _inventory.Remove(firetorch);
        }
    }
}
