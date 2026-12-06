using Subject22.Player;
using Subject22.UI;
using UnityEngine;
using UnityEngine.Events;

namespace Subject22.Story
{
    /// <summary>
    /// A zone that fires when the player walks in: says monologue lines, shows a hint, sets a story
    /// flag and runs an event. Example: the Act I cliff edge ("What the hell happened? Am I floating?").
    /// Needs a collider set to Is Trigger (added automatically).
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class StoryTrigger : MonoBehaviour
    {
        [Tooltip("Only fire once this flag is set. Leave empty to always fire.")]
        [SerializeField] string requiresFlag = "";
        [Tooltip("Don't fire if this flag is already set (e.g. its own flag, so it fires once per playthrough).")]
        [SerializeField] string skipIfFlag = "";
        [SerializeField] string setsFlag = "";
        [TextArea] [SerializeField] string[] sayLines = new string[0];
        [SerializeField] string hint = "";
        [SerializeField] bool oneShot = true;
        [SerializeField] UnityEvent onTriggered = new UnityEvent();

        bool _fired;
        public void RestoreFlag()
        {
            if (!string.IsNullOrEmpty(setsFlag)) _fired = StoryState.Has(setsFlag);
        }

        public UnityEvent OnTriggered => onTriggered;

        void Reset()
        {
            GetComponent<Collider>().isTrigger = true;
        }

        void Awake()
        {
            GetComponent<Collider>().isTrigger = true;
        }

        void OnTriggerEnter(Collider other)
        {
            if (_fired && oneShot) return;
            if (other.GetComponentInParent<FirstPersonController>() == null) return;
            if (!string.IsNullOrEmpty(requiresFlag) && !StoryState.Has(requiresFlag)) return;
            if (!string.IsNullOrEmpty(skipIfFlag) && StoryState.Has(skipIfFlag)) return;

            _fired = true;
            ScreenUI.Say(sayLines);
            if (!string.IsNullOrEmpty(hint)) ScreenUI.Hint(hint);
            StoryState.Set(setsFlag);
            onTriggered.Invoke();
        }

        void OnDrawGizmos()
        {
            var box = GetComponent<BoxCollider>();
            if (box == null) return;
            Gizmos.color = new Color(1f, 0.6f, 0.1f, 0.25f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawCube(box.center, box.size);
        }
    }
}
