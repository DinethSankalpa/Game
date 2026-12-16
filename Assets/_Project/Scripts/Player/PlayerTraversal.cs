using System.Collections.Generic;
using Subject22.World;
using UnityEngine;
using UnityEngine.InputSystem;
using Subject22.Settings;

namespace Subject22.Player
{
    /// <summary>
    /// Everything the player does besides walking: vault and mantle, ledge climbing, ladders and swimming.
    /// Sits next to <see cref="FirstPersonController"/> and takes over movement while busy
    /// (it sets <see cref="FirstPersonController.MovementSuspended"/>). Mouse look always stays with the controller.
    ///
    /// Controls:
    /// - Vault / mantle: hold W and press Space in front of a crate, wall, car or rubble 0.5 to 2.1 m high.
    ///   Thin, low things (up to 1.35 m) are vaulted over; anything else is climbed onto. Terrain is never mantled.
    /// - Ledges: jump at a ClimbLedge to grab it. While hanging: Space climbs to the next ledge up,
    ///   A/D + Space jumps sideways, S + Space drops to the ledge below, A/D shimmies, C lets go.
    ///   Space on the top ledge climbs over the rim. Only objects named ClimbLedge_* can be grabbed,
    ///   so the mountain can only be climbed where the designers put ledges.
    /// - Ladders: walk into one holding W (or fall into its shaft). W/S climb, Space jumps off.
    /// - Swimming: starts in water deeper than your chest. WASD swims where you look, Shift swims faster.
    ///   After 30 s in a row the player tires and is put back on the last solid ground (GDD swim limit).
    /// - Grappling-hook ropes (<see cref="GrappleRope"/>, started by holding E at one): S rappels down (Shift slides
    ///   faster), W climbs up (costs stamina), C or Space lets go. The bottom steps off onto the floor (or into the
    ///   water); the top climbs onto the ledge the rope hangs from.
    /// </summary>
    [DefaultExecutionOrder(-50)] // runs before the controller so a vault can swallow the jump
    [RequireComponent(typeof(FirstPersonController))]
    public class PlayerTraversal : MonoBehaviour
    {
        public enum State { Normal, Moving, Hanging, OnLadder, Swimming, OnRope }

        [Header("Vault and mantle")]
        [SerializeField] float minVaultHeight = 0.5f;
        [SerializeField] float maxVaultHeight = 1.35f;
        [SerializeField] float maxMantleHeight = 2.1f;
        [Tooltip("How far in front of the capsule an obstacle can be.")]
        [SerializeField] float vaultReach = 0.9f;
        [SerializeField] float vaultStaminaCost = 3f;

        [Header("Ledges")]
        [SerializeField] string ledgePrefix = "ClimbLedge";
        [Tooltip("Feet below the ledge top while hanging.")]
        [SerializeField] float hangDrop = 1.95f;
        [SerializeField] float ledgeReachUp = 2.7f;
        [SerializeField] float ledgeReachSide = 2.6f;
        [SerializeField] float ledgeJumpStaminaCost = 2f;
        [Tooltip("Space kept clear around the camera while hanging and climbing over, so it never ends up inside the rock.")]
        [SerializeField] float headClearance = 0.25f;
        [Tooltip("How far the hang point may move away from the wall when the rock leans out over a ledge.")]
        [SerializeField] float maxHangPushOut = 0.6f;
        [Tooltip("How far out from the wall the climb over the top may swing to get past an overhanging rim.")]
        [SerializeField] float maxClimbOverPushOut = 1.2f;

        [Header("Ladders")]
        [SerializeField] float ladderSpeed = 2.2f;

        [Header("Swimming")]
        [SerializeField] float swimSpeed = 2.4f;
        [SerializeField] float swimSprintSpeed = 3.6f;
        [SerializeField] float swimSprintDrainPerSecond = 8f;
        [Tooltip("Swimming starts when the feet are this far under the surface.")]
        [SerializeField] float swimStartDepth = 1.15f;
        [Tooltip("Feet under the surface while swimming (eyes just above the water).")]
        [SerializeField] float swimFloatDepth = 1.45f;
        [SerializeField] float maxSwimSeconds = 30f;
        [Tooltip("Space while swimming climbs onto a bank, dock or boat this high above the water at most.")]
        [SerializeField] float bankAboveWater = 2.8f;   // the island's shore banks stand ~2.5 m over the water
        [Tooltip("Up and down speed under water (C dives, Space rises).")]
        [SerializeField] float diveSpeed = 1.8f;
        [Tooltip("Seconds the player can stay under water before being put back on land.")]
        [SerializeField] float maxBreathSeconds = 25f;

        [Header("Grappling-hook rope")]
        // Renamed (play-test 9 Dec: the descent was too slow) so the new defaults replace the old scene values.
        [Tooltip("Metres per second down the rope holding S.")]
        [SerializeField] float ropeDownMps = 6f;
        [Tooltip("Metres per second down the rope holding S and Shift.")]
        [SerializeField] float ropeSlideMps = 14f;
        [SerializeField] float ropeUpSpeed = 1.6f;
        [SerializeField] float ropeUpDrainPerSecond = 4f;
        [Tooltip("Feet this far under the anchor when hooking on at the top (about the floor the anchor post stands on).")]
        [SerializeField] float ropeTopDrop = 1.15f;

        [Header("Input")]
        Key jumpKey => GameSettings.KeyOf(GameAction.Jump);   // Options > Controls
        Key letGoKey => GameSettings.KeyOf(GameAction.Crouch);
        Key sprintKey => GameSettings.KeyOf(GameAction.Sprint);
        [SerializeField] LayerMask mask = ~0;

        FirstPersonController _fpc;
        CharacterController _cc;
        PlayerStamina _stamina;
        Transform _eye;
        State _state;

        // Scripted move (vault, mantle, ledge jumps): a quadratic Bezier from a to c through b.
        Vector3 _a, _b, _c;
        float _t, _duration;
        State _after;
        Quaternion? _faceTo;
        // Optional second leg, started when the first one ends (climbing over the top: out and up, then in).
        bool _hasNextLeg;
        Vector3 _nextVia, _nextTo;
        float _nextSeconds;

