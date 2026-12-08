using UnityEngine;

namespace Subject22.World
{
    /// <summary>
    /// A small school of fish (TODO A7). The school drifts around its spot; each fish swims to points near the
    /// school's centre, under the surface and above the bottom (it keeps out of water shallower than a metre),
    /// with its tail beating. Fish dart away when the player (swimming, diving or rowing) comes close.
    /// Stand-in fish built in code (<see cref="Critters"/>); updates stop when the player is far away.
    /// Placed by Subject 22 > Build Steps > 8 under World_Ambient, on the water's surface.
    /// </summary>
    public sealed class FishSchool : MonoBehaviour
    {
        [SerializeField] int count = 8;
        [SerializeField] float roam = 10f;
        [SerializeField] float speed = 1.2f;
        [SerializeField] float fleeRadius = 5f;
        [SerializeField] Color colour = new Color(0.45f, 0.5f, 0.45f);

        const float ActiveDistance = 120f;

        class Fish
        {
            public Transform body, tail;
            public Vector3 pos, target, vel;
            public float phase, speedMul, size;
        }

        Fish[] _fish;
        Vector3 _centre, _drift;
        float _surface;

        public int Count => count;

        public void Configure(int fish, float roamRadius, Color c)
        {
            count = fish;
            roam = roamRadius;
            colour = c;
        }

        void Start()
        {
            _surface = transform.position.y;
            _centre = transform.position;
            _drift = _centre;
            var mat = Critters.Mat(colour, 0.7f);
            var fin = Critters.Mat(colour * 0.7f, 0.4f);
            var rng = new System.Random(name.GetHashCode());
            _fish = new Fish[Mathf.Max(1, count)];
            for (int i = 0; i < _fish.Length; i++)
            {
                var f = new Fish
                {
                    phase = (float)rng.NextDouble() * 10f,
                    speedMul = 0.8f + (float)rng.NextDouble() * 0.5f,
                    size = 0.8f + (float)rng.NextDouble() * 0.5f,
                };
                f.body = new GameObject("Fish_" + i).transform;
                f.body.SetParent(transform, false);
                f.body.localScale = Vector3.one * f.size;
                Critters.Part(f.body, PrimitiveType.Sphere, "Body", Vector3.zero, new Vector3(0.06f, 0.09f, 0.3f), mat);
                f.tail = Critters.Pivot(f.body, "Tail", new Vector3(0f, 0f, -0.14f));
                Critters.Part(f.tail, PrimitiveType.Cube, "Fin", new Vector3(0f, 0f, -0.05f), new Vector3(0.008f, 0.1f, 0.09f), fin);
                f.pos = PickPoint(rng);
                f.target = f.pos;
                f.body.position = f.pos;
                _fish[i] = f;
            }
        }

        /// <summary>A point in the water near the school's centre, at least a metre deep; else the centre.</summary>
        Vector3 PickPoint(System.Random rng = null)
        {
            for (int tries = 0; tries < 6; tries++)
            {
                float a = (float)(rng != null ? rng.NextDouble() : Random.value) * Mathf.PI * 2f;
                float r = (float)(rng != null ? rng.NextDouble() : Random.value) * 3.5f;
                var p = _drift + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                if (!Critters.Floor(new Vector3(p.x, _surface - 0.05f, p.z), 30f, out float bottom)) bottom = _surface - 4f;
                float depth = _surface - bottom;
                if (depth < 1f) continue;
                float y = Mathf.Lerp(bottom + 0.35f, _surface - 0.45f, (float)(rng != null ? rng.NextDouble() : Random.value));
                return new Vector3(p.x, y, p.z);
            }
            return new Vector3(_centre.x, _surface - 0.8f, _centre.z);
        }

        void Update()
        {
            if (_fish == null) return;
            var player = Critters.Player;
            if (player != null && (player.position - _centre).sqrMagnitude > ActiveDistance * ActiveDistance) return;

            float dt = Time.deltaTime;
            // The school wanders slowly around its spot.
            float t = Time.time * 0.05f;
            var wantDrift = _centre + new Vector3(Mathf.Sin(t * 1.3f + 1f), 0f, Mathf.Cos(t)) * roam;
            _drift = Vector3.MoveTowards(_drift, wantDrift, 0.6f * dt);

            foreach (var f in _fish)
            {
                float spd = speed * f.speedMul;
                bool flee = false;
                if (player != null)
                {
                    var away = f.pos - (player.position + Vector3.up * 0.5f);
                    if (away.sqrMagnitude < fleeRadius * fleeRadius)
                    {
                        flee = true;
                        away.y = 0f;
                        var dirAway = away.sqrMagnitude > 0.01f ? away.normalized : Random.insideUnitSphere;
                        f.target = new Vector3(f.pos.x, f.target.y, f.pos.z) + dirAway * 4f;
                        spd *= 3.5f;
                    }
                }
                if (!flee && (f.target - f.pos).sqrMagnitude < 0.25f) f.target = PickPoint();
                var to = f.target - f.pos;
                var desired = to.sqrMagnitude > 1e-4f ? to.normalized * spd : Vector3.zero;
                f.vel = Vector3.Lerp(f.vel, desired, 1f - Mathf.Exp(-3f * dt));
                f.pos += f.vel * dt;
                f.pos.y = Mathf.Min(f.pos.y, _surface - 0.25f);
                var flat = new Vector3(f.vel.x, f.vel.y * 0.3f, f.vel.z);
                if (flat.sqrMagnitude > 1e-4f) f.body.SetPositionAndRotation(f.pos, Quaternion.LookRotation(flat));
                else f.body.position = f.pos;
                float beat = (flee ? 22f : 9f) * (0.6f + f.vel.magnitude);
                f.tail.localRotation = Quaternion.Euler(0f, Mathf.Sin(Time.time * beat + f.phase) * 28f, 0f);
            }
        }
    }
}
