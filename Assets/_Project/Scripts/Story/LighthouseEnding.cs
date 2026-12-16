using System;
using System.Collections;
using Subject22.Interaction;
using Subject22.Items;
using Subject22.Player;
using Subject22.UI;
using Subject22.World;
using UnityEngine;

namespace Subject22.Story
{
    /// <summary>
    /// The lighthouse and the ending (Act VII, changed 9 Dec: a big signal fire instead of the water lens).
    /// On the lighthouse isle: pry the padlock off the fence gate with the crowbar; grapple up to the gallery; look
    /// through the binoculars and see the far island's light blinking; try the dead lamp and smash it; make camp
    /// and sleep. Then find 60 wood and 50 scrap metal (log and scrap piles across the isle appear once the lamp is
    /// smashed), build the fire pit on the gallery, light it with 20 wood and the lighter: nobody answers and it
    /// burns down. Sleep till midnight, bring 20 more wood and light it again: the far lighthouse answers, a rescue
    /// helicopter rises out of the clouds to the gallery, Act VII ends, and the end card plays (then the start menu).
    /// The pieces (gate, padlock, interaction points, the pit, the fire, its sound) are made by the world build
    /// (LighthouseBuilder, step 6) and handed over through the fields below.
    /// </summary>
    public sealed class LighthouseEnding : MonoBehaviour
    {
        public const string GateOpen = "act7_lighthouse_gate_open",   // set by the double gate (step 8, Openable)
             Scoped = "a7_scoped", LampSmashed = "a7_lamp_smashed",
            Camped = "a7_camped", Materials = "a7_materials", PitBuilt = "a7_pit_built", FireOne = "a7_fire_1",
            NoAnswer = "a7_no_answer", Rested = "a7_rested", MoreWood = "a7_more_wood", FireTwo = "a7_fire_2",
            Answered = "a7_answered";
        public const int PitWood = 60, PitScrap = 50, FireWood = 20;

        [Header("Gate")] public Transform gateLeaf, padlock, gatePoint;
        [Header("Gallery")] public Transform scopePoint, lampPoint, bedPoint, pitPoint;
        public GameObject pit, fire, lampGlass;
        public ParticleSystem lampShards;
        public AudioSource fireAudio, sfx;
        [Header("Far island")] public BeaconBlink farBeacon;
        [Header("Rescue")] public Helicopter heli;
        public AudioSource heliNear, heliFar;
        [Header("Items")] public ItemDefinition wood, scrap, lighter, crowbar, binoculars;

        Inventory _bag;
        FirstPersonController _fpc;
        bool _busy;
        float _endAt = -1f, _nextCheck;

        void Start()
        {
            _fpc = FindFirstObjectByType<FirstPersonController>();
            _bag = _fpc != null ? _fpc.GetComponent<Inventory>() : null;

            Station(gatePoint, 1.5f,
                () => Has(crowbar) ? "Pry the padlock off" : "Locked. A crowbar would open it",
                () => !StoryState.Has(GateOpen) && Has(crowbar), () => StartCoroutine(OpenGate()));
            Station(scopePoint, 0.4f,
                () => "Look out with the binoculars",
                () => Has(binoculars) && !StoryState.Has(Scoped) && !_busy, () => StartCoroutine(Scope()));
            Station(lampPoint, 1.2f,
                () => StoryState.Has(Scoped) ? "Try the lamp" : "The lamp",
                () => StoryState.Has(Scoped) && !StoryState.Has(LampSmashed) && !_busy, () => StartCoroutine(SmashLamp()));
            Station(bedPoint, 1.5f,
                () => StoryState.Has(NoAnswer) ? "Sleep until midnight" : "Make camp and sleep",
                () => !_busy && ((StoryState.Has(LampSmashed) && !StoryState.Has(Camped)) || (StoryState.Has(NoAnswer) && !StoryState.Has(Rested))),
                () => StartCoroutine(Sleep()));
            Station(pitPoint, 2f, PitPrompt, PitReady, () => StartCoroutine(PitUse()));
            // The pit model's own box collider surrounds the point, so the aim hits the model first: it answers E too
            // (play-test: no prompt at the built pit, so neither fire could be lit).
            if (pit != null) Station(pit.transform, 2f, PitPrompt, PitReady, () => StartCoroutine(PitUse()));

            ShowState();
        }

