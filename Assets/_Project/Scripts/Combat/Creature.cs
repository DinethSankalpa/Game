using System;
using System.Collections.Generic;
using Subject22.Interaction;
using Subject22.Items;
using Subject22.Player;
using Subject22.Story;
using Subject22.UI;
using Subject22.World;
using UnityEngine;

namespace Subject22.Combat
{
    /// <summary>
    /// A mutated animal that fights (TODO A1, A2, F3). States: idle (wanders near home) → notice (growls and turns)
    /// → chase → attack (wind-up with a yellow or red highlight, strike, recovery) → hurt / stagger → dead.
    /// It gives up and walks home, healed, when led too far away or when the player dies.
    ///
    /// Movement is simple steering over whatever is underneath (terrain, rock, floors): no navigation mesh. It
    /// won't step off drops, climb walls or wade into deep water. The model's root is moved; its pose (bob, lean,
    /// lunge, fall) is drawn on top (TODO A3 adds leg motion).
    ///
    /// The GDD's radiation aura hurts the player near an awake creature: 1 HP/s within auraRange, 3 HP/s in melee.
    /// Dormant until its act (act gates off with O wakes every creature). Dead, it can be searched (hold E) for loot.
    /// Added to the Creature_* models by Subject 22 > Build Steps > 8, which holds the stats table.
    /// </summary>
    public class Creature : MonoBehaviour, IDamageable, IInteractable, IHasHead
    {
        [Serializable]
        public struct Loot
        {
            public ItemDefinition item;
            public int amount;
        }

        [SerializeField] string displayName = "Mutated animal";
        [SerializeField] float maxHealth = 120f;
        [SerializeField] bool boss;
        [SerializeField] List<CreatureMove> moves = new List<CreatureMove>();
        [SerializeField] float walkSpeed = 1.6f;
        [SerializeField] float runSpeed = 6f;
        [SerializeField] float turnSpeed = 320f;
        [SerializeField] float noticeRange = 16f;
        [Tooltip("Notices the player this close even without a line of sight.")]
        [SerializeField] float hearRange = 9f;
        [Tooltip("Walks home when the player leads it this far from home.")]
        [SerializeField] float leashRange = 40f;
        [SerializeField, Range(1, 7)] int activeFromAct = 1;
        [Tooltip("Story flag set when it dies (for the act state machine).")]
        [SerializeField] string killedFlag = "";
        [SerializeField] List<Loot> loot = new List<Loot>();
        [Tooltip("The model's own rotation (some are exported lying down); the creature turns on top of it.")]
        [SerializeField] Quaternion modelRotation = Quaternion.identity;
        [SerializeField] float auraRange = 7f;
        [SerializeField] float auraCloseRange = 2.6f;

        /// <summary>Raised when a creature dies (for XP, U3).</summary>
        public static event Action<Creature> Killed;
        static readonly List<Creature> Active = new List<Creature>();
        public static IReadOnlyList<Creature> All => Active;

        enum State { Dormant, Idle, Notice, Chase, Attack, Recover, Stagger, Return, Dead }

        State _state = State.Idle;
        float _stateT;
        float _health;
        Vector3 _home;
        float _homeYaw;
        Vector3 _pos;          // logical position: feet on the ground
        float _yaw;
        float _footOffset;     // root height above the ground it stands on
        float _height, _halfLength, _halfWidth;
        Vector3 _wanderTo;
        float _nextWander;
        Transform _player;
        FirstPersonController _fpc;
        Survivor _survivor;
        Collider[] _own;
        Renderer[] _renderers;
        MaterialPropertyBlock _block;
        Color[][] _baseColours;
        Light _glow;
        AudioSource _audio;
        AnimalKind _kind;
        LegMotion _legs;
        float _nextCall, _hurtCallAt;
        GameObject _fx;

        // Attacking.
        int _move = -1;
        int _strikesLeft;
        bool _struck;
        Vector3 _lungeFrom, _lungeDir;
        float _lungeDone;
        readonly Dictionary<int, float> _readyAt = new Dictionary<int, float>();
        float _flashUntil;
        float _flinchAt = -10f, _flinchSize;
        Vector3 _flinchDir;
        float _auraDamage, _auraTick;
        float _unreachableFor;
        bool _looted;
        float _deathT;
        float _shownUntil;
        GUIStyle _nameStyle;
        float _backoffUntil, _nextBackoff;
        Vector3 _backoffDir;
        float _awareness;        // 0..1: how close it is to noticing the player (the detection meter)
        float _trailHealth = -1f; // the boss bar's pale "recent damage" trail
        static Texture2D _arcTex;

        public string DisplayName => displayName;
        public float MaxHealth => maxHealth;
        public float Health => _health;
        public bool Boss => boss;
        public bool Alive => _state != State.Dead;
        public IReadOnlyList<CreatureMove> Moves => moves;
        public int ActiveFromAct => activeFromAct;
        public string KilledFlag => killedFlag;
        public IReadOnlyList<Loot> LootTable => loot;
        public float RunSpeed => runSpeed;
        public Quaternion ModelRotation => modelRotation;
        bool Engaged => _state == State.Notice || _state == State.Chase || _state == State.Attack || _state == State.Recover || _state == State.Stagger;
        public bool AwakeNow => !ActGate.Enforced || ActGate.ActReached(activeFromAct);

