using Subject22.Player;
using Subject22.UI;
using UnityEngine;

namespace Subject22.Combat
{
    /// <summary>
    /// How the player feels a hit (TODO F5):
    /// - the view is knocked away from the blow, then settles; smaller knocks for bleeding, falls and radiation;
    /// - a red mark at the screen's edge points to where the blow came from;
    /// - a thump on every hit; below 30% health a heartbeat and a red edge that pulse with it;
    /// - at 0 health the view drops to the ground (the death screen, <see cref="DeathScreen"/>, takes over).
    /// The view offsets are put on the camera in LateUpdate and taken off again at the start of the next frame,
    /// before the controller's Update, so the controller (and aiming) always work from the real camera.
    /// Sits on the Player (Subject 22 > Build Steps > 8).
    /// </summary>
    [DefaultExecutionOrder(-100)]
    [RequireComponent(typeof(Survivor))]
    public class PlayerHitReaction : MonoBehaviour
    {
        [SerializeField] float lowHealth = 0.3f;
        [SerializeField] float markerSeconds = 1.4f;

        public static PlayerHitReaction Instance { get; private set; }

        Survivor _survivor;
        Transform _cam;
        AudioSource _audio, _heart;

        // The camera as the controller left it, and as this last wrote it.
        Quaternion _baseRot, _writtenRot;
        Vector3 _basePos, _writtenPos;
        bool _applied;

        Vector3 _kick;                 // pitch, yaw, roll (degrees)
        float _fall;                   // 0..1, the view dropping at death
        bool _dead;
        float _markAngle, _markUntil, _struckAt = -10f, _hurtSoundAt;
        static Texture2D _vignette;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetForPlayMode() { Instance = null; _vignette = null; }

        void Awake()
        {
            Instance = this;
            _survivor = GetComponent<Survivor>();
            _audio = gameObject.AddComponent<AudioSource>();
            _audio.playOnAwake = false;
            _audio.spatialBlend = 0f;
            _heart = gameObject.AddComponent<AudioSource>();
            _heart.playOnAwake = false;
            _heart.spatialBlend = 0f;
            _heart.loop = true;
            _heart.volume = 0f;
        }

        void OnEnable()
        {
            if (_survivor == null) return;
            _survivor.Damaged += OnDamaged;
            _survivor.Died += OnDied;
            _survivor.Recovered += OnRecovered;
        }