        /// <summary>Puts the gate, lamp, pit, fire and far light in step with the flags (a loaded game, the dev skip).</summary>
        void ShowState()
        {
            if (StoryState.Has(GateOpen)) { OpenGateNow(true); if (padlock != null) { padlock.gameObject.SetActive(false); padlock = null; } }
            if (StoryState.Has(Scoped) && farBeacon != null) farBeacon.SetActive(true);
            if (StoryState.Has(LampSmashed) && lampGlass != null) lampGlass.SetActive(false);
            if (pit != null) pit.SetActive(StoryState.Has(PitBuilt));
            Burn(StoryState.Has(FireTwo) || (StoryState.Has(FireOne) && !StoryState.Has(NoAnswer)));
            if (StoryState.Has(Answered) && farBeacon != null) Answer();
        }

        /// <summary>A free spot on the deck 1.8 m from the fire pit with a clear view of it, and the yaw that faces it.</summary>
        bool FinaleStand(out Vector3 stand, out float yaw)
        {
            stand = default; yaw = 0f;
            if (pitPoint == null) return false;
            var target = pitPoint.position;
            float deck = target.y - 0.4f;   // the point sits 0.4 m above the deck (LighthouseBuilder)
            for (int i = 0; i < 16; i++)
            {
                float a = i * 22.5f * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                var top = new Vector3(target.x, deck + 1.5f, target.z) + dir * 1.8f;
                if (!Physics.Raycast(top, Vector3.down, out var hit, 3f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (Mathf.Abs(hit.point.y - deck) > 0.5f) continue;   // off the deck, or on the rail
                var feet = hit.point;
                if (Physics.CheckCapsule(feet + Vector3.up * 0.45f, feet + Vector3.up * 1.6f, 0.3f, ~0, QueryTriggerInteraction.Ignore)) continue;
                var eye = feet + Vector3.up * 1.6f;
                if (Physics.Linecast(eye, target, out var seen, ~0, QueryTriggerInteraction.Ignore) && seen.transform != pitPoint &&
                    !(pit != null && seen.transform.IsChildOf(pit.transform))) continue;
                stand = feet + Vector3.up * 0.1f;
                yaw = Quaternion.LookRotation(-dir).eulerAngles.y;
                return true;
            }
            return false;
        }

        /// <summary>
        /// Developer mode (N): jump to the last beat, for testing the ending. Every earlier act and every Act VII
        /// step up to "Sleep until midnight" counts as done, the gate is open, the lamp smashed, the pit built and the
        /// first fire burned out; it is midnight, the bag gets the lighter and 20 wood, and the player stands on the
        /// gallery beside the pit, facing it. Hold E at the pit to light the fire and play the whole ending.
        /// </summary>
        public static void DevSkipToFinale()
        {
            var end = FindFirstObjectByType<LighthouseEnding>();
            if (end == null) { ScreenUI.Hint("No lighthouse ending in this scene (run Build Steps > 6)", 3f); return; }
            if (end._busy || StoryState.Has(FireTwo)) { ScreenUI.Hint("The ending is already playing", 2.5f); return; }
            if (end._fpc == null || end._bag == null) return;

            // Like the pause menu's developer act jump: quiet, no act banners, XP or old discovery lines.
            PauseMenu.DevQuiet(() =>
            {
                Subject22.Progress.Experience.Muted = true;
                try
                {
                    for (int n = 1; n < 7; n++) StoryState.Set($"act{n}_complete");
                    StoryState.Set("act7_started");
                    foreach (var l in VoiceLines.Lines)
                        if (!l.id.StartsWith("A7")) StoryState.Set("said_" + l.id);
                    foreach (var s in Subject22.Progress.ObjectiveTable.Steps)
                        if (s.act == 7 && s.id != "a7_relight") StoryState.Set(Subject22.Progress.Objectives.FlagOf(s));
                    foreach (var f in new[] { "area_island2", GateOpen, Scoped, LampSmashed, Camped, Materials, PitBuilt,
                                              FireOne, NoAnswer, Rested, MoreWood })
                        StoryState.Set(f);
                }
                finally { Subject22.Progress.Experience.Muted = false; }
            });
            end.ShowState();

            if (end.lighter != null && !end.Has(end.lighter)) end._bag.Add(end.lighter);
            if (end.wood != null && end.Count(end.wood) < FireWood) end._bag.Add(end.wood, FireWood - end.Count(end.wood));
            if (DayNightCycle.Instance != null) DayNightCycle.Instance.SkipTo(0.5f);

            // Stand on the gallery deck beside the pit, facing it (the bed is a quarter turn round the lamp room).
            if (end.FinaleStand(out var stand, out float yaw)) end._fpc.Teleport(stand, yaw);
            else if (end.bedPoint != null) end._fpc.Teleport(end.bedPoint.position + Vector3.up * 0.1f);
            ScreenUI.Hint("Developer: skipped to the ending. Hold E at the fire pit to light the last fire.", 5f);
        }

        void Update()
        {
            // The gate pried open (by the step 8 gate): the padlock drops off.
            if (padlock != null && padlock.GetComponent<Rigidbody>() == null && StoryState.Has(GateOpen))
            {
                padlock.SetParent(null, true);
                var rb = padlock.gameObject.AddComponent<Rigidbody>();
                padlock.gameObject.AddComponent<BoxCollider>();
                rb.AddForce(Vector3.up * 0.8f, ForceMode.Impulse);
                Destroy(padlock.gameObject, 6f);
                padlock = null;
            }
            if (Time.time >= _nextCheck)
            {
                _nextCheck = Time.time + 0.5f;
                // Objectives that are about carrying enough.
                if (StoryState.Has(Camped) && !StoryState.Has(Materials) && Count(wood) >= PitWood && Count(scrap) >= PitScrap) StoryState.Set(Materials);
                if (StoryState.Has(Rested) && !StoryState.Has(MoreWood) && Count(wood) >= FireWood) StoryState.Set(MoreWood);
            }
            if (_endAt > 0f && Time.unscaledTime > _endAt + 16f && !StartMenu.Active)
            {
                _endAt = -1f;
                if (_fpc != null) _fpc.InputEnabled = true;
                StartMenu.ShowFromGame();
            }
        }

        // ---------------------------------------------------------------- the beats

        IEnumerator OpenGate()
        {
            ScreenUI.Say("Come on... there.");
            Play(Audio.SoundBank.Pick("World.MetalDoor") ?? Combat.CombatSounds.UiClick, 1f);
            if (padlock != null)
            {
                var rb = padlock.gameObject.AddComponent<Rigidbody>();
                rb.AddForce(new Vector3(0.6f, 1.2f, 0.4f), ForceMode.Impulse);
                Destroy(padlock.gameObject, 8f);
            }
            float t = 0f;
            var from = gateLeaf != null ? gateLeaf.localRotation : Quaternion.identity;
            while (t < 1f && gateLeaf != null)
            {
                t += Time.deltaTime / 1.4f;
                gateLeaf.localRotation = from * Quaternion.Euler(0f, Mathf.SmoothStep(0f, 100f, t), 0f);
                yield return null;
            }
            OpenGateNow(false);
            StoryState.Set(GateOpen);
        }

        /// <summary>The gate stands open: no colliders, no padlock (swung open too, when a save is loaded).</summary>
        void OpenGateNow(bool swing)
        {
            if (gateLeaf == null) return;
            foreach (var c in gateLeaf.GetComponentsInChildren<Collider>()) c.enabled = false;
            if (padlock != null && padlock.GetComponent<Rigidbody>() == null) padlock.gameObject.SetActive(false);
            if (swing) gateLeaf.localRotation *= Quaternion.Euler(0f, 100f, 0f);
        }

        IEnumerator Scope()
        {
            _busy = true;
            var cam = Camera.main;
            if (cam == null || farBeacon == null) { StoryState.Set(Scoped); _busy = false; yield break; }
            if (_fpc != null) _fpc.InputEnabled = false;
            if (farBeacon != null) farBeacon.SetActive(true);
            float fov = cam.fieldOfView;
            var rot = cam.transform.rotation;
            // Look from the rail on the far island's side, wherever on the gallery the player stood.
            var camPos = cam.transform.position;
            if (scopePoint != null) cam.transform.position = scopePoint.position + Vector3.up * 0.45f;
            var look = Quaternion.LookRotation(farBeacon.transform.position - cam.transform.position);
            _scope = 0f;
            ScreenUI.Say("Is that... a light?", 3f);
            for (float t = 0f; t < 1f; t += Time.deltaTime / 1.2f)
            {
                _scope = t;
                cam.transform.rotation = Quaternion.Slerp(rot, look, Mathf.SmoothStep(0f, 1f, t));
                cam.fieldOfView = Mathf.Lerp(fov, 7f, Mathf.SmoothStep(0f, 1f, t));
                yield return null;
            }
            _scope = 1f;
            yield return new WaitForSeconds(3.5f);
            ScreenUI.Say(new[] { "Another island. Another lighthouse.", "Someone's out there, signalling." });
            yield return new WaitForSeconds(3f);
            for (float t = 1f; t > 0f; t -= Time.deltaTime / 0.8f)
            {
                _scope = t;
                cam.fieldOfView = Mathf.Lerp(fov, 7f, t);
                yield return null;
            }
            _scope = 0f;
            cam.fieldOfView = fov;
            cam.transform.rotation = rot;
            cam.transform.position = camPos;
            if (_fpc != null) _fpc.InputEnabled = true;
            StoryState.Set(Scoped);
            ScreenUI.Hint("The lamp. If it still works, they'd see it.", 5f);
            _busy = false;
        }

        IEnumerator SmashLamp()
        {
            _busy = true;
            ScreenUI.Say("Come on, come on... nothing. It's dead.", 3f);
            yield return new WaitForSeconds(2.5f);
            ScreenUI.Say("Useless!", 2f);
            if (lampShards != null) lampShards.Play();
            if (lampGlass != null) lampGlass.SetActive(false);
            Play(Audio.SoundBank.Pick("World.GlassBreak") ?? Audio.SoundBank.Pick("Combat.Clang"), 1f);
            ScreenUI.Flash(new Color(1f, 1f, 1f, 0.35f), 0.05f, 0.3f);
            StoryState.Set(LampSmashed);
            yield return new WaitForSeconds(2f);
            ScreenUI.Say(new[] { "Smart. Really smart.", "A fire, then. A big one, up here, where they can see it." });
            _busy = false;
        }

        IEnumerator Sleep()
        {
            _busy = true;
            bool midnight = StoryState.Has(NoAnswer);
            ScreenUI.Flash(Color.black, 2.5f, 1.5f);
            yield return new WaitForSeconds(1f);
            if (DayNightCycle.Instance != null) DayNightCycle.Instance.SkipTo(midnight ? 0.5f : 7f);
            if (midnight)
            {
                StoryState.Set(Rested);
                ScreenUI.Say(new[] { "Midnight. I can't just give up.", "More wood. One more try." });
            }
            else
            {
                StoryState.Set(Camped);
                ScreenUI.Say(new[] { "Morning.", "Wood and scrap metal: enough for a fire pit they can't miss." });
                ScreenUI.Hint($"Find *{PitWood} wood* and *{PitScrap} scrap metal* around the island.", 6f);
            }
            _busy = false;
        }

        string PitPrompt()
        {
            if (!StoryState.Has(PitBuilt))
                return $"Build the fire pit ({PitWood} wood, {PitScrap} scrap)   you have {Count(wood)} / {Count(scrap)}";
            if (!Has(lighter)) return "Need the lighter";
            return $"Light the fire ({FireWood} wood)   you have {Count(wood)}";
        }

        bool PitReady()
        {
            if (_busy) return false;
            if (!StoryState.Has(PitBuilt)) return StoryState.Has(Camped) && Count(wood) >= PitWood && Count(scrap) >= PitScrap;
            bool first = !StoryState.Has(FireOne), second = StoryState.Has(Rested) && !StoryState.Has(FireTwo);
            return (first || second) && Has(lighter) && Count(wood) >= FireWood;
        }

        IEnumerator PitUse()
        {
            _busy = true;
            if (!StoryState.Has(PitBuilt))
            {
                _bag.Remove(wood, PitWood);
                _bag.Remove(scrap, PitScrap);
                ScreenUI.Flash(Color.black, 1f, 1f);
                yield return new WaitForSeconds(0.8f);
                if (pit != null) pit.SetActive(true);
                StoryState.Set(PitBuilt);
                ScreenUI.Say("That'll hold a fire. Now wood to burn, and the lighter.", 4f);
                _busy = false;
                yield break;
            }

            _bag.Remove(wood, FireWood);
            bool second = StoryState.Has(Rested);
            Burn(true);
            if (!second)
            {
                StoryState.Set(FireOne);
                ScreenUI.Say(new[] { "Come on... see it. Please see it." });
                yield return new WaitForSeconds(25f);
                ScreenUI.Say(new[] { "Nothing.", "No answer." });
                yield return new WaitForSeconds(6f);
                Burn(false);
                StoryState.Set(NoAnswer);
                ScreenUI.Say("It's burned out. I can't... I need to rest.", 4f);
            }
            else
            {
                StoryState.Set(FireTwo);
                ScreenUI.Say("Please. Please...", 3f);
                yield return new WaitForSeconds(9f);
                Answer();
                StoryState.Set(Answered);
                ScreenUI.Say(new[] { "There! It's blinking back!", "I can't read it... I can't read Morse." });
                yield return new WaitForSeconds(7f);
                yield return Rescue();
                if (CutsceneVideo.TryPlay(_fpc, "helicopter_rescue", null, (1f, "Here! I'm here!")))
                    yield return new WaitWhile(() => CutsceneVideo.Active);
                // The credits, then the post-credits lab scene (one video, Tools/make_credits.py).
                if (CutsceneVideo.TryPlay(_fpc, "credits", null))
                    yield return new WaitWhile(() => CutsceneVideo.Active);
                _endAt = Time.unscaledTime;   // the end card, then the start menu
            }
            _busy = false;
        }

        /// <summary>
        /// The rescue: a far rotor sound grows, then a helicopter rises out of the cloud sea below the isle on the
        /// far island's side, climbs to the gallery with its searchlight on the fire and hovers there. The camera
        /// turns to watch it (the player's input is off until the end card).
        /// </summary>
        IEnumerator Rescue()
        {
            if (heli == null) { yield return new WaitForSeconds(3f); yield break; }
            var cam = Camera.main;
            if (heliFar != null) { heliFar.volume = 0f; heliFar.Play(); }
            ScreenUI.Say("...What's that sound?", 4f);
            for (float t = 0f; t < 1f; t += Time.deltaTime / 5f)
            {
                if (heliFar != null) heliFar.volume = Mathf.Lerp(0f, 0.8f, t);
                yield return null;
            }
            if (_fpc != null) _fpc.InputEnabled = false;
            // From far out and well below the isle, up to a hover beside the gallery, facing the fire.
            var centre = pitPoint != null ? pitPoint.position : transform.position;
            var away = farBeacon != null ? farBeacon.transform.position - centre : Vector3.forward;
            away.y = 0f; away.Normalize();
            var hover = centre + away * 22f + Vector3.up * 7f;
            var start = centre + away * 260f + Vector3.down * 120f;
            heli.gameObject.SetActive(true);
            var tr = heli.transform;
            if (heliNear != null) { heliNear.volume = 0f; heliNear.Play(); }
            ScreenUI.Say("A helicopter...", 3f);
            const float rise = 16f;
            Quaternion camFrom = cam != null ? cam.transform.rotation : Quaternion.identity;
            for (float t = 0f; t < 1f; t += Time.deltaTime / rise)
            {
                float e = Mathf.SmoothStep(0f, 1f, t);
                // A curve: out low first, then climbing in.
                var p = Vector3.Lerp(start, hover, e) + Vector3.up * Mathf.Sin(e * Mathf.PI) * 25f;
                var next = Vector3.Lerp(start, hover, Mathf.Min(1f, e + 0.02f));
                tr.position = p;
                var fwd = (e < 0.85f ? next - p : centre - p); fwd.y = 0f;
                if (fwd.sqrMagnitude > 1e-4f)
                    tr.rotation = Quaternion.Slerp(tr.rotation, Quaternion.LookRotation(fwd) * Quaternion.Euler(Mathf.Lerp(12f, 0f, e), 0f, Mathf.Sin(t * 9f) * 2f), Time.deltaTime * 2f);
                if (heliNear != null) heliNear.volume = Mathf.Lerp(0.1f, 1f, e);
                if (heliFar != null) heliFar.volume = Mathf.Lerp(0.8f, 0f, e);
                if (cam != null) cam.transform.rotation = Quaternion.Slerp(camFrom, Quaternion.LookRotation(p - cam.transform.position), Mathf.Clamp01(t * 3f));
                yield return null;
            }
            if (heliFar != null) heliFar.Stop();
            ScreenUI.Say(new[] { "They saw it. They came.", "I'm going home." });
            for (float t = 0f; t < 6f; t += Time.deltaTime)
            {
                tr.position = hover + Vector3.up * Mathf.Sin(t * 1.3f) * 0.4f;
                if (cam != null) cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, Quaternion.LookRotation(tr.position - cam.transform.position), Time.deltaTime * 3f);
                yield return null;
            }
        }

        void Burn(bool on)
        {
            if (fire != null) fire.SetActive(on);
            if (fireAudio != null) { if (on && !fireAudio.isPlaying) fireAudio.Play(); else if (!on) fireAudio.Stop(); }
        }

        void Answer()
        {
            if (farBeacon == null) return;
            farBeacon.pattern = new[] { 0.2f, 0.2f, 0.2f, 0.2f, 0.6f, 0.3f, 0.6f, 0.3f, 0.6f, 1.2f };
            farBeacon.peakIntensity *= 1.6f;
            farBeacon.SetActive(true);
        }

        // ---------------------------------------------------------------- helpers

        int Count(ItemDefinition i) => _bag != null && i != null ? _bag.Count(i) : 0;
        bool Has(ItemDefinition i) => Count(i) > 0;

        void Play(AudioClip clip, float pitch)
        {
            if (sfx == null || clip == null) return;
            sfx.pitch = pitch;
            sfx.PlayOneShot(clip);
        }

        void Station(Transform at, float hold, Func<string> prompt, Func<bool> ready, Action use)
        {
            if (at == null) return;
            var s = at.GetComponent<BeaconStation>() ?? at.gameObject.AddComponent<BeaconStation>();
            s.Set(hold, prompt, ready, use);
        }

        // ---------------------------------------------------------------- binocular view and end card

        float _scope;

        void OnGUI()
        {
            float W = Screen.width, H = Screen.height;
            if (_scope > 0f)
            {
                GUI.depth = -200;
                // Two round lenses: black outside them.
                float r = H * 0.42f, a = _scope;
                var c1 = new Vector2(W * 0.5f - r * 0.62f, H * 0.5f); var c2 = new Vector2(W * 0.5f + r * 0.62f, H * 0.5f);
                Mask(c1, c2, r, a, W, H);
            }
            if (_endAt > 0f)
            {
                GUI.depth = -900;
                float t = Time.unscaledTime - _endAt;
                float k = Mathf.Clamp01((t - 4f) / 2f);
                HudStyle.Fill(new Rect(0, 0, W, H), new Color(0, 0, 0, k));
                if (t > 6f)
                {
                    float a = Mathf.Clamp01((t - 6f) / 1.5f) * Mathf.Clamp01((16f - t) / 1.5f);
                    var logo = Resources.Load<Texture2D>("Menu/Logo/logo_2042");
                    float S = HudStyle.S;
                    if (logo != null)
                    {
                        float h = 160f * S, w = logo.width * h / logo.height;
                        HudStyle.Draw(new Rect((W - w) * 0.5f, H * 0.36f - h * 0.5f, w, h), logo, new Color(HudStyle.Cream.r, HudStyle.Cream.g, HudStyle.Cream.b, a));
                    }
                    var big = HudStyle.Style(HudStyle.Title, 40f, TextAnchor.MiddleCenter, false);
                    var small = HudStyle.Style(HudStyle.Body, 22f, TextAnchor.MiddleCenter, false);
                    HudStyle.Text(new Rect(0, H * 0.52f, W, 50f * S), "TO BE CONTINUED", big, HudStyle.Gold, a);
                    HudStyle.Text(new Rect(0, H * 0.6f, W, 30f * S), "Thank you for playing.", small, HudStyle.Cream, a);
                }
            }
        }

        static Texture2D _lenses;

        // A black screen with two overlapping soft round lenses, drawn as one texture (2:1) so they blend cleanly.
        static void Mask(Vector2 c1, Vector2 c2, float r, float a, float W, float H)
        {
            const int TW = 512, TH = 256;
            if (_lenses == null)
            {
                _lenses = new Texture2D(TW, TH, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                float lr = TH * 0.5f, lx = TW * 0.5f - lr * 0.62f, rx = TW * 0.5f + lr * 0.62f;
                for (int y = 0; y < TH; y++)
                    for (int x = 0; x < TW; x++)
                    {
                        float d = Mathf.Min(new Vector2(x - lx, y - lr).magnitude, new Vector2(x - rx, y - lr).magnitude) / lr;
                        _lenses.SetPixel(x, y, new Color(0, 0, 0, Mathf.SmoothStep(0f, 1f, (d - 0.86f) / 0.14f)));
                    }
                _lenses.Apply();
            }
            // The texture spans both lenses: height 2r, width 2r * 2 (centred on the screen).
            float h = r * 2f, w = h * 2f;
            var rect = new Rect((W - w) * 0.5f, (H - h) * 0.5f, w, h);
            var black = new Color(0, 0, 0, a);
            HudStyle.Fill(new Rect(0, 0, W, rect.y), black);
            HudStyle.Fill(new Rect(0, rect.yMax, W, H - rect.yMax), black);
            HudStyle.Fill(new Rect(0, rect.y, rect.x, h), black);
            HudStyle.Fill(new Rect(rect.xMax, rect.y, W - rect.xMax, h), black);
            var old = GUI.color;
            GUI.color = new Color(1, 1, 1, a);
            GUI.DrawTexture(rect, _lenses);
            GUI.color = old;
        }
    }

    /// <summary>A lighthouse interaction point whose prompt can change (how much wood you carry).</summary>
    public sealed class BeaconStation : MonoBehaviour, IInteractable
    {
        public float HoldDuration { get; private set; }
        Func<string> _prompt;
        Func<bool> _ready;
        Action _use;

        public void Set(float hold, Func<string> prompt, Func<bool> ready, Action use)
        { HoldDuration = hold; _prompt = prompt; _ready = ready; _use = use; }

        public bool CanInteract(PlayerInteractor user) => enabled && _ready != null && _ready();
        public string GetPrompt(PlayerInteractor user) => _prompt != null ? _prompt() : "";
        public void Interact(PlayerInteractor user) { if (CanInteract(user)) _use(); }
    }
}
