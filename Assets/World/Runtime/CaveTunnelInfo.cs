using UnityEngine;

namespace Subject22.World
{
    /// <summary>Attached to each generated cave tunnel so its role is readable in the inspector.</summary>
    public class CaveTunnelInfo : MonoBehaviour
    {
        [TextArea] public string note = "";
        public bool underwaterSection = false;
    }
}
