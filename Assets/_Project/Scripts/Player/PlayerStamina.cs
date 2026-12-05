using System;
using UnityEngine;

namespace Subject22.Player
{
    /// <summary>
    /// Stamina pool for sprinting, jumping and (later) dodging and heavy attacks.
    /// GDD 3.2: stamina also stands for hunger; eating restores it (see <see cref="Restore"/>).
    /// </summary>
    public class PlayerStamina : MonoBehaviour
    {
        [SerializeField] float maxStamina = 100f;
        [Tooltip("Stamina regained per second once the regen delay has passed.")]
        [SerializeField] float regenPerSecond = 15f;
        [Tooltip("Seconds after the last spend before stamina starts to come back.")]
        [SerializeField] float regenDelay = 1f;
        [Tooltip("Sprinting can't start again until stamina is back above this value after running dry.")]
        [SerializeField] float exhaustedThreshold = 20f;

        float _current;
        float _lastSpendTime = -999f;
        bool _exhausted;

        public float Max => maxStamina;
        public float Current => _current;
        public float Normalized => maxStamina > 0f ? _current / maxStamina : 0f;
        /// <summary>True after running dry, until stamina recovers past the exhausted threshold.</summary>
        public bool IsExhausted => _exhausted;

        /// <summary>Raised whenever the value changes: (current, max).</summary>
        public event Action<float, float> Changed;

        void Awake() => _current = maxStamina;

        void Update()
        {
            if (_current >= maxStamina || Time.time - _lastSpendTime < regenDelay) return;
            SetCurrent(_current + regenPerSecond * Time.deltaTime);
        }

        /// <summary>Spend a one-off amount (jump, dodge). Returns false and spends nothing if there isn't enough.</summary>
        public bool TrySpend(float amount)
        {
            if (_exhausted || _current < amount) return false;
            Spend(amount);
            return true;
        }

        /// <summary>Drain continuously (sprinting). Call every frame with amountPerSecond * deltaTime.</summary>
        public void Drain(float amount)
        {
            if (amount <= 0f) return;
            Spend(Mathf.Min(amount, _current));
        }

        /// <summary>Add stamina, e.g. from eating a ration.</summary>
        public void Restore(float amount) => SetCurrent(_current + amount);

        /// <summary>Change the maximum (levelling: +20 per level) and optionally refill.</summary>
        public void SetMax(float newMax, bool refill)
        {
            maxStamina = Mathf.Max(1f, newMax);
            SetCurrent(refill ? maxStamina : Mathf.Min(_current, maxStamina));
        }

        void Spend(float amount)
        {
            _lastSpendTime = Time.time;
            SetCurrent(_current - amount);
            if (_current <= 0.01f) _exhausted = true;
        }

        void SetCurrent(float value)
        {
            float clamped = Mathf.Clamp(value, 0f, maxStamina);
            if (_exhausted && clamped >= exhaustedThreshold) _exhausted = false;
            if (Mathf.Approximately(clamped, _current)) { _current = clamped; return; }
            _current = clamped;
            Changed?.Invoke(_current, maxStamina);
        }
    }
}
