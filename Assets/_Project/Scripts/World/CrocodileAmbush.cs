using Subject22.Story;
using Subject22.Player;
using Subject22.UI;
using UnityEngine;

namespace Subject22.World
{
    /// <summary>
    /// The Act IV crocodile (TODO A5). It lurks near the boat-break point with only its eyes above the water.
    /// When the rowing boat comes close it starts circling the boat, and at the break point it lunges and hits
    /// the hull. <see cref="Boat"/> waits for that hit, then breaks. Afterwards it circles the swimming player
    /// at a distance, now and then closing in for a lunge bite (red: it can't be parried, so swim away during the
    /// wind-up), and sinks out of sight once they are on land.
    ///
    /// It moves itself (no NavMesh): just around the lake surface, turning back when there's no water ahead.
    /// Built by Subject 22 > Build Steps > 6 (PopulateBuilder), linked to the boat by step 8.
    /// </summary>
    public class CrocodileAmbush : MonoBehaviour
    {
        enum Mode { Lurk, Circle, Lunge, Stalk, Gone }

        [Header("Built by step 6")]
        [SerializeField] float surfaceY = 7f;
        [Tooltip("The root's height that leaves only the eyes and back ridge above the water.")]
        [SerializeField] float lurkY = 6.5f;
        [Tooltip("Yaw added so the model faces where it swims (the model faces -Z).")]
        [SerializeField] float modelYaw = 180f;

        [Header("Behaviour")]
        [Tooltip("Starts circling once the rowing boat is this much closer than its break distance.")]
        [SerializeField] float noticeExtra = 30f;
        [SerializeField] float circleRadius = 9f;
        [SerializeField] float swimSpeed = 4.5f;
        [SerializeField] float lungeSeconds = 1.1f;
        [SerializeField] float lungeRise = 0.9f;
        [Tooltip("How much higher than lurking it swims while circling the boat and closing in: back and head out of the water.")]
        [SerializeField] float circleRise = 0.3f;
        [SerializeField] float approachSpeed = 9f;
        bool _approaching;
        [SerializeField] float stalkRadius = 10f;

        Mode _mode = Mode.Lurk;
        Boat _boat;
        Transform _player;
        PlayerTraversal _traversal;
        System.Action _onHit;
        Vector3 _lungeFrom, _lungeTo;
        float _t, _dir = 1f, _dryTime, _sinkT;

        public float SurfaceY => surfaceY;
        public float LurkY => lurkY;

        /// <summary>Used by the world build (step 6).</summary>
        public void Configure(float surfaceY, float lurkY, float modelYaw)
        {
            this.surfaceY = surfaceY;
            this.lurkY = lurkY;
            this.modelYaw = modelYaw;
        }

        /// <summary>Set once the player is out of the lake after the attack (objective a4_swim).</summary>
        public const string SurvivedFlag = "act4_croc_survived";

        /// <summary>Where it is now, for the boat to turn the view to it (play-test: show the crocodile).</summary>
        public Vector3 Position => transform.position;

        /// <summary>Called by the boat at its break point: lunge at it, then call <paramref name="onHit"/>.</summary>
        public bool Strike(Boat boat, System.Action onHit)
        {
            if (_mode == Mode.Gone || _mode == Mode.Lunge || boat == null) return false;
            _boat = boat;
            _onHit = onHit;
            foreach (var r in GetComponentsInChildren<Renderer>(true)) r.enabled = true;   // never strike unseen
            Vector3 b = boat.transform.position;
            // Comes at the hull from in front of where the player is looking (a little to one side), so the attack
            // is seen: first it swims round to that spot with its back out of the water, then it lunges.
            var cam = Camera.main != null ? Camera.main.transform : boat.transform;
            Vector3 look = Flat(cam.forward);
            if (look.sqrMagnitude < 0.01f) look = Flat(boat.transform.forward);
            Vector3 from = Quaternion.Euler(0f, Random.value < 0.5f ? 30f : -30f, 0f) * look.normalized;
            Vector3 start = new Vector3(b.x, lurkY + circleRise, b.z) + from * circleRadius;
            if (!WaterVolume.TryGetSurface(new Vector3(start.x, surfaceY - 0.5f, start.z), out _))
            {
                from = Flat(transform.position - b);
                if (from.sqrMagnitude < 1f) from = boat.transform.right;
                from.Normalize();
                start = new Vector3(b.x, lurkY + circleRise, b.z) + from * circleRadius;
            }
            _lungeFrom = start;
            _lungeTo = new Vector3(b.x, lurkY + lungeRise, b.z) + from * (boat.HalfWidth + 1.2f);
            _t = 0f;
            _approaching = true;
            _mode = Mode.Lunge;
            ScreenUI.Hint("It's coming straight at the boat!", 2.5f);
            Call(Combat.AnimalCall.Snarl, 1f);
            return true;
        }

