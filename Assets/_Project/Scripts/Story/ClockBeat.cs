using Subject22.Interaction;
using Subject22.Items;
using Subject22.Player;
using Subject22.UI;
using UnityEngine;

namespace Subject22.Story
{
    /// <summary>
    /// Act I: the ticking wall clock lying in the rubble on the upper floor of the two-storey house.
    /// The first time the player sees it (in view, within 9 m, nothing in between) a short cutscene turns the view to
    /// it ("act1_clock_seen") and asks them to pick it up and take the batteries.
    /// Hold E to pick it up; a short close-up (letterbox bars, the clock turned over in the hands, a line of
    /// thought) shows the battery cover on its back; then "[E] Take the batteries out" gives the 2 batteries,
    /// the ticking stops and "act1_clock_batteries" is set (the objective a1_clock). The batteries are inside
    /// the clock, never lying on the floor.
    /// Placed by Subject 22 > Build Steps > 8 (PlayableBuilder) on Prop_WallClock_2Batteries.
    /// </summary>
    public sealed class ClockBeat : MonoBehaviour, IInteractable
    {
        public const string Flag = "act1_clock_batteries";
        public const string SeenFlag = "act1_clock_seen";
        const float NoticeRange = 9f, NoticeSeconds = 3.4f;

        [SerializeField] ItemDefinition battery;
        [SerializeField] int batteries = 2;
        [Tooltip("The clock's model (a child); it is lifted into view for the close-up.")]
        [SerializeField] Transform model;
        [SerializeField] float cutsceneSeconds = 3.2f;

        enum Stage { Lying, Notice, Cutscene, Holding, Done }
        Stage _stage = Stage.Lying;
        float _t;
        Transform _cam;
        FirstPersonController _fpc;
        PlayerInteractor _user;
        Vector3 _fromPos;
        Quaternion _fromRot;
        Quaternion _noticeFrom;
        Camera _eyes;
        float _nextLook;

        public ItemDefinition Battery => battery;
        public Transform Model => model;

        public void Configure(ItemDefinition batteryItem, int count, Transform clockModel)
        {
            battery = batteryItem;
            batteries = count;
            model = clockModel;
        }

        // ------------------------------------------------------------------ IInteractable (picking it up)

        public float HoldDuration => 0.75f;   // story loot: a long press
        public string GetPrompt(PlayerInteractor interactor) => _stage == Stage.Lying ? "Pick up the ticking clock" : "";
        public bool CanInteract(PlayerInteractor interactor) => _stage == Stage.Lying;

        public void Interact(PlayerInteractor interactor)
        {
            if (_stage != Stage.Lying) return;
            _user = interactor;
            _fpc = interactor.GetComponent<FirstPersonController>();
            var cam = interactor.GetComponentInChildren<Camera>();
            _cam = cam != null ? cam.transform : interactor.ViewPoint;
            if (_fpc != null) _fpc.InputEnabled = false;
            if (model == null) model = transform;
            _fromPos = model.position;
            _fromRot = model.rotation;
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
            _stage = Stage.Cutscene;
            _t = 0f;
            ScreenUI.SayVoice("A1_21", "One in the afternoon. I've got time to get back before dark.");
            ScreenUI.Say("Wait... how is that thing even running? ...There's a battery in it.");
        }

        // ------------------------------------------------------------------ the close-up and the battery prompt

