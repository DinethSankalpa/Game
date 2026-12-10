using Subject22.UI;
using UnityEngine;

namespace Subject22.Story
{
    /// <summary>
    /// A voice line (VOICE_LINES id) with its subtitle, said by <see cref="Say"/>: hook it to a pickup's or an
    /// interactable's event in the world build, e.g. the church cables (A4_15). Says it once.
    /// </summary>
    public sealed class SayLine : MonoBehaviour
    {
        [SerializeField] string voiceId = "";
        [TextArea] [SerializeField] string text = "";
        bool _said;

        public void Configure(string id, string line) { voiceId = id; text = line; }

        public void Say()
        {
            if (_said) return;
            _said = true;
            ScreenUI.SayVoice(voiceId, text);
        }
    }
}