        Collider _ledge;
        float _lateral;
        Collider _lastLedge;
        float _ledgeCooldownUntil;

        Ladder _ladder;
        float _ladderCooldownUntil;
        float _ladderSince;
        bool _ladderNeedsFreshUp;

        float _swimTime;
        float _breath;
        bool _underwater;
        float _climbOutUntil;
        bool _rescuing;

        GrappleRope _rope;
        float _strokeT;
        float _ropeDown;   // how far below the rope's top the feet are
        bool _ropeTired;

        readonly List<Collider> _ledges = new List<Collider>();
        readonly Collider[] _overlap = new Collider[16];

        public State Current => _state;
        /// <summary>What the traversal last did, for debugging and tests (e.g. "vault", "grab ledge").</summary>
        public string LastAction { get; private set; } = "";
        public bool IsBusy => _state != State.Normal;
        public float SwimSecondsLeft => Mathf.Max(0f, maxSwimSeconds - _swimTime);

        void Awake()
        {
            _fpc = GetComponent<FirstPersonController>();
            _cc = GetComponent<CharacterController>();
            _stamina = GetComponent<PlayerStamina>();
            var cam = GetComponentInChildren<Camera>();
            _eye = cam != null ? cam.transform : null;
        }

        void Start() => RefreshLedges();

        /// <summary>Re-reads the ClimbLedge objects in the scene, e.g. after loading another area.</summary>
        public void RefreshLedges()
        {
            _ledges.Clear();
            foreach (var c in FindObjectsByType<Collider>(FindObjectsInactive.Exclude))
                if (!c.isTrigger && c.name.StartsWith(ledgePrefix)) _ledges.Add(c);
        }

        /// <summary>Drop whatever the player is doing and hand control back to walking (e.g. before a teleport).</summary>
        public void Cancel()
        {
            _rescuing = false;
            _hasNextLeg = false;
            _rope = null;
            EndControl();
        }

        void Update()
        {
            var kb = Keyboard.current;
            bool input = kb != null && _fpc.InputEnabled && Cursor.lockState == CursorLockMode.Locked;
            Vector2 mv = input ? ReadMove(kb) : Vector2.zero;
            bool jump = input && kb[jumpKey].wasPressedThisFrame;

            switch (_state)
            {
                case State.Normal: UpdateNormal(mv, jump); break;
                case State.Moving: UpdateMove(); break;
                case State.Hanging: UpdateHang(mv, jump, input && kb[letGoKey].wasPressedThisFrame); break;
                case State.OnLadder: UpdateLadder(mv, jump); break;
                case State.Swimming: UpdateSwim(mv, input && kb[sprintKey].isPressed, jump, input && kb[letGoKey].isPressed, input && kb[jumpKey].isPressed); break;
                case State.OnRope: UpdateRope(mv, input && kb[sprintKey].isPressed, jump || (input && kb[letGoKey].wasPressedThisFrame)); break;
            }
            if (_state != State.Swimming) _fpc.Roll = 0f;
        }

        static Vector2 ReadMove(Keyboard k)
        {
            var v = new Vector2(
                (GameSettings.Held(GameAction.Right) ? 1f : 0f) - (GameSettings.Held(GameAction.Left) ? 1f : 0f),
                (GameSettings.Held(GameAction.Forward) ? 1f : 0f) - (GameSettings.Held(GameAction.Back) ? 1f : 0f));
            return v.sqrMagnitude > 1f ? v.normalized : v;
        }

        // ------------------------------------------------------------------ normal

        void UpdateNormal(Vector2 mv, bool jump)
        {
            Vector3 feet = transform.position;

            if (WaterVolume.TryGetSurface(feet + Vector3.up * 0.1f, out float surface) && feet.y < surface - swimStartDepth)
            {
                _fpc.StandUpNow();   // swimming always uses the full-size body
                BeginSwim();
                return;
            }

            // Lying down (B9): no ladders, ledges or vaults until the player gets up (Z).
            if (_fpc.IsProne) return;

            // W at the foot (or falling into the shaft), and S at the top: back down into the hatch (play-test: S at the
            // top did nothing, only W grabbed the ladder).
            // Play-test 10 Dec: at the foot, W only grabs it when facing the rungs (walking away to the bed with W grabbed
            // it again); at the top, S beside the open hatch steps onto it (it needed Space to drop in first).
            if ((mv.y > 0.1f || mv.y < -0.1f || !_fpc.IsGrounded) && Time.time > _ladderCooldownUntil
                && (TryFindLadder(out var ladder) || (mv.y < -0.1f && _fpc.IsGrounded && TryFindLadderBeside(out ladder))))
            {
                bool atTop = transform.position.y > ladder.TopY - 0.6f;
                bool facing = Vector3.Dot(Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized, ladder.Facing) > 0.3f;
                if ((mv.y > 0.1f && (facing || atTop)) || !_fpc.IsGrounded || (mv.y < -0.1f && atTop))
                {
                    _fpc.StandUpNow();
                    BeginLadder(ladder);
                    if (atTop && _fpc.IsGrounded) SnapOntoLadderTop(ladder);
                    return;
                }
            }

            if ((!_fpc.IsGrounded || jump) && TryGrabLedge(_fpc.IsGrounded)) return;

            // Standing in the shallows: climb out onto the bank with Space, or by walking into it.
            bool wet = WaterAround(feet, out float shallows);
            if (wet && mv.y > 0.5f && PushingAgainstShore(feet) && TryClimbOutOfWater(shallows)) return;
            if (jump && mv.y > 0.1f && _fpc.IsGrounded && !_fpc.IsCrouching)
            {
                if (wet && TryClimbOutOfWater(shallows)) return;
                TryVaultOrMantle(wet, shallows);
            }
        }

        // ------------------------------------------------------------------ vault and mantle

        static readonly float[] LandProbeHeights = { 0.45f, 0.9f, 1.4f, 1.9f };
        // A swimmer's feet are ~1.45 m under the surface, so a dock deck sits above the land probes.
        static readonly float[] WaterProbeHeights = { 0.9f, 1.4f, 1.9f, 2.4f, 2.8f, 3.1f };

