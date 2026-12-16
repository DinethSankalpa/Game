using System;
using System.Collections.Generic;
using Subject22.Player;
using Subject22.Story;
using Subject22.UI;
using UnityEngine;

namespace Subject22.Combat
{
    /// <summary>
    /// The mutated eagle (TODO A4; GDD Act IV/VI: 100 HP, a swoop of 20 impact + 20 bleed, a blade parry-strike of
    /// 50 that only connects in a split second right before impact).
    ///
    /// Soars over its home. Once it has noticed the player it circles overhead, then winds up (hovers, screams,
    /// glows red) and dives. The dive is red (dodge it, Left Ctrl) until its last moment, when it flashes yellow:
    /// a parry (Q) then is the parry-strike, which knocks it to the ground, where blades can reach it for a moment.
    /// A hit while it dives low also knocks it down. It gives up and flies home, healed, when led too far away.
    ///
    /// The model is a single static mesh posed with its wings raised and talons forward (the strike pose). The
    /// creature tilts it forward to fly, and flaps by bending the wing vertices round each shoulder every frame.
    /// Built by Subject 22 > Build Steps > 8 (PlayableBuilder.AddEagles) on the Spawn_*Eagle* markers.
    /// </summary>
    public class Eagle : MonoBehaviour, IDamageable, IHasHead
    {
        [SerializeField] string displayName = "Mutated eagle";
        [SerializeField] float maxHealth = 100f;
        [SerializeField, Range(1, 7)] int activeFromAct = 6;
        [Tooltip("Story flag set when it dies (for the act state machine).")]
        [SerializeField] string killedFlag = "";
        [Tooltip("Tilted and rolled to fly; its child model's wings are bent to flap.")]
        [SerializeField] Transform pose;

        [Header("Flight")]
        [SerializeField] float soarRadius = 15f;
        [SerializeField] float soarHeight = 12f;
        [SerializeField] float huntRadius = 11f;
        [SerializeField] float huntHeight = 8f;
        [SerializeField] float flySpeed = 11f;
        [SerializeField] float diveSpeed = 24f;
        [SerializeField] float noticeRange = 34f;
        [SerializeField] float leashRange = 80f;
        [Tooltip("The model is posed upright (talons forward): tilt it this far forward to fly level.")]
        [SerializeField] float cruisePitch = 50f;
        [SerializeField] float divePitch = 75f;

        [Header("Swoop")]
        [SerializeField] float windup = 1.4f;   // the warning scream plays at its start
        [Tooltip("The last part of the dive (seconds) shown yellow: a parry then is the parry-strike.")]
        [SerializeField] float parryWindow = 0.3f;
        [SerializeField] float swoopDamage = 20f;
        [SerializeField] float bleedDamage = 20f;
        [SerializeField] float bleedSeconds = 4f;
        [SerializeField] float parryStrikeDamage = 50f;

        [Header("Wings (fractions of the mesh's width and height)")]
        [SerializeField] float shoulder = 0.08f;
        [SerializeField] float shoulderHeight = 0.55f;

        /// <summary>Raised when an eagle dies (for XP, U3).</summary>
        public static event Action<Eagle> Killed;
        static readonly List<Eagle> Active = new List<Eagle>();
        public static IReadOnlyList<Eagle> All => Active;

        public string DisplayName => displayName;
        public float MaxHealth => maxHealth;
        public float Health => _health;
        public int ActiveFromAct => activeFromAct;
        public string KilledFlag => killedFlag;
        public bool Alive => _state != State.Falling && _state != State.Dead;
        public float WindupSeconds => windup;

        enum State { Soar, Hunt, Windup, Dive, Climb, Stunned, Return, Falling, Dead }
        State _state = State.Soar;
        float _stateT, _health;
        Vector3 _home, _pos, _vel, _aim;
        float _yaw, _bank, _pitch, _circle, _huntFor, _flap, _wingAngle;
        bool _yellow, _resolved;
        Transform _player;
        Survivor _survivor;
        FirstPersonController _fpc;
        Collider[] _own;
        AudioSource _audio, _warnSrc;
        float _nextCall, _hurtCallAt, _shownUntil, _flashUntil;
        float _bleedLeft, _bleedTick;
        static bool _taughtEagle, _taughtBleed, _sleepTaught, _warnTaught;

