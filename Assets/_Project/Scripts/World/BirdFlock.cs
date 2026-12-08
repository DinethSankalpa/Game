using UnityEngine;

namespace Subject22.World
{
    /// <summary>
    /// A flock of birds wheeling over a place (TODO A7). Each bird circles the flock's centre on its own loop,
    /// flapping in bursts and gliding in between. When the player comes near (or a shot lands near them), the
    /// flock scatters higher and faster for a while, then settles back. Calls now and then when the player is in
    /// earshot. Stand-in birds built in code (<see cref="Critters"/>); updates stop when the player is far away.
    /// Placed by Subject 22 > Build Steps > 8 under World_Ambient.
    /// </summary>
    public sealed class BirdFlock : MonoBehaviour
    {
        [SerializeField] int count = 7;
        [SerializeField] float radius = 22f;
        [Tooltip("Height of the loops above this object.")]
        [SerializeField] float height = 22f;
        [SerializeField] float speed = 8f;
        [SerializeField] float scatterRadius = 22f;
        [SerializeField] Color colour = new Color(0.12f, 0.11f, 0.1f);
        [SerializeField] float size = 1f;

        const float ActiveDistance = 350f;

        class Bird
        {
            public Transform body, wingL, wingR;
            public Vector3 pos, vel;
            public float angle, radiusMul, heightOff, speedMul, phase;
            public int dir;
        }

        Bird[] _birds;
        float _scatterUntil;
        float _nextCall;
        AudioSource _audio;

        public int Count => count;

        public void Configure(int birds, float loopRadius, float loopHeight, float flySpeed, Color c, float scale)
        {
            count = birds;
            radius = loopRadius;
            height = loopHeight;
            speed = flySpeed;
            colour = c;
            size = scale;
        }

        void Start()
        {
            var mat = Critters.Mat(colour, 0.15f);
            var rng = new System.Random(name.GetHashCode());
            _birds = new Bird[Mathf.Max(1, count)];
            for (int i = 0; i < _birds.Length; i++)
            {
                var b = new Bird
                {
                    angle = (float)rng.NextDouble() * Mathf.PI * 2f,
                    radiusMul = 0.55f + (float)rng.NextDouble() * 0.6f,
                    heightOff = (float)rng.NextDouble() * 8f - 3f,
                    speedMul = 0.8f + (float)rng.NextDouble() * 0.4f,
                    phase = (float)rng.NextDouble() * 10f,
                    dir = 1,
                };
                b.body = new GameObject("Bird_" + i).transform;
                b.body.SetParent(transform, false);
                b.body.localScale = Vector3.one * size;
                Critters.Part(b.body, PrimitiveType.Sphere, "Body", Vector3.zero, new Vector3(0.12f, 0.1f, 0.34f), mat);
                Critters.Part(b.body, PrimitiveType.Sphere, "Head", new Vector3(0f, 0.03f, 0.18f), new Vector3(0.08f, 0.08f, 0.09f), mat);
                Critters.Part(b.body, PrimitiveType.Cube, "Tail", new Vector3(0f, 0f, -0.2f), new Vector3(0.12f, 0.01f, 0.1f), mat);
                b.wingL = Critters.Pivot(b.body, "Wing_L", new Vector3(-0.05f, 0.02f, 0.02f));
                b.wingR = Critters.Pivot(b.body, "Wing_R", new Vector3(0.05f, 0.02f, 0.02f));
                Critters.Part(b.wingL, PrimitiveType.Cube, "Wing", new Vector3(-0.2f, 0f, 0f), new Vector3(0.4f, 0.01f, 0.15f), mat);
                Critters.Part(b.wingR, PrimitiveType.Cube, "Wing", new Vector3(0.2f, 0f, 0f), new Vector3(0.4f, 0.01f, 0.15f), mat);
                b.pos = Target(b, 0f);
                b.body.position = b.pos;
                _birds[i] = b;
            }
            _audio = Critters.Source(gameObject, 8f, 90f);
            _audio.transform.position = transform.position + Vector3.up * height;
            _nextCall = Time.time + Random.Range(2f, 8f);
        }

        /// <summary>Scares the flock (a shot or a fight nearby).</summary>
        public void Scatter(float seconds = 8f) => _scatterUntil = Mathf.Max(_scatterUntil, Time.time + seconds);

        Vector3 Target(Bird b, float lift)
        {
            float r = radius * b.radiusMul * (1f + lift * 0.6f);
            float y = height + b.heightOff + Mathf.Sin(Time.time * 0.3f + b.phase) * 3f + lift * 18f;
            return transform.position + new Vector3(Mathf.Cos(b.angle) * r, y, Mathf.Sin(b.angle) * r);
        }

        void Update()
        {
            if (_birds == null) return;
            var player = Critters.Player;
            if (player != null)
            {
                var d = player.position - transform.position; d.y = 0f;
                float far = d.magnitude;
                if (far > ActiveDistance) return;
                if (far < scatterRadius) Scatter(6f);
                if (Time.time >= _nextCall && far < 90f)
                {
                    _nextCall = Time.time + Random.Range(4f, 11f);
                    var b = _birds[Random.Range(0, _birds.Length)];
                    _audio.transform.position = b.pos;
                    _audio.pitch = Random.Range(0.85f, 1.2f);
                    _audio.PlayOneShot(Critters.Chirp, 0.6f);
                }
            }

            float dt = Time.deltaTime;
            bool scared = Time.time < _scatterUntil;
            float lift = scared ? 1f : 0f;
            foreach (var b in _birds)
            {
                float spd = speed * b.speedMul * (scared ? 1.8f : 1f);
                b.angle += b.dir * spd / Mathf.Max(4f, radius * b.radiusMul) * dt;
                var want = Target(b, lift);
                var steer = (want - b.pos) * 1.5f;
                var desired = Vector3.ClampMagnitude(steer + Tangent(b) * spd, spd * 1.4f);
                var before = b.vel;
                b.vel = Vector3.Lerp(b.vel, desired, 1f - Mathf.Exp(-2.5f * dt));
                b.pos += b.vel * dt;

                // Facing along its flight, banked into the turn.
                if (b.vel.sqrMagnitude > 0.01f)
                {
                    float turn = Vector3.SignedAngle(new Vector3(before.x, 0f, before.z), new Vector3(b.vel.x, 0f, b.vel.z), Vector3.up) / Mathf.Max(dt, 1e-4f);
                    float bank = Mathf.Clamp(-turn * 0.5f, -45f, 45f);
                    b.body.SetPositionAndRotation(b.pos, Quaternion.LookRotation(b.vel) * Quaternion.Euler(0f, 0f, bank));
                }
                else b.body.position = b.pos;

                // Bursts of flapping (always when climbing or scared), gliding between.
                bool flap = scared || b.vel.y > 0.6f || Mathf.Sin(Time.time * 0.7f + b.phase) > 0.1f;
                float w = flap ? Mathf.Sin(Time.time * 14f * b.speedMul + b.phase) * 38f : 6f;
                b.wingL.localRotation = Quaternion.Euler(0f, 0f, -w);
                b.wingR.localRotation = Quaternion.Euler(0f, 0f, w);
            }
        }

        Vector3 Tangent(Bird b) => new Vector3(-Mathf.Sin(b.angle), 0f, Mathf.Cos(b.angle)) * b.dir;
    }
}
