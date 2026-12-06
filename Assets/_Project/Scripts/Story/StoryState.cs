using System;
using System.Collections.Generic;
using UnityEngine;

namespace Subject22.Story
{
    /// <summary>
    /// What has happened so far in the story, as named flags: "act1_ate_food", "act1_radio_tested"...
    /// Later acts check these instead of keeping their own state. Act I checkpoints persist these flags.
    /// </summary>
    public static class StoryState
    {
        static readonly HashSet<string> Flags = new HashSet<string>();

        /// <summary>Raised when a flag is set for the first time.</summary>
        public static event Action<string> FlagSet;

        public static bool Has(string flag) => !string.IsNullOrEmpty(flag) && Flags.Contains(flag);

        public static void Set(string flag)
        {
            if (string.IsNullOrEmpty(flag) || !Flags.Add(flag)) return;
            Debug.Log($"Story: {flag}");
            FlagSet?.Invoke(flag);
        }

        public static void Clear(string flag) => Flags.Remove(flag);

        public static IEnumerable<string> All => Flags;

        // Play mode starts without a domain reload in this project, so statics must be cleared by hand.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetForPlayMode()
        {
            Flags.Clear();
            FlagSet = null;
        }
    }
}
