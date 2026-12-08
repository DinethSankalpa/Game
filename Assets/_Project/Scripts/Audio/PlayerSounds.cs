using Subject22.Player;
using UnityEngine;

namespace Subject22.Audio
{
    /// <summary>
    /// The player's own sounds from the sound bank: a splash when falling into deep water (swimming starts),
    /// and fast breathing when stamina runs out. Lives on the Player (step 8).
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class PlayerSounds : MonoBehaviour
    {
        AudioSource _src;
        PlayerTraversal _trav;
        PlayerStamina _stamina;
        bool _wasSwimming, _wasExhausted;
        float _nextBreath, _nextCreak;

        void Awake()
        {
            _src = GetComponent<AudioSource>();
            _src.playOnAwake = false;
            _src.spatialBlend = 0f;
            _trav = GetComponent<PlayerTraversal>();
            _stamina = GetComponent<PlayerStamina>();
        }

        void Update()
        {
            bool swimming = _trav != null && _trav.Current == PlayerTraversal.State.Swimming;
            if (swimming && !_wasSwimming) Play("Player.Splash", 0.8f);
            _wasSwimming = swimming;

            // Heavy breathing whenever stamina is low (below a quarter), not only when it runs out.
            bool low = _stamina != null && (_stamina.IsExhausted || _stamina.Normalized < 0.25f);
            if (low && Time.time > _nextBreath)
            {
                Play("Player.Breathing", 0.5f);
                _nextBreath = Time.time + 4.5f;
            }
            _wasExhausted = low;

            // Old floorboards creak under the player in abandoned buildings and bunkers.
            var cc = GetComponent<CharacterController>();
            if (cc != null && cc.isGrounded && cc.velocity.sqrMagnitude > 1f && Time.time > _nextCreak
                && Physics.Raycast(transform.position + Vector3.up * 0.3f, Vector3.down, out var floor, 0.8f, ~0, QueryTriggerInteraction.Ignore)
                && !(floor.collider is TerrainCollider) && IsBuilding(floor.collider.transform))
            {
                Play("World.FloorCreak", 0.35f);
                _nextCreak = Time.time + Random.Range(1.6f, 3.5f);
            }
        }

        static bool IsBuilding(Transform t)
        {
            for (int i = 0; t != null && i < 6; i++, t = t.parent)
                if (t.name.StartsWith("Model_") || t.name.StartsWith("Zone01_StartingBunker") || t.name.StartsWith("Zone06_ChurchBunker") || t.name.StartsWith("FG_")) return true;
            return false;
        }

        void Play(string key, float volume)
        {
            var clip = SoundBank.Pick(key);
            if (clip != null) _src.PlayOneShot(clip, volume);
        }
    }
}
