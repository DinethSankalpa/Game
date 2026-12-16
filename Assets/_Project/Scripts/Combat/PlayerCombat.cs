using System;
using System.Collections.Generic;
using Subject22.Items;
using Subject22.Player;
using Subject22.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using Subject22.Settings;

namespace Subject22.Combat
{
    /// <summary>
    /// The player's melee (TODO F1, F2; controls from GDD 3.1):
    /// - LMB: light attack, a fast slash. Shift + LMB: heavy attack, a slower overhead strike that staggers.
    /// - Q: parry. Inside its short window it deflects yellow-highlighted attacks and staggers the attacker.
    ///   Red attacks can't be parried: the hit lands.
    /// - Left Ctrl: dodge, a quick step (the WASD direction, else backwards) that no attack can hit.
    /// Uses the best melee weapon in the inventory, with the GDD weapon damage table. Everything costs stamina.
    /// Incoming creature attacks come through <see cref="ReceiveAttack"/>, and damage goes to the team's Survivor.
    /// Sits on the Player (Subject 22 > Build Steps > 8).
    /// </summary>
    [RequireComponent(typeof(FirstPersonController))]
    public class PlayerCombat : MonoBehaviour
    {
        [Serializable]
        public struct Weapon
        {
            public ItemDefinition item;
            public float light;
            public float heavy;
            public float reach;
            [Tooltip("Length of the blade in the stand-in first-person model.")]
            public float bladeLength;
            [Tooltip("Optional real model for the first-person view (replaces the grey stand-in).")]
            public GameObject model;
            public Material modelMaterial;
            [Tooltip("In the model's own axes: from the handle towards the tip.")]
            public Vector3 modelTip;
            [Tooltip("In the model's own axes: the blade's spine side (up in the hand).")]
            public Vector3 modelUp;
            [Tooltip("Overall length in the hand, in metres.")]
            public float modelLength;
        }

        [SerializeField] List<Weapon> weapons = new List<Weapon>();
        [Header("Light attack")]
        [SerializeField] float lightWindup = 0.12f;
        [SerializeField] float lightTotal = 0.42f;
        [SerializeField] float lightStamina = 6f;
        [Header("Heavy attack")]
        [SerializeField] float heavyWindup = 0.38f;
        [SerializeField] float heavyTotal = 0.85f;
        [SerializeField] float heavyStamina = 16f;
        [Header("Parry (Q)")]
        [SerializeField] float parryWindow = 0.3f;
        [SerializeField] float parryTotal = 0.6f;
        [SerializeField] float parryStamina = 5f;
        [Header("Dodge (Left Ctrl)")]
        [SerializeField] float dodgeSeconds = 0.32f;
        [SerializeField] float dodgeDistance = 3.2f;
        [SerializeField] float dodgeStamina = 14f;
        [SerializeField] float dodgeCooldown = 0.25f;

        public static PlayerCombat Instance { get; private set; }

        FirstPersonController _fpc;
        CharacterController _cc;
        PlayerStamina _stamina;
        HandLight _handLight;
        Survivor _survivor;
        Inventory _inventory;
        AudioSource _audio;
        Transform _view, _blade;
        Weapon? _current;

        enum Action { None, Light, Heavy, Parry, Dodge }
        Action _action;
        float _actionT;
        bool _struck;
        Vector3 _dodgeDir;
        float _nextDodge;
        float _hitMarkUntil;
        float _incomingUntil;
        Telegraph _incoming;
        bool _taughtControls, _taughtRed;
        GUIStyle _cueStyle;

        /// <summary>True during a dodge: nothing can hit the player.</summary>
        public bool Dodging => _action == Action.Dodge;
        /// <summary>True inside the parry window.</summary>
        public bool Parrying => _action == Action.Parry && _actionT <= parryWindow;
        public Weapon? CurrentWeapon => _current;
        /// <summary>True during a swing, a parry or a dodge (the bow waits).</summary>
        public bool Busy => _action != Action.None;
        bool BowUp => PlayerBow.Instance != null && PlayerBow.Instance.Aiming;
        public bool WeaponInHand => _current.HasValue && (_handLight == null || !_handLight.IsOn) && !BowUp && !BowHeld && !Climbing;