        AudioSource _audio;

        /// <summary>Its rumble and hiss (generated, Combat.AnimalVoices).</summary>
        void Call(Combat.AnimalCall call, float volume)
        {
            EnsureAudio();
            _audio.pitch = Random.Range(0.92f, 1.08f);
            _audio.PlayOneShot(Combat.AnimalVoices.Get(Combat.AnimalKind.Crocodile, call), volume);
        }

        void EnsureAudio()
        {
            if (_audio == null)
            {
                _audio = gameObject.AddComponent<AudioSource>();
                _audio.spatialBlend = 1f;
                _audio.dopplerLevel = 0f;
                _audio.rolloffMode = AudioRolloffMode.Linear;
                _audio.minDistance = 3f;
                _audio.maxDistance = 60f;
                _audio.playOnAwake = false;
            }
        }

        void Snap()
        {
            EnsureAudio();
            _audio.pitch = 0.75f;
            _audio.PlayOneShot(Combat.CombatSounds.Bite, 1f);
        }

        void Update()
        {
            switch (_mode)
            {
                case Mode.Lurk: Lurk(); break;
                case Mode.Circle: Circle(); break;
                case Mode.Lunge: Lunge(); break;
                case Mode.Stalk: Stalk(); break;
                case Mode.Gone: Sink(); break;
            }
        }

        void Lurk()
        {
            Bob();
            if (_boat == null) _boat = FindAnyObjectByType<Boat>();
            if (_boat == null || !_boat.Aboard || _boat.Broken) return;
            if (Flat(_boat.transform.position - _boat.Landing).magnitude < _boat.BreakDistance + noticeExtra)
            {
                _mode = Mode.Circle;
                ScreenUI.Hint("Something is moving in the water...", 3f);
                Call(Combat.AnimalCall.Alert, 1f);
            }
        }

        void Circle()
        {
            if (_boat == null || _boat.Broken) { BeginStalk(); return; }
            if (!_boat.Aboard) { _mode = Mode.Lurk; return; }
            SwimAround(_boat.transform.position, circleRadius, lurkY + circleRise);
        }

