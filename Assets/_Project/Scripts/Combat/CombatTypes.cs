using System;
using UnityEngine;

namespace Subject22.Combat
{
    /// <summary>
    /// How an enemy attack can be answered (TODO F3), shown as a highlight on the attacker just before it lands.
    /// Yellow: parry (Q) or dodge (Left Ctrl). Red: dodge only; a parry fails and the hit lands.
    /// </summary>
    public enum Telegraph { Yellow, Red }

    /// <summary>What happened to an attack aimed at the player.</summary>
    public enum AttackOutcome { Hit, Parried, Dodged, Missed }

    /// <summary>One move in a creature's moveset (TODO A2).</summary>
    [Serializable]
    public struct CreatureMove
    {
        public string name;
        public Telegraph telegraph;
        [Tooltip("Damage to the player's health when it lands.")]
        public float damage;
        [Tooltip("Starts when the player is closer than this (metres from the creature's front).")]
        public float range;
        [Tooltip("Shortest distance it is used from (the charge needs a run-up).")]
        public float minRange;
        [Tooltip("Wind-up: the highlight shows for this long before the hit.")]
        public float windup;
        [Tooltip("How far the creature lunges forward as it strikes.")]
        public float lunge;
        [Tooltip("Recovery after the strike, before it can move or attack again.")]
        public float recovery;
        [Tooltip("Seconds before this move can be used again.")]
        public float cooldown;
        [Tooltip("How likely this move is picked among the ones in range.")]
        public float weight;
        [Tooltip("Follow-up strikes in the same move (the bear's swipe combo), each with its own short wind-up.")]
        public int repeats;

        public static CreatureMove Make(string name, Telegraph t, float damage, float range, float windup, float lunge,
                                        float recovery, float cooldown, float weight = 1f, float minRange = 0f, int repeats = 0) =>
            new CreatureMove { name = name, telegraph = t, damage = damage, range = range, windup = windup, lunge = lunge,
                               recovery = recovery, cooldown = cooldown, weight = weight, minRange = minRange, repeats = repeats };
    }

    /// <summary>A hit the player lands on something (a creature).</summary>
    public struct PlayerHit
    {
        public float damage;
        public bool heavy;
        public Vector3 point;
        public Vector3 direction;
        /// <summary>An arrow, not a blade.</summary>
        public bool ranged;
        /// <summary>An arrow that hit the head (the damage already includes the headshot bonus).</summary>
        public bool headshot;
    }

    /// <summary>Something whose head an arrow can hit for extra damage (GDD: bow 100 body, 200 headshot).</summary>
    public interface IHasHead
    {
        bool IsHead(Vector3 point);
    }

    /// <summary>Anything the player's weapon can hurt.</summary>
    public interface IDamageable
    {
        bool Alive { get; }
        void TakeHit(PlayerHit hit);
    }
}