        /// <param name="fromWater">Climbing out of water: rock and banks count, but only up to
        /// <see cref="bankAboveWater"/> over the surface, so the lake can't be used to skip a climb route.</param>
        bool TryVaultOrMantle(bool fromWater = false, float surface = 0f)
        {
            Vector3 fwd = Flat(transform.forward);
            Vector3 feet = transform.position;
            float reach = _cc.radius + vaultReach;
            float maxHeight = fromWater ? Mathf.Min(maxMantleHeight + 1.2f, surface + bankAboveWater - feet.y) : maxMantleHeight;

            RaycastHit wall = default;
            bool found = false;
            foreach (float h in fromWater ? WaterProbeHeights : LandProbeHeights)
            {
                if (!Physics.Raycast(feet + Vector3.up * h, fwd, out wall, reach, mask, QueryTriggerInteraction.Ignore)) continue;
                if (IsMine(wall.collider) || Mathf.Abs(wall.normal.y) > 0.55f) continue;
                if (wall.collider is TerrainCollider && !fromWater) return false; // rock and hills are not mantled: keeps the climb routes honest
                found = true;
                break;
            }
            if (!found) return false;

            Vector3 into = -Flat(wall.normal);
            if (into == Vector3.zero) into = fwd;

            // Find the top of the obstacle just past its face.
            Vector3 probe = wall.point + into * 0.3f;
            probe.y = feet.y + maxHeight + 0.5f;
            if (!Physics.SphereCast(probe, 0.12f, Vector3.down, out var top, maxHeight + 0.5f, mask, QueryTriggerInteraction.Ignore))
                return false;
            float height = top.point.y - feet.y;
            if (height < (fromWater ? 0.3f : minVaultHeight) || height > maxHeight || top.normal.y < 0.7f || (top.collider is TerrainCollider && !fromWater))
                return false;

            // Low and thin: vault over and land on the far side.
            if (height <= maxVaultHeight && !fromWater)
            {
                for (float k = 0.45f; k <= 1.7f; k += 0.25f)
                {
                    Vector3 p = wall.point + into * k;
                    p.y = top.point.y + 0.3f;
                    if (Physics.Raycast(p, Vector3.down, 0.65f, mask, QueryTriggerInteraction.Ignore)) continue; // still on top
                    Vector3 lp = wall.point + into * (k + _cc.radius + 0.3f);
                    lp.y = top.point.y + 0.3f;
                    if (Physics.Raycast(lp, Vector3.down, out var landHit, height + 4f, mask, QueryTriggerInteraction.Ignore)
                        && landHit.point.y < top.point.y - 0.3f && Fits(landHit.point))
                    {
                        if (!_stamina.TrySpend(vaultStaminaCost)) return false;
                        Vector3 over = wall.point + into * (k * 0.5f);
                        over.y = top.point.y + 0.45f;
                        LastAction = "vault over " + wall.collider.name;
                        StartMove(over, landHit.point + Vector3.up * 0.02f, 0.5f, State.Normal, null);
                        return true;
                    }
                    break;
                }
            }

            // Otherwise climb onto it.
            Vector3 stand = wall.point + into * (_cc.radius + 0.2f);
            stand.y = top.point.y + 0.6f;
            if (!Physics.Raycast(stand, Vector3.down, out var standHit, 1.2f, mask, QueryTriggerInteraction.Ignore)) return false;
            if (!Fits(standHit.point)) return false;
            if (!_stamina.TrySpend(vaultStaminaCost)) return false;
            Vector3 up = new Vector3(feet.x, standHit.point.y + 0.3f, feet.z) + fwd * 0.05f;
            LastAction = (fromWater ? "climb out onto " : "mantle onto ") + top.collider.name;
            StartMove(up, standHit.point + Vector3.up * 0.02f, 0.3f + 0.15f * height, State.Normal, null);
            return true;
        }

        // ------------------------------------------------------------------ ledges

        bool TryGrabLedge(bool fromGround)
        {
            Vector3 feet = transform.position;
            Vector3 look = Flat(transform.forward);
            Collider best = null;
            float bestScore = float.MaxValue, bestLat = 0f;

            foreach (var l in _ledges)
            {
                if (l == null || !l.enabled) continue;
                if (l == _lastLedge && Time.time < _ledgeCooldownUntil) continue;
                Vector3 c = l.bounds.center;
                if ((c - feet).sqrMagnitude > 16f) continue;

                float topY = l.bounds.max.y;
                float hands = topY - feet.y;
                if (fromGround ? (hands < 1.2f || hands > 2.7f) : (hands < 1.3f || hands > 2.4f)) continue;

                Vector3 f = Flat(l.transform.forward), r = Flat(l.transform.right);
                Vector3 front = c + f * HalfDepth(l);
                float outward = Vector3.Dot(feet - front, f);
                float lat = Vector3.Dot(feet - c, r);
                if (outward < -0.15f || outward > 1.1f || Mathf.Abs(lat) > HalfWidth(l) + 0.3f) continue;
                if (Vector3.Dot(look, -f) < 0.2f) continue; // must face the wall

                float score = Mathf.Abs(outward - 0.45f) + Mathf.Abs(hands - 1.95f);
                if (score < bestScore) { bestScore = score; best = l; bestLat = lat; }
            }
            if (best == null) return false;

            float t = fromGround ? 0.35f : 0.15f;
            BeginHang(best, Mathf.Clamp(bestLat, -LatLimit(best), LatLimit(best)), t);
            return true;
        }

        void BeginHang(Collider ledge, float lateral, float moveSeconds)
        {
            _fpc.StandUpNow();   // a crouched grab hangs at full height
            _ledge = ledge;
            _lateral = lateral;
            LastAction = "grab " + ledge.name;
            Vector3 target = HangPoint(ledge, lateral);
            Vector3 mid = Vector3.Lerp(transform.position, target, 0.5f) + Vector3.up * 0.3f;
            StartMove(mid, target, moveSeconds, State.Hanging, Quaternion.LookRotation(-Flat(ledge.transform.forward)));
        }