        void Lunge()
        {
            if (_approaching)
            {
                // Swim to the start point in front of the player, back showing.
                var p0 = Vector3.MoveTowards(transform.position, _lungeFrom, approachSpeed * Time.deltaTime);
                Face(_lungeFrom - transform.position);
                transform.position = p0;
                if ((p0 - _lungeFrom).sqrMagnitude > 0.25f) return;
                _approaching = false;
                Face(_lungeTo - _lungeFrom);
            }
            _t += Time.deltaTime / lungeSeconds;
            float s = Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, _t));
            Vector3 p = Vector3.Lerp(_lungeFrom, _lungeTo, s);
            p.y += Mathf.Sin(s * Mathf.PI) * 0.3f;
            Face(_lungeTo - _lungeFrom);
            transform.position = p;
            if (_t < 1f) return;
            var hit = _onHit;
            _onHit = null;
            Snap();
            hit?.Invoke();
            BeginStalk();
        }

        void BeginStalk()
        {
            var fpc = FindAnyObjectByType<FirstPersonController>();
            _player = fpc != null ? fpc.transform : null;
            _traversal = fpc != null ? fpc.GetComponent<PlayerTraversal>() : null;
            _dryTime = 0f;
            _mode = Mode.Stalk;
        }

        void Stalk()
        {
            if (_player == null) { _mode = Mode.Gone; StoryState.Set(SurvivedFlag); return; }
            bool swimming = _traversal != null && _traversal.Current == PlayerTraversal.State.Swimming;
            _dryTime = swimming ? 0f : _dryTime + Time.deltaTime;
            if (_dryTime > 2f)
            {
                _mode = Mode.Gone; _sinkT = 0f;
                if (!StoryState.Has(SurvivedFlag))
                {
                    StoryState.Set(SurvivedFlag);
                    ScreenUI.Say(new[] { "Made it... barely. Two cans left. Make them count." });
                }
                return;
            }
            _stalkT += Time.deltaTime;
            if (_biteT >= 0f) { UpdateBite(); return; }
            // A2: every so often it closes in for a lunge bite (red: no parry; swim away from it).
            if (swimming && _stalkT > biteFirstAfter && Time.time >= _nextBite) StartBite();
            else SwimAround(_player.position, stalkRadius, lurkY + circleRise);
        }

        [Header("Lunge bite at a swimmer (A2)")]
        [SerializeField] float biteFirstAfter = 5f;
        [SerializeField] float biteEvery = 7f;
        [SerializeField] float biteWindup = 1f;
        [SerializeField] float biteDamage = 18f;
        float _stalkT, _nextBite, _biteT = -1f;
        Vector3 _biteFrom;

        void StartBite()
        {
            _biteT = 0f;
            // Comes in to 4 m behind the swimmer first.
            var off = Flat(transform.position - _player.position);
            if (off.sqrMagnitude < 0.01f) off = Vector3.back;
            _biteFrom = new Vector3(_player.position.x, lurkY, _player.position.z) + off.normalized * 4f;
            if (Combat.PlayerCombat.Instance != null) Combat.PlayerCombat.Instance.WarnIncoming(Combat.Telegraph.Red, biteWindup);
            Call(Combat.AnimalCall.Snarl, 1f);
        }

        void UpdateBite()
        {
            _biteT += Time.deltaTime;
            if (_biteT < biteWindup)
            {
                // Wind-up: slides into place behind the swimmer and rises a little (the red cue is on the HUD).
                var p = Vector3.MoveTowards(transform.position, _biteFrom, swimSpeed * 1.3f * Time.deltaTime);
                p.y = Mathf.MoveTowards(transform.position.y, lurkY + 0.25f, Time.deltaTime);
                transform.position = p;
                Face(_player.position - transform.position);
                return;
            }
            // The lunge: a fast 3.5 m snap at where the swimmer is now; they get hit if still within its reach.
            const float snap = 0.25f;
            float k = Mathf.Clamp01((_biteT - biteWindup) / snap);
            var dir = Flat(_player.position - transform.position);
            if (k < 1f && dir.sqrMagnitude > 0.01f)
            {
                transform.position += dir.normalized * Mathf.Min(dir.magnitude, 14f * Time.deltaTime);
                Face(dir);
                return;
            }
            Snap();
            if (Flat(_player.position - transform.position).magnitude < 3f && Combat.PlayerCombat.Instance != null)
                Combat.PlayerCombat.Instance.ReceiveAttack(Combat.Telegraph.Red, biteDamage, transform.position, "the crocodile dragged you under");
            _biteT = -1f;
            _nextBite = Time.time + biteEvery;
        }

        void Sink()
        {
            if (_sinkT < 0f) return;
            _sinkT += Time.deltaTime;
            var p = transform.position;
            p.y = Mathf.MoveTowards(p.y, lurkY - 3f, Time.deltaTime * 0.8f);
            transform.position = p;
            if (_sinkT > 4f)
            {
                _sinkT = -1f;
                foreach (var r in GetComponentsInChildren<Renderer>()) r.enabled = false;
            }
        }

        /// <summary>Swim round a centre at a radius, eyes above water, turning back when the way ahead is dry.</summary>
        void SwimAround(Vector3 centre, float radius, float height)
        {
            Vector3 off = Flat(transform.position - centre);
            if (off.sqrMagnitude < 0.25f) off = Vector3.forward * radius;
            float r = off.magnitude;
            Vector3 radial = off / r;
            Vector3 tangent = Vector3.Cross(Vector3.up, radial) * _dir;
            // Close in or back off to the radius while going round.
            Vector3 want = (tangent + radial * Mathf.Clamp((radius - r) * 0.3f, -1f, 1f)).normalized;
            Vector3 next = transform.position + want * (swimSpeed * Time.deltaTime);
            Vector3 probe = next + want * 2.5f;
            if (!WaterVolume.TryGetSurface(new Vector3(probe.x, surfaceY - 0.5f, probe.z), out _)) { _dir = -_dir; return; }
            next.y = Mathf.MoveTowards(transform.position.y, height, Time.deltaTime);
            transform.position = next;
            Face(want);
        }

        void Bob()
        {
            var p = transform.position;
            p.y = lurkY + Mathf.Sin(Time.time * 0.7f) * 0.03f;
            transform.position = p;
        }

        void Face(Vector3 dir)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-4f) return;
            var want = Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(0f, modelYaw, 0f);
            transform.rotation = Quaternion.Slerp(transform.rotation, want, Mathf.Min(1f, 4f * Time.deltaTime));
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
    }
}