        // Wings.
        Mesh _mesh;
        Renderer _renderer;
        Vector3[] _baseV, _baseN, _v, _n;
        float[] _side, _weight;
        Vector2 _pivotR, _pivotL;
        MaterialPropertyBlock _block;
        Color _baseColour = Color.white;
        GUIStyle _nameStyle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetForPlayMode() { Killed = null; _taughtEagle = false; _taughtBleed = false; _sleepTaught = false; _warnTaught = false; }

        /// <summary>Used by the world build (step 8).</summary>
        public void Configure(string name, float health, int act, string flag, Transform posePivot)
        {
            displayName = name;
            maxHealth = health;
            activeFromAct = act;
            killedFlag = flag;
            pose = posePivot;
        }

        bool AwakeNow => !ActGate.Enforced || ActGate.ActReached(activeFromAct);

        void OnEnable() { if (!Active.Contains(this)) Active.Add(this); }
        void OnDisable() => Active.Remove(this);

        void Awake()
        {
            _health = maxHealth;
            // Step 8 places it on the wing, soarHeight over its marker.
            _home = transform.position - Vector3.up * soarHeight;
            _pos = transform.position;
            foreach (var c in GetComponents<Collider>()) c.enabled = true;   // off in the editor (see AddEagles)
            _yaw = transform.eulerAngles.y;
            _circle = UnityEngine.Random.value * Mathf.PI * 2f;
            _own = GetComponentsInChildren<Collider>(true);
            _block = new MaterialPropertyBlock();
            _audio = gameObject.AddComponent<AudioSource>();
            _audio.spatialBlend = 1f;
            _audio.dopplerLevel = 0f;
            _audio.rolloffMode = AudioRolloffMode.Linear;
            _audio.minDistance = 4f;
            _audio.maxDistance = 90f;
            _audio.playOnAwake = false;
            _nextCall = Time.time + UnityEngine.Random.Range(3f, 10f);
            PrepareWings();
        }

        void Start()
        {
            _fpc = FindAnyObjectByType<FirstPersonController>();
            if (_fpc != null)
            {
                _player = _fpc.transform;
                _survivor = _fpc.GetComponent<Survivor>();
                if (_survivor != null) _survivor.Recovered += OnPlayerRecovered;
            }
            if (!string.IsNullOrEmpty(killedFlag) && StoryState.Has(killedFlag)) LieDead();
        }

        void OnDestroy() { if (_survivor != null) _survivor.Recovered -= OnPlayerRecovered; }

        void OnPlayerRecovered()
        {
            if (!Alive) return;
            _bleedLeft = 0f;
            Go(State.Return);
        }

        // ------------------------------------------------------------------ the brain

        void Update()
        {
            float dt = Time.deltaTime;
            _stateT += dt;
            switch (_state)
            {
                case State.Soar: UpdateSoar(dt); SleepHint(); break;
                case State.Hunt: UpdateHunt(dt); break;
                case State.Windup: UpdateWindup(dt); break;
                case State.Dive: UpdateDive(dt); break;
                case State.Climb: UpdateClimb(dt); break;
                case State.Stunned: UpdateStunned(dt); break;
                case State.Return: UpdateReturn(dt); break;
                case State.Falling: UpdateFalling(dt); break;
            }
            UpdateBleed(dt);
            Pose(dt);
            Tint();
        }

        void Go(State s)
        {
            _state = s;
            _stateT = 0f;
            if (s == State.Hunt) _huntFor = UnityEngine.Random.Range(2.5f, 4.5f);
        }

        Vector3 PlayerChest => _player.position + Vector3.up * 1.2f;
        /// <summary>It goes for the eyes: the camera, or head height without one.</summary>
        Vector3 PlayerFace => Camera.main != null && Camera.main.transform.IsChildOf(_player) ? Camera.main.transform.position : _player.position + Vector3.up * 1.6f;

        /// <summary>Testing aid: say why it only circles (the act gates normally keep you out of its place).</summary>
        void SleepHint()
        {
            if (_sleepTaught || AwakeNow || _player == null) return;
            if (Flat(_player.position - _home).magnitude > noticeRange) return;
            _sleepTaught = true;
            ScreenUI.Hint($"(Testing) The eagle only circles until Act {activeFromAct}. Press O to wake every animal.", 6f);
        }