        /// <summary>Play-test: the sword is put away while the bow is equipped.</summary>
        bool BowHeld => PlayerBow.Instance != null && PlayerBow.Instance.Equipped;

        PlayerTraversal _trav;
        /// <summary>Play-test: no weapon in view while hanging on ledges, on ladders or ropes, or swimming.</summary>
        bool Climbing
        {
            get
            {
                if (_trav == null) _trav = GetComponent<PlayerTraversal>();
                return _trav != null && _trav.Current != PlayerTraversal.State.Normal && _trav.Current != PlayerTraversal.State.Swimming;
            }
        }
        public IReadOnlyList<Weapon> Weapons => weapons;

        public void Configure(List<Weapon> list) => weapons = list;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetForPlayMode() => Instance = null;

        void Awake()
        {
            Instance = this;
            _fpc = GetComponent<FirstPersonController>();
            _cc = GetComponent<CharacterController>();
            _stamina = GetComponent<PlayerStamina>();
            _handLight = GetComponent<HandLight>();
            _survivor = GetComponent<Survivor>();
            _inventory = GetComponent<Inventory>();
            _audio = gameObject.AddComponent<AudioSource>();
            _audio.playOnAwake = false;
            _audio.spatialBlend = 0f;
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        // ------------------------------------------------------------------ input and actions

        bool CanAct => _fpc.InputEnabled && Cursor.lockState == CursorLockMode.Locked && !WorldMap.IsOpen
                       && (!_fpc.MovementSuspended || _action == Action.Dodge) && (_survivor == null || !_survivor.Recovering);

        void Update()
        {
            PickWeapon();
            var kb = Keyboard.current;
            var mouse = Mouse.current;

            if (_action == Action.None && kb != null && mouse != null && CanAct)
            {
                bool shift = GameSettings.Held(GameAction.Sprint) || kb[Key.RightShift].isPressed;
                if (GameSettings.Pressed(GameAction.Dodge) && Time.time >= _nextDodge) StartDodge(kb);
                else if (WeaponInHand && GameSettings.Pressed(GameAction.Parry)) Start(Action.Parry, parryStamina);
                else if (WeaponInHand && mouse.leftButton.wasPressedThisFrame)
                    Start(shift ? Action.Heavy : Action.Light, shift ? heavyStamina : lightStamina);
            }

            if (_action != Action.None) Tick();
            AnimateView();
        }

        void Start(Action a, float cost)
        {
            if (_stamina != null && !_stamina.TrySpend(cost))
            {
                ScreenUI.Hint("Too tired.", 1.2f);
                return;
            }
            _action = a;
            _actionT = 0f;
            _struck = false;
            if (a == Action.Light || a == Action.Heavy) Play(CombatSounds.Swing, a == Action.Heavy ? 0.8f : 1.1f, 0.7f);
        }

        void StartDodge(Keyboard kb)
        {
            var input = new Vector3(GameSettings.Move().x, 0f, GameSettings.Move().y);
            if (input.sqrMagnitude < 0.01f) input = Vector3.back;
            var dir = transform.TransformDirection(input.normalized);
            dir.y = 0f;
            if (_stamina != null && !_stamina.TrySpend(dodgeStamina)) { ScreenUI.Hint("Too tired to dodge.", 1.2f); return; }
            if (PlayerBow.Instance != null) PlayerBow.Instance.StopAim();
            _action = Action.Dodge;
            _actionT = 0f;
            _dodgeDir = dir.normalized;
            _fpc.MovementSuspended = true;
            _fpc.ClearVelocity();
            Play(CombatSounds.Dodge, 1f, 0.6f);
        }

        void Tick()
        {
            _actionT += Time.deltaTime;
            switch (_action)
            {
                case Action.Light:
                    if (!_struck && _actionT >= lightWindup) { _struck = true; Strike(false); }
                    if (_actionT >= lightTotal) _action = Action.None;
                    break;
                case Action.Heavy:
                    if (!_struck && _actionT >= heavyWindup) { _struck = true; Strike(true); }
                    if (_actionT >= heavyTotal) _action = Action.None;
                    break;
                case Action.Parry:
                    if (_actionT >= parryTotal) _action = Action.None;
                    break;
                case Action.Dodge:
                {
                    // Fast at first, easing out; a little gravity keeps it on slopes.
                    float speed = dodgeDistance / dodgeSeconds * 1.6f * (1f - Mathf.Clamp01(_actionT / dodgeSeconds));
                    if (_cc.enabled) _cc.Move(_dodgeDir * speed * Time.deltaTime + Vector3.down * 4f * Time.deltaTime);
                    if (_actionT >= dodgeSeconds) EndDodge();
                    break;
                }
            }
        }

        void EndDodge()
        {
            _action = Action.None;
            _fpc.MovementSuspended = false;
            _fpc.ClearVelocity();
            _nextDodge = Time.time + dodgeCooldown;
        }

        void OnDisable()
        {
            if (_action == Action.Dodge) EndDodge();
            _action = Action.None;
        }

        /// <summary>The weapon's hit: a short sphere cast from the eyes; walls in the way stop it.</summary>
        void Strike(bool heavy)
        {
            if (!WeaponInHand) return;
            var w = _current.Value;
            var cam = Camera.main != null ? Camera.main.transform : transform;
            var hits = Physics.SphereCastAll(cam.position, 0.35f, cam.forward, w.reach, ~0, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var h in hits)
            {
                if (h.collider.transform.IsChildOf(transform)) continue;
                var target = h.collider.GetComponentInParent<IDamageable>();
                if (target == null)
                {
                    if (h.distance > 0.05f) { Play(CombatSounds.Clang, 0.6f, 0.25f); break; }   // a wall or a rock
                    continue;
                }
                if (!target.Alive) continue;
                target.TakeHit(new PlayerHit
                {
                    damage = heavy ? w.heavy : w.light,
                    heavy = heavy,
                    point = h.distance > 0f ? h.point : h.collider.ClosestPoint(cam.position),
                    direction = cam.forward,
                });
                _hitMarkUntil = Time.time + 0.18f;
                Play(heavy ? CombatSounds.HeavyHit : CombatSounds.Hit, 1f, 0.9f);
                break;
            }
        }

        /// <summary>The weapon chosen in the inventory wheel. Null (or not carried): the best one carried is used.</summary>
        public ItemDefinition Preferred { get; set; }

        /// <summary>True if this item is a melee weapon the combat system knows.</summary>
        public bool IsWeapon(ItemDefinition item)
        {
            foreach (var w in weapons) if (w.item == item) return true;
            return false;
        }

        void PickWeapon()
        {
            Weapon? best = null;
            if (_inventory != null)
                foreach (var w in weapons)
                    if (w.item != null && _inventory.Has(w.item) && (!best.HasValue || w.light > best.Value.light)) best = w;
            if (Preferred != null && _inventory != null && _inventory.Has(Preferred))
                foreach (var w in weapons)
                    if (w.item == Preferred) { best = w; break; }
            bool changed = best.HasValue != _current.HasValue || (best.HasValue && best.Value.item != _current.Value.item);
            _current = best;
            if (changed) BuildView();
        }

        // ------------------------------------------------------------------ incoming attacks

        /// <summary>
        /// A creature's attack reaches the player. Dodging avoids anything; a parry stops yellow attacks only.
        /// Returns what happened so the attacker can stagger on a parry.
        /// </summary>
        /// <summary>A parry or dodge that beat a real attack (the slow-motion/vignette effect listens).</summary>
        public static event System.Action<AttackOutcome> PerfectDefense;

        public AttackOutcome ReceiveAttack(Telegraph telegraph, float damage, Vector3 from, string cause = null)
        {
            if (Dodging) { PerfectDefense?.Invoke(AttackOutcome.Dodged); return AttackOutcome.Dodged; }
            if (_survivor != null && _survivor.Recovering) return AttackOutcome.Missed;
            var toAttacker = from - transform.position; toAttacker.y = 0f;
            bool facing = toAttacker.sqrMagnitude < 0.01f || Vector3.Angle(transform.forward, toAttacker) < 100f;
            if (Parrying && facing)
            {
                if (telegraph == Telegraph.Yellow)
                {
                    Play(CombatSounds.Clang, 1f, 1f);
                    PerfectDefense?.Invoke(AttackOutcome.Parried);
                    return AttackOutcome.Parried;
                }
                if (!_taughtRed) { _taughtRed = true; ScreenUI.Hint("Red attacks can't be parried. Dodge them (Left Ctrl).", 4f); }
            }
            if (_survivor != null) _survivor.Damage(damage, cause);
            // F5: the blow knocks the view and lowers the bow.
            PlayerHitReaction.Instance?.Struck(from, damage);
            if (PlayerBow.Instance != null) PlayerBow.Instance.StopAim();
            return AttackOutcome.Hit;
        }

        /// <summary>A creature has started winding up an attack on the player (the HUD cue).</summary>
        public void WarnIncoming(Telegraph telegraph, float seconds)
        {
            _incoming = telegraph;
            _incomingUntil = Time.time + seconds;
        }

        /// <summary>Shown the first time a creature turns on the player.</summary>
        public void TeachControlsOnce()
        {
            if (_taughtControls) return;
            _taughtControls = true;
            ScreenUI.Hint("LMB attack    Shift + LMB heavy attack\nQ parry YELLOW attacks    Left Ctrl dodge RED attacks", 7f);
        }

        void Play(AudioClip clip, float pitch, float volume)
        {
            if (clip == null || _audio == null) return;
            _audio.pitch = pitch * UnityEngine.Random.Range(0.94f, 1.06f);
            _audio.PlayOneShot(clip, volume);
        }

        // ------------------------------------------------------------------ the stand-in first-person weapon

        void BuildView()
        {
            if (_view != null) Destroy(_view.gameObject);
            _view = null;
            if (!_current.HasValue) return;
            var cam = Camera.main != null ? Camera.main.transform : null;
            if (cam == null || !cam.IsChildOf(transform)) return;
            float len = Mathf.Max(0.2f, _current.Value.bladeLength);
            _view = new GameObject("Weapon_View").transform;
            _view.SetParent(cam, false);
            _view.localPosition = new Vector3(0.3f, -0.3f, 0.42f);
            _blade = new GameObject("Blade_Pivot").transform;
            _blade.SetParent(_view, false);
            if (_current.Value.model != null && ShowModel(_current.Value)) return;
            var steel = MakeMat(new Color(0.55f, 0.55f, 0.53f), 0.75f, 0.55f);
            var grip = MakeMat(new Color(0.16f, 0.11f, 0.08f), 0f, 0.2f);
            Part(_blade, "Grip", new Vector3(0f, 0f, 0.06f), new Vector3(0.035f, 0.035f, 0.13f), grip);
            Part(_blade, "Guard", new Vector3(0f, 0f, 0.13f), new Vector3(0.12f, 0.02f, 0.02f), steel);
            Part(_blade, "Blade", new Vector3(0f, 0f, 0.14f + len * 0.5f), new Vector3(0.045f, 0.008f, len), steel);
        }

        /// <summary>The weapon's real model in the hand: tip forward, spine up, handle at the grip.</summary>
        bool ShowModel(Weapon w)
        {
            var m = Instantiate(w.model, _blade);
            m.name = "Model";
            // The imported katana has a separate sheath assembly beside the blade.
            if (w.item.Id == "rusty_sword" && w.model.name == "Katana")
            {
                var sheath = m.transform.Find("Plane.007");
                if (sheath != null) sheath.gameObject.SetActive(false);
            }
            foreach (var c in m.GetComponentsInChildren<Collider>()) Destroy(c);
            foreach (var r in m.GetComponentsInChildren<Renderer>())
            {
                if (w.modelMaterial != null) r.sharedMaterial = w.modelMaterial;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            Vector3 tip = w.modelTip.sqrMagnitude > 0f ? w.modelTip.normalized : Vector3.forward;
            Vector3 up = w.modelUp.sqrMagnitude > 0f ? w.modelUp.normalized : Vector3.up;
            m.transform.localRotation = Quaternion.Inverse(Quaternion.LookRotation(tip, up));
            // The kitchen knife mesh runs along its local X axis. Roll it without changing the grip angle.
            if (w.item.name == "RustyKnife") m.transform.localRotation *= Quaternion.AngleAxis(180f, Vector3.right);
            m.transform.localPosition = Vector3.zero;
            m.transform.localScale = Vector3.one;
            // Measure along the blade (in the blade pivot's space), then scale and slide the handle into the hand.
            float lo = float.MaxValue, hi = float.MinValue;
            foreach (var mf in m.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null) continue;
                // Bounds are available on imported meshes with Read/Write disabled.
                var bounds = mf.sharedMesh.bounds;
                for (int corner = 0; corner < 8; corner++)
                {
                    var v = new Vector3((corner & 1) == 0 ? bounds.min.x : bounds.max.x,
                        (corner & 2) == 0 ? bounds.min.y : bounds.max.y,
                        (corner & 4) == 0 ? bounds.min.z : bounds.max.z);
                    float z = _blade.InverseTransformPoint(mf.transform.TransformPoint(v)).z;
                    lo = Mathf.Min(lo, z); hi = Mathf.Max(hi, z);
                }
            }
            if (hi <= lo) { Destroy(m); return false; }
            float s = (w.modelLength > 0f ? w.modelLength : _current.Value.bladeLength + 0.15f) / (hi - lo);
            m.transform.localScale = Vector3.one * s;
            m.transform.localPosition = new Vector3(0f, 0f, -lo * s - 0.04f);
            return true;
        }

        internal static Material MakeMat(Color c, float metal, float smooth)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(shader) { color = c };
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            return m;
        }

