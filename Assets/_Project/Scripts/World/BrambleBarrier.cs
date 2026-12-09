using Subject22.Interaction;
using Subject22.Player;
using Subject22.Story;
using Subject22.UI;
using UnityEngine;

namespace Subject22.World
{
    /// <summary>
    /// The Act III cave's bramble barrier (the torch puzzle). A thorny wall closes the main route until the player
    /// burns it: light the firetorch with F (it needs the lighter from the corpse just before), then hold E.
    /// The brambles flare up and burn away, the wall opens and story flag act3_brambles_burned is set.
    /// The wall stays solid until they burn (play-test: it could be walked through with the act gates off; ghost fly G
    /// still goes through it for testing). Flames (built hidden) play while it burns. Built by Subject 22 > Build Steps > 8.
    /// </summary>
    public class BrambleBarrier : MonoBehaviour, IInteractable
    {
        [SerializeField] Collider block;
        [Tooltip("Fire particles over the brambles, hidden until they burn.")]
        [SerializeField] GameObject flames;
        [SerializeField] string burnedFlag = "act3_brambles_burned";
        [SerializeField] float holdSeconds = 1.5f;
        [SerializeField] float burnSeconds = 3f;

        Renderer[] _twigs;
        Vector3[] _scales;
        Light _fire;
        float _burnT = -1f;
        float _embersUntil = -1f;
        bool _burned;

        public Collider Block => block;
        public bool Burned => _burned;

        /// <summary>Used by the world build (step 8).</summary>
        public void Configure(Collider block, GameObject flames = null)
        {
            this.block = block;
            this.flames = flames;
        }

        void Awake()
        {
            _twigs = GetComponentsInChildren<Renderer>();
            _scales = new Vector3[_twigs.Length];
            for (int i = 0; i < _twigs.Length; i++) _scales[i] = _twigs[i].transform.localScale;
            if (StoryState.Has(burnedFlag)) Finish();
        }

        // ------------------------------------------------------------------ interaction

        public float HoldDuration => holdSeconds;

        public string GetPrompt(PlayerInteractor interactor)
        {
            if (_burned || _burnT >= 0f) return "";
            if (TorchLit(interactor)) return "Burn the brambles";
            // Play-test: no prompt said what to do. Greyed (no E) until the firetorch is lit.
            return "Dry brambles: light your firetorch (F), then hold E to burn them";
        }

        public bool CanInteract(PlayerInteractor interactor) => !_burned && _burnT < 0f && TorchLit(interactor);

        public void Interact(PlayerInteractor interactor)
        {
            if (!CanInteract(interactor)) return;
            _burnT = 0f;
            var go = new GameObject("Bramble_Fire");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = Vector3.up * 1.2f;
            _fire = go.AddComponent<Light>();
            _fire.type = LightType.Point;
            _fire.color = new Color(1f, 0.55f, 0.2f);
            _fire.range = 12f;
            _fire.shadows = LightShadows.None;
            if (flames != null) flames.SetActive(true);
            ScreenUI.Say("Come on... burn.");
        }

        static bool TorchLit(PlayerInteractor interactor)
        {
            var hand = interactor != null ? interactor.GetComponent<HandLight>() : null;
            return hand != null && hand.Current == HandLight.Kind.Fire;
        }

        // ------------------------------------------------------------------ burning

        void Update()
        {
            if (block != null && !_burned) block.enabled = true;   // solid until burned, act gates or not
            if (_embersUntil > 0f && Time.time > _embersUntil) { _embersUntil = -1f; if (flames != null) flames.SetActive(false); }
            if (_burnT < 0f) return;

            _burnT += Time.deltaTime;
            float s = Mathf.Clamp01(_burnT / burnSeconds);
            _fire.intensity = Mathf.Sin(s * Mathf.PI) * 6f * (0.8f + Mathf.PerlinNoise(Time.time * 10f, 0f) * 0.4f);
            for (int i = 0; i < _twigs.Length; i++)
            {
                if (_twigs[i] == null) continue;
                // Each twig shrivels at its own pace, from the top down.
                float k = Mathf.Clamp01(s * 1.4f - (i % 5) * 0.08f);
                var sc = _scales[i];
                _twigs[i].transform.localScale = new Vector3(sc.x * (1f - 0.5f * k), sc.y * (1f - k), sc.z * (1f - 0.5f * k));
            }
            if (s >= 1f)
            {
                Finish();
                ScreenUI.Say("That did it. The gap behind is low... I'll have to crawl.");
                TutorialCards.Show("squeeze");   // playtest: tell the player to go prone for the tight hole, like the other tutorials
            }
        }

        void Finish()
        {
            _burned = true;
            _burnT = -1f;
            if (_fire != null) Destroy(_fire.gameObject);
            foreach (var t in _twigs) if (t != null) t.enabled = false;
            if (block != null) block.enabled = false;
            // The last flames die down over a couple of seconds (none on a loaded save).
            if (flames != null) { if (flames.activeSelf) _embersUntil = Time.time + 2.5f; else flames.SetActive(false); }
            StoryState.Set(burnedFlag);
        }
    }
}