        void UpdateSoar(float dt)
        {
            _circle += flySpeed * 0.7f / soarRadius * dt;
            var target = _home + new Vector3(Mathf.Cos(_circle), 0f, Mathf.Sin(_circle)) * soarRadius + Vector3.up * soarHeight;
            Fly(target, flySpeed * 0.7f, 8f, dt);
            // No idle screeches while it soars (playtest: a random scream on the mountain sounded like a death cry).
            if (_player == null || !AwakeNow || PlayerSheltered()) return;
            if (Flat(_player.position - _pos).magnitude < noticeRange && Flat(_player.position - _home).magnitude < leashRange && SeesPlayer())
            {
                Call(AnimalCall.Alert, 1f);
                if (!_taughtEagle)
                {
                    _taughtEagle = true;
                    ScreenUI.Hint("An eagle! When it dives: dodge (Left Ctrl), or parry (Q) just as it flashes yellow to strike it down.", 7f);
                }
                if (PlayerCombat.Instance != null) PlayerCombat.Instance.TeachControlsOnce();
                Go(State.Hunt);
            }
        }

        void UpdateHunt(float dt)
        {
            if (LostPlayer()) { Go(State.Return); return; }
            _circle += flySpeed / huntRadius * dt;
            var c = _player.position;
            var target = c + new Vector3(Mathf.Cos(_circle), 0f, Mathf.Sin(_circle)) * huntRadius + Vector3.up * huntHeight;
            Fly(target, flySpeed, 10f, dt);
            if (_stateT > _huntFor && SeesPlayer())
            {
                Go(State.Windup);
                Warn();
                _yellow = false;
                if (PlayerCombat.Instance != null)
                    PlayerCombat.Instance.WarnIncoming(Telegraph.Red, windup + Vector3.Distance(_pos, PlayerChest) / diveSpeed);
            }
        }

        void UpdateWindup(float dt)
        {
            // Hangs in the air, rising a little, turned to the player: then commits.
            _vel = Vector3.MoveTowards(_vel, Vector3.up * 1.5f, 20f * dt);
            _pos += _vel * dt;
            TurnTo(PlayerFace - _pos, 360f, dt);
            if (_stateT < windup) return;
            _aim = PlayerFace;
            _resolved = false;
            Go(State.Dive);
        }

        void UpdateDive(float dt)
        {
            // A little homing in the first half, then straight: that's the moment to dodge.
            var face = PlayerFace;
            float toPlayer = Vector3.Distance(_pos, face);
            // Play-test: the warning showed and then it flew past. It now homes all the way, so a warned dive lands
            // (dodge and parry still beat it).
            _aim = Vector3.Lerp(_aim, face, (toPlayer > 6f ? 2.5f : 7f) * dt);
            var dir = (_aim - _pos).normalized;
            _vel = Vector3.MoveTowards(_vel, dir * diveSpeed, 90f * dt);
            _pos += _vel * dt;
            TurnTo(_vel, 720f, dt);

            float timeLeft = toPlayer / Mathf.Max(1f, _vel.magnitude);
            if (!_yellow && timeLeft <= parryWindow)
            {
                _yellow = true;   // the split second for the parry-strike
                if (PlayerCombat.Instance != null) PlayerCombat.Instance.WarnIncoming(Telegraph.Yellow, timeLeft + 0.05f);
            }

            if (!_resolved && toPlayer < 2.4f)
            {
                _resolved = true;
                var outcome = PlayerCombat.Instance != null ? PlayerCombat.Instance.ReceiveAttack(Telegraph.Yellow, swoopDamage, _pos, "an eagle tore into you") : AttackOutcome.Missed;
                Play(CombatSounds.Bite, 1.5f, 1f);
                if (outcome == AttackOutcome.Parried)
                {
                    Damage(parryStrikeDamage, true);
                    if (Alive) { ScreenUI.Hint("Parry-strike!", 1.5f); KnockDown(); }
                    return;
                }
                if (outcome == AttackOutcome.Hit) StartBleed();
                // Talons in the face, then it beats away past the player's shoulder and climbs off.
                var off = Flat(_vel); if (off.sqrMagnitude < 0.1f) off = Flat(_pos - _player.position);
                _vel = off.normalized * flySpeed * 1.3f + Vector3.up * 5f;
                _yellow = false;
                Go(State.Climb);
                return;
            }
            // Past the player, or the aim point, or the ground: pull up.
            bool past = Vector3.Dot(_aim - _pos, _vel) < 0f;
            if (past || _stateT > 2.5f || NearGround(1.2f))
            {
                _yellow = false;
                Go(State.Climb);
            }
        }

