using System.Collections.Generic;
using UnityEngine;

namespace Subject22.Combat
{
    /// <summary>
    /// Procedural leg motion for the four-legged animals (TODO A3), which have no animations. Creature drives it
    /// every frame with its speed and what it is doing.
    ///
    /// Gait: a walk (one leg after another) when slow, a trot (diagonal pairs) when running; legs swing from the
    /// hip and the lower leg folds as the paw comes forward. Wind-ups brace the front legs (the bear rears a paw for
    /// its paw strike), and a dead animal's legs fold.
    ///
    /// Two ways to move the legs:
    /// - Bones: a rigged model (the bear: LeftArm/LeftForeArm at the front, LeftUpLeg/LeftLeg behind, Mixamo style)
    ///   turns its leg bones.
    /// - Mesh: a single static mesh (the wolves and dogs) is bent: the vertices of each leg (lower half of the body,
    ///   split left/right and front/back) turn round a hip and a knee. The mesh must be Read/Write enabled
    ///   (step 8 sets that on the models it uses).
    /// Added to every Creature by Subject 22 > Build Steps > 8.
    /// </summary>
    [RequireComponent(typeof(Creature))]
    public sealed class LegMotion : MonoBehaviour
    {
        public enum Mode { None, Bones, Mesh }

        [Tooltip("Hip swing at full run, degrees.")]
        [SerializeField] float runSwing = 32f;
        [SerializeField] float walkSwing = 18f;
        [Tooltip("How far the lower leg folds as the paw comes forward, degrees.")]
        [SerializeField] float lift = 38f;
        [Tooltip("Steps per metre travelled, scaled by the animal's size.")]
        [SerializeField] float strideScale = 1f;

        public Mode Using { get; private set; }

        // Legs: 0 left front, 1 right front, 2 left hind, 3 right hind.
        static readonly float[] WalkPhase = { 0.25f, 0.75f, 0f, 0.5f };
        static readonly float[] TrotPhase = { 0f, 0.5f, 0.5f, 0f };

        Creature _creature;
        Quaternion _bodyRest;   // the body's frame at rest: y up, z forward
        float _height = 1f, _phase, _gait, _amp, _speed;
        Vector3 _lastPos;
        bool _atRest = true, _deadPosed;

        // Bones.
        readonly Transform[] _upper = new Transform[4], _lower = new Transform[4];
        readonly Quaternion[] _upperRest = new Quaternion[4], _lowerRest = new Quaternion[4];
        readonly Vector3[] _upperAxis = new Vector3[4], _lowerAxis = new Vector3[4];

        // Mesh.
        Mesh _mesh;
        Renderer _renderer;
        Vector3[] _baseV, _baseN, _v, _n;
        byte[] _leg;            // 255 = not a leg
        byte[] _hipW, _kneeW;   // 0-16
        readonly Vector3[] _hipPivot = new Vector3[4], _kneePivot = new Vector3[4];
        Vector3 _axis;          // the body's right, in mesh space
        const int Steps = 16;
        readonly Quaternion[,] _hipQ = new Quaternion[4, Steps + 1], _kneeQ = new Quaternion[4, Steps + 1];

        void Awake()
        {
            _creature = GetComponent<Creature>();
            _bodyRest = transform.rotation * Quaternion.Inverse(_creature.ModelRotation);
            _lastPos = transform.position;
            if (!SetUpBones()) SetUpMesh();
        }

        // ------------------------------------------------------------------ driving

        /// <summary>
        /// Called by Creature after it has posed the body. <paramref name="windup"/> 0-1 through an attack's wind-up,
        /// <paramref name="paw"/> when that attack is a paw strike, <paramref name="striking"/> during the strike.
        /// </summary>
        public void Drive(float runSpeed, float windup, bool paw, bool striking, bool dead, float dt)
        {
            if (Using == Mode.None || dt <= 0f) return;
            var p = transform.position;
            var flat = p - _lastPos; flat.y = 0f;
            _lastPos = p;
            _speed = Mathf.Lerp(_speed, flat.magnitude / dt, 8f * dt);

            float run = Mathf.Clamp01(_speed / Mathf.Max(0.5f, runSpeed));
            float moving = Mathf.Clamp01(_speed / 0.4f);
            _gait = Mathf.MoveTowards(_gait, run > 0.45f ? 1f : 0f, 2.5f * dt);
            _amp = Mathf.Lerp(_amp, moving * Mathf.Lerp(walkSwing, runSwing, run), 8f * dt);
            // Longer legs take longer strides.
            float stride = Mathf.Max(0.4f, _height * 1.5f) * strideScale * Mathf.Lerp(1f, 1.4f, run);
            _phase = Mathf.Repeat(_phase + _speed / stride * dt, 1f);

            bool still = _amp < 0.3f && windup <= 0f && !striking && !dead;
            if (still && _atRest) return;
            if (dead && _deadPosed) return;

            var swing = new float[4];
            var bend = new float[4];
            for (int i = 0; i < 4; i++)
            {
                float ph = (_phase + Mathf.Lerp(WalkPhase[i], TrotPhase[i], _gait)) * Mathf.PI * 2f;
                swing[i] = _amp * Mathf.Sin(ph);
                bend[i] = lift * (_amp / Mathf.Max(1f, runSwing)) * Mathf.Max(0f, Mathf.Cos(ph));
            }
            if (windup > 0f)
            {
                // Brace: front legs reach forward, hind legs gather under.
                for (int i = 0; i < 2; i++) { swing[i] = Mathf.Lerp(swing[i], 14f, windup); bend[i] = Mathf.Lerp(bend[i], 8f, windup); }
                for (int i = 2; i < 4; i++) { swing[i] = Mathf.Lerp(swing[i], 10f, windup); bend[i] = Mathf.Lerp(bend[i], 20f, windup); }
                if (paw) { swing[1] = Mathf.Lerp(swing[1], 75f, windup); bend[1] = Mathf.Lerp(bend[1], 55f, windup); }
            }
            if (striking && paw) { swing[1] = -20f; bend[1] = 5f; }
            if (dead)
                for (int i = 0; i < 4; i++) { swing[i] = i < 2 ? 25f : -15f; bend[i] = 45f; }

            bool posed = true;
            if (Using == Mode.Bones) PoseBones(swing, bend);
            else posed = PoseMesh(swing, bend);
            _atRest = still && posed;
            _deadPosed = dead && posed;
        }