        internal static Transform Part(Transform parent, string name, Vector3 pos, Vector3 size, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = size;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go.transform;
        }

        void AnimateView()
        {
            if (_view == null) return;
            bool show = WeaponInHand && (PlayerBow.Instance == null || PlayerBow.Instance.Draw <= 0f);
            if (_view.gameObject.activeSelf != show) _view.gameObject.SetActive(show);
            if (!show) return;
            // Rest: held low on the right, tip forward and up a little.
            var rest = Quaternion.Euler(-12f, -8f, -10f);
            Quaternion rot = rest;
            Vector3 pos = new Vector3(0.3f, -0.3f, 0.42f);
            float t = _actionT;
            switch (_action)
            {
                case Action.Light:
                {
                    // Right to left slash.
                    float k = t < lightWindup ? -Mathf.SmoothStep(0f, 1f, t / lightWindup) * 0.4f
                                              : Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - lightWindup) / 0.12f));
                    float back = t > lightWindup + 0.12f ? Mathf.SmoothStep(1f, 0f, (t - lightWindup - 0.12f) / (lightTotal - lightWindup - 0.12f)) : 1f;
                    float yaw = Mathf.Lerp(0f, -95f, k) * back + (k < 0f ? -k * 60f : 0f);
                    rot = rest * Quaternion.Euler(10f * k * back, yaw, -60f * Mathf.Abs(k) * back);
                    pos += new Vector3(-0.15f * k * back, 0.05f * Mathf.Abs(k) * back, 0.08f * Mathf.Abs(k) * back);
                    break;
                }
                case Action.Heavy:
                {
                    // Raised overhead, then brought down hard.
                    float raise = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / heavyWindup));
                    float down = t > heavyWindup ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - heavyWindup) / 0.1f)) : 0f;
                    float back = t > heavyWindup + 0.15f ? Mathf.SmoothStep(1f, 0f, (t - heavyWindup - 0.15f) / (heavyTotal - heavyWindup - 0.15f)) : 1f;
                    float pitch = (-80f * raise * (1f - down) + 70f * down) * back;
                    rot = rest * Quaternion.Euler(pitch, -10f * raise * back, 0f);
                    pos += new Vector3(-0.1f * raise * back, (0.25f * raise * (1f - down) - 0.05f * down) * back, 0.05f * down * back);
                    break;
                }
                case Action.Parry:
                {
                    // Blade held across the face.
                    float up = t < parryWindow ? Mathf.SmoothStep(0f, 1f, t / 0.06f) : Mathf.SmoothStep(1f, 0f, (t - parryWindow) / (parryTotal - parryWindow));
                    rot = Quaternion.Slerp(rest, Quaternion.Euler(-5f, -80f, -80f), up);
                    pos = Vector3.Lerp(pos, new Vector3(0.05f, -0.08f, 0.45f), up);
                    break;
                }
                case Action.Dodge:
                    pos += new Vector3(0f, -0.08f, -0.05f);
                    break;
            }
            // A little sway when walking.
            float sway = _fpc.Velocity.magnitude > 0.5f ? Mathf.Sin(Time.time * 9f) * 0.012f : 0f;
            _view.localPosition = Vector3.Lerp(_view.localPosition, pos + new Vector3(sway, Mathf.Abs(sway), 0f), 1f - Mathf.Exp(-30f * Time.deltaTime));
            _blade.localRotation = Quaternion.Slerp(_blade.localRotation, rot, 1f - Mathf.Exp(-35f * Time.deltaTime));
        }

        // ------------------------------------------------------------------ HUD

        void OnGUI()
        {
            if (WorldMap.IsOpen) return;
            float cx = Screen.width * 0.5f, cy = Screen.height * 0.5f;
            if (_current.HasValue && Cursor.lockState == CursorLockMode.Locked && !BowUp)
            {
                Box(new Rect(cx - 2f, cy - 2f, 4f, 4f), new Color(1f, 1f, 1f, 0.55f));
                if (Time.time < _hitMarkUntil)
                {
                    var c = new Color(1f, 0.85f, 0.75f, 0.95f);
                    var m = GUI.matrix;
                    GUIUtility.RotateAroundPivot(45f, new Vector2(cx, cy));
                    Box(new Rect(cx - 11f, cy - 1.5f, 22f, 3f), c);
                    Box(new Rect(cx - 1.5f, cy - 11f, 3f, 22f), c);
                    GUI.matrix = m;
                }
            }
            if (Time.time < _incomingUntil)
            {
                bool red = _incoming == Telegraph.Red;
                var col = red ? new Color(1f, 0.2f, 0.15f, 0.95f) : new Color(1f, 0.85f, 0.15f, 0.95f);
                _cueStyle ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
                _cueStyle.fontSize = Mathf.RoundToInt(Screen.height / 40f * Subject22.UI.HudStyle.Boost);
                var m = GUI.matrix;
                GUIUtility.RotateAroundPivot(45f, new Vector2(cx, cy - 60f));
                Box(new Rect(cx - 9f, cy - 69f, 18f, 18f), col);
                GUI.matrix = m;
                var old = GUI.color;
                GUI.color = col;
                GUI.Label(new Rect(cx - 150f, cy - 105f, 300f, 30f), red ? "DODGE" : "PARRY", _cueStyle);
                GUI.color = old;
            }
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
