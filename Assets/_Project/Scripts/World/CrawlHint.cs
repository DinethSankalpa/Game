using Subject22.Player;
using Subject22.UI;
using UnityEngine;

namespace Subject22.World
{
    /// <summary>
    /// A trigger just before a crawl-only gap (the cave's tight gap): while the player stands or crouches in it,
    /// "Press Z to crawl" shows (play-test: there was no message before the narrow path). Placed by step 8.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public sealed class CrawlHint : MonoBehaviour
    {
        [SerializeField] string text = "Too low to crouch through. Press *Z* to crawl (W to move, Z again to get up).";
        float _next;

        void Reset() => GetComponent<BoxCollider>().isTrigger = true;

        void OnTriggerStay(Collider other)
        {
            if (Time.time < _next) return;
            var fpc = other.GetComponentInParent<FirstPersonController>();
            if (fpc == null || fpc.IsProne) return;
            _next = Time.time + 8f;
            ScreenUI.Hint(text, 4f);
        }
    }
}