        public void Configure(string name, float health, bool isBoss, List<CreatureMove> moveset, float walk, float run,
                              float notice, int act, string flag, List<Loot> drops, Quaternion modelRot)
        {
            displayName = name;
            maxHealth = health;
            boss = isBoss;
            moves = moveset;
            walkSpeed = walk;
            runSpeed = run;
            noticeRange = notice;
            activeFromAct = act;
            killedFlag = flag;
            loot = drops;
            modelRotation = modelRot;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetForPlayMode() { Killed = null; _auraTaught = false; }

        static bool _auraTaught;
        bool _sleepTaught;   // each animal says once why it's asleep (a shared flag left later animals silent)

        void OnEnable() { if (!Active.Contains(this)) Active.Add(this); }
        void OnDisable() => Active.Remove(this);

        void Awake()
        {
            _health = maxHealth;
            _own = GetComponentsInChildren<Collider>(true);
            var box = GetComponent<BoxCollider>();
            var b = box != null ? box.bounds : new Bounds(transform.position, Vector3.one);
            _height = b.size.y;
            _halfLength = Mathf.Max(b.extents.x, b.extents.z);
            _halfWidth = Mathf.Min(b.extents.x, b.extents.z);
            _yaw = (transform.rotation * Quaternion.Inverse(modelRotation)).eulerAngles.y;
            _homeYaw = _yaw;
            _footOffset = GroundAt(transform.position, out float g) ? transform.position.y - g : 0f;
            _pos = transform.position - Vector3.up * _footOffset;
            _home = _pos;
            _fx = transform.Find("MutationFX")?.gameObject;
            _legs = GetComponent<LegMotion>();

            var list = new List<Renderer>();
            foreach (var r in GetComponentsInChildren<Renderer>())
                if (!(r is ParticleSystemRenderer)) list.Add(r);
            _renderers = list.ToArray();
            _baseColours = new Color[_renderers.Length][];
            for (int i = 0; i < _renderers.Length; i++)
            {
                var mats = _renderers[i].sharedMaterials;
                _baseColours[i] = new Color[mats.Length];
                for (int m = 0; m < mats.Length; m++)
                    _baseColours[i][m] = mats[m] != null && mats[m].HasProperty("_BaseColor") ? mats[m].GetColor("_BaseColor") : Color.white;
            }
            _block = new MaterialPropertyBlock();

            var lg = new GameObject("Telegraph_Light");
            lg.transform.SetParent(transform, false);
            lg.transform.position = transform.position + Vector3.up * _height * 0.7f;
            _glow = lg.AddComponent<Light>();
            _glow.type = LightType.Point;
            _glow.range = Mathf.Max(3f, _halfLength * 3f);
            _glow.intensity = 0f;
            _glow.shadows = LightShadows.None;
            _glow.enabled = false;

            _kind = AnimalVoices.KindOf(displayName + " " + name);
            _audio = gameObject.AddComponent<AudioSource>();
            _audio.spatialBlend = 1f;
            _audio.dopplerLevel = 0f;
            // Linear fall-off: loud up close and still heard across a clearing (a wolf's howl carries further).
            _audio.rolloffMode = AudioRolloffMode.Linear;
            _audio.minDistance = 3f;
            _audio.maxDistance = _kind == AnimalKind.Wolf || boss ? 90f : 60f;
            _audio.playOnAwake = false;
            _nextCall = Time.time + UnityEngine.Random.Range(2f, 8f);
        }

        void Start()
        {
            _fpc = FindAnyObjectByType<FirstPersonController>();
            if (_fpc != null)
            {
                _player = _fpc.transform;
                _survivor = _fpc.GetComponent<Survivor>();
                if (_survivor != null) _survivor.Recovered += ResetAfterPlayerDeath;
            }
            if (!string.IsNullOrEmpty(killedFlag) && StoryState.Has(killedFlag)) DieQuietly();
        }

        void OnDestroy() { if (_survivor != null) _survivor.Recovered -= ResetAfterPlayerDeath; }

        // ------------------------------------------------------------------ the brain

        void Update()
        {
            float dt = Time.deltaTime;
            _stateT += dt;
            if (_state != State.Dead && !AwakeNow && _state != State.Dormant) Go(State.Dormant);

            switch (_state)
            {
                case State.Dormant:
                    if (AwakeNow) { Go(State.Idle); break; }
                    // Testing aid: say why it's ignoring you (the act gates normally keep you out of its place).
                    if (!_sleepTaught && _player != null && Flat(_player.position - _pos).magnitude < 14f)
                    {
                        _sleepTaught = true;
                        ScreenUI.Hint($"(Testing) This {displayName.ToLowerInvariant()} sleeps until Act {activeFromAct}. Press O to wake every animal.", 5f);
                    }
                    break;
                case State.Idle: UpdateIdle(); break;
                case State.Notice:
                    TurnTowards(_player.position, dt);
                    if (_stateT > 0.7f) Go(State.Chase);
                    break;
                case State.Chase: UpdateChase(dt); break;
                case State.Attack: UpdateAttack(dt); break;
                case State.Recover:
                    TurnTowards(_player.position, dt * 0.5f);
                    if (_stateT > CurrentMove.recovery) Go(State.Chase);
                    break;
                case State.Stagger:
                    if (_stateT > _staggerFor) Go(State.Chase);
                    break;
                case State.Return: UpdateReturn(dt); break;
                case State.Dead:
                    _deathT += dt;
                    break;
            }

            if (Time.time < _backoffUntil && _state != State.Dead) StepTo(_pos + _backoffDir * 4f * dt);   // reel back (won't step off drops)
            UpdateAura(dt);
            UpdateTelegraph();
            Pose();
            DriveLegs(dt);
        }

        /// <summary>A3: the legs follow how fast it moves and what it's doing (LegMotion).</summary>
        void DriveLegs(float dt)
        {
            if (_legs == null) return;
            bool attacking = _state == State.Attack && _move >= 0;
            float windup = attacking && !_struck ? Mathf.Clamp01(_stateT / Mathf.Max(0.05f, Windup)) : 0f;
            bool paw = attacking && CurrentMove.name != null && CurrentMove.name.IndexOf("paw", StringComparison.OrdinalIgnoreCase) >= 0;
            try { _legs.Drive(runSpeed, windup, paw, attacking && _struck, _state == State.Dead, dt); }
            catch (Exception e)
            {
                // Leg motion is looks only: never let it stop the animal.
                Debug.LogException(e, this);
                _legs = null;
            }
        }

        void Go(State s)
        {
            if (s == State.Notice || s == State.Chase) _awareness = 1f;
            if (s == State.Idle || s == State.Return) _awareness = 0f;
            if (s == State.Notice)
            {
                Call(AnimalCall.Alert, 1f);
                _nextCall = Time.time + UnityEngine.Random.Range(2.5f, 4f);
                if (PlayerCombat.Instance != null) PlayerCombat.Instance.TeachControlsOnce();
            }
            if (s == State.Idle) _nextWander = Time.time + UnityEngine.Random.Range(2f, 5f);
            _state = s;
            _stateT = 0f;
        }

        CreatureMove CurrentMove => _move >= 0 && _move < moves.Count ? moves[_move] : default;

        void UpdateIdle()
        {
            if (_player == null) return;
            // Detection meter: seeing the player fills it (faster when close, slower when crouched or prone),
            // losing sight drains it. Full = it notices you.
            if (CanSeePlayer(noticeRange))
            {
                float d = Flat(_player.position - _pos).magnitude;
                float rate = 0.4f + 1.6f * Mathf.Clamp01(1f - d / Mathf.Max(1f, noticeRange));
                var fpc = _player.GetComponent<FirstPersonController>();
                if (fpc != null && (fpc.IsCrouching || fpc.IsProne)) rate *= 0.5f;
                _awareness = Mathf.Min(1f, _awareness + rate * Time.deltaTime);
                if (_awareness >= 1f) { Go(State.Notice); return; }
            }
            else _awareness = Mathf.Max(0f, _awareness - 0.35f * Time.deltaTime);
            // Now and then a growl, grunt or (wolves) a howl, so you hear it before you see it.
            if (Time.time >= _nextCall)
            {
                _nextCall = Time.time + (_kind == AnimalKind.Wolf ? UnityEngine.Random.Range(14f, 26f) : UnityEngine.Random.Range(7f, 14f));
                // The bear stays silent until it strikes: its ambush at the cave exit must be a surprise.
                if (!(boss && _kind == AnimalKind.Bear) && (_player.position - _pos).sqrMagnitude < _audio.maxDistance * _audio.maxDistance) Call(AnimalCall.Idle, 0.7f);
            }
            if (Time.time >= _nextWander)
            {
                var r = UnityEngine.Random.insideUnitCircle * 4f;
                _wanderTo = _home + new Vector3(r.x, 0f, r.y);
                _nextWander = Time.time + UnityEngine.Random.Range(4f, 9f);
            }
            if ((Flat(_wanderTo - _pos)).sqrMagnitude > 0.3f) MoveTowards(_wanderTo, walkSpeed, Time.deltaTime);
        }

        void UpdateChase(float dt)
        {
            if (_player == null) return;
            var to = Flat(_player.position - _pos);
            float dist = to.magnitude;
            if (Flat(_player.position - _home).magnitude > leashRange || Flat(_pos - _home).magnitude > leashRange + 5f) { Go(State.Return); return; }

            // The player is swimming, climbing or up where it can't reach: give up after a while.
            bool unreachable = _fpc != null && _fpc.MovementSuspended && dist > ReachOf(1.6f) + 1f;
            _unreachableFor = unreachable ? _unreachableFor + dt : 0f;
            if (_unreachableFor > 6f) { _unreachableFor = 0f; Go(State.Return); return; }

            if (Time.time >= _nextCall)
            {
                _nextCall = Time.time + UnityEngine.Random.Range(1.8f, 3.5f);
                Call(AnimalCall.Chase, 0.8f);
            }

            int pick = PickMove(dist);
            float facing = Vector3.Angle(Forward, to);
            if (pick >= 0 && facing < 35f) { BeginAttack(pick); return; }

            float stopAt = ReachOf(ShortestRange()) * 0.75f;
            if (dist > stopAt) MoveTowards(_player.position, runSpeed, dt);
            else TurnTowards(_player.position, dt);
        }

        void UpdateReturn(float dt)
        {
            if (Flat(_home - _pos).magnitude < 0.8f || _stateT > 25f)
            {
                _pos = _home;
                _health = maxHealth;
                Go(State.Idle);
                return;
            }
            MoveTowards(_home, walkSpeed * 1.6f, dt);
            // Seen again on the way home, close by: back to the fight.
            if (_stateT > 3f && _player != null && CanSeePlayer(noticeRange * 0.5f) && Flat(_player.position - _home).magnitude < leashRange * 0.8f)
                Go(State.Chase);
        }

        // ------------------------------------------------------------------ attacks

        float _staggerFor;

        int PickMove(float dist)
        {
            float total = 0f;
            for (int i = 0; i < moves.Count; i++) if (Usable(i, dist)) total += Mathf.Max(0.01f, moves[i].weight);
            if (total <= 0f) return -1;
            float roll = UnityEngine.Random.value * total;
            for (int i = 0; i < moves.Count; i++)
            {
                if (!Usable(i, dist)) continue;
                roll -= Mathf.Max(0.01f, moves[i].weight);
                if (roll <= 0f) return i;
            }
            return -1;
        }

        bool Usable(int i, float dist)
        {
            var m = moves[i];
            if (_readyAt.TryGetValue(i, out float t) && Time.time < t) return false;
            return dist <= ReachOf(m.range) && (m.minRange <= 0f || dist >= ReachOf(m.minRange));
        }

        /// <summary>A move's range counts from the creature's front, not its middle.</summary>
        float ReachOf(float range) => range + _halfLength;

        float ShortestRange()
        {
            float best = 2f;
            bool any = false;
            foreach (var m in moves) if (m.minRange <= 0f && (!any || m.range < best)) { best = m.range; any = true; }
            return best;
        }

        void BeginAttack(int move)
        {
            _move = move;
            _strikesLeft = moves[move].repeats;
            _struck = false;
            Go(State.Attack);
            // The wind-up snarl is the sound cue to parry or dodge (deeper for a red, unblockable move).
            Call(AnimalCall.Snarl, 1f, moves[move].telegraph == Telegraph.Red ? 0.88f : 1.05f);
            _nextCall = Time.time + UnityEngine.Random.Range(2f, 3.5f);
            if (PlayerCombat.Instance != null) PlayerCombat.Instance.WarnIncoming(moves[move].telegraph, moves[move].windup);
        }

        float Windup => _strikesLeft < CurrentMove.repeats ? Mathf.Min(0.35f, CurrentMove.windup) : CurrentMove.windup;

        void UpdateAttack(float dt)
        {
            var m = CurrentMove;
            float windup = Windup;
            if (!_struck)
            {
                // Tracks the player through most of the wind-up, then commits: that's the moment to dodge.
                if (_stateT < windup * 0.7f) TurnTowards(_player.position, dt * 1.5f);
                if (_stateT >= windup)
                {
                    _struck = true;
                    _lungeFrom = _pos;
                    _lungeDir = Forward;
                    _lungeDone = 0f;
                    Play(CombatSounds.Bite, _kind == AnimalKind.Bear ? 0.7f : _kind == AnimalKind.Dog ? 1.2f : 1f, 1f);
                }
                return;
            }

            // The strike: a quick lunge, and the hit lands when it arrives.
            float strikeTime = Mathf.Max(0.16f, m.lunge / 16f);   // a long charge takes its time (16 m/s)
            float t = _stateT - windup;
            if (_lungeDone < 1f)
            {
                float k = Mathf.Clamp01(t / strikeTime);
                var target = _lungeFrom + _lungeDir * m.lunge * k;
                // Stop at the player, at walls and at drops.
                float toPlayer = Flat(_player.position - _pos).magnitude;
                if (toPlayer > _halfLength + 0.5f) StepTo(target);
                _lungeDone = k;
                if (k >= 1f) LandHit(m);
                return;
            }

            if (t > strikeTime + 0.05f)
            {
                if (_strikesLeft > 0)
                {
                    _strikesLeft--;
                    _struck = false;
                    _stateT = 0f;
                    if (PlayerCombat.Instance != null) PlayerCombat.Instance.WarnIncoming(m.telegraph, Windup);
                    return;
                }
                _readyAt[_move] = Time.time + m.cooldown;
                Go(State.Recover);
            }
        }

        void LandHit(CreatureMove m)
        {
            if (_player == null || PlayerCombat.Instance == null) return;
            var to = Flat(_player.position - _pos);
            bool inReach = to.magnitude <= _halfLength + Mathf.Max(1.3f, m.range - m.lunge) + 0.4f;
            bool inFront = Vector3.Angle(Forward, to) < 70f;
            bool sameLevel = Mathf.Abs(_player.position.y - _pos.y) < _height + 1f;
            if (!inReach || !inFront || !sameLevel) return;
            var outcome = PlayerCombat.Instance.ReceiveAttack(m.telegraph, m.damage, transform.position, $"the {displayName.ToLowerInvariant()} killed you");
            if (outcome == AttackOutcome.Parried) Stagger(boss ? 1.4f : 1.8f);
        }

        void Stagger(float seconds)
        {
            _staggerFor = seconds;
            _strikesLeft = 0;
            if (_move >= 0) _readyAt[_move] = Time.time + CurrentMove.cooldown;
            Go(State.Stagger);
        }

        // ------------------------------------------------------------------ being hit

        public void TakeHit(PlayerHit hit)
        {
            if (_state == State.Dead) return;
            float dmg = hit.damage * (_state == State.Stagger ? 1.5f : 1f);
            if (Subject22.Settings.DevMode.OneHitKill) dmg = Mathf.Max(dmg, _health);   // developer mode
            _health -= dmg;
            _flashUntil = Time.time + 0.12f;
            _shownUntil = Time.time + 8f;
            if (_health <= 0f) { Die(); return; }
            // F5 hit reaction: a jolt away from the blow, smaller for the bosses.
            _flinchAt = Time.time;
            _flinchDir = Flat(hit.direction).normalized;
            _flinchSize = (hit.heavy || hit.headshot ? 1f : 0.6f) * (boss ? 0.45f : 1f);
            if (Time.time >= _hurtCallAt) { _hurtCallAt = Time.time + 0.6f; Call(AnimalCall.Hurt, 0.9f); }

            if (_state == State.Idle || _state == State.Dormant || _state == State.Return || _state == State.Notice)
            {
                if (_state == State.Dormant) return;   // not its act yet: the gates are on, so this is a test hit
                Go(State.Chase);
                if (PlayerCombat.Instance != null) PlayerCombat.Instance.TeachControlsOnce();
                return;
            }
            // Heavy hits stagger (the bosses shrug off all but a heavy hit in their recovery).
            if (hit.heavy && (!boss || _state == State.Recover)) Stagger(boss ? 0.9f : 0.8f);
            // A boss reels back a couple of metres after a hit (at most every 2.5 s), giving the player room to reposition.
            if (boss && Time.time >= _nextBackoff && _player != null)
            {
                _nextBackoff = Time.time + 2.5f;
                _backoffUntil = Time.time + 0.5f;
                var away = _pos - _player.position; away.y = 0f;
                _backoffDir = away.sqrMagnitude > 0.01f ? away.normalized : -transform.forward;
                if (_state == State.Attack || _state == State.Chase) Stagger(0.6f);
            }
        }

        /// <summary>The front of the body, upper half (F4 headshots).</summary>
        public bool IsHead(Vector3 point)
        {
            var d = point - _pos;
            float ahead = Vector3.Dot(d, Quaternion.Euler(0f, _yaw, 0f) * Vector3.forward);
            return ahead > _halfLength * 0.5f && d.y > _height * 0.4f;
        }

        void Die()
        {
            _health = 0f;
            Go(State.Dead);
            _deathT = 0f;
            if (_fx != null) _fx.SetActive(false);
            if (!string.IsNullOrEmpty(killedFlag)) StoryState.Set(killedFlag);
            if (_audio != null) _audio.Stop();   // a long howl or bark mustn't play on after it dies
            // No death cry (playtest: the generated yelp sounded wrong); it just drops.
            ScreenUI.Hint($"{displayName} is dead.", 3f);
            Killed?.Invoke(this);
        }

        /// <summary>A save was loaded after this animal started: if its killed flag is now set, lie dead.</summary>
        public void RestoreFromSave()
        {
            if (_state != State.Dead && !string.IsNullOrEmpty(killedFlag) && StoryState.Has(killedFlag)) DieQuietly();
        }

        /// <summary>Already killed in a loaded save: lie there, searched or not.</summary>
        void DieQuietly()
        {
            _health = 0f;
            _state = State.Dead;
            _deathT = 10f;
            if (_fx != null) _fx.SetActive(false);
        }

        void ResetAfterPlayerDeath()
        {
            if (_state == State.Dead) return;
            _pos = _home;
            _yaw = _homeYaw;
            _health = maxHealth;
            _readyAt.Clear();
            _shownUntil = 0f;      // no red alert or boss bar left on screen after the player respawns
            _awareness = 0f;
            _trailHealth = -1f;
            _backoffUntil = 0f;
            Go(AwakeNow ? State.Idle : State.Dormant);
        }

        // ------------------------------------------------------------------ searching the body

        /// <summary>A quick tap for an ordinary body; a long press when it carries something the story needs
        /// (a unique item, e.g. the white wolf's rusty sword).</summary>
        public float HoldDuration
        {
            get
            {
                foreach (var l in loot) if (l.item != null && l.item.IsUnique) return 0.75f;
                return 0f;
            }
        }
        public string GetPrompt(PlayerInteractor interactor) => _state == State.Dead && !_looted ? $"Search the {displayName.ToLowerInvariant()}" : "";
        public bool CanInteract(PlayerInteractor interactor) => _state == State.Dead && !_looted;

        public void Interact(PlayerInteractor interactor)
        {
            if (!CanInteract(interactor)) return;
            _looted = true;
            var inv = interactor.GetComponent<Inventory>();
            var got = new List<string>();
            if (inv != null)
                foreach (var l in loot)
                    if (l.item != null && l.amount > 0 && inv.Add(l.item, l.amount) > 0) got.Add(l.item.Describe(l.amount));
            ScreenUI.Hint(got.Count > 0 ? "Found: " + string.Join(", ", got) : "Nothing useful.", 3f);
        }

        // ------------------------------------------------------------------ the radiation aura

        void UpdateAura(float dt)
        {
            if (_state == State.Dead || _state == State.Dormant || _player == null || _survivor == null) return;
            float d = Flat(_player.position - _pos).magnitude - _halfLength;
            if (Mathf.Abs(_player.position.y - _pos.y) > 6f) d = float.MaxValue;
            float rate = d < auraCloseRange ? 3f : d < auraRange ? 1f : 0f;
            _auraDamage += rate * dt;
            _auraTick += dt;
            if (_auraTick >= 1f)
            {
                _auraTick = 0f;
                if (_auraDamage > 0.01f)
                {
                    _survivor.Damage(_auraDamage, $"the {displayName.ToLowerInvariant()}'s radiation poisoned you");
                    if (!_auraTaught)
                    {
                        _auraTaught = true;
                        ScreenUI.Hint($"The {displayName.ToLowerInvariant()} gives off radiation: it hurts within a few metres, more up close.", 5f);
                    }
                }
                _auraDamage = 0f;
            }
        }

        // ------------------------------------------------------------------ moving

        Vector3 Forward => Quaternion.Euler(0f, _yaw, 0f) * Vector3.forward;

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        void TurnTowards(Vector3 target, float dt)
        {
            var to = Flat(target - _pos);
            if (to.sqrMagnitude < 0.01f) return;
            float want = Quaternion.LookRotation(to).eulerAngles.y;
            _yaw = Mathf.MoveTowardsAngle(_yaw, want, turnSpeed * dt);
        }

        /// <summary>Turn and step towards a point, steering round obstacles; false when every way is blocked.</summary>
        bool MoveTowards(Vector3 target, float speed, float dt)
        {
            TurnTowards(target, dt);
            var to = Flat(target - _pos);
            if (to.sqrMagnitude < 0.0001f) return true;
            float step = Mathf.Min(speed * dt, to.magnitude);
            // Only walk once roughly facing the way (animals turn, they don't strafe).
            if (Vector3.Angle(Forward, to) > 60f) return true;
            foreach (float angle in new[] { 0f, 30f, -30f, 60f, -60f, 90f, -90f })
            {
                var dir = Quaternion.Euler(0f, angle, 0f) * to.normalized;
                if (StepTo(_pos + dir * step)) return true;
            }
            return false;
        }

        /// <summary>Move to a point if there's ground there at about the same height, no wall and no deep water.</summary>
        bool StepTo(Vector3 next)
        {
            var dir = Flat(next - _pos);
            float len = dir.magnitude;
            if (len < 0.0001f) return true;
            dir /= len;
            // Wall check at knee and chest height.
            foreach (float h in new[] { 0.45f, 0.75f })
            {
                var from = _pos + Vector3.up * (_height * h);
                foreach (var hit in Physics.SphereCastAll(from, Mathf.Max(0.15f, _halfWidth * 0.6f), dir, len + _halfLength, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (IsOwn(hit.collider) || hit.collider.GetComponentInParent<FirstPersonController>() != null) continue;
                    if (hit.collider is TerrainCollider && hit.normal.y > 0.6f) continue;   // a slope, not a wall
                    if (hit.distance <= 0f) continue;
                    return false;
                }
            }
            if (!GroundAt(next, out float g)) return false;
            if (Mathf.Abs(g - _pos.y) > Mathf.Max(0.6f, len * 1.2f + 0.35f)) return false;   // a drop or a ledge
            if (WaterVolume.TryGetSurface(new Vector3(next.x, g + 0.4f, next.z), out _)) return false;
            _pos = new Vector3(next.x, g, next.z);
            return true;
        }

        bool GroundAt(Vector3 p, out float y)
        {
            y = p.y;
            bool found = false;
            foreach (var h in Physics.RaycastAll(new Vector3(p.x, p.y + 1.5f, p.z), Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (IsOwn(h.collider) || h.collider.GetComponentInParent<FirstPersonController>() != null) continue;
                if (h.normal.y < 0.45f) continue;
                if (!found || h.point.y > y) { y = h.point.y; found = true; }
            }
            return found;
        }

        bool IsOwn(Collider c)
        {
            if (_own == null) return false;
            foreach (var o in _own) if (o == c) return true;
            return false;
        }

        bool CanSeePlayer(float range)
        {
            if (_player == null) return false;
            var eye = _pos + Vector3.up * _height * 0.8f;
            var chest = _player.position + Vector3.up * 1.2f;
            if ((chest - eye).sqrMagnitude > range * range) return false;
            // Close by it hears or smells you, round corners and through fences.
            if ((chest - eye).sqrMagnitude < hearRange * hearRange) return true;
            foreach (var h in Physics.RaycastAll(eye, chest - eye, (chest - eye).magnitude, ~(1 << 2), QueryTriggerInteraction.Ignore))
            {
                if (IsOwn(h.collider) || h.collider.GetComponentInParent<FirstPersonController>() != null) continue;
                return false;
            }
            return true;
        }

        // ------------------------------------------------------------------ looks

        /// <summary>Bob while moving, crouch in the wind-up, lunge forward, rear back when staggered, roll over dead.</summary>
        void Pose()
        {
            float pitch = 0f, roll = 0f, bob = 0f;
            switch (_state)
            {
                case State.Chase:
                case State.Return:
                    bob = Mathf.Abs(Mathf.Sin(Time.time * (_state == State.Chase ? 11f : 6f))) * _height * 0.04f;
                    pitch = _state == State.Chase ? 4f : 0f;
                    break;
                case State.Idle:
                    bob = Mathf.Sin(Time.time * 1.7f) * _height * 0.01f;
                    break;
                case State.Notice:
                    pitch = -6f * Mathf.Sin(Mathf.Clamp01(_stateT / 0.7f) * Mathf.PI);
                    break;
                case State.Attack:
                    if (!_struck) { pitch = -10f * Mathf.Clamp01(_stateT / Mathf.Max(0.05f, Windup)); bob = -_height * 0.05f * Mathf.Clamp01(_stateT / Mathf.Max(0.05f, Windup)); }
                    else pitch = 12f * (1f - Mathf.Clamp01((_stateT - Windup) / 0.3f));
                    break;
                case State.Stagger:
                    pitch = -14f * Mathf.Sin(Mathf.Clamp01(_stateT / _staggerFor) * Mathf.PI);
                    roll = Mathf.Sin(_stateT * 18f) * 6f * (1f - Mathf.Clamp01(_stateT / _staggerFor));
                    break;
                case State.Dead:
                    roll = 82f * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_deathT / 0.7f));
                    break;
            }
            // F5: the hit jolt, on top of the state's pose (it doesn't move the creature's real position).
            float jolt = _state == State.Dead ? 0f : 1f - Mathf.Clamp01((Time.time - _flinchAt) / 0.28f);
            Vector3 push = Vector3.zero;
            if (jolt > 0f)
            {
                jolt *= jolt * _flinchSize;
                pitch -= 9f * jolt;
                push = _flinchDir * (0.18f * jolt);
                if (Vector3.Dot(_flinchDir, Quaternion.Euler(0f, _yaw, 0f) * Vector3.right) > 0f) roll -= 6f * jolt; else roll += 6f * jolt;
            }
            transform.position = _pos + push + Vector3.up * (_footOffset + bob);
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f) * Quaternion.Euler(pitch, 0f, roll) * modelRotation;
            if (_state == State.Dead) RestOnGround(Mathf.Clamp01(_deathT / 0.7f));
        }

