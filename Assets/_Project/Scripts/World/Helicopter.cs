using UnityEngine;

namespace Subject22.World
{
    /// <summary>
    /// The rescue helicopter of the ending (LighthouseEnding): spins the main and tail rotors, and sways a little
    /// while it flies. Its path is driven by LighthouseEnding; it is built (hidden) by LighthouseBuilder, step 6.
    /// </summary>
    public sealed class Helicopter : MonoBehaviour
    {
        public Transform mainRotor, tailRotor;
        public Vector3 mainAxis = Vector3.up, tailAxis = Vector3.right;
        public float mainRpm = 280f, tailRpm = 1400f;

        void Update()
        {
            if (mainRotor != null) mainRotor.Rotate(mainAxis, mainRpm * 6f * Time.deltaTime, Space.Self);
            if (tailRotor != null) tailRotor.Rotate(tailAxis, tailRpm * 6f * Time.deltaTime, Space.Self);
        }
    }
}
