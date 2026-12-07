using System;
using Subject22.Player;
using UnityEngine;
using UnityEngine.InputSystem;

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
        [SerializeField] Key interactKey = Key.E;

        FirstPersonController _controller;
        IInteractable _current;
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
            if (!Physics.SphereCast(viewPoint.position, aimRadius, viewPoint.forward, out var hit, reach, mask, QueryTriggerInteraction.Ignore))
                return null;
            if (hit.collider.transform.IsChildOf(transform)) return null;
            // Find the first enabled interactable on the hit object or its parents.
            foreach (var mb in hit.collider.GetComponentsInParent<MonoBehaviour>())
                if (mb is IInteractable interactable && mb.isActiveAndEnabled)
                    return interactable;
            return null;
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
