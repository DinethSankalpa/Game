using Subject22.Interaction;
using Subject22.Items;
using Subject22.UI;
using UnityEngine;

namespace Subject22.Story
{
    /// <summary>
    /// Act I (GDD: "Pry metal box (Rusty Knife breaks → get Machete Knife)"; play-test: "I should get the machete
    /// after killing the dog"). The marker Prop_MetalBox_RustyKnifePry was an empty point inside the clock building,
    /// so the objective pointed there and nothing gave the machete. This turns it into a rusted metal box beside the
    /// mutated dog, with a gold glow (a story loot box). Once the dog is dead, hold E: the rusty knife snaps prying
    /// the lid and the machete is inside. Installs itself when the scene has the marker.
    /// </summary>
    public sealed class MacheteBox : MonoBehaviour, IInteractable
    {
        public const string Flag = "act1_machete_box";
        public static readonly Vector3 SpawnOffset = new Vector3(-3f, 0f, 3f);
        const string DogFlag = "act1_dog_defeated";

        Transform _lid;
        ParticleSystem _glow;
        bool _open;

        internal static void Install()
        {
            var marker = GameObject.Find("Prop_MetalBox_RustyKnifePry");
            if (marker == null || marker.GetComponent<MacheteBox>() != null) return;
            marker.AddComponent<MacheteBox>();
        }

        void Awake()
        {
            // Use the stationary spawn marker. The dog itself can start inactive, move or be removed.
            var spawn = GameObject.Find("Spawn_MutatedDog_ActI");
            if (spawn != null)
            {
                transform.SetParent(spawn.transform.parent, true);
                Vector3 p = spawn.transform.position + SpawnOffset;
                if (Physics.Raycast(p + Vector3.up, Vector3.down, out var hit, 4f, ~0, QueryTriggerInteraction.Ignore))
                    p = hit.point;
                transform.SetPositionAndRotation(p, Quaternion.Euler(0f, 35f, 0f));
            }
            Build();
            if (StoryState.Has(Flag)) Opened();
        }

        void OnEnable() => StoryState.FlagSet += OnFlag;
        void OnDisable() => StoryState.FlagSet -= OnFlag;

        void OnFlag(string flag)
        {
            if (flag == Flag) Opened();
        }

        void Build()
        {
            var rust = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.32f, 0.2f, 0.12f) };
            rust.SetFloat("_Metallic", 0.6f);
            rust.SetFloat("_Smoothness", 0.25f);
            Part("Box_Body", new Vector3(0f, 0.22f, 0f), new Vector3(0.8f, 0.44f, 0.5f), rust, transform);
            var hinge = new GameObject("Box_LidHinge").transform;
            hinge.SetParent(transform, false);
            hinge.localPosition = new Vector3(0f, 0.45f, -0.25f);
            _lid = hinge;
            Part("Box_Lid", new Vector3(0f, 0.03f, 0.25f), new Vector3(0.82f, 0.06f, 0.52f), rust, hinge);

            var col = gameObject.GetComponent<BoxCollider>();
            if (col == null) col = gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.25f, 0f);
            col.size = new Vector3(0.9f, 0.55f, 0.6f);

            _glow = GoldGlow(transform, new Vector3(0.8f, 0.1f, 0.5f));
        }

        /// <summary>A gold sparkle over a story loot spot (a box of the given size), shared with other story props.</summary>
        public static ParticleSystem GoldGlow(Transform parent, Vector3 area, bool white = false)
        {
            var g = new GameObject("Box_Glow");
            g.transform.SetParent(parent, false);
            g.transform.localPosition = new Vector3(0f, 0.5f, 0f);
            var glow = g.AddComponent<ParticleSystem>();
            var main = glow.main;
            main.startColor = white ? new Color(0.95f, 0.95f, 1f, 0.7f) : new Color(1f, 0.8f, 0.25f, 0.9f);
            main.startSize = 0.05f;
            main.startLifetime = 1.4f;
            main.startSpeed = 0.25f;
            main.maxParticles = 60;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = glow.emission; em.rateOverTime = 18f;
            var sh = glow.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = area;
            var r = g.GetComponent<ParticleSystemRenderer>();
            var pm = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            pm.SetColor("_BaseColor", white ? new Color(0.9f, 0.92f, 1f, 1f) : new Color(1f, 0.85f, 0.35f, 1f));
            pm.SetTexture("_BaseMap", SoftDot());
            pm.SetFloat("_Surface", 1f);
            pm.SetFloat("_Blend", 2f);   // additive
            pm.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            pm.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            pm.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
            pm.SetInt("_ZWrite", 0);
            pm.renderQueue = 3000;
            r.sharedMaterial = pm;
            return glow;
        }

        static Texture2D _dot;

        /// <summary>A soft round spark (the default particle quad is a hard square).</summary>
        static Texture2D SoftDot()
        {
            if (_dot != null) return _dot;
            const int n = 32;
            _dot = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = new Vector2(x - n / 2f + 0.5f, y - n / 2f + 0.5f).magnitude / (n / 2f);
                    float a = Mathf.Clamp01(1f - d);
                    _dot.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
                }
            _dot.Apply();
            return _dot;
        }

        static void Part(string name, Vector3 pos, Vector3 size, Material m, Transform parent)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = m;
        }

        // ------------------------------------------------------------------ interaction

        public float HoldDuration => 1.2f;

        public string GetPrompt(PlayerInteractor interactor)
        {
            if (_open) return "";
            if (!StoryState.Has(DogFlag)) return "A rusted metal box. Deal with the dog first";
            return HasItem(interactor, "RustyKnife") ? "Pry the box open with the rusty knife" : "Pry the box open";
        }

        public bool CanInteract(PlayerInteractor interactor) => !_open && StoryState.Has(DogFlag);

        public void Interact(PlayerInteractor interactor)
        {
            if (!CanInteract(interactor)) return;
            var bag = interactor != null ? interactor.Inventory : null;
            var knife = Find("RustyKnife");
            var machete = Find("MacheteKnife");
            if (bag == null || machete == null) return;
            if (knife != null && bag.Remove(knife))
            {
                AudioSource.PlayClipAtPoint(Combat.CombatSounds.Clang, transform.position, 0.45f);
                ScreenUI.SayVoice("A1_15", "Aah, shit. The knife broke trying to open the box.");
            }
            bag.Add(machete);
            StoryState.Set(Flag);
            ScreenUI.Say("A machete. Now that's a blade.");
        }

        void Opened()
        {
            _open = true;
            if (_lid != null) _lid.localRotation = Quaternion.Euler(-105f, 0f, 0f);
            if (_glow != null) { _glow.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); _glow.gameObject.SetActive(false); }
        }

        static bool HasItem(PlayerInteractor interactor, string id)
        {
            var def = Find(id);
            return def != null && interactor != null && interactor.Inventory != null && interactor.Inventory.Has(def);
        }

        static ItemDefinition Find(string id) => ItemCatalog.Find(id);
    }
}
