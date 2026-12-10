using Subject22.Items;
using UnityEngine;
using UnityEngine.Events;

namespace Subject22.Interaction
{
    /// <summary>
    /// Doors, gates, hatches and shutters. Swings or slides a moving part when used.
    /// Supports locks ("Locked", "Jammed") and one-way latches, e.g. the middle courtyard gate that
    /// only opens from the rock-shelter side (GDD Zone 1/5).
    /// </summary>
    public class Openable : MonoBehaviour, IInteractable
    {
        public enum Motion { Swing, Slide }
        public enum Side { Either, Front, Back }

        [Header("Moving part")]
        [Tooltip("The part that moves. Leave empty to move this object.")]
        [SerializeField] Transform movingPart;
        [SerializeField] Motion motion = Motion.Swing;
        [Tooltip("Swing: degrees around the part's local axis below.")]
        [SerializeField] float swingAngle = 90f;
        [SerializeField] Vector3 swingAxis = Vector3.up;
        [Tooltip("Slide: local offset when fully open. Use (0, 2.5, 0) to lift a gate or shutter.")]
        [SerializeField] Vector3 slideOffset = new Vector3(0f, 2.5f, 0f);
        [SerializeField] float openSeconds = 0.8f;

        [Header("State")]
        [SerializeField] bool startsOpen;
        [SerializeField] bool canClose = true;
        [SerializeField] bool locked;
        [SerializeField] string lockedPrompt = "Locked";

        [Tooltip("Items needed to open it, e.g. the Crowbar for the depot gate. Not needed to close it.")]
        [SerializeField] ItemRequirement requiresToOpen = new ItemRequirement();

        [Header("One-way latch")]
        [Tooltip("Front = the side this object's blue Z arrow points to.")]
        [SerializeField] Side openableFrom = Side.Either;
        [SerializeField] string wrongSidePrompt = "Latched from the other side";

        [Header("Prompts")]
        [SerializeField] string openPrompt = "Open";
        [SerializeField] string closePrompt = "Close";
        [Tooltip("0 = tap E. Above 0 = hold E (e.g. prying with the crowbar).")]
        [SerializeField] float holdDuration;

        [Header("Story")]
        [Tooltip("Optional story flag set when it opens. If the flag is already set (a loaded save), it starts open.")]
        [SerializeField] string storyFlag = "";

        [Header("Events")]
        [SerializeField] UnityEvent onOpened = new UnityEvent();
        [SerializeField] UnityEvent onClosed = new UnityEvent();

        Quaternion _closedRotation;
        Vector3 _closedPosition;
        float _t;      // 0 = closed, 1 = open
        float _target;

        public bool IsOpen => _target > 0.5f;
        public bool IsLocked => locked;
        /// <summary>Lock or unlock from code (story gates), with the text shown while locked.</summary>
        public void SetLocked(bool isLocked, string prompt = null)
        {
            locked = isLocked;
            if (prompt != null) lockedPrompt = prompt;
        }
        public float HoldDuration => holdDuration;
        public UnityEvent OnOpened => onOpened;
        public UnityEvent OnClosed => onClosed;

        void Awake()
        {
            if (movingPart == null) movingPart = transform;
            _closedRotation = movingPart.localRotation;
            _closedPosition = movingPart.localPosition;
            _t = _target = startsOpen ? 1f : 0f;
            Apply();
        }

        void Start()
        {
            // Opened in an earlier session (e.g. the lighthouse gate pried with the crowbar): stay open.
            if (!string.IsNullOrEmpty(storyFlag) && Subject22.Story.StoryState.Has(storyFlag) && !IsOpen)
            {
                _t = _target = 1f;
                openableFrom = Side.Either;
                Apply();
            }
        }

        void Update()
        {
            if (Mathf.Approximately(_t, _target)) return;
            _t = Mathf.MoveTowards(_t, _target, Time.deltaTime / Mathf.Max(0.01f, openSeconds));
            Apply();
        }

        public string GetPrompt(PlayerInteractor interactor)
        {
            if (locked) return lockedPrompt;
            if (IsOpen) return closePrompt;
            if (!OnAllowedSide(interactor)) return wrongSidePrompt;
            if (!requiresToOpen.IsMet(interactor?.Inventory)) return requiresToOpen.MissingText(interactor?.Inventory);
            return openPrompt;
        }

        public bool CanInteract(PlayerInteractor interactor)
        {
            if (locked) return false;
            if (IsOpen) return canClose;
            return OnAllowedSide(interactor) && requiresToOpen.IsMet(interactor?.Inventory);
        }

        public void Interact(PlayerInteractor interactor)
        {
            if (!CanInteract(interactor)) return;
            if (IsOpen) { Close(); return; }
            requiresToOpen.ConsumeFrom(interactor?.Inventory);
            Open();
            // This hatch is already present in the generated scene. Other doors keep their normal behaviour.
            const string sunlight = Story.Act1Bunker.FlagHatchOpened;
            if (openPrompt != "Open hatch" || interactor == null) return;
            var bunker = GameObject.Find("Zone01_StartingBunker");
            if (bunker == null || !transform.IsChildOf(bunker.transform)) return;
            if (Story.StoryState.Has(sunlight) || Story.StoryState.Has("obj_a1_out")) return;
            void Complete() => Story.StoryState.Set(sunlight);
            if (!UI.CutsceneVideo.TryPlay(interactor.GetComponent<Player.FirstPersonController>(), "opening_the_hatch", Complete,
                (2f, "Agh— damn, that's bright."))) Complete();
        }

        /// <summary>Open from a script (story events) regardless of side.</summary>
        public void Open()
        {
            if (IsOpen) return;
            _target = 1f;
            // Once opened, a one-way latch is undone from both sides.
            openableFrom = Side.Either;
            if (!string.IsNullOrEmpty(storyFlag)) Subject22.Story.StoryState.Set(storyFlag);
            onOpened.Invoke();
        }

        public void Close()
        {
            if (!IsOpen) return;
            _target = 0f;
            onClosed.Invoke();
        }

        /// <summary>Lock it, e.g. the courtyard gate jammed by the Act V tremor. Closes it if open.</summary>
        public void Lock(string reason = null)
        {
            locked = true;
            if (!string.IsNullOrEmpty(reason)) lockedPrompt = reason;
            if (IsOpen) Close();
        }

        public void Unlock() => locked = false;

        bool OnAllowedSide(PlayerInteractor interactor)
        {
            if (openableFrom == Side.Either || interactor == null) return true;
            float side = Vector3.Dot(interactor.transform.position - transform.position, transform.forward);
            return openableFrom == Side.Front ? side >= 0f : side < 0f;
        }

        void Apply()
        {
            // Ease in and out so doors don't start and stop abruptly.
            float e = Mathf.SmoothStep(0f, 1f, _t);
            if (motion == Motion.Swing)
                movingPart.localRotation = _closedRotation * Quaternion.AngleAxis(swingAngle * e, swingAxis.normalized);
            else
                movingPart.localPosition = _closedPosition + slideOffset * e;
        }

        void OnDrawGizmosSelected()
        {
            if (openableFrom == Side.Either) return;
            // Green arrow points to the side the latch can be opened from.
            Gizmos.color = Color.green;
            Vector3 dir = openableFrom == Side.Front ? transform.forward : -transform.forward;
            Vector3 start = transform.position + Vector3.up;
            Gizmos.DrawLine(start, start + dir * 1.5f);
            Gizmos.DrawSphere(start + dir * 1.5f, 0.1f);
        }
    }
}