        // ------------------------------------------------------------------ bones

        bool SetUpBones()
        {
            var smr = GetComponentInChildren<SkinnedMeshRenderer>();
            if (smr == null || smr.bones == null || smr.bones.Length == 0) return false;
            string[,] names = { { "LeftArm", "LeftForeArm" }, { "RightArm", "RightForeArm" }, { "LeftUpLeg", "LeftLeg" }, { "RightUpLeg", "RightLeg" } };
            var all = GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < 4; i++)
            {
                _upper[i] = FindBone(all, names[i, 0]);
                _lower[i] = FindBone(all, names[i, 1]);
                if (_upper[i] == null) return false;
            }
            var right = _bodyRest * Vector3.right;
            for (int i = 0; i < 4; i++)
            {
                _upperRest[i] = _upper[i].localRotation;
                _upperAxis[i] = Quaternion.Inverse(_upper[i].rotation) * right;
                if (_lower[i] != null)
                {
                    _lowerRest[i] = _lower[i].localRotation;
                    _lowerAxis[i] = Quaternion.Inverse(_lower[i].rotation) * right;
                }
            }
            var b = smr.bounds;
            _height = b.size.y;
            Using = Mode.Bones;
            return true;
        }

        /// <summary>A bone whose name ends with the given one ("mixamorig:LeftArm" counts; "LeftForeArm" isn't "LeftArm").</summary>
        static Transform FindBone(Transform[] all, string bone)
        {
            foreach (var t in all)
            {
                string n = t.name;
                int colon = n.LastIndexOf(':');
                if (colon >= 0) n = n.Substring(colon + 1);
                if (string.Equals(n, bone, System.StringComparison.OrdinalIgnoreCase)) return t;
            }
            return null;
        }

        void PoseBones(float[] swing, float[] bend)
        {
            for (int i = 0; i < 4; i++)
            {
                // A forward swing turns the leg backwards round the body's right axis (the foot goes forward).
                _upper[i].localRotation = _upperRest[i] * Quaternion.AngleAxis(-swing[i], _upperAxis[i]);
                if (_lower[i] != null)
                    _lower[i].localRotation = _lowerRest[i] * Quaternion.AngleAxis(bend[i], _lowerAxis[i]);
            }
        }

        // ------------------------------------------------------------------ mesh

