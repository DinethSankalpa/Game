using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Subject22.Player;
using Subject22.Story;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.Video;

namespace Subject22.UI
{
    /// <summary>
    /// What the game opens with: the intro cutscene (Resources/Menu/Video/cutscene_intro), then the 2042 title
    /// animation (title_intro), then the start menu over a slow slideshow of the location shots
    /// (Resources/Menu/Backgrounds; the posters with text are left out): CONTINUE (the save file, SaveGame), NEW GAME, OPTIONS (OptionsPanel)
    /// and QUIT TO DESKTOP. Hold Space to skip a video. While it is up the world is frozen (time scale 0, the
    /// listener paused, the player's input off); the videos and the menu sounds ignore the listener pause.
    /// It sits over the main scene (made automatically when a scene with the player loads; nothing is placed in
    /// the scene). The pause menu's "Quit to main menu" brings it back without the videos.
    /// In the editor: Subject 22 > Start Menu On Play turns it off for quick testing.
    /// </summary>
    public sealed class StartMenu : MonoBehaviour
    {
        enum Phase { Cutscene, Title, Menu, Options, Confirm, Starting, Off }

        const float SkipHold = 1.0f, SlideSeconds = 7f, SlideFade = 1.4f, StartFade = 0.7f;
        public const string EditorPrefKey = "2042.StartMenuOnPlay", SkipOnceKey = "2042.SkipStartMenuOnce";

        /// <summary>True while the intro or the menu covers the game (other UI stays out of the way).</summary>
        public static bool Active => _instance != null && _instance._phase != Phase.Off;

        static StartMenu _instance;
        static bool _menuOnlyAfterLoad;   // a New Game from the in-game menu reloads the scene: no videos then
        static bool _autoNewGame;         // ...and starts at once

        Phase _phase = Phase.Off;
        FirstPersonController _fpc;
        SaveGame _save;
        VideoPlayer _video;
        AudioSource _videoAudio, _ui;
        RenderTexture _videoRT;
        float _phaseAt, _skipHeld, _keyShownAt = -10f;
        bool _videoStarted, _videoEnded, _dirty, _continuing, _drum;
        int _sel, _hover = -1, _hoverNow = -1;
        readonly List<Texture2D> _slides = new List<Texture2D>();
        int _slide;
        float _slideAt;
        Texture2D _logo;
        SaveGame.Summary? _summary;
        readonly OptionsPanel _options = new OptionsPanel();
        float _nextNudge;

        static readonly string[] Items = { "CONTINUE", "NEW GAME", "OPTIONS", "QUIT TO DESKTOP" };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _instance = null; _menuOnlyAfterLoad = false; _autoNewGame = false; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Attach();
        }

        static void OnSceneLoaded(Scene s, LoadSceneMode m) { if (m == LoadSceneMode.Single) Attach(); }

        static void Attach()
        {
            var fpc = FindFirstObjectByType<FirstPersonController>();
            if (fpc == null || fpc.GetComponent<StartMenu>() != null) return;
            if (fpc.GetComponent<SaveGame>() == null) fpc.gameObject.AddComponent<SaveGame>();
            var menu = fpc.gameObject.AddComponent<StartMenu>();
            bool show = true;
#if UNITY_EDITOR
            show = UnityEditor.EditorPrefs.GetBool(EditorPrefKey, true);
            if (UnityEditor.SessionState.GetBool(SkipOnceKey, false)) { UnityEditor.SessionState.EraseBool(SkipOnceKey); show = false; }
#endif
            if (_autoNewGame) { _autoNewGame = false; _menuOnlyAfterLoad = false; menu.Begin(Phase.Off); return; }
            if (!show) return;
            menu.Begin(_menuOnlyAfterLoad ? Phase.Menu : Phase.Cutscene);
            _menuOnlyAfterLoad = false;
        }

