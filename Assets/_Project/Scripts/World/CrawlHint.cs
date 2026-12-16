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
        [Tooltip("Show it once only (any hint, not just the crawl one).")]
        [SerializeField] bool once;
        [Tooltip("Not shown while the player is lying down (the crawl hint). Off for other hints.")]
        [SerializeField] bool skipWhenProne = true;
        float _next;
        bool _shown;

        /// <summary>Reused for other "you are here, do this" hints (e.g. the grappling hook platform). Built by step 8.</summary>
        public void Configure(string hint, bool onlyOnce)
        {
            text = hint;
            once = onlyOnce;
            skipWhenProne = false;
        }

        void Reset() => GetComponent<BoxCollider>().isTrigger = true;

        void OnTriggerStay(Collider other)
        {
            if (Time.time < _next || (once && _shown)) return;
            var fpc = other.GetComponentInParent<FirstPersonController>();
            if (fpc == null || (skipWhenProne && fpc.IsProne)) return;
            _next = Time.time + 8f;
            _shown = true;
            ScreenUI.Hint(text, 4f);
        }
    }
}