        void Update()
        {
            if (PauseMenu.IsOpen) return;
            if (_stage == Stage.Lying && StoryState.Has(Flag)) { Finish(false); return; }
            if (_stage == Stage.Lying && !StoryState.Has(SeenFlag) && Time.time >= _nextLook) { _nextLook = Time.time + 0.2f; TryNotice(); }
            if (_stage == Stage.Notice) { NoticeUpdate(); return; }
            if (_stage == Stage.Cutscene)
            {
                _t += Time.deltaTime;
                float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_t / 0.9f));
                // Lifted up in front of the eyes, face first, then slowly turned over to show the back.
                var hold = _cam.position + _cam.forward * 0.55f - _cam.up * 0.08f;
                float turn = Mathf.SmoothStep(0f, 180f, Mathf.Clamp01((_t - 1.1f) / 1.4f));
                var face = Quaternion.LookRotation(-_cam.forward, _cam.up) * Quaternion.Euler(0f, turn, 0f);
                model.position = Vector3.Lerp(_fromPos, hold, u);
                model.rotation = Quaternion.Slerp(_fromRot, face, u);
                if (_t >= cutsceneSeconds && !ScreenUI.IsSpeaking) { _stage = Stage.Holding; _t = 0f; }
                return;
            }
            if (_stage == Stage.Holding)
            {
                _t += Time.deltaTime;
                model.position = _cam.position + _cam.forward * 0.55f - _cam.up * 0.08f;
                model.rotation = Quaternion.LookRotation(-_cam.forward, _cam.up) * Quaternion.Euler(0f, 180f, 0f);
                if (_t > 0.25f && Subject22.Settings.GameSettings.Pressed(Subject22.Settings.GameAction.Interact)) TakeBatteries();
            }
        }

        // ------------------------------------------------------------------ noticing it (the first sight)

        void TryNotice()
        {
            if (_eyes == null) _eyes = Camera.main;
            if (_fpc == null) _fpc = FindFirstObjectByType<FirstPersonController>();
            if (_eyes == null || _fpc == null || !_fpc.InputEnabled || Time.timeScale < 0.5f) return;
            var target = (model != null ? model : transform).position;
            var eye = _eyes.transform.position;
            if ((target - eye).sqrMagnitude > NoticeRange * NoticeRange) return;
            var vp = _eyes.WorldToViewportPoint(target);
            if (vp.z <= 0f || vp.x < 0.12f || vp.x > 0.88f || vp.y < 0.1f || vp.y > 0.9f) return;
            if (Physics.Linecast(eye, target + Vector3.up * 0.08f, out var hit, ~0, QueryTriggerInteraction.Ignore)
                && !hit.transform.IsChildOf(transform) && hit.collider.GetComponentInParent<FirstPersonController>() == null) return;
            _stage = Stage.Notice;
            _t = 0f;
            _noticeFrom = _eyes.transform.rotation;
            _fpc.InputEnabled = false;
            StoryState.Set(SeenFlag);
            // The clock reads one in the afternoon.
            if (Subject22.World.DayNightCycle.Instance != null) Subject22.World.DayNightCycle.Instance.SkipTo(13f);
            ScreenUI.Say(new[] { "Tick... tick... Is that a clock?", "A clock. Still running, after ten years?" });
        }

        void NoticeUpdate()
        {
            _t += Time.deltaTime;
            var target = (model != null ? model : transform).position + Vector3.up * 0.05f;
            var look = Quaternion.LookRotation(target - _eyes.transform.position);
            _eyes.transform.rotation = Quaternion.Slerp(_noticeFrom, look, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_t / 0.9f)));
            if (_t < NoticeSeconds || ScreenUI.IsSpeaking) return;
            // Hand control back facing the clock.
            var flat = target - _fpc.transform.position; flat.y = 0f;
            if (flat.sqrMagnitude > 0.01f) _fpc.Teleport(_fpc.transform.position, Quaternion.LookRotation(flat).eulerAngles.y);
            _fpc.InputEnabled = true;
            _stage = Stage.Lying;
            ScreenUI.Hint("A ticking clock means *working batteries*. Pick up the clock (hold E) and take them out.", 6f);
        }

        void TakeBatteries()
        {
            var inv = _user != null ? _user.Inventory : null;
            if (inv != null && battery != null) inv.Add(battery, batteries);
            ScreenUI.Hint(battery != null ? $"Took {batteries} batteries out of the clock. It stops ticking." : "The clock stops ticking.", 3f);
            // Play-test: say what comes next, so the player heads home (Docs/VOICE_LINES.md A1_23).
            ScreenUI.Say("Two batteries. Still good. That's what I came for. Let's go home.", 4f);
            Finish(true);
        }

        void Finish(bool now)
        {
            _stage = Stage.Done;
            StoryState.Set(Flag);
            foreach (var a in GetComponentsInChildren<AudioSource>(true)) a.Stop();   // the ticking (Amb_ClockTick)
            if (now)
            {
                // Put the dead clock back down where it lay.
                if (model != null) { model.position = _fromPos; model.rotation = _fromRot; }
                if (_fpc != null) _fpc.InputEnabled = true;
            }
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
            enabled = false;
        }

        void OnDisable()
        {
            // Never leave the player frozen (the object switched off mid-cutscene).
            if (_stage == Stage.Cutscene || _stage == Stage.Holding || _stage == Stage.Notice) { if (_fpc != null) _fpc.InputEnabled = true; }
        }

        void OnGUI()
        {
            if (_stage != Stage.Cutscene && _stage != Stage.Holding && _stage != Stage.Notice) return;
            float S = HudStyle.S;
            // Letterbox bars slide in for the close-up (and for the first sight, sliding out at its end).
            float bar = Screen.height * 0.11f * (_stage == Stage.Holding ? 1f
                      : Mathf.Clamp01(_t / 0.5f));
            HudStyle.Fill(new Rect(0, 0, Screen.width, bar), Color.black);
            HudStyle.Fill(new Rect(0, Screen.height - bar, Screen.width, bar), Color.black);
            if (_stage != Stage.Holding) return;
            // "[E] Take the batteries out" in the lower bar.
            var st = HudStyle.Style(HudStyle.BodyBold, 22f, TextAnchor.MiddleLeft, false);
            const string label = "Take the batteries out";
            float key = 38f * S;
            var size = st.CalcSize(new GUIContent(label));
            float total = key + 12f * S + size.x;
            float x = Screen.width * 0.5f - total * 0.5f, y = Screen.height - bar * 0.5f;
            HudStyle.KeyCap(new Vector2(x + key * 0.5f, y), Subject22.Settings.GameSettings.KeyName(Subject22.Settings.GameSettings.KeyOf(Subject22.Settings.GameAction.Interact)), key);
            HudStyle.Text(new Rect(x + key + 12f * S, y - size.y * 0.5f, size.x + 4f, size.y), label, st, HudStyle.Cream, 1f);
        }
    }
}