        /// <summary>
        /// Dead, it rolls onto its side round its feet, which swung the far side of a wide body (the bear) under the
        /// ground (playtest). Lift it so the lowest corner of its body box lies on the ground, a little sunk in.
        /// </summary>
        void RestOnGround(float k)
        {
            var box = GetComponent<BoxCollider>();
            if (box == null || k <= 0f) return;
            Vector3 c = box.center, e = box.size * 0.5f;
            float low = float.MaxValue;
            for (int i = 0; i < 8; i++)
            {
                var corner = c + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z);
                low = Mathf.Min(low, transform.TransformPoint(corner).y);
            }
            transform.position += Vector3.up * ((_pos.y + 0.04f - low) * k);   // _pos is on the ground it stood on
        }

        void UpdateTelegraph()
        {
            bool winding = _state == State.Attack && !_struck;
            float pulse = 0f;
            Color tint = Color.white;
            if (winding)
            {
                float k = Mathf.Clamp01(_stateT / Mathf.Max(0.05f, Windup));
                pulse = 0.35f + 0.65f * k * (0.75f + 0.25f * Mathf.Sin(Time.time * 30f));
                tint = CurrentMove.telegraph == Telegraph.Red ? new Color(1f, 0.12f, 0.08f) : new Color(1f, 0.82f, 0.1f);
            }
            bool flash = Time.time < _flashUntil;
            _glow.enabled = winding;
            if (winding) { _glow.color = tint; _glow.intensity = 6f * pulse; }

            for (int i = 0; i < _renderers.Length; i++)
            {
                var r = _renderers[i];
                if (r == null) continue;
                for (int m = 0; m < _baseColours[i].Length; m++)
                {
                    if (!winding && !flash) { r.SetPropertyBlock(null, m); continue; }
                    var c = _baseColours[i][m];
                    c = flash ? Color.Lerp(c, Color.white, 0.8f) : Color.Lerp(c, tint, pulse * 0.75f);
                    r.GetPropertyBlock(_block, m);
                    _block.SetColor("_BaseColor", c);
                    _block.SetColor("_EmissionColor", flash ? Color.white * 0.6f : tint * pulse * 1.5f);
                    r.SetPropertyBlock(_block, m);
                }
            }
        }