        void Awake()
        {
            _instance = this;
            _fpc = GetComponent<FirstPersonController>();
            _save = GetComponent<SaveGame>();
            var go = new GameObject("Sfx_StartMenu");
            go.transform.SetParent(transform, false);
            _ui = go.AddComponent<AudioSource>();
            _ui.playOnAwake = false; _ui.spatialBlend = 0f; _ui.ignoreListenerPause = true;
            Settings.SoundMixer.Scripted(_ui);
            _options.Sound = click => Play(click);
        }

        void OnDestroy()
        {
            if (_instance == this) _instance = null;
            StopVideo();
        }

        // ---------------------------------------------------------------- flow

        void Begin(Phase p)
        {
            if (p == Phase.Off) { _dirty = true; return; }
            Freeze(true);
            _summary = SaveGame.Peek();
            _sel = _summary.HasValue ? 0 : 1;
            LoadArt();
            Go(p);
        }

        /// <summary>From the pause menu: save, then show the start menu (no videos).</summary>
        public static void ShowFromGame()
        {
            var me = _instance;
            if (me == null) return;
            if (me._save != null) me._save.Save();
            me._dirty = true;
            me.Begin(Phase.Menu);
        }

        void Go(Phase p)
        {
            _phase = p;
            _phaseAt = Time.unscaledTime;
            _skipHeld = 0f;
            _hover = -1;
            switch (p)
            {
                case Phase.Cutscene: PlayVideo("cutscene_intro"); break;
                case Phase.Title: PlayVideo("title_intro"); _drum = false; break;
                case Phase.Menu: StopVideo(); _slideAt = Time.unscaledTime; break;
                case Phase.Options: _options.Reset(); break;
            }
        }