        void SetUpMesh()
        {
            var mf = GetComponentInChildren<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return;
            if (!mf.sharedMesh.isReadable)
            {
                Debug.LogWarning($"[Subject22] {name}: its mesh isn't Read/Write enabled, so its legs can't move (run step 8).", this);
                return;
            }
            _renderer = mf.GetComponent<Renderer>();
            _mesh = Instantiate(mf.sharedMesh);
            _mesh.name = mf.sharedMesh.name + " (legs)";
            _mesh.MarkDynamic();
            _baseV = _mesh.vertices;
            _baseN = _mesh.normals;
            if (_baseN == null || _baseN.Length != _baseV.Length) _baseN = new Vector3[_baseV.Length];
            int n = _baseV.Length;

            // Every vertex in the body's frame: x right, y up, z forward, from the creature's root.
            var mt = mf.transform;
            var inv = Quaternion.Inverse(_bodyRest);
            var body = new Vector3[n];
            Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
            for (int i = 0; i < n; i++)
            {
                body[i] = inv * (mt.TransformPoint(_baseV[i]) - transform.position);
                min = Vector3.Min(min, body[i]);
                max = Vector3.Max(max, body[i]);
            }
            var size = max - min;
            _height = size.y;
            float hipY = min.y + size.y * 0.5f, kneeY = min.y + size.y * 0.24f;
            float midX = (min.x + max.x) * 0.5f, midZ = (min.z + max.z) * 0.5f;
            float band = size.x * 0.05f;

            // Which leg each low vertex belongs to, and where each leg is (the middle of its lowest part).
            _leg = new byte[n];
            _hipW = new byte[n];
            _kneeW = new byte[n];
            var sum = new Vector3[4];
            var count = new int[4];
            for (int i = 0; i < n; i++)
            {
                var b = body[i];
                _leg[i] = 255;
                if (b.y > hipY || Mathf.Abs(b.x - midX) < band) continue;
                int leg = (b.z > midZ ? 0 : 2) + (b.x > midX ? 1 : 0);
                _leg[i] = (byte)leg;
                float hw = Mathf.SmoothStep(0f, 1f, (hipY - b.y) / (size.y * 0.14f));
                hw *= Mathf.SmoothStep(0f, 1f, (Mathf.Abs(b.x - midX) - band) / (size.x * 0.06f));
                float kw = Mathf.SmoothStep(0f, 1f, (kneeY - b.y) / (size.y * 0.06f));
                _hipW[i] = (byte)Mathf.RoundToInt(hw * Steps);
                _kneeW[i] = (byte)Mathf.RoundToInt(kw * Steps);
                if (b.y < kneeY) { sum[leg] += b; count[leg]++; }
            }
            for (int l = 0; l < 4; l++)
            {
                if (count[l] == 0) { Debug.LogWarning($"[Subject22] {name}: no leg found {(l < 2 ? "front" : "behind")} {(l % 2 == 0 ? "left" : "right")}; legs stay still.", this); return; }
                var c = sum[l] / count[l];
                _hipPivot[l] = mt.InverseTransformPoint(transform.position + _bodyRest * new Vector3(c.x, hipY, c.z));
                _kneePivot[l] = mt.InverseTransformPoint(transform.position + _bodyRest * new Vector3(c.x, kneeY, c.z));
            }
            _axis = mt.InverseTransformDirection(_bodyRest * Vector3.right).normalized;
            _v = (Vector3[])_baseV.Clone();
            _n = (Vector3[])_baseN.Clone();
            // Swinging legs reach outside the rest bounds.
            var bounds = _mesh.bounds;
            bounds.Expand(bounds.size * 0.3f);
            _mesh.bounds = bounds;
            mf.sharedMesh = _mesh;
            Using = Mode.Mesh;
        }

        /// <summary>False when skipped (out of sight or far away).</summary>
        bool PoseMesh(float[] swing, float[] bend)
        {
            if (_renderer != null && !_renderer.isVisible) return false;
            var cam = Camera.main;
            if (cam != null && (cam.transform.position - transform.position).sqrMagnitude > 90f * 90f) return false;
            for (int l = 0; l < 4; l++)
                for (int s = 0; s <= Steps; s++)
                {
                    float k = s / (float)Steps;
                    _hipQ[l, s] = Quaternion.AngleAxis(-swing[l] * k, _axis);
                    _kneeQ[l, s] = Quaternion.AngleAxis(bend[l] * k, _axis);
                }
            for (int i = 0; i < _baseV.Length; i++)
            {
                int l = _leg[i];
                if (l == 255) continue;
                var v = _baseV[i];
                var nrm = _baseN[i];
                int kw = _kneeW[i];
                if (kw > 0)
                {
                    var q = _kneeQ[l, kw];
                    v = _kneePivot[l] + q * (v - _kneePivot[l]);
                    nrm = q * nrm;
                }
                int hw = _hipW[i];
                if (hw > 0)
                {
                    var q = _hipQ[l, hw];
                    v = _hipPivot[l] + q * (v - _hipPivot[l]);
                    nrm = q * nrm;
                }
                _v[i] = v;
                _n[i] = nrm;
            }
            _mesh.vertices = _v;
            _mesh.normals = _n;
            return true;
        }

        // ------------------------------------------------------------------ for the verifier

        /// <summary>How this creature's legs would move ("bones", "mesh"), or why they can't.</summary>
        public static string Describe(GameObject go, Quaternion modelRotation)
        {
            var smr = go.GetComponentInChildren<SkinnedMeshRenderer>();
            if (smr != null && smr.bones != null && smr.bones.Length > 0)
            {
                var all = go.GetComponentsInChildren<Transform>(true);
                var missing = new List<string>();
                foreach (var b in new[] { "LeftArm", "RightArm", "LeftUpLeg", "RightUpLeg" })
                    if (FindBone(all, b) == null) missing.Add(b);
                return missing.Count == 0 ? "bones" : "no leg bones " + string.Join(", ", missing);
            }
            var mf = go.GetComponentInChildren<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return "no mesh";
            if (!mf.sharedMesh.isReadable) return "mesh not Read/Write enabled";
            return "mesh";
        }
    }
}
