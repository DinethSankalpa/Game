using Subject22.Player;
using Subject22.UI;
using UnityEngine;

namespace Subject22.Story
{
    /// <summary>
    /// An invisible wall that keeps the player out of a place until its act (TODO S3). Walking up to it from
    /// outside says why ("I should check the camp first."). Placed by Subject 22 > Build Steps > 8.
    ///
    /// The gate's forward axis points into the gated place. Its own collider is a trigger zone round the wall
    /// (for the line); the solid wall is the child "Wall". Both are on Ignore Raycast, so they never block
    /// interaction prompts or ground checks.
    ///
    /// An act counts as reached when "act{N}_started" or "act{N-1}_complete" is set (Act I sets act1_complete).
    /// The act state machine (S2) should set those flags. Dev tools: O turns every gate off and on.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public sealed class ActGate : MonoBehaviour
    {
        [Tooltip("The wall opens when this act is reached.")]
        [SerializeField, Range(2, 7)] int opensAtAct = 2;
        [Tooltip("Closes again once the act after this one is reached. 0 = stays open.")]
        [SerializeField, Range(0, 7)] int closesAfterAct;
        [TextArea] [SerializeField] string message = "I should check the camp first.";
        [SerializeField] BoxCollider wall;
        [SerializeField] float repeatSeconds = 6f;

        /// <summary>False: every gate is open (dev tools, testing).</summary>
        public static bool Enforced = true;

        float _nextSay;

        public int OpensAtAct => opensAtAct;
        public int ClosesAfterAct => closesAfterAct;
        public string Message => message;
        public BoxCollider Wall => wall;

        public static bool ActReached(int act) =>
            act <= 1 || StoryState.Has($"act{act}_started") || StoryState.Has($"act{act - 1}_complete");

        public bool IsOpen => !Enforced || (ActReached(opensAtAct) && (closesAfterAct <= 0 || !ActReached(closesAfterAct + 1)));

        public void Configure(int opens, int closesAfter, string text, BoxCollider wallCollider)
        {
            opensAtAct = opens;
            closesAfterAct = closesAfter;
            message = text;
            wall = wallCollider;
        }

        void Awake() => GetComponent<BoxCollider>().isTrigger = true;

        void Update()
        {
            if (wall != null) wall.enabled = !IsOpen;
        }

        void OnTriggerEnter(Collider other) => TrySay(other);
        void OnTriggerStay(Collider other) => TrySay(other);

        void TrySay(Collider other)
        {
            if (IsOpen || Time.time < _nextSay || string.IsNullOrEmpty(message)) return;
            var player = other.GetComponentInParent<FirstPersonController>();
            if (player == null) return;
            // Only from outside: someone teleported in (testing) doesn't need telling.
            if (Vector3.Dot(player.transform.position - transform.position, transform.forward) > 0f) return;
            _nextSay = Time.time + repeatSeconds;
            ScreenUI.Say(message);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetForPlayMode() => Enforced = true;

        // Outline only, so the Game view (with Gizmos on) isn't washed red when you stand at a gate.
        // The wall is filled in only while the gate is selected.
        void OnDrawGizmos()
        {
            if (wall == null) return;
            Gizmos.color = new Color(0.9f, 0.2f, 0.2f, 0.8f);
            Gizmos.matrix = wall.transform.localToWorldMatrix;
            Gizmos.DrawWireCube(wall.center, wall.size);
        }

        void OnDrawGizmosSelected()
        {
            if (wall == null) return;
            Gizmos.color = new Color(0.9f, 0.2f, 0.2f, 0.25f);
            Gizmos.matrix = wall.transform.localToWorldMatrix;
            Gizmos.DrawCube(wall.center, wall.size);
        }
    }
}
