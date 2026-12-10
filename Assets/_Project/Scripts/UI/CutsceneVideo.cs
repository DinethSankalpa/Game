using System;
using Subject22.Player;
using Subject22.Settings;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Video;

namespace Subject22.UI
{
    /// <summary>Plays a story video over the game and restores gameplay before handing control to the caller.
    /// The caption lines are said (subtitles) after the video ends, not over it.</summary>
    public sealed class CutsceneVideo : MonoBehaviour
    {
        const float SkipHold = 0.8f;
        static CutsceneVideo _active;
        static int _finishedFrame;

        FirstPersonController _player;
        VideoPlayer _video;
        RenderTexture _picture;
        Action _complete;
        (float time, string text)[] _captions;
        bool _wasEnabled, _wasPaused, _ownsGameplay, _finished;
        float _oldTimeScale, _deadline, _held;

        public static bool Active => _active != null;
        public static bool BlocksPause => Active || _finishedFrame == Time.frameCount;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetForPlayMode() { _active = null; _finishedFrame = -1; }

        public static bool TryPlay(FirstPersonController player, string name, Action complete,
            params (float time, string text)[] captions)
        {
            if (Active || player == null || StartMenu.Active || PauseMenu.IsOpen) return false;
            var clip = Resources.Load<VideoClip>("Cutscenes/" + name);
            if (clip == null)
            {
                Debug.LogWarning("Missing story video: " + name);
                return false;
            }
            _active = new GameObject("Cutscene: " + name).AddComponent<CutsceneVideo>();
            _active.Begin(player, clip, complete, captions);
            return true;
        }

        void Begin(FirstPersonController player, VideoClip clip, Action complete, (float time, string text)[] captions)
        {
            _player = player;
            _complete = complete;
            _captions = captions;
            _wasEnabled = player.InputEnabled;
            _wasPaused = AudioListener.pause;
            _oldTimeScale = Time.timeScale;
            _ownsGameplay = true;
            player.InputEnabled = false;
            AudioListener.pause = true;
            Time.timeScale = 0f;

            _picture = new RenderTexture((int)clip.width, (int)clip.height, 0);
            _video = gameObject.AddComponent<VideoPlayer>();
            _video.playOnAwake = false;
            _video.clip = clip;
            _video.renderMode = VideoRenderMode.RenderTexture;
            _video.targetTexture = _picture;
            _video.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
            _video.waitForFirstFrame = true;
            _video.audioOutputMode = VideoAudioOutputMode.AudioSource;
            if (clip.audioTrackCount > 0)
            {
                var audio = gameObject.AddComponent<AudioSource>();
                audio.playOnAwake = false;
                audio.ignoreListenerPause = true;
                audio.spatialBlend = 0f;
                audio.volume = GameSettings.Effects;
                SoundMixer.Scripted(audio);
                _video.controlledAudioTrackCount = 1;
                _video.EnableAudioTrack(0, true);
                _video.SetTargetAudioSource(0, audio);
            }
            _video.prepareCompleted += Play;
            _video.loopPointReached += _ => Finish();
            _video.errorReceived += (_, message) => Fail(message);
            _deadline = Time.unscaledTime + 10f;
            _video.Prepare();
        }

        void Play(VideoPlayer player)
        {
            if (_finished) return;
            _deadline = Time.unscaledTime + (float)player.length + 10f;
            player.Play();
        }

        void Update()
        {
            if (_finished) return;
            var keyboard = Keyboard.current;
            _held = keyboard != null && keyboard.spaceKey.isPressed ? _held + Time.unscaledDeltaTime : 0f;
            if (_held >= SkipHold || (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)) Finish();
            else if (Time.unscaledTime >= _deadline) Fail("Playback timed out.");
        }

        void Fail(string message)
        {
            Debug.LogWarning(name + ": " + message);
            Finish();
        }

        void Finish()
        {
            if (_finished) return;
            _finished = true;
            _finishedFrame = Time.frameCount;
            RestoreGameplay();
            Destroy(gameObject);
            // Play-test: the hero's lines come after the video, not over it.
            if (_captions != null)
                foreach (var cue in _captions)
                    if (!string.IsNullOrEmpty(cue.text)) ScreenUI.Say(cue.text);
            _complete?.Invoke();
        }

        void OnDestroy() => RestoreGameplay();

        void RestoreGameplay()
        {
            if (!_ownsGameplay) return;
            _ownsGameplay = false;
            if (_active == this) _active = null;
            if (_video != null)
            {
                _video.Stop();
                _video.targetTexture = null;
            }
            if (_picture != null)
            {
                _picture.Release();
                Destroy(_picture);
            }
            if (_player != null) _player.InputEnabled = _wasEnabled;
            AudioListener.pause = _wasPaused;
            Time.timeScale = _oldTimeScale;
        }

        void OnGUI()
        {
            if (_finished) return;
            GUI.depth = -1100;
            float width = Screen.width, height = Screen.height;
            var full = new Rect(0, 0, width, height);
            HudStyle.Fill(full, Color.black);
            if (_video.frame >= 0) GUI.DrawTexture(full, _picture, ScaleMode.ScaleToFit);

            var skip = HudStyle.Style(HudStyle.Body, 15f, TextAnchor.MiddleRight, false);
            var footer = new Rect(0, height * 0.93f, width - 20f * HudStyle.S, height * 0.06f);
            HudStyle.Text(footer, "Hold Space or press Esc to skip", skip, Color.white, 0.85f);
        }
    }
}
