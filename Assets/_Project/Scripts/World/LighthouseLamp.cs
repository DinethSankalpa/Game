using UnityEngine;

namespace Subject22.World
{
    /// <summary>
    /// The signalman's lamp on the Island 3 lighthouse gallery. The Morse system will drive it later
    /// (SetOn per flash); for now it can simply be on or off. GDD: flashes only read at night.
    /// </summary>
    public class LighthouseLamp : MonoBehaviour
    {
        [SerializeField] Light lamp;
        [Tooltip("Glowing lens object, shown while the lamp is on.")]
        [SerializeField] GameObject glow;
        [Tooltip("On at the start of Play. Turn off once the day/night cycle controls it.")]
        [SerializeField] bool onAtStart = true;

        public bool IsOn { get; private set; }

        /// <summary>Where the light sits, for aiming the player's view or the Morse camera.</summary>
        public Vector3 SignalPoint => lamp != null ? lamp.transform.position : transform.position;

        void Start() => SetOn(onAtStart);

        public void SetOn(bool on)
        {
            IsOn = on;
            if (lamp != null) lamp.enabled = on;
            if (glow != null) glow.SetActive(on);
        }
    }
}
