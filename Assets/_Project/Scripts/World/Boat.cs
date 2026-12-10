using Subject22.Interaction;
using Subject22.Player;
using Subject22.Story;
using Subject22.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using Subject22.Settings;

namespace Subject22.World
{
    /// <summary>
    /// The Act IV rowing boat (TODO P3). It is moored at the dock on the Great Lake. Hold E on it to board,
    /// then W/S to row forwards and back, A/D to steer and E to get out on any bank or dock beside it.
    /// The lantern on the stern lights when you board.
    ///
    /// On the way to the mountain it breaks a short way out from the boat landing (where the step 3 marker
    /// Trigger_BoatBreak_9sFromEastShore sits, about 31 m out). It sinks, and the player swims the rest of the way.
    /// It can't be used before Act IV (<see cref="ActGate.ActReached"/>; the O dev key lifts that, like the gates).
    ///
    /// The root sits on the water surface and turns and moves as the boat. The visual "Hull" child bobs.
    /// Subject 22 > Build Steps > 8 builds it around the dock's boat model.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public class Boat : MonoBehaviour, IInteractable
    {
        [Header("Built by step 8")]
        [SerializeField] Transform hull;
        [SerializeField] Light lantern;
        [Tooltip("Where the rower's feet go, in the root's local space (sitting, so below the gunwale).")]
        [SerializeField] Vector3 seatLocal = new Vector3(0f, -0.45f, -0.6f);
        [SerializeField] float halfLength = 2.2f;
        [SerializeField] float halfWidth = 0.8f;
        [SerializeField] float waterY = 8f;
        [Tooltip("The mountain boat landing: the boat breaks once it is this close to it.")]
        [SerializeField] Vector3 landing;
        [SerializeField] float breakDistance = 31f;
        [SerializeField] bool breaks = true;

        [Header("Rowing")]
        [SerializeField] float maxSpeed = 3.5f;
        [SerializeField] float maxReverse = 1.5f;
        [SerializeField] float acceleration = 1.6f;
        [SerializeField] float drag = 0.6f;
        [SerializeField] float turnRate = 45f;
        [SerializeField] float holdSeconds = 0.4f;
        [SerializeField] int actNeeded = 4;

        FirstPersonController _fpc;
        PlayerTraversal _traversal;
        PlayerInteractor _interactor;
        CharacterController _cc;
        Transform _player;
        bool _aboard;
        bool _broken;
        float _speed;
        float _sinkT = -1f;
        bool _striking;
        CrocodileAmbush _croc;
        Vector3 _hullPos;
        Quaternion _hullRot;
        float _nextBlockedHint;
        readonly RaycastHit[] _hits = new RaycastHit[16];
        readonly Collider[] _overlap = new Collider[16];

        public bool Aboard => _aboard;
        public bool Broken => _broken;
        public Vector3 Landing => landing;
        public float BreakDistance => breakDistance;
        public float HalfLength => halfLength;
        public float HalfWidth => halfWidth;
        public float WaterY => waterY;
        public Vector3 SeatWorld => transform.TransformPoint(seatLocal);

        /// <summary>Used by the world build (step 8).</summary>
        public void Configure(Transform hull, Light lantern, Vector3 seatLocal, float halfLength, float halfWidth,
                              float waterY, Vector3 landing, float breakDistance, bool breaks)
        {
            this.hull = hull;
            this.lantern = lantern;
            this.seatLocal = seatLocal;
            this.halfLength = halfLength;
            this.halfWidth = halfWidth;
            this.waterY = waterY;
            this.landing = landing;
            this.breakDistance = breakDistance;
            this.breaks = breaks;
        }

        Transform _paddles;

        void Awake()
        {
            if (hull != null) { _hullPos = hull.localPosition; _hullRot = hull.localRotation; }
            if (lantern != null) lantern.enabled = false;
            // Play-test: the boat has no oars until the player makes a paddle (they show while rowing).
            _paddles = transform.Find("Paddles");
            if (_paddles != null) _paddles.gameObject.SetActive(false);
        }

        static Items.ItemDefinition _paddleItem;
        static Items.ItemDefinition PaddleItem
        {
            get
            {
                if (_paddleItem == null)
                    foreach (var d in Resources.FindObjectsOfTypeAll<Items.ItemDefinition>())
                        if (d != null && (d.Id == "paddle" || d.name == "Paddle")) { _paddleItem = d; break; }
                return _paddleItem;
            }
        }

        /// <summary>A paddle is carried (or the item doesn't exist in this build, or the gates are off for testing).</summary>
        static bool HasPaddle(PlayerInteractor interactor)
            => PaddleItem == null || !ActGate.Enforced || (interactor != null && interactor.Inventory != null && interactor.Inventory.Has(PaddleItem));

        // ------------------------------------------------------------------ interaction

        public float HoldDuration => holdSeconds;

        public string GetPrompt(PlayerInteractor interactor)
        {
            if (_broken) return "Wrecked";
            if (!ActOpen) return "I've no reason to take the boat out yet.";
            if (!HasPaddle(interactor)) return "No oars in it. I could make a paddle at the camp's toolbox.";
            return "Board the boat";
        }

        public bool CanInteract(PlayerInteractor interactor) => !_broken && !_aboard && ActOpen && interactor != null && HasPaddle(interactor);

        public void Interact(PlayerInteractor interactor)
        {
            if (!CanInteract(interactor)) return;
            Board(interactor);
        }

        bool ActOpen => LocationRestrictions.CanBoardBoat &&
            (!LocationRestrictions.Enforced || ActGate.ActReached(actNeeded));

        void Board(PlayerInteractor interactor)
        {
            _player = interactor.transform;
            _fpc = _player.GetComponent<FirstPersonController>();
            _traversal = _player.GetComponent<PlayerTraversal>();
            _cc = _player.GetComponent<CharacterController>();
            _interactor = interactor;
            if (_fpc == null || _cc == null) { _player = null; return; }

            if (_traversal != null) { _traversal.Cancel(); _traversal.enabled = false; }
            _fpc.StandUpNow();
            _fpc.ClearVelocity();
            _fpc.MovementSuspended = true;
            _cc.enabled = false;
            _interactor.enabled = false;
            _player.SetPositionAndRotation(SeatWorld, Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
            _aboard = true;
            _speed = 0f;
            if (lantern != null) lantern.enabled = true;
            if (_paddles != null) _paddles.gameObject.SetActive(true);
            StoryState.Set("act4_boat_boarded");
        }

        /// <summary>Hand the player back to walking, wherever they are now.</summary>
        void Release()
        {
            _aboard = false;
            _speed = 0f;
            if (_player == null) return;
            if (_cc != null) _cc.enabled = true;
            if (_fpc != null) { _fpc.ClearVelocity(); _fpc.MovementSuspended = false; }
            if (_traversal != null) _traversal.enabled = true;
            if (_interactor != null) _interactor.enabled = true;
            _player = null;
        }

        // ------------------------------------------------------------------ rowing

        void Update()
        {
            if (_sinkT >= 0f) { Sink(); return; }
            Bob();
            if (!_aboard) return;

            // Moved away some other way (a dev teleport, a checkpoint load): just let go.
            if (_player == null || (_player.position - SeatWorld).sqrMagnitude > 16f) { Release(); return; }
            if (_striking)
            {
                // The crocodile is coming in: hold still until it hits, and turn the player's head to it (play-test:
                // in one run the only sign of the attack was a splash).
                if (_croc != null && _fpc != null) _fpc.LookToward(_croc.transform.position + Vector3.up * 0.3f, 5f);
                return;
            }

            var kb = Keyboard.current;
            bool input = kb != null && _fpc.InputEnabled && Cursor.lockState == CursorLockMode.Locked;
            float row = input ? GameSettings.Move().y : 0f;
            float steer = input ? GameSettings.Move().x : 0f;
            if (input && GameSettings.Pressed(GameAction.Interact)) { TryGetOut(); return; }

            float dt = Time.deltaTime;
            float target = row > 0f ? row * maxSpeed : row * maxReverse;
            if (Mathf.Abs(row) > 0.01f) _speed = Mathf.MoveTowards(_speed, target, acceleration * dt);
            else _speed = Mathf.MoveTowards(_speed, 0f, drag * dt);

            // A boat turns better with way on it, but can still be turned on the spot with the oars.
            float turn = steer * turnRate * (0.45f + 0.55f * Mathf.Clamp01(Mathf.Abs(_speed) / maxSpeed)) * dt;
            if (_speed < -0.05f) turn = -turn;
            if (Mathf.Abs(turn) > 0f)
            {
                transform.Rotate(0f, turn, 0f, Space.World);
                _player.Rotate(0f, turn, 0f, Space.World);   // the view turns with the boat
            }

            if (Mathf.Abs(_speed) > 0.001f)
            {
                float dir = Mathf.Sign(_speed);
                if (Blocked(dir, Mathf.Abs(_speed) * dt, out string why))
                {
                    _speed = 0f;
                    if (Time.time > _nextBlockedHint) { _nextBlockedHint = Time.time + 2.5f; ScreenUI.Hint(why, 2f); }
                    Debug.Log($"[Boat] can't row on: {why}", this);
                }
                else transform.position += transform.forward * (_speed * dt);
            }

            if (breaks && !_broken && Flat(transform.position - landing).magnitude < breakDistance)
            {
                // The crocodile (A5) lunges first and the hull breaks when it hits; without one it just breaks.
                var croc = FindAnyObjectByType<CrocodileAmbush>();
                if (croc != null && croc.isActiveAndEnabled && croc.Strike(this, Break)) { _striking = true; _speed = 0f; _croc = croc; }
                else Break();
            }
        }

        void LateUpdate()
        {
            if (_aboard && _player != null) _player.position = SeatWorld + (hull != null ? hull.localPosition - _hullPos : Vector3.zero);
        }

        /// <summary>True if the next step would run into something, ground the boat, or leave the water.</summary>
        bool Blocked(float dir, float step, out string why)
        {
            Vector3 fwd = transform.forward * dir;
            Vector3 origin = new Vector3(transform.position.x, waterY + 0.35f, transform.position.z);
            float radius = halfWidth * 0.8f;
            int n = Physics.SphereCastNonAlloc(origin, radius, fwd, _hits, halfLength - radius + step + 0.3f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = _hits[i].collider;
                if (_hits[i].distance <= 0f || Ours(c) || IsPlayer(c)) continue;
                why = $"Bumped into {c.name}.";
                return true;
            }

            // The bow must stay over water deep enough to float in.
            Vector3 bow = origin + fwd * (halfLength + step + 0.4f);
            if (!WaterVolume.TryGetSurfaceIgnoringDepth(new Vector3(bow.x, waterY - 0.2f, bow.z), out _)) { why = "No water ahead."; return true; }
            n = Physics.RaycastNonAlloc(new Vector3(bow.x, waterY + 0.5f, bow.z), Vector3.down, _hits, 1.1f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (!Ours(_hits[i].collider) && !IsPlayer(_hits[i].collider)) { why = $"Too shallow here ({_hits[i].collider.name})."; return true; }
            why = null;
            return false;
        }

        /// <summary>Step out onto the nearest standable ground beside the boat, preferring where the player is looking.</summary>
        void TryGetOut()
        {
            Vector3 look = Flat(_player.forward).normalized;
            bool found = false;
            Vector3 best = default;
            float bestScore = float.MaxValue;
            for (float r = 0.8f; r <= 4.01f; r += 0.8f)
            {
                for (int i = 0; i < 16; i++)
                {
                    float a = i * Mathf.PI / 8f;
                    var local = new Vector3(Mathf.Sin(a) * (halfWidth + r), 0f, Mathf.Cos(a) * (halfLength + r));
                    Vector3 p = transform.TransformPoint(local);
                    if (!StandableAt(p, out Vector3 feet)) continue;
                    float score = r + (1f - Vector3.Dot(look, Flat(feet - transform.position).normalized)) * 1.5f;
                    if (score < bestScore) { bestScore = score; best = feet; found = true; }
                }
            }
            if (!found)
            {
                ScreenUI.Hint("Too far from the shore to get out. Row up to a bank or the dock.", 3f);
                return;
            }
            var fpc = _fpc;
            float yaw = _player.eulerAngles.y;
            Release();
            fpc.Teleport(best + Vector3.up * 0.05f, yaw);
        }

        bool StandableAt(Vector3 p, out Vector3 feet)
        {
            feet = default;
            int n = Physics.RaycastNonAlloc(new Vector3(p.x, waterY + 4f, p.z), Vector3.down, _hits, 6f, ~0, QueryTriggerInteraction.Ignore);
            float bestY = float.NegativeInfinity;
            RaycastHit hit = default;
            for (int i = 0; i < n; i++)
                if (!Ours(_hits[i].collider) && !IsPlayer(_hits[i].collider) && _hits[i].point.y > bestY) { bestY = _hits[i].point.y; hit = _hits[i]; }
            if (float.IsNegativeInfinity(bestY)) return false;
            if (hit.normal.y < 0.7f || hit.point.y < waterY - 0.1f || hit.point.y > waterY + 2.5f) return false;
            if (WaterVolume.TryGetSurface(hit.point + Vector3.up * 0.1f, out _)) return false;
            const float r = 0.35f;
            int m = Physics.OverlapCapsuleNonAlloc(hit.point + Vector3.up * (r + 0.1f), hit.point + Vector3.up * (1.8f - r), r, _overlap, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < m; i++)
                if (!Ours(_overlap[i]) && !IsPlayer(_overlap[i])) return false;
            feet = hit.point;
            return true;
        }

        // ------------------------------------------------------------------ the break (Act IV)

        void Break()
        {
            _broken = true;
            StoryState.Set("act4_boat_broken");
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;

            var fpc = _fpc;
            var player = _player;
            Vector3 side = transform.right * (halfWidth + 0.6f);
            Release();
            if (fpc != null && player != null)
            {
                // Into the water beside the hull, low enough that swimming starts at once.
                Vector3 p = transform.position + side;
                fpc.Teleport(new Vector3(p.x, waterY - 1.5f, p.z), player.eulerAngles.y);
                // A swimmer who tires is put back on the mountain shore, not in the lake.
                fpc.SetStableGround(landing);
            }
            if (player != null) LoseTheCargo(player);
            if (_paddles != null) _paddles.gameObject.SetActive(false);
            ScreenUI.Flash(new Color(0.75f, 0.85f, 0.9f), 0.05f, 0.6f);
            ScreenUI.Say(new[] { "Something hit the hull-!", "The paddle's gone... and the food. It's going down. I have to swim for it." });
            _sinkT = 0f;
        }

        /// <summary>
        /// Play-test: the wreck costs him the paddle and all the food but 2 cans, and leaves him at 18% health.
        /// </summary>
        static void LoseTheCargo(Transform player)
        {
            var bag = player.GetComponent<Items.Inventory>();
            if (bag != null)
            {
                var drop = new System.Collections.Generic.List<(Items.ItemDefinition, int)>();
                int cansKept = 0;
                foreach (var kv in bag.Items)
                {
                    var def = kv.Key;
                    if (def == null) continue;
                    if (def == PaddleItem) { drop.Add((def, kv.Value)); continue; }
                    if (def.Category != Items.ItemCategory.Food) continue;
                    bool can = def.Id == "food_can" || def.name == "CanOfFood";
                    int keep = can ? Mathf.Min(kv.Value, 2 - cansKept) : 0;
                    if (can) cansKept += keep;
                    if (kv.Value - keep > 0) drop.Add((def, kv.Value - keep));
                }
                foreach (var (def, n) in drop) bag.Remove(def, n);
            }
            var survivor = player.GetComponent<Player.Survivor>();
            if (survivor != null) survivor.SetLevel(survivor.Level, Mathf.Min(survivor.Health, survivor.Max * 0.18f));
        }

        void Sink()
        {
            _sinkT += Time.deltaTime;
            float s = Mathf.Clamp01(_sinkT / 5f);
            if (hull != null)
            {
                hull.localPosition = _hullPos + Vector3.down * (3f * s * s);
                hull.localRotation = _hullRot * Quaternion.Euler(-12f * s, 0f, 28f * s);
            }
            if (lantern != null) lantern.intensity = Mathf.Lerp(lantern.intensity, 0f, Time.deltaTime * 1.5f);
            if (s >= 1f)
            {
                _sinkT = -1f;
                if (hull != null) hull.gameObject.SetActive(false);
                if (lantern != null) lantern.enabled = false;
            }
        }

        void Bob()
        {
            if (hull == null) return;
            float t = Time.time;
            float pitch = Mathf.Sin(t * 0.9f) * 1.2f - _speed * 0.6f;
            hull.localPosition = _hullPos + Vector3.up * (Mathf.Sin(t * 1.3f) * 0.04f);
            hull.localRotation = _hullRot * Quaternion.Euler(pitch, 0f, Mathf.Sin(t * 1.1f) * 1.5f);
        }

        // ------------------------------------------------------------------ helpers

        bool Ours(Collider c) => c != null && (c.transform == transform || c.transform.IsChildOf(transform));

        bool IsPlayer(Collider c) => c != null && (c.CompareTag("Player") || (_player != null && c.transform.IsChildOf(_player)));

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        void OnGUI()
        {
            if (!_aboard) return;
            const string text = "Boat   W/S: row   A/D: steer   E: get out (next to a bank or the dock)";
            var style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 15 };
            var rect = new Rect(0f, Screen.height - 70f, Screen.width, 26f);
            GUI.color = new Color(0f, 0f, 0f, 0.7f);
            GUI.Label(new Rect(rect.x + 1, rect.y + 1, rect.width, rect.height), text, style);
            GUI.color = Color.white;
            GUI.Label(rect, text, style);
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.3f, 0.7f, 1f, 0.8f);
            Gizmos.DrawWireSphere(transform.TransformPoint(seatLocal), 0.25f);
            if (!breaks) return;
            Gizmos.color = new Color(1f, 0.4f, 0.2f, 0.8f);
            Gizmos.DrawWireSphere(new Vector3(landing.x, waterY, landing.z), breakDistance);
        }
    }
}