        void UpdateHang(Vector2 mv, bool jump, bool letGo)
        {
            if (_ledge == null || !_ledge.enabled) { Release(); return; }
            if (letGo) { Release(); return; }

            if (jump)
            {
                var next = FindNextLedge(mv, out float nextLat);
                if (next != null)
                {
                    if (!_stamina.TrySpend(ledgeJumpStaminaCost)) { UI.ScreenUI.Hint("Too tired to jump. Wait for your stamina.", 2f); return; }
                    _ledge = next;
                    _lateral = nextLat;
                    LastAction = "jump to " + next.name;
                    Vector3 target = HangPoint(next, nextLat);
                    Vector3 mid = Vector3.Lerp(transform.position, target, 0.5f) + Vector3.up * 0.45f;
                    StartMove(mid, target, 0.45f, State.Hanging, Quaternion.LookRotation(-Flat(next.transform.forward)));
                    return;
                }
                if (mv.y >= 0f && TryMantleFromLedge()) return;
                if (mv.y < -0.1f) { Release(); return; }
                return;
            }

            if (Mathf.Abs(mv.x) > 0.1f)
            {
                float lim = LatLimit(_ledge);
                _lateral = Mathf.Clamp(_lateral + mv.x * 1.1f * Time.deltaTime, -lim, lim);
                transform.position = HangPoint(_ledge, _lateral);
            }
        }

        Collider FindNextLedge(Vector2 mv, out float lateral)
        {
            lateral = 0f;
            Vector3 f0 = Flat(_ledge.transform.forward), r0 = Flat(_ledge.transform.right);
            Vector3 hand = _ledge.bounds.center + f0 * HalfDepth(_ledge) + r0 * _lateral;
            hand.y = _ledge.bounds.max.y;

            int side = mv.x > 0.2f ? 1 : mv.x < -0.2f ? -1 : 0;
            bool down = mv.y < -0.2f && side == 0;
            Vector3 ideal = down ? Vector3.down * 1.9f : side != 0 ? r0 * (side * 1.6f) + Vector3.up * 0.4f : Vector3.up * 1.9f;

            Collider best = null;
            float bestScore = float.MaxValue;
            foreach (var l in _ledges)
            {
                if (l == null || l == _ledge || !l.enabled) continue;
                Vector3 c = l.bounds.center;
                if ((c - hand).sqrMagnitude > 25f) continue;
                Vector3 f = Flat(l.transform.forward), r = Flat(l.transform.right);
                float lim = LatLimit(l);
                float lat = Mathf.Clamp(Vector3.Dot(hand - c, r), -lim, lim);
                Vector3 grip = c + f * HalfDepth(l) + r * lat;
                grip.y = l.bounds.max.y;

                Vector3 d = grip - hand;
                float horiz = new Vector2(d.x, d.z).magnitude;
                float e = (horiz / ledgeReachSide) * (horiz / ledgeReachSide) + (d.y / ledgeReachUp) * (d.y / ledgeReachUp);
                if (e > 1.25f) continue;

                float sideways = Vector3.Dot(d, r0);
                if (down) { if (d.y > -0.4f) continue; }
                else if (side != 0) { if (sideways * side < 0.3f || d.y < -1.2f) continue; }
                else if (d.y < 0.4f) continue;

                float score = (d - ideal).magnitude;
                if (score < bestScore) { bestScore = score; best = l; lateral = lat; }
            }
            return best;
        }

        bool TryMantleFromLedge()
        {
            Vector3 f = Flat(_ledge.transform.forward), r = Flat(_ledge.transform.right);
            Vector3 front = _ledge.bounds.center + f * HalfDepth(_ledge) + r * _lateral;
            float top = _ledge.bounds.max.y;

            foreach (float k in new[] { 0.6f, 1.0f, 1.4f, 1.9f, 2.5f })
            {
                Vector3 p = front - f * k;
                p.y = top + 3f;
                if (!Physics.Raycast(p, Vector3.down, out var hit, 3.6f, mask, QueryTriggerInteraction.Ignore)) continue;
                if (hit.collider == _ledge || hit.normal.y < 0.6f) continue;
                if (hit.point.y < top - 0.3f || hit.point.y > top + ledgeReachUp) continue;
                if (!Fits(hit.point)) continue;

                LastAction = "climb over the top onto " + hit.collider.name;
                ClimbOver(hit.point + Vector3.up * 0.02f, f);
                return true;
            }
            return false;
        }

        /// <summary>
        /// Climb from the hang onto the top in two legs: out and up past the rim, then in onto the top.
        /// Going straight up (as before) took the camera through the rock where the rim overhangs the ledge (B8).
        /// Picks the smallest swing out from the wall that keeps the camera clear of rock the whole way.
        /// </summary>
        void ClimbOver(Vector3 target, Vector3 outward)
        {
            Vector3 a = transform.position;
            Vector3 via1 = a, up = a, via2 = a;
            for (float o = 0f; o <= maxClimbOverPushOut + 0.01f; o += 0.2f)
            {
                via1 = a + outward * o;                                        // move away from the wall first...
                up = via1;
                up.y = target.y + 0.1f;                                         // ...then up until the feet clear the rim
                via2 = new Vector3(target.x, up.y, target.z);                   // ...then across onto the top
                if (PathClear(a, via1, up) && PathClear(up, via2, target)) break;
            }
            // If nothing is fully clear, the widest swing is still used: it is the least bad.
            _hasNextLeg = true;
            _nextVia = via2;
            _nextTo = target;
            _nextSeconds = 0.35f;
            StartMove(via1, up, 0.5f, State.Normal, null);
        }

        /// <summary>True if the camera stays out of rock along the curve a → c through b (same curve as UpdateMove).</summary>
        bool PathClear(Vector3 a, Vector3 b, Vector3 c)
        {
            for (int i = 1; i <= 10; i++)
            {
                float s = i / 10f, u = 1f - s;
                if (!HeadClear(u * u * a + 2f * u * s * b + s * s * c)) return false;
            }
            return true;
        }

        float EyeHeight => _eye != null ? _eye.localPosition.y : _fpc.StandingHeight * 0.9f;