        void UpdateClimb(float dt)
        {
            var away = Flat(_vel);
            if (away.sqrMagnitude < 0.1f) away = Flat(transform.forward);
            var target = _pos + away.normalized * 14f + Vector3.up * 9f;
            Fly(target, flySpeed * 1.3f, 16f, dt);
            if (_stateT > 2.6f) Go(LostPlayer() ? State.Return : State.Hunt);   // flies right off before it circles back
        }

        void KnockDown()
        {
            _yellow = false;
            Go(State.Stunned);
            _vel = Flat(_vel) * 0.3f;
        }

        void UpdateStunned(float dt)
        {
            // Tumbles to the ground and flaps there for a moment: in reach of a blade.
            if (Ground(_pos, out float g) && _pos.y > g + 0.35f)
            {
                _vel.y = Mathf.Max(_vel.y - 14f * dt, -9f);
                _pos += _vel * dt;
                if (_pos.y < g + 0.35f) { _pos.y = g + 0.35f; _vel = Vector3.zero; }
                else _stateT = Mathf.Min(_stateT, 0.3f);   // the time on the ground counts from landing
            }
            else _vel = Vector3.zero;
            if (_stateT > 2.2f) Go(State.Climb);
        }

        void UpdateReturn(float dt)
        {
            var target = _home + Vector3.up * soarHeight;
            Fly(target, flySpeed, 10f, dt);
            if ((target - _pos).sqrMagnitude < 9f || _stateT > 20f)
            {
                _health = maxHealth;
                Go(State.Soar);
            }
        }

        void UpdateFalling(float dt)
        {
            _vel.y -= 14f * dt;
            _pos += _vel * dt;
            if (Ground(_pos, out float g) && _pos.y <= g + 0.25f)
            {
                _pos.y = g + 0.25f;
                _vel = Vector3.zero;
                Go(State.Dead);
            }
            if (_stateT > 8f) Go(State.Dead);
        }

        bool LostPlayer() =>
            _player == null || (_survivor != null && _survivor.Recovering) || Flat(_player.position - _home).magnitude > leashRange
            || PlayerSheltered();

        /// <summary>Underground (a bunker, the cave): an eagle can't reach the player there, so it gives up.</summary>
        static bool PlayerSheltered() => AreaDiscovery.Current != null && AreaDiscovery.Current.Underground;

        /// <summary>The scream before the dive, loud and heard from anywhere, so the player can get ready.</summary>
        void Warn()
        {
            var clip = Subject22.Audio.SoundBank.Pick("Eagle.Alert") ?? AnimalVoices.Get(AnimalKind.Eagle, AnimalCall.Alert);
            if (clip == null) return;
            if (_warnSrc == null)
            {
                _warnSrc = gameObject.AddComponent<AudioSource>();
                _warnSrc.playOnAwake = false;
                _warnSrc.dopplerLevel = 0f;
                _warnSrc.spatialBlend = 0.5f;   // half 2D: always heard, still a little from its side
                _warnSrc.rolloffMode = AudioRolloffMode.Linear;
                _warnSrc.minDistance = 10f;
                _warnSrc.maxDistance = 120f;
            }
            _warnSrc.PlayOneShot(clip, 1f);
            if (!_warnTaught) { _warnTaught = true; ScreenUI.Hint("The eagle screams before it dives: get ready to dodge (Left Ctrl) or parry (Q).", 5f); }
        }

        bool Near(float r) => _player != null && (_player.position - _pos).sqrMagnitude < r * r;

        bool SeesPlayer()
        {
            if (_player == null) return false;
            var to = PlayerChest - _pos;
            foreach (var h in Physics.RaycastAll(_pos, to.normalized, to.magnitude, ~0, QueryTriggerInteraction.Ignore))
            {
                if (IsOwn(h.collider) || h.collider.GetComponentInParent<FirstPersonController>() != null) continue;
                return false;
            }
            return true;
        }

        // ------------------------------------------------------------------ flying

