using System;
using Subject22.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using Subject22.Settings;

namespace Subject22.Interaction
{
    /// <summary>
    /// Finds the interactable under the crosshair and runs it on E (tap) or after holding E.
    /// Lives on the Player next to the FirstPersonController.
    /// </summary>
    public class PlayerInteractor : MonoBehaviour
    {
        [SerializeField] Transform viewPoint;
        [Tooltip("How far the player can reach, in metres from the camera.")]
        [SerializeField] float reach = 2.5f;
        [Tooltip("A thin cast makes small items easier to aim at than a single ray.")]
        [SerializeField] float aimRadius = 0.08f;
        [SerializeField] LayerMask mask = ~0;
        Key interactKey => GameSettings.KeyOf(GameAction.Interact);   // Options > Controls

        FirstPersonController _controller;
        IInteractable _current;
        readonly RaycastHit[] _castHits = new RaycastHit[16];
        float _holdTime;
        bool _holdConsumed; // the hold completed; wait for E to be released before starting another

        /// <summary>The interactable under the crosshair, or null.</summary>
        public IInteractable Current => _current;
        /// <summary>0–1 progress of the current hold, 0 when not holding.</summary>
        public float HoldProgress => _current != null && _current.HoldDuration > 0f
            ? Mathf.Clamp01(_holdTime / _current.HoldDuration) : 0f;
        public Transform ViewPoint => viewPoint;
        /// <summary>The player's inventory, for pickups and item requirements. May be null on test rigs.</summary>
        public Items.Inventory Inventory { get; private set; }

        /// <summary>Raised when the interactable under the crosshair changes (may be null).</summary>
        public event Action<IInteractable> FocusChanged;
        /// <summary>Raised after an interaction completes.</summary>
        public event Action<IInteractable> Interacted;

        void Awake()
        {
            _controller = GetComponent<FirstPersonController>();
            Inventory = GetComponent<Items.Inventory>();
            if (viewPoint == null)
            {
                var cam = GetComponentInChildren<Camera>();
                viewPoint = cam != null ? cam.transform : transform;
            }
        }

        void Update()
        {
            bool inputActive = (_controller == null || _controller.InputEnabled)
                               && Cursor.lockState == CursorLockMode.Locked;
            SetFocus(inputActive ? FindTarget() : null);

            var keyboard = Keyboard.current;
            if (_current == null || keyboard == null || !inputActive) { ResetHold(); return; }

            var key = keyboard[interactKey];
            if (!key.isPressed) { ResetHold(); return; }
            if (_holdConsumed || !_current.CanInteract(this)) return;

            if (_current.HoldDuration <= 0f)
            {
                if (key.wasPressedThisFrame) Complete();
                return;
            }

            _holdTime += Time.deltaTime;
            if (_holdTime >= _current.HoldDuration) Complete();
        }

        IInteractable FindTarget()
        {
            // 1. Exactly under the crosshair. 2. A wider cast (small things, a body lying low).
            // 3. Loot close by and roughly ahead: the loot marker shows the E ring, so E must work then.
            var t = Cast(aimRadius) ?? Cast(0.3f) ?? NearestLoot();
            if (t != null) return t;
            // Keep the current one while it's still in reach and roughly ahead: head bob or a small turn
            // mustn't drop the prompt for a frame (playtest: it flashed up and vanished before E could be pressed).
            return StillInReach(_current) ? _current : null;
        }

        IInteractable Cast(float radius)
        {
            if (!Physics.SphereCast(viewPoint.position, radius, viewPoint.forward, out var hit, reach, mask, QueryTriggerInteraction.Ignore))
                return null;
            if (hit.collider.transform.IsChildOf(transform))
            {
                // Looking down at floor loot can cross the player's capsule before reaching the item.
                int count = Physics.SphereCastNonAlloc(viewPoint.position, radius, viewPoint.forward, _castHits,
                    reach, mask, QueryTriggerInteraction.Ignore);
                Collider nearest = null;
                float distance = float.PositiveInfinity;
                for (int i = 0; i < count; i++)
                {
                    var candidate = _castHits[i];
                    if (candidate.distance >= distance || candidate.collider.transform.IsChildOf(transform)) continue;
                    nearest = candidate.collider;
                    distance = candidate.distance;
                }
                return nearest != null ? Owner(nearest, out _) : null;
            }
            return Owner(hit.collider, out _);
        }

        /// <summary>The first enabled interactable on the collider's object or its parents.</summary>
        static IInteractable Owner(Collider c, out MonoBehaviour owner)
        {
            foreach (var mb in c.GetComponentsInParent<MonoBehaviour>())
                if (mb is IInteractable interactable && mb.isActiveAndEnabled) { owner = mb; return interactable; }
            owner = null;
            return null;
        }

        /// <summary>Loot = something to take or search: pickups and dead animals.</summary>
        public static bool IsLoot(IInteractable i) => i is Items.Pickup || i is Combat.Creature;

        readonly Collider[] _near = new Collider[48];

        IInteractable NearestLoot()
        {
            var eye = viewPoint.position;
            int n = Physics.OverlapSphereNonAlloc(eye, reach + 0.3f, _near, mask, QueryTriggerInteraction.Ignore);
            IInteractable best = null;
            float bestScore = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var c = _near[i];
                if (c == null || c.transform.IsChildOf(transform)) continue;
                var it = Owner(c, out var owner);
                if (it == null || !IsLoot(it) || !it.CanInteract(this)) continue;
                if (!Ahead(c, owner, 35f, reach + 0.3f, out float angle, out float dist)) continue;
                float score = angle + dist * 6f;
                if (score < bestScore) { bestScore = score; best = it; }
            }
            return best;
        }

        bool StillInReach(IInteractable it)
        {
            if (!(it is MonoBehaviour mb) || mb == null || !mb.isActiveAndEnabled || !it.CanInteract(this)) return false;
            foreach (var c in mb.GetComponentsInChildren<Collider>())
                if (c.enabled && !c.isTrigger && Ahead(c, mb, 40f, reach + 0.5f, out _, out _)) return true;
            return false;
        }

        /// <summary>The collider's nearest point is within range, within the angle of the view, and in sight.</summary>
        bool Ahead(Collider c, MonoBehaviour owner, float maxAngle, float range, out float angle, out float dist)
        {
            var eye = viewPoint.position;
            var p = c.ClosestPoint(eye);
            var to = p - eye;
            dist = to.magnitude;
            angle = dist < 0.05f ? 0f : Vector3.Angle(viewPoint.forward, to);
            if (dist > range || angle > maxAngle) return false;
            if (dist > 0.05f && Physics.Raycast(eye, to / dist, out var hit, dist - 0.05f, mask, QueryTriggerInteraction.Ignore)
                && !hit.collider.transform.IsChildOf(transform) && !hit.collider.transform.IsChildOf(owner.transform))
                return false;   // a wall in between
            return true;
        }

        // Turned off while something else owns E (e.g. rowing the boat): drop the prompt.
        void OnDisable() => SetFocus(null);

        void SetFocus(IInteractable target)
        {
            if (ReferenceEquals(target, _current)) return;
            _current = target;
            ResetHold();
            FocusChanged?.Invoke(_current);
        }

        void Complete()
        {
            var target = _current;
            _holdConsumed = true;
            _holdTime = 0f;
            target.Interact(this);
            Interacted?.Invoke(target);
        }

        void ResetHold()
        {
            _holdTime = 0f;
            _holdConsumed = false;
        }
    }
}