        /// <summary>True if nothing solid is within headClearance of where the camera would be with the feet at <paramref name="feet"/>.</summary>
        bool HeadClear(Vector3 feet)
        {
            var eye = feet + Vector3.up * EyeHeight;
            if (UnderTerrain(eye)) return false;
            int n = Physics.OverlapSphereNonAlloc(eye, headClearance, _overlap, mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (!IsMine(_overlap[i])) return false;
            return true;
        }

        /// <summary>
        /// True if the point is below a terrain's surface (inside the ground). An overlap test only finds the terrain
        /// near its surface, so a camera deeper in (the top ledge of the first mountain climb, playtest) looked fine
        /// to HeadClear and the view showed the mountain from inside. Terrain holes (cave mouths) don't count.
        /// </summary>
        public static bool UnderTerrain(Vector3 p, float margin = 0.15f)
        {
            foreach (var t in Terrain.activeTerrains)
            {
                if (t == null || t.terrainData == null) continue;
                var td = t.terrainData;
                Vector3 local = p - t.transform.position;
                if (local.x < 0f || local.z < 0f || local.x > td.size.x || local.z > td.size.z) continue;
                float h = t.SampleHeight(p) + t.transform.position.y;
                if (p.y > h - margin) continue;
                int hx = Mathf.Clamp(Mathf.FloorToInt(local.x / td.size.x * td.holesResolution), 0, td.holesResolution - 1);
                int hz = Mathf.Clamp(Mathf.FloorToInt(local.z / td.size.z * td.holesResolution), 0, td.holesResolution - 1);
                if (!td.GetHoles(hx, hz, 1, 1)[0, 0]) continue;   // false = a hole here
                return true;
            }
            return false;
        }

        void Release()
        {
            _lastLedge = _ledge;
            _ledgeCooldownUntil = Time.time + 0.6f;
            if (_ledge != null) transform.position += Flat(_ledge.transform.forward) * 0.15f;
            _ledge = null;
            EndControl();
        }

        Vector3 HangPoint(Collider ledge, float lateral)
        {
            Vector3 f = Flat(ledge.transform.forward), r = Flat(ledge.transform.right);
            Vector3 p = ledge.bounds.center + f * (HalfDepth(ledge) + _cc.radius + 0.1f) + r * lateral;
            p.y = ledge.bounds.max.y - hangDrop;
            // Where the rock leans out over the ledge, the camera would sit inside it and the view goes black (B8).
            // Hang a little further from the wall until the head is clear.
            for (float o = 0f; o <= maxHangPushOut + 0.01f; o += 0.1f)
                if (HeadClear(p + f * o)) return p + f * o;
            // Still in the ground (the rim slopes away over the top ledge): hang further out, then lower, but never
            // with the camera inside the mountain.
            for (float o = maxHangPushOut + 0.1f; o <= 1.6f; o += 0.1f)
                if (HeadClear(p + f * o)) return p + f * o;
            for (float down = 0.2f; down <= 1.0f; down += 0.2f)
                if (HeadClear(p + f * maxHangPushOut - Vector3.up * down)) return p + f * maxHangPushOut - Vector3.up * down;
            return p;
        }

        static float HalfDepth(Collider l) => l is BoxCollider b ? b.size.z * 0.5f * l.transform.lossyScale.z : 0.4f;
        static float HalfWidth(Collider l) => l is BoxCollider b ? b.size.x * 0.5f * l.transform.lossyScale.x : 0.75f;
        static float LatLimit(Collider l) => Mathf.Max(0f, HalfWidth(l) - 0.15f);

        // ------------------------------------------------------------------ ladders

        bool TryFindLadder(out Ladder ladder)
        {
            ladder = null;
            Vector3 p = transform.position;
            int n = Physics.OverlapCapsuleNonAlloc(p + Vector3.up * 0.4f, p + Vector3.up * 1.4f, _cc.radius, _overlap, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++)
            {
                if (!_overlap[i].isTrigger) continue;
                ladder = _overlap[i].GetComponent<Ladder>();
                if (ladder != null) return true;
            }
            return false;
        }

        /// <summary>A ladder whose top is right beside the player (standing by the open hatch).</summary>
        bool TryFindLadderBeside(out Ladder ladder)
        {
            ladder = null;
            Vector3 p = transform.position;
            int n = Physics.OverlapSphereNonAlloc(p + Vector3.up * 0.5f, 1.3f, _overlap, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++)
            {
                if (!_overlap[i].isTrigger) continue;
                var l = _overlap[i].GetComponent<Ladder>();
                if (l == null || Mathf.Abs(p.y - l.TopY) >= 0.8f) continue;
                // Only when the shaft is open (a shut hatch lid would be hit just under the top).
                Vector3 line = l.ClimbLine;
                if (Physics.Raycast(new Vector3(line.x, l.TopY + 1.2f, line.z), Vector3.down, out var lid, 2f, mask, QueryTriggerInteraction.Ignore)
                    && lid.point.y > l.TopY - 0.6f) continue;
                ladder = l; return true;
            }
            return false;
        }

        /// <summary>From the top: straight onto the climb line, just under the rim, so S goes down at once.</summary>
        void SnapOntoLadderTop(Ladder ladder)
        {
            Vector3 line = ladder.ClimbLine;
            bool was = _cc.enabled;
            _cc.enabled = false;
            transform.position = new Vector3(line.x, ladder.TopY - 0.4f, line.z);
            transform.rotation = Quaternion.LookRotation(ladder.Facing);
            _cc.enabled = was;
            _ladderNeedsFreshUp = true;
        }

        void BeginLadder(Ladder ladder)
        {
            LastAction = "grab ladder " + ladder.transform.parent?.name;
            _ladderSince = Time.time;
            // Grabbed at the top (walked or fell into the hatch): W must be let go and pressed again to climb out.
            _ladderNeedsFreshUp = transform.position.y > ladder.TopY - 1f;
            _ladder = ladder;
            _state = State.OnLadder;
            _fpc.MovementSuspended = true;
            _fpc.ClearVelocity();
        }

        void UpdateLadder(Vector2 mv, bool jump)
        {
            if (_ladder == null) { EndControl(); return; }
            Vector3 p = transform.position;

            if (jump)
            {
                _ladderCooldownUntil = Time.time + 0.6f;
                _ladder = null;
                EndControl();
                return;
            }

            // Step off at the top onto the floor in front of the ladder.
            // (not right after grabbing it from the top, or walking into the hatch would pop the player back out)
            if (mv.y <= 0.1f) _ladderNeedsFreshUp = false;
            if (mv.y > 0.1f && p.y >= _ladder.TopY - 0.1f && Time.time > _ladderSince + 0.5f && !_ladderNeedsFreshUp)
            {
                var b = _ladder.Box.bounds;
                Vector3 face = _ladder.Facing;
                float half = Mathf.Abs(Vector3.Dot(b.extents, new Vector3(Mathf.Abs(face.x), 0f, Mathf.Abs(face.z))));
                Vector3 exit = new Vector3(b.center.x, _ladder.TopY + 1.5f, b.center.z) + face * (half + _cc.radius + 0.35f);
                if (Physics.Raycast(exit, Vector3.down, out var floor, 3f, mask, QueryTriggerInteraction.Ignore) && Fits(floor.point))
                {
                    _ladderCooldownUntil = Time.time + 0.6f;
                    _ladder = null;
                    LastAction = "step off ladder top";
                    Vector3 up = new Vector3(p.x, floor.point.y + 0.3f, p.z);
                    StartMove(up, floor.point + Vector3.up * 0.02f, 0.45f, State.Normal, null);
                    return;
                }
            }

            // Off the bottom.
            if (mv.y < -0.1f && _cc.isGrounded && p.y <= _ladder.BottomY + 0.3f)
            {
                _ladderCooldownUntil = Time.time + 0.6f;
                _ladder = null;
                EndControl();
                return;
            }

            // Turn to face the rungs.
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(_ladder.Facing), Mathf.Min(1f, 6f * Time.deltaTime));

            Vector3 line = _ladder.ClimbLine;
            Vector3 toLine = new Vector3(line.x - p.x, 0f, line.z - p.z);
            float down = mv.y * ladderSpeed * Time.deltaTime;
            // At the top, off to the side of the shaft: get over it before going down, or the hatch rim stops the body
            // (play-test: S "sometimes" didn't climb down - it did when grabbed straight over the shaft).
            // (only just after grabbing, so a climb line the body can't quite reach never blocks it for good)
            if (down < 0f && p.y > _ladder.TopY - 1.6f && toLine.magnitude > 0.12f && Time.time < _ladderSince + 0.4f) down = 0f;
            Vector3 move = toLine * Mathf.Min(1f, 12f * Time.deltaTime) + Vector3.up * down;
            if (p.y + move.y > _ladder.TopY + 0.05f) move.y = Mathf.Max(0f, _ladder.TopY + 0.05f - p.y);
            _cc.Move(move);
        }

