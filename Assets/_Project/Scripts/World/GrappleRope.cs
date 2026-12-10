using Subject22.Interaction;
using Subject22.Items;
using Subject22.Player;
using UnityEngine;

namespace Subject22.World
{
    /// <summary>
    /// A grappling-hook rope (TODO W2): rappel down from an anchor, or throw the hook up and climb to it.
    /// Lives on an anchor marker (RappelAnchor_* on the waterfall descent, Grapple_Anchor_Top on the lighthouse);
    /// Subject 22 > Build Steps > 8 adds it and works out where the rope ends.
    ///
    /// Hold E at the anchor post to hook on and rope down, or at the rope's foot to throw the hook up and climb.
    /// Without the grappling hook the prompt reads "Need a grappling hook". Once hooked on, the rope stays, so the
    /// way back is open. On the rope (see <see cref="PlayerTraversal"/>): S down, W up, Shift slides down faster,
    /// C or Space lets go.
    /// </summary>
    public class GrappleRope : MonoBehaviour, IInteractable
    {
        [Tooltip("Where the rope hangs from, in world space.")]
        [SerializeField] Vector3 top;
        [Tooltip("Where it ends, in world space: the floor or ground under the top, or the water surface.")]
        [SerializeField] Vector3 bottom;
        [Tooltip("The rope ends in water: the player swims off it.")]
        [SerializeField] bool bottomInWater;
        [Tooltip("Dry ground near the foot, for a rope that ends in water: where a swimmer who tires is put back.")]
        [SerializeField] Vector3 shoreFallback;
        [SerializeField] ItemDefinition hook;
        [Tooltip("The rope is already hanging (otherwise it appears when the player hooks on).")]
        [SerializeField] bool deployed;
        [Tooltip("The foot can be used before the rope hangs: the player throws the hook up from below (the lighthouse).")]
        [SerializeField] bool throwFromBelow;
        [SerializeField] float holdSeconds = 0.6f;
        [SerializeField] Material ropeMaterial;

        LineRenderer _line;
        GameObject _foot;

        public Vector3 Top => top;
        public Vector3 Bottom => bottom;
        public bool BottomInWater => bottomInWater;
        public Vector3 ShoreFallback => shoreFallback;
        public float Length => Vector3.Distance(top, bottom);
        public bool Deployed => deployed;
        /// <summary>Away from the wall: the player hangs on this side of the rope, facing back along it.</summary>
        public Vector3 Outward
        {
            get
            {
                var f = transform.forward; f.y = 0f;
                return f.sqrMagnitude < 1e-6f ? Vector3.forward : f.normalized;
            }
        }

        /// <summary>Point on the rope, <paramref name="down"/> metres from the top.</summary>
        public Vector3 PointAt(float down) => Vector3.Lerp(top, bottom, Length < 1e-3f ? 0f : Mathf.Clamp01(down / Length));

        /// <summary>Used by the world build (step 8).</summary>
        public void Configure(Vector3 top, Vector3 bottom, bool bottomInWater, Vector3 shoreFallback, ItemDefinition hook, bool throwFromBelow, Material ropeMaterial)
        {
            this.top = top;
            this.bottom = bottom;
            this.bottomInWater = bottomInWater;
            this.shoreFallback = shoreFallback;
            this.hook = hook;
            this.throwFromBelow = throwFromBelow;
            this.ropeMaterial = ropeMaterial;
            deployed = false;
            BuildVisuals();
        }

        void Awake() => BuildVisuals();

        /// <summary>Hang the rope (the hook is now on the anchor).</summary>
        public void Deploy()
        {
            deployed = true;
            RefreshVisuals();
        }

        // ------------------------------------------------------------------ interaction

        public float HoldDuration => holdSeconds;

        public string GetPrompt(PlayerInteractor interactor)
        {
            if (!HasHook(interactor)) return "Need a grappling hook";
            if (NearTop(interactor)) return deployed ? "Rope down" : "Hook on and rope down";
            return deployed ? "Climb the rope" : "Throw the grappling hook up and climb";
        }

        public bool CanInteract(PlayerInteractor interactor)
        {
            if (interactor == null || !HasHook(interactor)) return false;
            var traversal = interactor.GetComponent<PlayerTraversal>();
            return traversal != null && traversal.Current != PlayerTraversal.State.OnRope;
        }

        public void Interact(PlayerInteractor interactor)
        {
            var traversal = interactor != null ? interactor.GetComponent<PlayerTraversal>() : null;
            if (traversal == null) return;
            // Play-test: E at the anchor did nothing in fly mode (V / G), which switches climbing off. Land first.
            if (!traversal.enabled && interactor.TryGetComponent<PlayerDevTools>(out var dev)) dev.Land();
            if (!traversal.enabled) return;
            bool fromTop = NearTop(interactor);
            Deploy();
            traversal.BeginRope(this, fromTop);
        }

        bool HasHook(PlayerInteractor interactor)
            => deployed || hook == null || (interactor != null && interactor.Inventory != null && interactor.Inventory.Has(hook));

        bool NearTop(PlayerInteractor interactor)
        {
            if (interactor == null) return true;
            Vector3 p = interactor.transform.position;
            return (p - top).sqrMagnitude < (p - bottom).sqrMagnitude;
        }

        // ------------------------------------------------------------------ visuals

        void BuildVisuals()
        {
            var ropeT = transform.Find("Rope");
            if (ropeT == null)
            {
                ropeT = new GameObject("Rope").transform;
                ropeT.SetParent(transform, false);
            }
            _line = ropeT.GetComponent<LineRenderer>();
            if (_line == null) _line = ropeT.gameObject.AddComponent<LineRenderer>();
            _line.useWorldSpace = true;
            _line.positionCount = 2;
            _line.SetPosition(0, top);
            _line.SetPosition(1, bottom);
            _line.widthMultiplier = 0.05f;
            _line.numCapVertices = 2;
            _line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (ropeMaterial != null) _line.sharedMaterial = ropeMaterial;

            // The coiled rope end lying at the foot: what the player aims at to climb (or to throw the hook from).
            var footT = transform.Find("Rope_Foot");
            if (footT == null)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                go.name = "Rope_Foot";
                footT = go.transform;
                footT.SetParent(transform, false);
                // A primitive cylinder brings a capsule collider; a box fits a flat coil better.
                var cap = go.GetComponent<CapsuleCollider>();
                if (cap != null) { if (Application.isPlaying) Destroy(cap); else DestroyImmediate(cap); }
                go.AddComponent<BoxCollider>();
            }
            _foot = footT.gameObject;
            footT.SetPositionAndRotation(bottom + Vector3.up * 0.08f, Quaternion.identity);
            footT.localScale = new Vector3(0.55f, 0.08f, 0.55f);
            var r = _foot.GetComponent<Renderer>();
            if (r != null && ropeMaterial != null) r.sharedMaterial = ropeMaterial;
            RefreshVisuals();
        }

        void RefreshVisuals()
        {
            if (_line != null) _line.enabled = deployed;
            if (_foot != null) _foot.SetActive(deployed || throwFromBelow);
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.9f, 0.7f, 0.3f, 0.9f);
            Gizmos.DrawLine(top, bottom);
            Gizmos.DrawWireSphere(top, 0.2f);
            Gizmos.DrawWireSphere(bottom, 0.3f);
            if (bottomInWater) { Gizmos.color = Color.cyan; Gizmos.DrawWireSphere(shoreFallback, 0.5f); }
        }
    }
}
