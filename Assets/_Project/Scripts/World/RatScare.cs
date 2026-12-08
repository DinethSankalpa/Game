using Subject22.Story;
using Subject22.UI;
using UnityEngine;

namespace Subject22.World
{
    /// <summary>
    /// The Act I rat scare (TODO A7) on the clock building's ground floor (Trigger_Rats_GroundFloor). The first time
    /// the player walks in, a few rats burst out squeaking, scurry away from the player along the floor (turning at
    /// walls), and are gone into the dark a few seconds later. Once per save (story flag act1_rats_scattered).
    /// Stand-in rats built in code (<see cref="Critters"/>) until a rigged rat model arrives.
    /// Placed by Subject 22 > Build Steps > 8 on the trigger marker.
    /// </summary>
    public sealed class RatScare : MonoBehaviour
    {
        public const string Flag = "act1_rats_scattered";

        [SerializeField] int count = 5;
        [SerializeField] float triggerRadius = 4f;
        [SerializeField] float runSeconds = 3.2f;
        [SerializeField] string line = "Rats. Just rats.";

        const float Speed = 3.2f;

        class Rat
        {
            public Transform body, tail;
            public Vector3 pos, dir;
            public float phase, delay, life;
            public bool gone;
        }

        Rat[] _rats;
        bool _running;
        float _runT;
        AudioSource _audio;

        public int Count => count;
        public float TriggerRadius => triggerRadius;

        void Update()
        {
            if (!_running)
            {
                if (StoryState.Has(Flag)) { enabled = false; return; }
                var player = Critters.Player;
                if (player == null) return;
                var d = player.position - transform.position;
                if (Mathf.Abs(d.y) > 2.5f || d.x * d.x + d.z * d.z > triggerRadius * triggerRadius) return;
                StartScare(player);
                return;
            }

            _runT += Time.deltaTime;
            bool any = false;
            foreach (var r in _rats)
            {
                if (r.gone) continue;
                any = true;
                if (_runT < r.delay) continue;
                Run(r, Time.deltaTime);
            }
            if (!any || _runT > runSeconds + 3f)
            {
                foreach (var r in _rats) if (r.body != null) Destroy(r.body.gameObject);
                _running = false;
                enabled = false;
            }
        }

        void StartScare(Transform player)
        {
            StoryState.Set(Flag);
            _running = true;
            _runT = 0f;
            _audio = Critters.Source(gameObject, 2f, 25f);
            var fur = Critters.Mat(new Color(0.22f, 0.19f, 0.17f), 0.2f);
            var pink = Critters.Mat(new Color(0.62f, 0.45f, 0.42f), 0.3f);
            var eye = Critters.Mat(new Color(0.02f, 0.02f, 0.02f), 0.9f);
            Critters.Floor(transform.position + Vector3.up * 0.5f, 3f, out float floor);
            var fromPlayer = transform.position - player.position; fromPlayer.y = 0f;
            if (fromPlayer.sqrMagnitude < 0.01f) fromPlayer = transform.forward;
            fromPlayer.Normalize();

            _rats = new Rat[Mathf.Max(1, count)];
            for (int i = 0; i < _rats.Length; i++)
            {
                // Out from under things around the trigger, then away from the player in a spread.
                var off = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * Random.Range(0.4f, 1.6f);
                var r = new Rat
                {
                    pos = new Vector3(transform.position.x + off.x, floor, transform.position.z + off.z),
                    dir = Quaternion.Euler(0f, Random.Range(-70f, 70f), 0f) * fromPlayer,
                    phase = Random.Range(0f, 10f),
                    delay = i * 0.12f + Random.Range(0f, 0.15f),
                };
                // Not under the marker: it may be scaled, and the rats shrink themselves away at the end.
                r.body = new GameObject("Rat_" + i).transform;
                r.body.position = r.pos;
                Critters.Part(r.body, PrimitiveType.Sphere, "Body", new Vector3(0f, 0.05f, 0f), new Vector3(0.09f, 0.08f, 0.2f), fur, true);
                Critters.Part(r.body, PrimitiveType.Sphere, "Head", new Vector3(0f, 0.05f, 0.12f), new Vector3(0.06f, 0.055f, 0.09f), fur);
                Critters.Part(r.body, PrimitiveType.Sphere, "Ear_L", new Vector3(-0.022f, 0.085f, 0.11f), new Vector3(0.025f, 0.025f, 0.008f), pink);
                Critters.Part(r.body, PrimitiveType.Sphere, "Ear_R", new Vector3(0.022f, 0.085f, 0.11f), new Vector3(0.025f, 0.025f, 0.008f), pink);
                Critters.Part(r.body, PrimitiveType.Sphere, "Eye_L", new Vector3(-0.02f, 0.065f, 0.15f), Vector3.one * 0.012f, eye);
                Critters.Part(r.body, PrimitiveType.Sphere, "Eye_R", new Vector3(0.02f, 0.065f, 0.15f), Vector3.one * 0.012f, eye);
                r.tail = Critters.Pivot(r.body, "Tail", new Vector3(0f, 0.035f, -0.1f));
                Critters.Part(r.tail, PrimitiveType.Cube, "Tail", new Vector3(0f, 0f, -0.1f), new Vector3(0.008f, 0.008f, 0.2f), pink);
                r.body.rotation = Quaternion.LookRotation(r.dir);
                _rats[i] = r;
            }
            _audio.PlayOneShot(Critters.Squeak, 0.9f);
            Invoke(nameof(SqueakAgain), 0.5f);
            if (!string.IsNullOrEmpty(line)) ScreenUI.Say(line, 2.5f);
        }

        void SqueakAgain()
        {
            if (_audio == null) return;
            _audio.pitch = 1.15f;
            _audio.PlayOneShot(Critters.Squeak, 0.7f);
        }

        void Run(Rat r, float dt)
        {
            r.life += dt;
            // A wall (or furniture) ahead: turn away from it.
            var eye = r.pos + Vector3.up * 0.06f;
            if (Physics.Raycast(eye, r.dir, out var hit, 0.35f, ~0, QueryTriggerInteraction.Ignore) && hit.collider.GetComponentInParent<Player.FirstPersonController>() == null)
            {
                var slide = Vector3.ProjectOnPlane(r.dir, hit.normal); slide.y = 0f;
                r.dir = slide.sqrMagnitude > 0.01f ? slide.normalized : Quaternion.Euler(0f, Random.value < 0.5f ? 120f : -120f, 0f) * r.dir;
            }
            // A little zig-zag.
            r.dir = Quaternion.Euler(0f, Mathf.Sin(r.life * 9f + r.phase) * 140f * dt, 0f) * r.dir;
            var next = r.pos + r.dir * Speed * dt;
            if (Critters.Floor(next + Vector3.up * 0.3f, 0.8f, out float y)) next.y = y;
            else { r.dir = -r.dir; next = r.pos; }   // no floor ahead (a stair or a hole): turn round
            r.pos = next;
            // Gone into the dark at the end: shrink away.
            float fade = Mathf.Clamp01((runSeconds - r.life) / 0.4f);
            if (fade <= 0f) { r.gone = true; r.body.gameObject.SetActive(false); return; }
            r.body.SetPositionAndRotation(r.pos + Vector3.up * Mathf.Abs(Mathf.Sin(r.life * 30f)) * 0.012f, Quaternion.LookRotation(r.dir));
            r.body.localScale = Vector3.one * fade;
            r.tail.localRotation = Quaternion.Euler(0f, Mathf.Sin(r.life * 20f + r.phase) * 25f, 0f);
        }
    }
}