        // ------------------------------------------------------------------ swimming

        void BeginSwim()
        {
            LastAction = "swim";
            _state = State.Swimming;
            _fpc.MovementSuspended = true;
            _fpc.ClearVelocity();
            _swimTime = 0f;
            _breath = maxBreathSeconds;
            _underwater = false;
            _rescuing = false;
        }

        /// <param name="down">C held: dive.</param>
        /// <param name="up">Space held: swim up (under water).</param>
        void UpdateSwim(Vector2 mv, bool sprint, bool jump, bool down, bool up)
        {
            // Play-test: a swim "animation": the head tilts side to side with each stroke while moving.
            _strokeT += Time.deltaTime * (sprint ? 3.2f : 2.2f);
            _fpc.Roll = mv.sqrMagnitude > 0.01f ? Mathf.Sin(_strokeT) * 5f : Mathf.Sin(_strokeT * 0.5f) * 1.5f;
            Vector3 p = transform.position;
            if (!WaterVolume.TryGetSurface(p + Vector3.up * 0.1f, out float surface)) { EndControl(); return; }

            // Feet touch the bottom in the shallows: walk out.
            if (Physics.Raycast(p + Vector3.up * 0.5f, Vector3.down, out var bed, 3f, mask, QueryTriggerInteraction.Ignore)
                && bed.point.y > surface - swimStartDepth + 0.05f)
            {
                EndControl();
                return;
            }

            float floatY = surface - swimFloatDepth;
            // Eyes under the surface: dived with C, or held down by a ceiling (the flooded cave shortcut, Act V).
            _underwater = p.y < floatY - 0.35f;

            // Keep a Space press alive briefly, so it still works as the swimmer reaches the edge.
            if (!_underwater)
            {
                if (jump) _climbOutUntil = Time.time + 0.6f;
                if (Time.time < _climbOutUntil && (TryClimbOutOfWater(surface) || TryVaultOrMantle(true, surface))) { _climbOutUntil = 0f; return; }
                // Swimming into the shore for a moment also climbs out (no need to know about Space).
                if (mv.y > 0.5f && PushingAgainstShore(p) && TryClimbOutOfWater(surface)) return;
            }

            bool fast = sprint && mv.y > 0f && !_stamina.IsExhausted && _stamina.Current > 0f;
            if (fast) _stamina.Drain(swimSprintDrainPerSecond * Time.deltaTime);
            var cam = Camera.main != null ? Camera.main.transform : transform;
            Vector3 dir;
            float vy;
            if (_underwater || down)
            {
                // Under water W swims where you look (up and down too); C dives, Space rises, otherwise drift up slowly.
                dir = (_underwater ? cam.forward : Flat(cam.forward)) * mv.y + Flat(cam.right) * mv.x;
                vy = (down ? -diveSpeed : 0f) + (up ? diveSpeed : 0f);
                if (!down && !up && Mathf.Abs(mv.y) < 0.01f) vy = 0.35f;
            }
            else
            {
                dir = Flat(cam.forward) * mv.y + Flat(cam.right) * mv.x;
                vy = Mathf.Clamp((floatY - p.y) * 3f, -3f, 2f);
            }
            Vector3 move = (dir * (fast ? swimSprintSpeed : swimSpeed) + Vector3.up * vy) * Time.deltaTime;
            if (p.y + move.y > floatY && vy >= 0f) move.y = Mathf.Max(0f, floatY - p.y);   // never rise out of the water
            _cc.Move(move);

            _swimTime += Time.deltaTime;
            if (_underwater) _breath -= Time.deltaTime;
            else _breath = Mathf.Min(maxBreathSeconds, _breath + Time.deltaTime * 4f);

            bool tired = _swimTime > maxSwimSeconds, drowning = _breath <= 0f;
            if ((tired || drowning) && !_rescuing)
            {
                _rescuing = true;
                UI.ScreenUI.Hint(drowning ? "Out of breath..." : "You can't stay afloat any longer...", 3f);
                UI.ScreenUI.FadeThrough(Color.black, 0.8f, () =>
                {
                    EndControl();
                    _fpc.Teleport(_fpc.LastStablePosition);
                    _rescuing = false;
                }, 0.5f, 1f);
            }
        }