        void OnDisable()
        {
            if (_survivor != null)
            {
                _survivor.Damaged -= OnDamaged;
                _survivor.Died -= OnDied;
                _survivor.Recovered -= OnRecovered;
            }
            Restore();
            if (_heart != null) _heart.Stop();
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        /// <summary>A creature's blow landed, from <paramref name="from"/>.</summary>
        public void Struck(Vector3 from, float damage)
        {
            var to = from - transform.position; to.y = 0f;
            float angle = to.sqrMagnitude < 0.01f ? 0f : Vector3.SignedAngle(transform.forward, to, Vector3.up);
            float size = Mathf.Clamp(damage / 20f, 0.5f, 1.8f);
            // Knocked back from the front, twisted from the sides.
            float side = Mathf.Sin(angle * Mathf.Deg2Rad);
            float front = Mathf.Cos(angle * Mathf.Deg2Rad);
            _kick += new Vector3(-7f * front * size, -5f * side * size, 9f * side * size + 2f * Random.Range(-1f, 1f));
            _markAngle = angle;
            _markUntil = Time.time + markerSeconds;
            _struckAt = Time.time;
            PlayHurt(Mathf.Clamp01(0.55f + damage / 60f));
        }

        void OnDamaged(float loss)
        {
            // Hits through Struck already reacted; this is bleeding, falls, radiation and the bear's aura.
            if (Time.time - _struckAt < 0.05f) return;
            if (loss >= 3f)
            {
                _kick += new Vector3(Random.Range(-2f, 2f), 0f, Random.Range(-2f, 2f)) * Mathf.Clamp(loss / 10f, 0.5f, 2f);
                if (Time.time >= _hurtSoundAt) PlayHurt(0.45f);
            }
        }

        void PlayHurt(float volume)
        {
            _hurtSoundAt = Time.time + 0.35f;
            _audio.pitch = Random.Range(0.92f, 1.08f);
            _audio.PlayOneShot(CombatSounds.Hurt, volume);
        }

        void OnDied()
        {
            _dead = true;
            _markUntil = 0f;
            _audio.pitch = 1f;
            _audio.PlayOneShot(CombatSounds.Collapse, 0.9f);
        }

        void OnRecovered()
        {
            _dead = false;
            _fall = 0f;
            _kick = Vector3.zero;
            Restore();
        }

        void Update()
        {
            Restore();
            // The heartbeat below 30% health.
            float k = _survivor.Max > 0f ? _survivor.Health / _survivor.Max : 1f;
            float want = !_dead && _survivor.Health > 0f && k < lowHealth ? Mathf.Lerp(0.9f, 0.35f, k / lowHealth) : 0f;
            if (want > 0f && !_heart.isPlaying)
            {
                _heart.clip = CombatSounds.Heartbeat;
                _heart.Play();
            }
            _heart.volume = Mathf.MoveTowards(_heart.volume, want, Time.deltaTime);
            _heart.pitch = Mathf.Lerp(1.25f, 0.95f, Mathf.Clamp01(k / lowHealth));
            if (_heart.isPlaying && _heart.volume <= 0f) _heart.Stop();
        }

        void LateUpdate()
        {
            if (_cam == null)
            {
                var cam = Camera.main;
                if (cam == null || !cam.transform.IsChildOf(transform)) return;
                _cam = cam.transform;
            }
            float dt = Time.deltaTime;
            _kick = Vector3.Lerp(_kick, Vector3.zero, 1f - Mathf.Exp(-9f * dt));
            _fall = Mathf.MoveTowards(_fall, _dead ? 1f : 0f, dt / 0.9f);
            float f = Mathf.SmoothStep(0f, 1f, _fall);

            bool active = _kick.sqrMagnitude > 0.0004f || f > 0f;
            if (!active) return;

            // Update put the camera back as the controller left it; offset it from there.
            _baseRot = _cam.localRotation;
            _basePos = _cam.localPosition;
            _applied = true;

            var offsetRot = Quaternion.Euler(_kick.x - 12f * f, _kick.y, _kick.z + 78f * f);
            var offsetPos = new Vector3(0.25f * f, -Mathf.Max(0f, _basePos.y - 0.25f) * f, 0f);
            _writtenRot = _baseRot * offsetRot;
            _writtenPos = _basePos + offsetPos;
            _cam.localRotation = _writtenRot;
            _cam.localPosition = _writtenPos;
        }

        /// <summary>Takes this script's offsets back off the camera (unless something else has moved it since).</summary>
        void Restore()
        {
            if (!_applied || _cam == null) { _applied = false; return; }
            if (Quaternion.Angle(_cam.localRotation, _writtenRot) <= 0.01f) _cam.localRotation = _baseRot;
            if ((_cam.localPosition - _writtenPos).sqrMagnitude <= 1e-8f) _cam.localPosition = _basePos;
            _applied = false;
        }

        // ------------------------------------------------------------------ HUD

        void OnGUI()
        {
            if (WorldMap.IsOpen) return;
            float w = Screen.width, h = Screen.height;

            // The red edge at low health, pulsing with the heartbeat.
            float k = _survivor.Max > 0f ? _survivor.Health / _survivor.Max : 1f;
            if (!_dead && _survivor.Health > 0f && k < lowHealth)
            {
                float beat = _heart.isPlaying && _heart.clip != null
                    ? Mathf.Exp(-_heart.time * 6f) + 0.7f * Mathf.Exp(-Mathf.Max(0f, _heart.time - 0.22f) * 6f) * (_heart.time > 0.22f ? 1f : 0f)
                    : 0f;
                float a = Mathf.Lerp(0.55f, 0.2f, k / lowHealth) * (0.75f + 0.25f * Mathf.Clamp01(beat));
                var old = GUI.color;
                GUI.color = new Color(0.6f, 0.02f, 0.02f, a);
                GUI.DrawTexture(new Rect(0f, 0f, w, h), Vignette());
                GUI.color = old;
            }

            // Where the last blow came from: a red mark round the centre, pointing at it.
            if (Time.time < _markUntil)
            {
                float a = Mathf.Clamp01((_markUntil - Time.time) / 0.5f) * 0.85f;
                var c = new Vector2(w * 0.5f, h * 0.5f);
                float r = h * 0.17f;
                var m = GUI.matrix;
                GUIUtility.RotateAroundPivot(_markAngle, c);
                var old = GUI.color;
                GUI.color = new Color(0.9f, 0.1f, 0.06f, a);
                // A short arc of three blocks above the centre (rotated to the blow's direction).
                for (int i = -2; i <= 2; i++)
                {
                    var mm = GUI.matrix;
                    GUIUtility.RotateAroundPivot(i * 7f, c);
                    float len = 34f - Mathf.Abs(i) * 6f;
                    GUI.DrawTexture(new Rect(c.x - len * 0.25f, c.y - r - 6f, len * 0.5f, 6f), Texture2D.whiteTexture);
                    GUI.matrix = mm;
                }
                GUI.color = old;
                GUI.matrix = m;
            }
        }

        /// <summary>Clear in the middle, solid at the corners.</summary>
        static Texture2D Vignette()
        {
            if (_vignette != null) return _vignette;
            const int n = 128;
            _vignette = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "HitVignette" };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy) / 1.414f;
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1f, d));
                    px[y * n + x] = new Color(1f, 1f, 1f, a);
                }
            _vignette.SetPixels(px);
            _vignette.Apply();
            return _vignette;
        }
    }
}
