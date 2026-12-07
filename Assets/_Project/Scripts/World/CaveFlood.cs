using Subject22.Story;
using UnityEngine;

namespace Subject22.World
{
    /// <summary>
    /// The Act V cave flood (TODO S5). It turns the FloodWater_Cave_ActV water on once Act V is reached
    /// (<see cref="ActGate.ActReached"/>: act5_started or act4_complete). The shortcut's dip then becomes a swim,
    /// with an underwater stretch where the tunnel ceiling is below the water (dive with C, see PlayerTraversal).
    /// The water object starts switched off, so this lives on its own object. Built by Subject 22 > Build Steps > 8.
    /// K in the dev tools floods it early.
    /// </summary>
    public class CaveFlood : MonoBehaviour
    {
        [SerializeField] GameObject water;
        [SerializeField] int act = 5;

        /// <summary>Dev tools: flood the cave whatever the act.</summary>
        public static bool DevFlood;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetForPlayMode() => DevFlood = false;

        public GameObject Water => water;
        public int Act => act;

        /// <summary>Used by the world build (step 8).</summary>
        public void Configure(GameObject water, int act)
        {
            this.water = water;
            this.act = act;
        }

        public bool Flooded => DevFlood || ActGate.ActReached(act);

        void Update()
        {
            if (water == null) return;
            bool on = Flooded;
            if (water.activeSelf != on) water.SetActive(on);
        }
    }
}