        /// <summary>True while swimming with the eyes under the surface.</summary>
        public bool Swimming => _state == State.Swimming;
        public bool Underwater => _state == State.Swimming && _underwater;
        public float BreathLeft => Mathf.Max(0f, _breath);

        // ------------------------------------------------------------------ grappling-hook rope

        /// <summary>Take hold of a rope: at its top (to rope down) or at its foot (to climb up).</summary>
        public void BeginRope(GrappleRope rope, bool fromTop)
        {
            if (rope == null) return;
            _fpc.StandUpNow();
            _rescuing = false;
            _hasNextLeg = false;
            _rope = rope;
            _ropeTired = false;
            // From the foot: start a little way up. At the very end the rope's own "reached the foot" check let go at once
            // unless W was already held (play-test: "Climb the rope" at the lighthouse did nothing).
            _ropeDown = fromTop ? Mathf.Min(ropeTopDrop, rope.Length) : Mathf.Max(Mathf.Min(ropeTopDrop, rope.Length), rope.Length - 0.7f);
            LastAction = (fromTop ? "rope down from " : "climb rope to ") + rope.name;
            Vector3 target = RopeFeet(_ropeDown);
            Vector3 mid = Vector3.Lerp(transform.position, target, 0.5f) + Vector3.up * 0.25f;
            StartMove(mid, target, 0.45f, State.OnRope, Quaternion.LookRotation(-rope.Outward));
        }

        /// <summary>Where the feet go for a point on the rope: just on the open side of it, facing the wall.</summary>
        Vector3 RopeFeet(float down) => _rope.PointAt(down) + _rope.Outward * (_cc.radius + 0.12f);

        void UpdateRope(Vector2 mv, bool sprint, bool letGo)
        {
            if (_rope == null) { EndControl(); return; }
            if (letGo)
            {
                // Falls from where it is. A long fall puts the player back on the last stable ground (the top).
                LastAction = "let go of " + _rope.name;
                transform.position += _rope.Outward * 0.2f;
                _rope = null;
                EndControl();
                return;
            }

            float minDown = Mathf.Min(ropeTopDrop, _rope.Length);
            if (mv.y > 0.1f)
            {
                if (_stamina.IsExhausted || _stamina.Current <= 0f)
                {
                    if (!_ropeTired) UI.ScreenUI.Hint("Too tired to climb. Hang on and wait for your stamina.", 2f);
                    _ropeTired = true;
                }
                else
                {
                    _ropeTired = false;
                    _stamina.Drain(ropeUpDrainPerSecond * Time.deltaTime);
                    _ropeDown -= ropeUpSpeed * mv.y * Time.deltaTime;
                }
            }
            else if (mv.y < -0.1f)
                _ropeDown += (sprint ? ropeSlideMps : ropeDownMps) * -mv.y * Time.deltaTime;

            if (_ropeDown <= minDown)
            {
                _ropeDown = minDown;
                if (mv.y > 0.1f && TryLeaveRopeAtTop()) return;
            }
            if (_ropeDown >= _rope.Length)
            {
                _ropeDown = _rope.Length;
                LeaveRopeAtBottom();
                return;
            }

            transform.position = RopeFeet(_ropeDown);
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(-_rope.Outward), Mathf.Min(1f, 6f * Time.deltaTime));
        }

        /// <summary>Climb off the top onto the ledge or deck behind the anchor.</summary>
        bool TryLeaveRopeAtTop()
        {
            Vector3 top = _rope.Top;
            Vector3 inward = -_rope.Outward;
            foreach (float k in new[] { 0.7f, 1.0f, 1.4f, 1.8f, 2.3f, 3.0f })
            {
                Vector3 p = top + inward * k + Vector3.up * 1.2f;
                if (!Physics.Raycast(p, Vector3.down, out var floor, 3.5f, mask, QueryTriggerInteraction.Ignore)) continue;
                if (floor.normal.y < 0.6f || !Fits(floor.point)) continue;
                LastAction = "climb off the top of " + _rope.name;
                _rope = null;
                Vector3 up = new Vector3(transform.position.x, floor.point.y + 0.4f, transform.position.z);
                StartMove(up, floor.point + Vector3.up * 0.02f, 0.6f, State.Normal, null);
                return true;
            }
            return false;
        }

        void LeaveRopeAtBottom()
        {
            var rope = _rope;
            _rope = null;
            LastAction = "reach the foot of " + rope.name;
            Vector3 feet = RopeFeet(rope.Length);

            if (rope.BottomInWater)
            {
                // Into the water: swim from here. If the swimmer tires, they're put back on the nearest shore
                // (not at the top of the rope, and not here in the water).
                transform.position = feet + Vector3.down * (swimFloatDepth + 0.05f);
                EndControl();
                _fpc.SetStableGround(rope.ShoreFallback);
                BeginSwim();
                return;
            }

            EndControl();
            if (Physics.Raycast(feet + Vector3.up * 1f, Vector3.down, out var floor, 3f, mask, QueryTriggerInteraction.Ignore))
                feet = floor.point + Vector3.up * 0.02f;
            // Teleport also makes this the new stable ground, so the long way down isn't taken for a fall.
            _fpc.Teleport(feet);
        }

        // ------------------------------------------------------------------ scripted moves