        /// <summary>Steers towards a point, keeping clear of the ground and turning away from walls ahead.</summary>
        void Fly(Vector3 target, float speed, float accel, float dt)
        {
            if (Ground(target, out float gt)) target.y = Mathf.Max(target.y, gt + 5f);
            var desired = (target - _pos);
            desired = desired.sqrMagnitude > 0.01f ? desired.normalized * speed : Vector3.zero;
            // A wall or a cliff ahead: climb and turn along it.
            var ahead = _vel.sqrMagnitude > 1f ? _vel.normalized : transform.forward;
            if (Physics.SphereCast(_pos, 0.6f, ahead, out var hit, speed * 0.9f, ~0, QueryTriggerInteraction.Ignore) && !IsOwn(hit.collider)
                && hit.collider.GetComponentInParent<FirstPersonController>() == null)
            {
                var along = Vector3.ProjectOnPlane(ahead, hit.normal);
                desired = (along.normalized + hit.normal * 0.8f + Vector3.up * 0.8f).normalized * speed;
            }
            if (Ground(_pos, out float g) && _pos.y < g + 3f) desired.y = Mathf.Max(desired.y, speed * 0.6f);
            _vel = Vector3.MoveTowards(_vel, desired, accel * dt);
            _pos += _vel * dt;
            TurnTo(_vel, 220f, dt);
        }

