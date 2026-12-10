using System;
using System.Collections.Generic;
using Subject22.Items;
using Subject22.Player;
using Subject22.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Subject22.Combat
{
    /// <summary>
    /// The player's bow (TODO F4). Needs a bow and arrows in the inventory.
    /// - Hold RMB: raise the bow and draw (full draw in <see cref="drawSeconds"/>); the view zooms in a little.
    /// - LMB while drawing: loose an arrow. Damage and speed grow with the draw (GDD: 100 body, 200 headshot).
    /// - Let go of RMB: lower the bow without shooting.
    /// Arrows fly with a little drop (<see cref="Arrow"/>), stick where they land and are picked up by walking over
    /// them; arrows in an animal come back once it's dead. An arrow knocks an eagle out of the sky.
    /// Holding the draw costs stamina; a dodge or running out of stamina lowers the bow.
    /// Sits on the Player next to <see cref="PlayerCombat"/> (Subject 22 > Build Steps > 8).
    /// </summary>
    [RequireComponent(typeof(PlayerCombat))]
    public class PlayerBow : MonoBehaviour
    {
        [Serializable]
        public struct Bow
        {
            public ItemDefinition item;
            [Tooltip("Damage of a full-draw arrow to the body.")]
            public float damage;
            [Tooltip("Headshot damage is damage × this.")]
            public float headMultiplier;
        }

        [SerializeField] List<Bow> bows = new List<Bow>();
        [SerializeField] ItemDefinition arrowItem;
        [SerializeField] float drawSeconds = 0.75f;
        [Tooltip("Arrow speed at the lightest and at full draw (m/s).")]
        [SerializeField] Vector2 speed = new Vector2(40f, 60f);   // play-test: a light draw no longer lobs the arrow
        [Tooltip("Fraction of full damage at the lightest draw.")]
        [SerializeField] float minDamage = 0.35f;
        [SerializeField] float holdStaminaPerSecond = 4f;
        [SerializeField] float looseStamina = 3f;
        [SerializeField] float zoomFov = 14f;
        [SerializeField] float reloadSeconds = 0.45f;

        public static PlayerBow Instance { get; private set; }

        PlayerCombat _combat;
        FirstPersonController _fpc;
        PlayerStamina _stamina;
        Survivor _survivor;
        Inventory _bag;
        AudioSource _audio;
        Camera _cam;
        float _baseFov;
        Bow? _current;

        bool _aiming;
        float _draw;          // 0..1
        float _raise;         // 0..1, the view coming up
        float _readyAt;
        bool _drawSoundPlayed;
        float _hitMarkUntil;
        bool _headMark, _taught;
        GUIStyle _countStyle;
        PlayerDebugHUD _hud;

        Transform _view, _upper, _lower, _nocked;
        LineRenderer _string;

        /// <summary>True while the bow is raised: the blade stays down.</summary>
        public bool Aiming => _aiming;

        /// <summary>
        /// Play-test: the bow is held (in the right hand, lowered) once chosen in the inventory wheel or drawn with RMB,
        /// and the sword is put away while it is. Choosing a melee weapon in the wheel puts the bow away again.
        /// </summary>
        public bool Equipped => _equipped && _current.HasValue;
        bool _equipped;

        public void Equip(bool on)
        {
            if (!on) StopAim();
            _equipped = on;
        }

        public bool IsBow(ItemDefinition item)
        {
            foreach (var b in bows) if (b.item == item) return true;
            return false;
        }
        public float Draw => _draw;
        public IReadOnlyList<Bow> Bows => bows;
        public ItemDefinition ArrowItem => arrowItem;

        public void Configure(List<Bow> list, ItemDefinition arrows)
        {
            bows = list;
            arrowItem = arrows;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetForPlayMode() => Instance = null;

        void Awake()
        {
            Instance = this;
            _combat = GetComponent<PlayerCombat>();
            _fpc = GetComponent<FirstPersonController>();
            _stamina = GetComponent<PlayerStamina>();
            _survivor = GetComponent<Survivor>();
            _bag = GetComponent<Inventory>();
            _audio = gameObject.AddComponent<AudioSource>();
            _audio.playOnAwake = false;
            _audio.spatialBlend = 0f;
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        void OnDisable()
        {
            _aiming = false;
            _draw = _raise = 0f;
            if (_cam != null) _cam.fieldOfView = _baseFov;
            if (_view != null) _view.gameObject.SetActive(false);
        }

        int Arrows => _bag != null && arrowItem != null ? _bag.Count(arrowItem) : 0;

        bool CanAct => _fpc.InputEnabled && Cursor.lockState == CursorLockMode.Locked && !WorldMap.IsOpen
                       && !_fpc.MovementSuspended && (_survivor == null || !_survivor.Recovering) && !_combat.Busy;

        void Update()
        {
            PickBow();
            var mouse = Mouse.current;
            bool held = mouse != null && mouse.rightButton.isPressed;

            if (!_aiming)
            {
                if (held && mouse.rightButton.wasPressedThisFrame && CanAct && _current.HasValue)
                {
                    _equipped = true;
                    if (Arrows <= 0) ScreenUI.Hint("No arrows.", 1.5f);
                    else if (_stamina != null && _stamina.Current < 2f) ScreenUI.Hint("Too tired to draw the bow.", 1.2f);
                    else StartAim();
                }
            }
            else
            {
                bool stop = !held || !_current.HasValue || _fpc.MovementSuspended || !_fpc.InputEnabled
                            || Cursor.lockState != CursorLockMode.Locked || WorldMap.IsOpen
                            || (_survivor != null && _survivor.Recovering);
                if (stop) StopAim();
                else
                {
                    bool ready = Time.time >= _readyAt && Arrows > 0;
                    if (ready)
                    {
                        if (!_drawSoundPlayed) { _drawSoundPlayed = true; Play(CombatSounds.BowDraw, 1f, 0.55f); }
                        _draw = Mathf.MoveTowards(_draw, 1f, Time.deltaTime / Mathf.Max(0.05f, drawSeconds));
                        if (_stamina != null && _draw > 0.3f && !_stamina.TrySpend(holdStaminaPerSecond * Time.deltaTime))
                        {
                            ScreenUI.Hint("Too tired to hold the draw.", 1.2f);
                            StopAim();
                        }
                    }
                    if (_aiming && mouse.leftButton.wasPressedThisFrame && ready && _draw > 0.12f) Loose();
                }
            }

            if (!_current.HasValue) _equipped = false;
            // Held low while equipped, raised to the eye while aiming; out of sight while climbing or swimming.
            float rest = Equipped && !Busy ? HeldLow : 0f;
            _raise = Mathf.MoveTowards(_raise, _aiming ? 1f : rest, Time.deltaTime * 6f);
            Zoom();
            AnimateView();
        }

        const float HeldLow = 0.28f;
        PlayerTraversal _traversal;

        /// <summary>Climbing, on a rope or ladder, or swimming: no bow in view.</summary>
        bool Busy
        {
            get
            {
                if (_traversal == null) _traversal = GetComponent<PlayerTraversal>();
                return _traversal != null && _traversal.Current != PlayerTraversal.State.Normal;
            }
        }

        void StartAim()
        {
            _aiming = true;
            _draw = 0f;
            _drawSoundPlayed = false;
            _readyAt = Mathf.Max(_readyAt, Time.time + 0.12f);
            if (!_taught)
            {
                _taught = true;
                ScreenUI.Hint("Hold RMB to draw the bow, LMB to shoot. A full draw hits hardest; aim for the head.", 6f);
            }
        }

        /// <summary>Lowers the bow (a dodge, a fall, running out of stamina, or letting go of RMB).</summary>
        public void StopAim()
        {
            _aiming = false;
            _draw = 0f;
        }

        void Loose()
        {
            if (!_current.HasValue || _bag == null || arrowItem == null || !_bag.Remove(arrowItem, 1)) return;
            if (_stamina != null) _stamina.TrySpend(looseStamina);
            var cam = _cam != null ? _cam.transform : transform;
            var bow = _current.Value;
            float k = _draw;
            float spd = Mathf.Lerp(speed.x, speed.y, k);
            float dmg = bow.damage * Mathf.Lerp(minDamage, 1f, k * k);
            // From just in front of the eye, so it can't start inside a wall the player touches.
            var from = cam.position + cam.forward * 0.3f + cam.right * 0.02f - cam.up * 0.03f;
            Arrow.Fire(from, cam.forward * spd, dmg, Mathf.Max(1f, bow.headMultiplier), transform, arrowItem);
            Play(CombatSounds.BowLoose, Mathf.Lerp(1.15f, 0.95f, k), 0.9f);
            _draw = 0f;
            _drawSoundPlayed = false;
            _readyAt = Time.time + reloadSeconds;
            if (Arrows <= 0) { ScreenUI.Hint("That was the last arrow.", 2f); StopAim(); }
        }

        /// <summary>An arrow hit something alive: the hit mark (bigger for a headshot).</summary>
        public void MarkHit(bool head)
        {
            _hitMarkUntil = Time.time + (head ? 0.35f : 0.2f);
            _headMark = head;
            if (head) Play(CombatSounds.Hit, 1.25f, 0.5f);
        }

        void PickBow()
        {
            Bow? best = null;
            if (_bag != null)
                foreach (var b in bows)
                    if (b.item != null && _bag.Has(b.item) && (!best.HasValue || b.damage > best.Value.damage)) best = b;
            _current = best;
        }

        void Zoom()
        {
            if (_cam == null)
            {
                _cam = Camera.main;
                if (_cam == null || !_cam.transform.IsChildOf(transform)) { _cam = null; return; }
                _baseFov = _cam.fieldOfView;
            }
            float want = _baseFov - zoomFov * _raise * (0.4f + 0.6f * _draw);
            _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, want, 1f - Mathf.Exp(-12f * Time.deltaTime));
        }

        void Play(AudioClip clip, float pitch, float volume)
        {
            if (clip == null || _audio == null) return;
            _audio.pitch = pitch * UnityEngine.Random.Range(0.96f, 1.04f);
            _audio.PlayOneShot(clip, volume);
        }

        // ------------------------------------------------------------------ the stand-in first-person bow

        void BuildView()
        {
            if (_cam == null) return;
            var wood = PlayerCombat.MakeMat(new Color(0.36f, 0.24f, 0.14f), 0f, 0.3f);
            var wrap = PlayerCombat.MakeMat(new Color(0.18f, 0.14f, 0.11f), 0f, 0.15f);
            _view = new GameObject("Bow_View").transform;
            _view.SetParent(_cam.transform, false);
            // The bow held upright on the left, a little tilted, as a right-handed archer sees it.
            PlayerCombat.Part(_view, "Grip", Vector3.zero, new Vector3(0.035f, 0.11f, 0.04f), wrap);
            _upper = Limb(_view, "Limb_Upper", 1f, wood);
            _lower = Limb(_view, "Limb_Lower", -1f, wood);
            var sgo = new GameObject("String");
            sgo.transform.SetParent(_view, false);
            _string = sgo.AddComponent<LineRenderer>();
            _string.useWorldSpace = false;
            _string.positionCount = 3;
            _string.widthMultiplier = 0.004f;
            _string.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _string.receiveShadows = false;
            _string.sharedMaterial = PlayerCombat.MakeMat(new Color(0.85f, 0.82f, 0.74f), 0f, 0.1f);
            _nocked = Arrow.Build().transform;
            _nocked.name = "Arrow_Nocked";
            _nocked.SetParent(_view, false);
            foreach (var r in _view.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>A limb of three segments curving back towards the archer.</summary>
        static Transform Limb(Transform view, string name, float sign, Material mat)
        {
            var root = new GameObject(name).transform;
            root.SetParent(view, false);
            root.localPosition = new Vector3(0f, 0.05f * sign, 0f);
            var at = NewJoint(root);
            for (int i = 0; i < 3; i++)
            {
                PlayerCombat.Part(at, "Seg" + i, new Vector3(0f, 0.065f * sign, 0f), new Vector3(0.028f - i * 0.006f, 0.13f, 0.018f), mat);
                var next = NewJoint(at);
                next.localPosition = new Vector3(0f, 0.13f * sign, 0f);
                // Each segment bends back towards the archer (-Z), like a braced bow.
                next.localRotation = Quaternion.Euler(-14f * sign, 0f, 0f);
                at = next;
            }
            return root;

            static Transform NewJoint(Transform parent)
            {
                var t = new GameObject("Joint").transform;
                t.SetParent(parent, false);
                return t;
            }
        }

        /// <summary>The limb tip in the view's space (the end of its last joint).</summary>
        Vector3 Tip(Transform limb)
        {
            var t = limb;
            while (true)
            {
                Transform joint = null;
                foreach (Transform c in t) if (c.name == "Joint") { joint = c; break; }
                if (joint == null) break;
                t = joint;
            }
            return _view.InverseTransformPoint(t.position);
        }

        void AnimateView()
        {
            bool show = _raise > 0.01f && _current.HasValue;
            if (show && _view == null) BuildView();
            if (_view == null) return;
            _view.gameObject.SetActive(show);
            if (!show) return;
            float r = Mathf.SmoothStep(0f, 1f, _raise);
            // Play-test: the bow is in the right hand only. Low on the right when held, up in front of the right eye
            // when drawn.
            var down = new Vector3(0.3f, -0.62f, 0.38f);
            var up = new Vector3(0.07f, -0.04f, 0.42f);
            _view.localPosition = Vector3.Lerp(down, up, r);
            _view.localRotation = Quaternion.Euler(Mathf.Lerp(40f, 0f, r), 0f, Mathf.Lerp(30f, 12f, r));
            // The limbs flex a little as the string comes back.
            float flex = 6f * _draw;
            _upper.localRotation = Quaternion.Euler(-flex, 0f, 0f);
            _lower.localRotation = Quaternion.Euler(flex, 0f, 0f);
            var top = Tip(_upper);
            var bottom = Tip(_lower);
            float rest = Mathf.Max(top.z, bottom.z);
            var nock = new Vector3(0f, 0f, rest - Mathf.Lerp(0.02f, 0.3f, _draw));
            _string.SetPosition(0, top);
            _string.SetPosition(1, nock);
            _string.SetPosition(2, bottom);
            bool loaded = Time.time >= _readyAt && Arrows > 0;
            _nocked.gameObject.SetActive(loaded);
            // The arrow lies on the string with its tip past the grip (left of it, for a bow in the right hand).
            _nocked.localPosition = nock + new Vector3(-0.012f, 0f, 0.66f);
            _nocked.localRotation = Quaternion.identity;
        }

        // ------------------------------------------------------------------ HUD

        void OnGUI()
        {
            if (WorldMap.IsOpen || !_current.HasValue || Cursor.lockState != CursorLockMode.Locked) return;
            float cx = Screen.width * 0.5f, cy = Screen.height * 0.5f;
            if (_aiming)
            {
                // The sight closes in as the draw grows.
                float gap = Mathf.Lerp(26f, 5f, _draw);
                var c = _draw >= 0.999f ? new Color(1f, 0.9f, 0.55f, 0.95f) : new Color(1f, 1f, 1f, 0.75f);
                Box(new Rect(cx - gap - 9f, cy - 1f, 9f, 2f), c);
                Box(new Rect(cx + gap, cy - 1f, 9f, 2f), c);
                Box(new Rect(cx - 1f, cy + gap, 2f, 9f), c);
                Box(new Rect(cx - 1.5f, cy - 1.5f, 3f, 3f), c);
            }
            if (Time.time < _hitMarkUntil)
            {
                var c = _headMark ? new Color(1f, 0.35f, 0.25f, 0.95f) : new Color(1f, 0.85f, 0.75f, 0.95f);
                float s = _headMark ? 15f : 11f;
                var m = GUI.matrix;
                GUIUtility.RotateAroundPivot(45f, new Vector2(cx, cy));
                Box(new Rect(cx - s, cy - 1.5f, s * 2f, 3f), c);
                Box(new Rect(cx - 1.5f, cy - s, 3f, s * 2f), c);
                GUI.matrix = m;
            }
            // The arrow count, bottom right, once the player has a bow (in the HUD's font).
            if (_hud == null) _hud = GetComponent<PlayerDebugHUD>();
            if ((_hud != null && !_hud.ShowVitals) || InventoryWheel.AnyOpen) return;
            float S = HudStyle.S;
            _countStyle = HudStyle.Style(HudStyle.Label, 18f, TextAnchor.LowerRight, false);
            HudStyle.Text(new Rect(Screen.width - 260f * S, Screen.height - 64f * S, 232f * S, 36f * S), $"ARROWS  {Arrows}", _countStyle,
                          Arrows > 0 ? HudStyle.Cream : HudStyle.Danger, 0.9f);
        }

        static void Box(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }
    }
}