        void Freeze(bool on)
        {
            if (on)
            {
                Time.timeScale = 0f;
                AudioListener.pause = true;
                if (_fpc != null) _fpc.InputEnabled = false;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else
            {
                Time.timeScale = 1f;
                AudioListener.pause = false;
                if (_fpc != null) _fpc.InputEnabled = true;
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        void Update()
        {
            if (_phase == Phase.Off) return;
            var kb = Keyboard.current;
            if (kb != null && kb.anyKey.wasPressedThisFrame) _keyShownAt = Time.unscaledTime;

            if (_phase == Phase.Cutscene || _phase == Phase.Title)
            {
                bool held = kb != null && kb.spaceKey.isPressed;
                _skipHeld = held ? _skipHeld + Time.unscaledDeltaTime : 0f;
                // A video started while the window was in the background stays paused: nudge it when it can run.
                if (_videoStarted && !_videoEnded && _video != null && !_video.isPlaying && Time.unscaledTime >= _nextNudge)
                {
                    _nextNudge = Time.unscaledTime + 0.5f;
                    _video.Play();
                }
                bool ended = _videoEnded;
                bool failed = _video == null || (!_videoStarted && Time.unscaledTime - _phaseAt > 10f);
                // The title animation is silent: a drum hit as 2042 appears (3.6 s in).
                if (_phase == Phase.Title && !_drum && _videoStarted && _video != null && _video.time >= 3.5)
                {
                    _drum = true;
                    var clip = Audio.SoundBank.Pick("Music.Drum");
                    if (clip != null) _ui.PlayOneShot(clip, 0.9f * Settings.GameSettings.Music);
                }
                if (_skipHeld >= SkipHold || ended || failed) Go(_phase == Phase.Cutscene ? Phase.Title : Phase.Menu);
                return;
            }
            if (_phase == Phase.Menu) MenuKeys(kb);
            if (_phase == Phase.Confirm && kb != null)
            {
                if (kb.escapeKey.wasPressedThisFrame || kb.nKey.wasPressedThisFrame) { Play(true); Go(Phase.Menu); }
                else if (kb.enterKey.wasPressedThisFrame || kb.yKey.wasPressedThisFrame) { Play(true); NewGame(); }
            }
            if (_phase == Phase.Starting && Time.unscaledTime - _phaseAt >= StartFade) FinishStart();

            if (_phase == Phase.Menu && _slides.Count > 1 && Time.unscaledTime - _slideAt > SlideSeconds)
            {
                _slide = (_slide + 1) % _slides.Count;
                _slideAt = Time.unscaledTime;
            }
        }

        void MenuKeys(Keyboard kb)
        {
            if (kb == null) return;
            int dir = (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame ? 1 : 0) -
                      (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame ? 1 : 0);
            if (dir != 0)
            {
                for (int n = 0; n < Items.Length; n++)
                {
                    _sel = (_sel + dir + Items.Length) % Items.Length;
                    if (Enabled(_sel)) break;
                }
                Play(false);
            }
            if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame) Choose(_sel);
        }

        bool Enabled(int i) => i != 0 || _summary.HasValue;

        void Choose(int i)
        {
            if (!Enabled(i)) return;
            Play(true);
            switch (i)
            {
                case 0: _continuing = true; Go(Phase.Starting); break;
                case 1:
                    if (_summary.HasValue || _dirty) Go(Phase.Confirm);
                    else { _continuing = false; Go(Phase.Starting); }
                    break;
                case 2: Go(Phase.Options); break;
                case 3:
                    if (_dirty && _save != null) _save.Save();
#if UNITY_EDITOR
                    UnityEditor.EditorApplication.isPlaying = false;
#else
                    Application.Quit();
#endif
                    break;
            }
        }

        void NewGame()
        {
            SaveGame.Delete();
            _summary = null;
            if (!_dirty) { _continuing = false; Go(Phase.Starting); return; }
            // The world has been played in: start again from a fresh copy of the scene.
            ResetStatics(typeof(StartMenu).Assembly);
            _autoNewGame = true;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            var scene = SceneManager.GetActiveScene();
            if (scene.buildIndex >= 0) SceneManager.LoadScene(scene.buildIndex); else SceneManager.LoadScene(scene.name);
        }

        /// <summary>
        /// Runs every [RuntimeInitializeOnLoadMethod(SubsystemRegistration)] reset in our code, the same ones Unity
        /// runs when Play mode starts, so a reloaded scene doesn't keep the old run's story flags and listeners.
        /// </summary>
        static void ResetStatics(Assembly asm)
        {
            var keepAuto = _autoNewGame;
            foreach (var t in asm.GetTypes())
                foreach (var m in t.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
                {
                    var a = m.GetCustomAttribute<RuntimeInitializeOnLoadMethodAttribute>();
                    if (a == null || a.loadType != RuntimeInitializeLoadType.SubsystemRegistration || m.GetParameters().Length != 0) continue;
                    if (t == typeof(StartMenu)) continue;
                    try { m.Invoke(null, null); } catch (Exception e) { Debug.LogWarning($"StartMenu reset {t.Name}.{m.Name}: {e.InnerException?.Message ?? e.Message}"); }
                }
            foreach (var flag in StoryState.All.ToArray()) StoryState.Clear(flag);
            _autoNewGame = keepAuto;
        }

        void FinishStart()
        {
            Go(Phase.Off);
            Freeze(false);
            if (_continuing && _save != null && !_dirty && !_save.Load())
                ScreenUI.Hint("The save couldn't be loaded; starting from here.", 5f);
            _continuing = false;
            _dirty = true;
            ScreenUI.Flash(Color.black, 0.9f, 0.9f);
        }

        // ---------------------------------------------------------------- video

        void PlayVideo(string name)
        {
            StopVideo();
            var clip = Resources.Load<VideoClip>("Menu/Video/" + name);
            if (clip == null) { Debug.LogWarning("StartMenu: no video Resources/Menu/Video/" + name); return; }
            var go = new GameObject("__MenuVideo");
            go.transform.SetParent(transform, false);
            _video = go.AddComponent<VideoPlayer>();
            _videoAudio = go.AddComponent<AudioSource>();
            _videoAudio.playOnAwake = false; _videoAudio.spatialBlend = 0f; _videoAudio.ignoreListenerPause = true;
            _videoAudio.volume = Settings.GameSettings.Music;
            Settings.SoundMixer.Scripted(_videoAudio);
            _videoRT = new RenderTexture((int)clip.width, (int)clip.height, 0);
            _video.playOnAwake = false;
            _video.clip = clip;
            _video.renderMode = VideoRenderMode.RenderTexture;
            _video.targetTexture = _videoRT;
            _video.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;   // the world is frozen at time scale 0
            _video.audioOutputMode = VideoAudioOutputMode.AudioSource;
            _video.EnableAudioTrack(0, true);
            _video.SetTargetAudioSource(0, _videoAudio);
            _video.isLooping = false;
            _videoStarted = _videoEnded = false;
            _video.prepareCompleted += v => { v.Play(); _videoStarted = true; };
            _video.loopPointReached += v => _videoEnded = true;
            _video.Prepare();
        }

        void StopVideo()
        {
            if (_video != null) { _video.Stop(); Destroy(_video.gameObject); }
            _video = null;
            if (_videoRT != null) { _videoRT.Release(); Destroy(_videoRT); _videoRT = null; }
        }

        // ---------------------------------------------------------------- art and sound

        void LoadArt()
        {
            if (_slides.Count > 0) return;
            _logo = Resources.Load<Texture2D>("Menu/Logo/logo_2042");
            // Only the clean location shots: the posters carry text, which fights the menu (9 Dec).
            var bgs = Resources.LoadAll<Texture2D>("Menu/Backgrounds").ToList();
            // Start on the island (what the title animation ends on).
            var island = bgs.FirstOrDefault(t => t.name == "bg_island");
            if (island != null) { bgs.Remove(island); _slides.Add(island); }
            _slides.AddRange(bgs);
            _slide = 0;
        }

        void Play(bool click)
        {
            var clip = click ? Combat.CombatSounds.UiClick : Combat.CombatSounds.UiHover;
            if (clip != null) _ui.PlayOneShot(clip, (click ? 0.8f : 0.35f) * Settings.GameSettings.Effects);
        }

        // ---------------------------------------------------------------- drawing

        void OnGUI()
        {
            if (_phase == Phase.Off) return;
            GUI.depth = -1000;
            float W = Screen.width, H = Screen.height, S = HudStyle.S;
            var e = Event.current;
            if (e.type == EventType.Layout) _hoverNow = -1;

            if (_phase == Phase.Cutscene || _phase == Phase.Title)
            {
                HudStyle.Fill(new Rect(0, 0, W, H), Color.black);
                if (_videoRT != null && _videoStarted) DrawFit(_videoRT, 1f);
                float since = Time.unscaledTime - _keyShownAt;
                if (since < 3f || _skipHeld > 0f)
                {
                    float a = _skipHeld > 0f ? 1f : Mathf.Clamp01((3f - since) / 0.5f);
                    var st = HudStyle.Style(HudStyle.Label, 22f, TextAnchor.MiddleRight, false);
                    HudStyle.KeyCap(new Vector2(W - 60f * S, H - 60f * S), "SPACE", 44f * S, _skipHeld / SkipHold, a);
                    HudStyle.Text(new Rect(0, H - 80f * S, W - 100f * S, 40f * S), "HOLD TO SKIP", st, HudStyle.Cream, a);
                }
                return;
            }

            DrawSlides(W, H);
            float panelW = Mathf.Max(420f * S, W * 0.32f);
            // Left panel, darker toward its right edge like a sheet of smoked glass.
            HudStyle.Fill(new Rect(0, 0, panelW, H), new Color(0.02f, 0.025f, 0.03f, 0.62f));
            HudStyle.Fill(new Rect(panelW - 1f, 0, 1f, H), new Color(1f, 1f, 1f, 0.12f));
            // Bottom bar.
            float barH = 64f * S;
            HudStyle.Fill(new Rect(0, H - barH, W, barH), new Color(0f, 0f, 0f, 0.55f));

            DrawLogo(new Vector2(panelW * 0.5f, H * 0.2f), S);

            if (_phase == Phase.Options)
            {
                var r = new Rect(panelW + 40f * S, 60f * S, Mathf.Min(W - panelW - 80f * S, 1100f * S), H - barH - 100f * S);
                if (!_options.Draw(r)) Go(Phase.Menu);
            }
            DrawItems(panelW, H, S);
            if (_phase == Phase.Confirm) DrawConfirm(W, H, S);
            DrawHints(W, H, barH, S);

            if (e.type == EventType.Repaint)
            {
                if (_hoverNow != _hover && _hoverNow >= 0 && _phase == Phase.Menu) Play(false);
                _hover = _hoverNow;
            }
            if (_phase == Phase.Starting)
                HudStyle.Fill(new Rect(0, 0, W, H), new Color(0, 0, 0, Mathf.Clamp01((Time.unscaledTime - _phaseAt) / StartFade)));
            else if (Time.unscaledTime - _phaseAt < 0.8f && _phase == Phase.Menu && _hover < 0)
                HudStyle.Fill(new Rect(0, 0, W, H), new Color(0, 0, 0, 1f - Mathf.Clamp01((Time.unscaledTime - _phaseAt) / 0.8f)));
        }

        void DrawSlides(float W, float H)
        {
            HudStyle.Fill(new Rect(0, 0, W, H), Color.black);
            if (_slides.Count == 0) return;
            float t = Time.unscaledTime - _slideAt;
            var cur = _slides[_slide];
            var prev = _slides[(_slide - 1 + _slides.Count) % _slides.Count];
            if (t < SlideFade && _slides.Count > 1) DrawKenBurns(prev, t + SlideSeconds, 1f);
            DrawKenBurns(cur, t, _slides.Count > 1 ? Mathf.Clamp01(t / SlideFade) : 1f);
        }

        // A slow push-in across each slide's time on screen.
        void DrawKenBurns(Texture2D tex, float t, float alpha)
        {
            float k = Mathf.Clamp01(t / (SlideSeconds + SlideFade));
            float zoom = 1.02f + 0.06f * k;
            DrawFit(tex, alpha, zoom, new Vector2(0.004f * Screen.width * (k - 0.5f), 0f));
        }

        static void DrawFit(Texture tex, float alpha, float zoom = 1f, Vector2 shift = default)
        {
            float W = Screen.width, H = Screen.height;
            float s = Mathf.Max(W / tex.width, H / tex.height) * zoom;   // cover the screen
            float w = tex.width * s, h = tex.height * s;
            var old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.DrawTexture(new Rect((W - w) * 0.5f + shift.x, (H - h) * 0.5f + shift.y, w, h), tex);
            GUI.color = old;
        }

        void DrawLogo(Vector2 c, float S)
        {
            // Gold blast rays turning slowly clockwise behind the logotype (as in the title animation).
            // Bigger than first drawn (play-test: hard to read), and never wider than the panel.
            const float LogoScale = 1.3f;
            float r0 = 70f * LogoScale * S, r1 = 150f * LogoScale * S;
            var rnd = new System.Random(7);
            var old = GUI.matrix;
            float rot = Time.unscaledTime * 9f;
            for (int i = 0; i < 48; i++)
            {
                float len = Mathf.Lerp(0.35f, 1f, (float)rnd.NextDouble());
                float a = (float)rnd.NextDouble();
                GUI.matrix = old;
                GUIUtility.RotateAroundPivot(rot + i * 360f / 48f, c);
                float l = (r1 - r0) * len;
                HudStyle.Fill(new Rect(c.x + r0 * 1.1f, c.y - 1f * S, l, (i % 3 == 0 ? 2.5f : 1.6f) * S),
                    new Color(HudStyle.Gold.r, HudStyle.Gold.g, HudStyle.Gold.b, 0.25f + 0.35f * a));
            }
            GUI.matrix = old;
            HudStyle.Draw(new Rect(c.x - r0, c.y - r0, r0 * 2f, r0 * 2f), HudStyle.Ring(0.03f), new Color(HudStyle.Gold.r, HudStyle.Gold.g, HudStyle.Gold.b, 0.6f));
            if (_logo != null)
            {
                float h = 120f * LogoScale * S, w = _logo.width * h / _logo.height;
                float maxW = Mathf.Max(420f * S, Screen.width * 0.32f) * 0.92f;
                if (w > maxW) { h *= maxW / w; w = maxW; }
                HudStyle.Draw(new Rect(c.x - w * 0.5f + 3f * S, c.y - h * 0.5f + 4f * S, w, h), _logo, new Color(0, 0, 0, 0.6f));
                HudStyle.Draw(new Rect(c.x - w * 0.5f, c.y - h * 0.5f, w, h), _logo, HudStyle.Cream);
            }
            else
            {
                var st = HudStyle.Style(HudStyle.Title, 110f * LogoScale, TextAnchor.MiddleCenter, false);
                HudStyle.Text(new Rect(c.x - 200f * S, c.y - 60f * S, 400f * S, 120f * S), "2042", st, HudStyle.Cream);
            }
        }

        void DrawItems(float panelW, float H, float S)
        {
            var st = HudStyle.Style(HudStyle.Label, 34f, TextAnchor.MiddleCenter, false);
            var small = HudStyle.Style(HudStyle.Body, 17f, TextAnchor.MiddleCenter, false);
            float y = H * 0.44f, row = 62f * S;
            bool interactive = _phase == Phase.Menu;
            for (int i = 0; i < Items.Length; i++)
            {
                var r = new Rect(panelW * 0.1f, y, panelW * 0.8f, row - 10f * S);
                bool on = Enabled(i);
                if (interactive && on && r.Contains(Event.current.mousePosition))
                {
                    if (Event.current.type == EventType.Layout) _hoverNow = i;
                    if (_sel != i && Event.current.type == EventType.MouseMove) _sel = i;
                    if (Event.current.type == EventType.MouseDown && Event.current.button == 0) { _sel = i; Event.current.Use(); Choose(i); }
                }
                bool sel = interactive ? _sel == i : (_phase == Phase.Options && i == 2) || (_phase == Phase.Confirm && i == 1);
                Color c = !on ? new Color(1f, 1f, 1f, 0.22f) : sel ? HudStyle.Gold : HudStyle.Dim;
                if (sel)
                {
                    float lw = r.width * 0.85f;
                    var g = new Color(HudStyle.Gold.r, HudStyle.Gold.g, HudStyle.Gold.b, 0.9f);
                    HudStyle.Fill(new Rect(r.center.x - lw * 0.5f, r.y + 2f * S, lw, 1.5f * S), new Color(HudStyle.Cream.r, HudStyle.Cream.g, HudStyle.Cream.b, 0.5f));
                    HudStyle.Fill(new Rect(r.center.x - lw * 0.5f, r.yMax - 4f * S, lw, 1.5f * S), new Color(HudStyle.Cream.r, HudStyle.Cream.g, HudStyle.Cream.b, 0.5f));
                    HudStyle.Fill(new Rect(r.center.x - lw * 0.3f, r.yMax - 1f * S, lw * 0.6f, 2f * S), g);
                }
                HudStyle.Text(r, Items[i], st, c);
                y += row;
                if (i == 0 && sel && _summary.HasValue)
                {
                    var s = _summary.Value;
                    string line = $"Act {s.act}" + (string.IsNullOrEmpty(s.objective) ? "" : "  ·  " + s.objective) + "  ·  " + s.savedAt;
                    HudStyle.Text(new Rect(r.x - panelW * 0.05f, y - 12f * S, r.width + panelW * 0.1f, 24f * S), line, small, HudStyle.Cream, 0.8f);
                    y += 18f * S;
                }
            }
        }

        void DrawConfirm(float W, float H, float S)
        {
            HudStyle.Fill(new Rect(0, 0, W, H), new Color(0, 0, 0, 0.55f));
            var r = new Rect(W * 0.5f - 300f * S, H * 0.5f - 110f * S, 600f * S, 220f * S);
            HudStyle.Fill(r, new Color(0.03f, 0.035f, 0.04f, 0.95f));
            HudStyle.Fill(new Rect(r.x, r.y, r.width, 2f * S), HudStyle.Gold);
            var head = HudStyle.Style(HudStyle.Title, 34f, TextAnchor.MiddleCenter, false);
            var body = HudStyle.Style(HudStyle.Body, 19f, TextAnchor.MiddleCenter, true);
            HudStyle.Text(new Rect(r.x, r.y + 20f * S, r.width, 44f * S), "START A NEW GAME?", head, HudStyle.Cream);
            HudStyle.Text(new Rect(r.x + 30f * S, r.y + 68f * S, r.width - 60f * S, 50f * S),
                _summary.HasValue ? "Your saved progress will be lost." : "You'll start again from the beginning.", body, HudStyle.Dim);
            var yes = new Rect(r.x + 60f * S, r.yMax - 66f * S, 210f * S, 44f * S);
            var no = new Rect(r.xMax - 270f * S, r.yMax - 66f * S, 210f * S, 44f * S);
            if (ConfirmButton(yes, "YES", "ENTER", 10, S)) NewGame();
            if (ConfirmButton(no, "NO", "ESC", 11, S)) Go(Phase.Menu);
        }

        bool ConfirmButton(Rect r, string label, string key, int id, float S)
        {
            bool h = r.Contains(Event.current.mousePosition);
            if (h && Event.current.type == EventType.Layout) _hoverNow = id;
            HudStyle.Fill(r, new Color(1f, 1f, 1f, h ? 0.16f : 0.07f));
            HudStyle.KeyCap(new Vector2(r.x + 34f * S, r.center.y), key, 30f * S);
            HudStyle.Text(new Rect(r.x + 64f * S, r.y, r.width - 70f * S, r.height), label,
                HudStyle.Style(HudStyle.Label, 24f, TextAnchor.MiddleLeft, false), h ? HudStyle.Gold : HudStyle.Cream);
            if (h && Event.current.type == EventType.MouseDown && Event.current.button == 0) { Event.current.Use(); Play(true); return true; }
            return false;
        }

        void DrawHints(float W, float H, float barH, float S)
        {
            var st = HudStyle.Style(HudStyle.Label, 20f, TextAnchor.MiddleLeft, false);
            float x = W - 40f * S, cy = H - barH * 0.5f;
            void Hint(string key, string label)
            {
                float w = st.CalcSize(new GUIContent(label)).x;
                x -= w;
                HudStyle.Text(new Rect(x, cy - 14f * S, w + 4f, 28f * S), label, st, HudStyle.Cream);
                float kw = HudStyle.KeyWidth(key, 30f * S);
                x -= kw * 0.5f + 10f * S;
                HudStyle.KeyCap(new Vector2(x, cy), key, 30f * S);
                x -= kw * 0.5f + 34f * S;
            }
            if (_phase == Phase.Options || _phase == Phase.Confirm) Hint("ESC", "BACK");
            if (_phase == Phase.Menu) { Hint("ENTER", "SELECT"); Hint("W S", "MOVE"); }
            var small = HudStyle.Style(HudStyle.Body, 15f, TextAnchor.MiddleLeft, false);
            HudStyle.Text(new Rect(30f * S, cy - 12f * S, 400f * S, 24f * S), "v" + Application.version, small, HudStyle.Dim, 0.7f);
        }
    }
}