        void TurnTo(Vector3 dir, float degPerSec, float dt)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) return;
            float want = Quaternion.LookRotation(dir).eulerAngles.y;
            float before = _yaw;
            _yaw = Mathf.MoveTowardsAngle(_yaw, want, degPerSec * dt);
            float rate = Mathf.DeltaAngle(before, _yaw) / Mathf.Max(dt, 0.0001f);
            _bank = Mathf.Lerp(_bank, Mathf.Clamp(-rate * 0.35f, -45f, 45f), 4f * dt);
        }

        bool NearGround(float clearance) => Ground(_pos, out float g) && _pos.y < g + clearance;

        bool Ground(Vector3 at, out float y)
        {
            y = 0f;
            var hits = Physics.RaycastAll(at + Vector3.up * 60f, Vector3.down, 200f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MinValue;
            foreach (var h in hits)
            {
                if (IsOwn(h.collider) || h.collider.GetComponentInParent<FirstPersonController>() != null) continue;
                if (h.point.y > at.y + 1f) continue;   // a ceiling or an overhang above us
                if (h.point.y > best) best = h.point.y;
            }
            if (best == float.MinValue) return false;
            y = best;
            return true;
        }

        bool IsOwn(Collider c)
        {
            foreach (var o in _own) if (o == c) return true;
            return false;
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        // ------------------------------------------------------------------ being hit

        public void TakeHit(PlayerHit hit)
        {
            if (!Alive) return;
            Damage(Subject22.Settings.DevMode.OneHitKill ? Mathf.Max(hit.damage, _health) : hit.damage, false);   // one-hit kills: developer mode
            // A blade that reaches it in the air (on the way down or out of a dive) knocks it down, and so does an
            // arrow anywhere in the sky (F4): it tumbles to the ground, in reach of a blade.
            if (Alive && (hit.ranged || _state == State.Dive || _state == State.Climb || _state == State.Windup)) KnockDown();
        }

        /// <summary>The front fifth of the body, along its heading (F4 headshots).</summary>
        public bool IsHead(Vector3 point)
        {
            var fwd = _vel.sqrMagnitude > 0.01f ? _vel.normalized : transform.forward;
            return Vector3.Dot(point - _pos, fwd) > 0.22f;
        }

        void Damage(float amount, bool parry)
        {
            _health -= amount;
            _flashUntil = Time.time + 0.15f;
            _shownUntil = Time.time + 8f;
            if (_health <= 0f) { Die(); return; }
            if (Time.time >= _hurtCallAt) { _hurtCallAt = Time.time + 0.5f; Call(AnimalCall.Hurt, 1f); }
            if (parry) Play(CombatSounds.Hit, 1.1f, 1f);
        }

        void Die()
        {
            _health = 0f;
            _yellow = false;
            _bleedLeft = 0f;
            Go(State.Falling);
            if (!string.IsNullOrEmpty(killedFlag)) StoryState.Set(killedFlag);
            // No death scream (playtest: it sounded wrong); it just falls.
            ScreenUI.Hint($"{displayName} is dead.", 3f);
            Killed?.Invoke(this);
        }

        /// <summary>Already killed in a loaded save.</summary>
        void LieDead()
        {
            _health = 0f;
            _pos = Ground(_home, out float g) ? new Vector3(_home.x, g + 0.25f, _home.z) : _home;
            Go(State.Dead);
        }

        void StartBleed()
        {
            _bleedLeft = bleedDamage;
            _bleedTick = 0f;
            if (!_taughtBleed)
            {
                _taughtBleed = true;
                ScreenUI.Hint("The talons cut deep: you're bleeding for a few seconds.", 4f);
            }
        }

        void UpdateBleed(float dt)
        {
            if (_bleedLeft <= 0f || _survivor == null) return;
            _bleedTick += dt;
            if (_bleedTick < 0.5f) return;
            _bleedTick = 0f;
            float d = Mathf.Min(_bleedLeft, bleedDamage / Mathf.Max(0.5f, bleedSeconds) * 0.5f);
            _bleedLeft -= d;
            _survivor.Damage(d, "you bled out from the eagle's claws");
        }

        // ------------------------------------------------------------------ looks

        void Pose(float dt)
        {
            transform.SetPositionAndRotation(_pos, Quaternion.Euler(0f, _yaw, 0f));
            float pitch, roll = _bank, wings;
            switch (_state)
            {
                case State.Windup:
                    pitch = 5f; wings = Flap(9f, 25f, -40f, dt); break;          // upright, beating hard
                case State.Dive:
                    // Nose down, wings tucked; the talons swing forward for the strike.
                    pitch = _yellow ? -5f : divePitch; wings = Hold(_yellow ? 10f : 35f, dt); roll *= 0.3f; break;
                case State.Climb:
                    pitch = cruisePitch - 15f; wings = Flap(7f, 20f, -50f, dt); break;
                case State.Stunned:
                    pitch = 10f; roll = 55f + Mathf.Sin(_stateT * 7f) * 10f; wings = Flap(5f, 10f, -60f, dt); break;
                case State.Falling:
                    pitch = 40f + _stateT * 200f; roll = _stateT * 260f; wings = Hold(-60f, dt); break;
                case State.Dead:
                    pitch = 0f; roll = 80f; wings = Hold(-70f, dt); break;
                default:
                    pitch = cruisePitch;
                    // Glides in long stretches, with a few beats now and then (more when climbing).
                    bool beat = _vel.y > 1.5f || Mathf.Repeat(Time.time + _home.x, 6f) < 1.6f;
                    wings = beat ? Flap(5.5f, 15f, -45f, dt) : Hold(-22f, dt);
                    break;
            }
            _pitch = Mathf.LerpAngle(_pitch, pitch, (_state == State.Dive ? 10f : 4f) * dt);
            if (pose != null) pose.localRotation = Quaternion.Euler(_pitch, 0f, roll);
            BendWings(wings);
        }

        float Flap(float hz, float up, float down, float dt)
        {
            _flap += hz * dt;
            float k = 0.5f + 0.5f * Mathf.Sin(_flap * Mathf.PI * 2f);
            return Mathf.Lerp(down, up, k);
        }

        float Hold(float angle, float dt) => _wingAngle = Mathf.Lerp(_wingAngle, angle, 6f * dt);

        void Tint()
        {
            if (_renderer == null) return;
            Color tint = _baseColour;
            if (_state == State.Windup || _state == State.Dive)
            {
                var c = _yellow ? new Color(1f, 0.85f, 0.15f) : new Color(1f, 0.15f, 0.1f);
                float pulse = 0.55f + 0.25f * Mathf.Sin(Time.time * 18f);
                tint = Color.Lerp(_baseColour, c, pulse);
                _block.SetColor("_EmissionColor", c * 0.6f);
            }
            else _block.SetColor("_EmissionColor", Color.black);
            if (Time.time < _flashUntil) tint = Color.white * 2f;
            _block.SetColor("_BaseColor", tint);
            _renderer.SetPropertyBlock(_block);
        }

        // ------------------------------------------------------------------ wings

        void PrepareWings()
        {
            var mf = GetComponentInChildren<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return;
            _renderer = mf.GetComponent<Renderer>();
            if (_renderer != null && _renderer.sharedMaterial != null && _renderer.sharedMaterial.HasProperty("_BaseColor"))
                _baseColour = _renderer.sharedMaterial.GetColor("_BaseColor");
            if (!mf.sharedMesh.isReadable) { Debug.LogWarning($"[Subject22] {name}: the eagle mesh isn't Read/Write enabled, so its wings can't flap.", this); return; }
            _mesh = Instantiate(mf.sharedMesh);
            _mesh.name = mf.sharedMesh.name + " (flapping)";
            _mesh.MarkDynamic();
            mf.sharedMesh = _mesh;
            _baseV = _mesh.vertices;
            _baseN = _mesh.normals;
            _v = (Vector3[])_baseV.Clone();
            _n = (Vector3[])_baseN.Clone();
            var b = _mesh.bounds;
            float w = b.size.x, cx = b.center.x, py = b.min.y + b.size.y * shoulderHeight;
            _pivotR = new Vector2(cx + w * shoulder, py);
            _pivotL = new Vector2(cx - w * shoulder, py);
            _side = new float[_baseV.Length];
            _weight = new float[_baseV.Length];
            for (int i = 0; i < _baseV.Length; i++)
            {
                float dx = _baseV[i].x - cx;
                float d = Mathf.Abs(dx) - w * shoulder;
                _side[i] = Mathf.Sign(dx);
                // Soft at the shoulder, a little extra bend towards the tip.
                _weight[i] = Mathf.SmoothStep(0f, 1f, d / (w * 0.1f)) + 0.35f * Mathf.SmoothStep(0f, 1f, (d - w * 0.2f) / (w * 0.25f));
            }
            // The flapping mesh moves well outside its rest bounds.
            var big = b;
            big.Expand(new Vector3(0f, b.size.x, b.size.y));
            _mesh.bounds = big;
        }

        void BendWings(float angle)
        {
            _wingAngle = angle;
            if (_mesh == null || _renderer == null || !_renderer.isVisible) return;
            if (_player != null && (_player.position - _pos).sqrMagnitude > 120f * 120f) return;
            // Relative to the rest pose (wings raised about 40 degrees).
            float rest = 40f;
            float rel = (angle - rest) * Mathf.Deg2Rad;
            for (int i = 0; i < _baseV.Length; i++)
            {
                float wgt = _weight[i];
                if (wgt <= 0.0001f) { _v[i] = _baseV[i]; _n[i] = _baseN[i]; continue; }
                float a = rel * wgt * _side[i];
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                var p = _side[i] > 0f ? _pivotR : _pivotL;
                var v = _baseV[i];
                float x = v.x - p.x, y = v.y - p.y;
                _v[i] = new Vector3(p.x + x * c - y * s, p.y + x * s + y * c, v.z);
                var n = _baseN[i];
                _n[i] = new Vector3(n.x * c - n.y * s, n.x * s + n.y * c, n.z);
            }
            _mesh.vertices = _v;
            _mesh.normals = _n;
        }

        // ------------------------------------------------------------------ sound

        void Call(AnimalCall call, float volume) => Play(AnimalVoices.Get(AnimalKind.Eagle, call), 1f, volume);

        void Play(AudioClip clip, float pitch, float volume)
        {
            if (clip == null || _audio == null) return;
            _audio.pitch = pitch * UnityEngine.Random.Range(0.94f, 1.06f);
            _audio.PlayOneShot(clip, volume);
        }

        // ------------------------------------------------------------------ health bar

        void OnGUI()
        {
            if (WorldMap.IsOpen || !Alive) return;
            bool engaged = _state == State.Hunt || _state == State.Windup || _state == State.Dive || _state == State.Climb || _state == State.Stunned;
            if (!engaged && Time.time > _shownUntil) return;
            var cam = Camera.main;
            if (cam == null) return;
            var sp = cam.WorldToScreenPoint(_pos + Vector3.up * 1.4f);
            if (sp.z <= 0f || sp.z > 70f) return;
            float bw = 80f, frac = Mathf.Clamp01(_health / maxHealth);
            var r = new Rect(sp.x - bw * 0.5f, Screen.height - sp.y, bw, 6f);
            Fill(new Rect(r.x - 1f, r.y - 1f, r.width + 2f, r.height + 2f), new Color(0f, 0f, 0f, 0.7f));
            Fill(new Rect(r.x, r.y, r.width * frac, r.height), new Color(0.8f, 0.15f, 0.1f, 0.95f));
        }

        static void Fill(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }
    }
}