        /// <summary>One of its calls (AnimalVoices); smaller animals of a kind sound a little higher.</summary>
        void Call(AnimalCall call, float volume, float pitch = 1f)
        {
            if (_kind == AnimalKind.Dog && _height > 1.2f) pitch *= 0.85f;
            if (_kind == AnimalKind.Wolf && boss) pitch *= 0.85f;
            Play(AnimalVoices.Get(_kind, call), pitch, volume);
        }

        void Play(AudioClip clip, float pitch, float volume)
        {
            if (clip == null || _audio == null) return;
            _audio.pitch = pitch * UnityEngine.Random.Range(0.93f, 1.07f);
            _audio.PlayOneShot(clip, volume);
        }

        // ------------------------------------------------------------------ health bar

        void OnGUI()
        {
            if (WorldMap.IsOpen || _state == State.Dead || _state == State.Dormant) return;
            if (Subject22.UI.InventoryWheel.AnyOpen) return;
            _nameStyle ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            float frac = Mathf.Clamp01(_health / maxHealth);
            if (_trailHealth < 0f || _trailHealth < frac) _trailHealth = frac;
            _trailHealth = Mathf.MoveTowards(_trailHealth, frac, Time.unscaledDeltaTime * 0.25f);
            bool engaged = Engaged || Time.time < _shownUntil;

            // Boss: a big bar at the top centre with its name (shown while fighting it).
            if (boss && engaged)
            {
                _nameStyle.fontSize = Mathf.RoundToInt(Screen.height / 46f * Subject22.UI.HudStyle.Boost);
                _nameStyle.normal.textColor = new Color(0.96f, 0.93f, 0.86f);
                float w = Screen.width * 0.44f;
                var bar = new Rect((Screen.width - w) * 0.5f, 54f, w, 10f);
                GUI.Label(new Rect(bar.x, bar.y - 28f, w, 24f), displayName, _nameStyle);
                Fill(new Rect(bar.x - 3f, bar.y - 3f, bar.width + 6f, bar.height + 6f), new Color(0.78f, 0.62f, 0.3f, 0.9f));   // gold frame
                Fill(new Rect(bar.x - 1f, bar.y - 1f, bar.width + 2f, bar.height + 2f), new Color(0f, 0f, 0f, 0.85f));
                Fill(new Rect(bar.x, bar.y, bar.width * _trailHealth, bar.height), new Color(0.95f, 0.92f, 0.85f, 0.8f));  // recent damage
                Fill(new Rect(bar.x, bar.y, bar.width * frac, bar.height), new Color(0.78f, 0.13f, 0.1f, 0.98f));
            }

            var cam = Camera.main;
            if (cam == null) return;
            var sp = cam.WorldToScreenPoint(_pos + Vector3.up * (_height + 0.45f));
            if (sp.z <= 0f || sp.z > 45f) return;
            float x = sp.x, y = Screen.height - sp.y;

            // Detection arc above the head: white while it's becoming aware, yellow once it noticed, red when hunting.
            float aware = engaged ? 1f : _awareness;
            if (aware > 0.01f)
            {
                Color col = _state == State.Notice ? new Color(1f, 0.82f, 0.25f, 0.95f)
                          : engaged ? new Color(0.9f, 0.2f, 0.15f, 0.95f) : new Color(1f, 1f, 1f, 0.85f);
                DrawArc(new Vector2(x, y - 10f), 26f, aware, col);
            }
            // Health bar under it while fighting (bosses use the big bar).
            if (engaged && !boss)
            {
                float bw = 76f;
                var r = new Rect(x - bw * 0.5f, y + 2f, bw, 5f);
                Fill(new Rect(r.x - 1f, r.y - 1f, r.width + 2f, r.height + 2f), new Color(0f, 0f, 0f, 0.7f));
                Fill(new Rect(r.x, r.y, r.width * _trailHealth, r.height), new Color(0.95f, 0.92f, 0.85f, 0.6f));
                Fill(new Rect(r.x, r.y, r.width * frac, r.height), new Color(0.8f, 0.15f, 0.1f, 0.95f));
            }
        }

        /// <summary>A shallow chevron-like arc (like Far Cry Primal's detection meter), filled left to right.</summary>
        static void DrawArc(Vector2 c, float radius, float fill, Color col)
        {
            if (_arcTex == null)
            {
                _arcTex = new Texture2D(8, 8) { hideFlags = HideFlags.DontSave };
                var px = new Color[64]; for (int k = 0; k < 64; k++) px[k] = Color.white;
                _arcTex.SetPixels(px); _arcTex.Apply();
            }
            const int seg = 18;
            var old = GUI.color;
            for (int k = 0; k < seg; k++)
            {
                float t = (k + 0.5f) / seg;
                float a = Mathf.Lerp(-55f, 55f, t) * Mathf.Deg2Rad;
                var p = c + new Vector2(Mathf.Sin(a), -Mathf.Cos(a) * 0.35f) * radius;
                bool lit = t <= fill;
                GUI.color = lit ? col : new Color(0f, 0f, 0f, 0.45f);
                float thick = 3f + 2f * (1f - Mathf.Abs(t - 0.5f) * 2f);
                GUI.DrawTexture(new Rect(p.x - 2f, p.y - thick * 0.5f, 4.5f, thick), _arcTex);
            }
            GUI.color = old;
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
