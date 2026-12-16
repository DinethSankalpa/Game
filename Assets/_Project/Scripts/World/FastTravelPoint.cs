using System;
using System.Collections.Generic;
using Subject22.Player;
using Subject22.Story;
using Subject22.UI;
using UnityEngine;

namespace Subject22.World
{
    /// <summary>
    /// A campsite the player can fast travel to from the world map (TODO M2). Walking up to it the first time
    /// unlocks it ("camp_{id}" story flag). Fast travel as a whole opens at the campsite marked
    /// unlocksFastTravel (the church bunker, Docs/MAP_LAYOUT.md); with the act gates off (O) it is always open.
    /// A camp can't be travelled to before its act, or after closedAtAct (the starting bunker collapses in Act V).
    /// Placed on the FastTravel_Campsite* markers by Subject 22 > Build Steps > 8.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FastTravelPoint : MonoBehaviour
    {
        public const string SystemFlag = "fast_travel_unlocked";

        [SerializeField] string id = "camp";
        [SerializeField] string label = "Campsite";
        [Tooltip("Where the player stands after travelling here (on the ground).")]
        [SerializeField] Vector3 arrival;
        [SerializeField] float arrivalYaw;
        [SerializeField, Range(1, 7)] int opensAtAct = 1;
        [Tooltip("0 = never closes. Otherwise closed once this act is reached.")]
        [SerializeField, Range(0, 7)] int closedAtAct;
        [Tooltip("Finding this camp turns fast travel on.")]
        [SerializeField] bool unlocksFastTravel;
        [SerializeField] float unlockRadius = 7f;

        static readonly List<FastTravelPoint> Active = new List<FastTravelPoint>();

        /// <summary>Set by later systems (combat) to block travel: return a reason, or null when travel is fine.</summary>
        public static Func<string> ExtraBlock;

        Transform _player;

        public string Id => id;
        public string Label => label;
        public Vector3 Arrival => arrival;
        public float ArrivalYaw => arrivalYaw;
        public int OpensAtAct => opensAtAct;
        public bool UnlocksFastTravel => unlocksFastTravel;
        public string Flag => "camp_" + id;
        public bool Found => StoryState.Has(Flag);
        public static IReadOnlyList<FastTravelPoint> All => Active;
        public static bool SystemOpen => !ActGate.Enforced || StoryState.Has(SystemFlag);

        public void Configure(string campId, string campLabel, Vector3 arrivalPoint, float yaw, int opens, int closes, bool unlocksSystem)
        {
            id = campId;
            label = campLabel;
            arrival = arrivalPoint;
            arrivalYaw = yaw;
            opensAtAct = opens;
            closedAtAct = closes;
            unlocksFastTravel = unlocksSystem;
        }

        void OnEnable() { if (!Active.Contains(this)) Active.Add(this); }
        void OnDisable() => Active.Remove(this);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetForPlayMode() => ExtraBlock = null;

        void Update()
        {
            if (Found) return;
            if (_player == null)
            {
                var fpc = FindAnyObjectByType<FirstPersonController>();
                if (fpc == null) return;
                _player = fpc.transform;
            }
            var d = _player.position - arrival;
            if (Mathf.Abs(d.y) > 5f || d.x * d.x + d.z * d.z > unlockRadius * unlockRadius) return;
            if (_player.TryGetComponent<LocationRestrictions>(out var restrictions) &&
                (restrictions.DestinationBlock(_player.position) != null || restrictions.DestinationBlock(arrival) != null)) return;
            StoryState.Set(Flag);
            // Dying wakes you at the last camp you found (until checkpoints, S6, take over).
            var survivor = _player.GetComponent<Survivor>();
            if (survivor != null) survivor.Respawn = transform;
            if (unlocksFastTravel && !StoryState.Has(SystemFlag))
            {
                StoryState.Set(SystemFlag);
                ScreenUI.Hint($"Campsite found: {label}\nFast travel unlocked. Press M to open the map.", 6f);
            }
            else
                ScreenUI.Hint(SystemOpen ? $"Campsite found: {label}\nYou can fast travel here from the map (M)."
                                         : $"Campsite found: {label}", 5f);
        }

        /// <summary>Why the player can't travel here right now, or null if they can.</summary>
        public string BlockReason()
        {
            if (!Found) return "You haven't found this camp yet.";
            var story = StoryBeats.TravelBlock(id);   // Act V: only the camp the story is heading for
            if (story != null) return story;
            if (!SystemOpen) return "Fast travel opens at the church bunker.";
            if (LocationRestrictions.Enforced && !ActGate.ActReached(opensAtAct)) return "Not yet.";
            if (closedAtAct > 0 && ActGate.ActReached(closedAtAct)) return "There's no way back there now.";
            var player = FindAnyObjectByType<LocationRestrictions>();
            return player != null ? player.DestinationBlock(arrival) : null;
        }

        /// <summary>Why the player can't fast travel from where they are, or null if they can.</summary>
        public static string BlockReasonNow(FirstPersonController fpc)
        {
            if (fpc == null) return "No player.";
            if (fpc.MovementSuspended) return "You can't travel while climbing, swimming or rowing.";
            if (!fpc.IsGrounded) return "You can't travel in mid-air.";
            return ExtraBlock?.Invoke();
        }

        /// <summary>Fade out, move the player to the camp, fade back in.</summary>
        public void TravelHere(FirstPersonController fpc)
        {
            var traversal = fpc.GetComponent<PlayerTraversal>();
            const string burialSeen = "cutscene_burial_seen";
            ScreenUI.FadeThrough(Color.black, 0.6f, () =>
            {
                if (BlockReason() != null) return;
                if (traversal != null) traversal.Cancel();
                fpc.Teleport(arrival + Vector3.up * 0.05f, arrivalYaw);
                if (id == "church_bunker" && ActGate.ActReached(5) && !ActGate.ActReached(7) &&
                    StoryState.Has(StoryBeats.BunkerFloodedFlag) && !StoryState.Has(burialSeen))
                {
                    if (!CutsceneVideo.TryPlay(fpc, "burial_of_the_girl", () => StoryState.Set(burialSeen), (2f, "Rest in peace.")))
                    { ScreenUI.Say("Rest in peace."); StoryState.Set(burialSeen); }
                }
            }, 0.5f, 0.9f);
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.4f, 1f, 0.6f, 0.9f);
            Gizmos.DrawWireSphere(arrival + Vector3.up * 0.9f, 0.5f);
            Gizmos.DrawLine(arrival, arrival + Quaternion.Euler(0f, arrivalYaw, 0f) * Vector3.forward * 1.5f);
        }
    }
}