        void StartMove(Vector3 via, Vector3 to, float seconds, State after, Quaternion? face)
        {
            _a = transform.position;
            _b = via;
            _c = to;
            _t = 0f;
            _duration = Mathf.Max(0.05f, seconds);
            _after = after;
            _faceTo = face;
            _state = State.Moving;
            _cc.enabled = false;
            _fpc.MovementSuspended = true;
            _fpc.ClearVelocity();
        }

        void UpdateMove()
        {
            _t = Mathf.Min(1f, _t + Time.deltaTime / _duration);
            float s = Mathf.SmoothStep(0f, 1f, _t);
            float u = 1f - s;
            transform.position = u * u * _a + 2f * u * s * _b + s * s * _c;
            if (_faceTo.HasValue)
                transform.rotation = Quaternion.Slerp(transform.rotation, _faceTo.Value, Mathf.Min(1f, 12f * Time.deltaTime));
            if (_t < 1f) return;

            if (_hasNextLeg)
            {
                _hasNextLeg = false;
                StartMove(_nextVia, _nextTo, _nextSeconds, _after, _faceTo);
                return;
            }
            if (_after == State.Hanging || _after == State.OnRope) { _state = _after; return; } // the capsule stays off while hanging
            EndControl();
        }

        void EndControl()
        {
            _state = State.Normal;
            _cc.enabled = true;
            _fpc.ClearVelocity();
            _fpc.MovementSuspended = false;
        }

        // ------------------------------------------------------------------ helpers

        bool Fits(Vector3 feet)
        {
            float r = _cc.radius * 0.95f;
            float h = _fpc.StandingHeight;
            int n = Physics.OverlapCapsuleNonAlloc(feet + Vector3.up * (r + 0.08f), feet + Vector3.up * (h - r), r, _overlap, mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (!IsMine(_overlap[i])) return false;
            return true;
        }

        float _pushStart = -1f;
        Vector3 _pushFrom;

        /// <summary>True once the player has pushed forward for 0.4 s without really moving (a bank in the way).</summary>
        bool PushingAgainstShore(Vector3 p)
        {
            if (_pushStart < 0f || (p - _pushFrom).sqrMagnitude > 0.09f) { _pushStart = Time.time; _pushFrom = p; return false; }
            return Time.time - _pushStart > 0.4f;
        }

        /// <summary>
        /// Climbing out of water onto a shore: looks up to 2.4 m ahead for ground the player can stand on, up to
        /// <see cref="bankAboveWater"/> over the surface, including steep banks (terrain counts here). Swimmers
        /// used to get stuck at every shore: the banks stand ~2.5 m out of the water and are often steeper than
        /// the climb-out allowed.
        /// </summary>
        bool TryClimbOutOfWater(float surface)
        {
            Vector3 fwd = Flat(transform.forward);
            Vector3 feet = transform.position;
            float topLimit = surface + bankAboveWater;
            foreach (float k in new[] { 0.5f, 0.9f, 1.3f, 1.8f, 2.4f })
            {
                Vector3 q = feet + fwd * (_cc.radius + k);
                q.y = topLimit + 0.6f;
                if (!Physics.Raycast(q, Vector3.down, out var hit, bankAboveWater + 2f, mask, QueryTriggerInteraction.Ignore)) continue;
                if (IsMine(hit.collider)) continue;
                if (hit.point.y > topLimit || hit.point.y < surface - 0.1f) continue;   // too high, or still water/shallows
                if (hit.normal.y < 0.5f) continue;                                    // a cliff, not a bank
                if (WaterVolume.TryGetSurface(hit.point + Vector3.up * 0.05f, out _)) continue;
                // Test the fit a little off the ground: on a sloped bank the capsule's bottom touches the slope.
                if (!Fits(hit.point + Vector3.up * 0.3f)) continue;
                LastAction = "climb out of the water onto " + hit.collider.name;
                Vector3 over = new Vector3(feet.x, hit.point.y + 0.35f, feet.z) + fwd * 0.1f;
                StartMove(over, hit.point + Vector3.up * 0.15f, 0.45f + 0.12f * Mathf.Max(0f, hit.point.y - feet.y), State.Normal, null);
                _pushStart = -1f;
                return true;
            }
            return false;
        }

        /// <summary>Shallow water just around the feet (the water test itself skips shallows).</summary>
        static bool WaterAround(Vector3 feet, out float surface)
        {
            // Ask about a point a little deeper: shallows are "water" for this purpose if the surface is above the feet.
            if (WaterVolume.TryGetSurfaceIgnoringDepth(feet, out surface) && surface > feet.y + 0.05f) return true;
            surface = 0f;
            return false;
        }

        bool IsMine(Collider c) => c.transform == transform || c.transform.IsChildOf(transform);

        static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude < 1e-6f ? Vector3.zero : v.normalized;
        }

        void OnGUI()
        {
            string text = null;
            switch (_state)
            {
                case State.Hanging:
                    text = "Hanging   Space: climb up   A/D + Space: jump sideways   S + Space: drop down   A/D: shimmy   C: let go";
                    break;
                case State.OnLadder:
                    text = "Ladder   W/S: climb   Space: jump off";
                    break;
                case State.Swimming:
                    if (_underwater)
                    {
                        // Murky water over the view while the eyes are under.
                        var tint = GUI.color;
                        GUI.color = new Color(0.04f, 0.16f, 0.17f, 0.55f);
                        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
                        GUI.color = tint;
                        text = $"Under water   {BreathLeft:0} s of breath   W: swim where you look   Space: up   C: down";
                    }
                    else
                        text = $"Swimming   {SwimSecondsLeft:0} s before you tire   Shift: swim faster   C: dive   Space: climb out onto a low bank or dock";
                    break;
                case State.OnRope:
                    text = "Rope   S: rope down (Shift: slide faster)   W: climb up   C or Space: let go";
                    break;
            }
            if (text == null) return;
            var style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 15 };
            var rect = new Rect(0f, Screen.height - 70f, Screen.width, 26f);
            GUI.color = new Color(0f, 0f, 0f, 0.7f);
            GUI.Label(new Rect(rect.x + 1, rect.y + 1, rect.width, rect.height), text, style);
            GUI.color = Color.white;
            GUI.Label(rect, text, style);
        }
    }
}
