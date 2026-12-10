using System;
using System.Collections.Generic;
using Subject22.Interaction;
using Subject22.Player;
using UnityEngine;
using System.Linq;

namespace Subject22.UI
{
    public sealed class MorseDecoder : MonoBehaviour
    {
        static readonly string[] Codes = ".- -... -.-. -.. . ..-. --. .... .. .--- -.- .-.. -- -. --- .--. --.- .-. ... - ..- ...- .-- -..- -.-- --..".Split(' ');
        const string Message = "SOS";
        string answer = "", feedback = "";
        float previousTime;
        bool focusAnswer = true;
        Action solved;
        FirstPersonController player;
        bool previousInput, previousCursor;
        CursorLockMode previousLock;
        AudioSource receiver;
        AudioClip transmission;
        bool active;
        // Play-test: one continuous beep stream hid where letters ended. Each mark's time in the signal, so the
        // panel can write the code out as it is heard, one box per letter, and say when the message is over.
        struct Mark { public int letter, index, start, end; }
        static readonly List<Mark> Marks = new List<Mark>();
        static int _total;

        public static void Open(PlayerInteractor user, Action complete)
        {
            if (!user || user.GetComponent<MorseDecoder>()) return;
            var panel = user.gameObject.AddComponent<MorseDecoder>();
            panel.solved = complete;
            panel.player = user.GetComponent<FirstPersonController>();
            panel.previousInput = panel.player.InputEnabled;
            panel.previousLock = Cursor.lockState;
            panel.previousCursor = Cursor.visible;
            panel.previousTime = Time.timeScale;
            panel.active = true;
            panel.player.InputEnabled = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Time.timeScale = 0;
            panel.receiver = user.gameObject.AddComponent<AudioSource>();
            panel.receiver.ignoreListenerPause = true;
            panel.receiver.volume = .35f;
            panel.transmission = MakeSignal();
            panel.Replay();
        }

        static AudioClip MakeSignal()
        {
            const int rate = 22050, unit = 3308;
            var samples = new List<float>();
            Marks.Clear();
            for (int li = 0; li < Message.Length; li++)
            {
                char letter = Message[li];
                string code = Codes[letter - 'A'];
                for (int mi = 0; mi < code.Length; mi++)
                {
                    char mark = code[mi];
                    int length = unit * (mark == '.' ? 1 : 3);
                    Marks.Add(new Mark { letter = li, index = mi, start = samples.Count, end = samples.Count + length });
                    for (int i = 0; i < length; i++)
                    {
                        float envelope = Mathf.Clamp01(Mathf.Min(i, length - 1 - i) / 100f);
                        samples.Add(envelope * Mathf.Sin(2 * Mathf.PI * 650 * i / rate));
                    }
                    samples.AddRange(new float[unit]);
                }
                samples.AddRange(new float[6 * unit]);   // a long gap between letters (was 2 units)
            }
            samples.AddRange(new float[4 * unit]);   // quiet at the end: the message is over
            _total = samples.Count;
            var clip = AudioClip.Create("Radio transmission", samples.Count, 1, rate, false);
            clip.SetData(samples.ToArray(), 0);
            return clip;
        }

        void Replay() { receiver.Stop(); receiver.clip = transmission; receiver.Play(); }

        /// <summary>Where the signal is, in samples: the end once it has finished, so the whole code stays on screen.</summary>
        int Heard()
        {
            if (receiver != null && receiver.isPlaying) return receiver.timeSamples;
            return _total;
        }

        /// <summary>The code as heard so far: one box per letter, its marks filling in as they play.</summary>
        void DrawReceived(Rect area)
        {
            int at = Heard();
            int letters = Message.Length;
            float gap = 12f, w = (area.width - gap * (letters - 1)) / letters;
            var boxStyle = new GUIStyle(GUI.skin.box) { fontSize = 30, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            var small = new GUIStyle(GUI.skin.label) { fontSize = 13, alignment = TextAnchor.MiddleCenter };
            for (int l = 0; l < letters; l++)
            {
                string code = "";
                bool playing = false;
                foreach (var m in Marks)
                {
                    if (m.letter != l || at < m.start) continue;
                    code += Codes[Message[l] - 'A'][m.index] == '.' ? "•" : "—";
                    if (at < m.end) playing = true;
                }
                var r = new Rect(area.x + l * (w + gap), area.y, w, area.height - 18f);
                var old = GUI.color;
                if (playing) GUI.color = new Color(1f, 0.85f, 0.4f);
                GUI.Box(r, code.Length > 0 ? code : " ", boxStyle);
                GUI.color = old;
                GUI.Label(new Rect(r.x, r.yMax, r.width, 18f), $"Letter {l + 1}", small);
            }
            bool over = at >= _total || (Marks.Count > 0 && at >= Marks[Marks.Count - 1].end);
            if (over) GUI.Label(new Rect(area.x, area.yMax + 2f, area.width, 20f), "END OF MESSAGE", small);
        }
        void CheckAnswer()
        {
            if (answer == Message)
            {
                Close();
                solved?.Invoke();
                return;
            }

            feedback = answer.Length == 0
                ? "Type the letters you heard."
                : "Not quite. Compare each box with the chart.";
            focusAnswer = true;
        }

        void OnGUI()
        {
            if (!active) return;
            GUI.depth = -1000;
            var old = GUI.matrix;
            float scale = Mathf.Min(Screen.width/850f, Screen.height/500f);
            GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width-850*scale)/2,(Screen.height-500*scale)/2),Quaternion.identity,new Vector3(scale,scale,1));
            GUI.Box(new Rect(0,0,850,500), "RADIO   /   SIGNAL DECODER");
            GUI.Box(new Rect(14,38,378,444),"MORSE REFERENCE");
            GUI.Label(new Rect(30,70,344,68),"Short beep = • (dot). Long beep = — (dash). A long pause ends a letter. Match each box to the chart.");
            for (int i=0;i<26;i++)
                GUI.Label(new Rect(36+(i/9)*116,150+(i%9)*32,110,29), $"{(char)('A'+i)}     {Codes[i].Replace('.', '•').Replace('-', '—')}");
            GUI.Box(new Rect(404,38,432,444),"RECEIVED MESSAGE");
            GUI.Label(new Rect(424,64,390,40),$"The signal is {Message.Length} letters long. Each box below fills in as a letter is heard; match it to the chart.");
            DrawReceived(new Rect(424,106,388,80));
            var key = Event.current;
            bool submit = key.type == EventType.KeyDown &&
                (key.keyCode == KeyCode.Return || key.keyCode == KeyCode.KeypadEnter);
            bool cancel = key.type == EventType.KeyDown && key.keyCode == KeyCode.Escape;
            if (submit || cancel) key.Use();

            GUI.Label(new Rect(424,214,390,24),"Your answer");
            GUI.SetNextControlName("MorseAnswer");
            string typed = GUI.TextField(new Rect(424,238,388,40), answer, 24);
            string normalized = new string(typed.ToUpperInvariant().Where(c => c >= 'A' && c <= 'Z').ToArray());
            if (normalized != answer)
            {
                answer = normalized;
                feedback = "";
            }

            if (GUI.Button(new Rect(424,292,180,40),"Replay signal"))
            {
                Replay();
                focusAnswer = true;
            }
            if (GUI.Button(new Rect(616,292,196,40),"Check message") || submit) CheckAnswer();
            GUI.Label(new Rect(424,342,392,50),feedback);
            if (GUI.Button(new Rect(710,428,102,34),"Close") || cancel) Close();

            if (active && focusAnswer && Event.current.type == EventType.Repaint)
            {
                GUI.FocusControl("MorseAnswer");
                focusAnswer = false;
            }
            GUI.matrix = old;
        }

        void Close() { Restore(); Destroy(this); }
        void OnDestroy() { Restore(); }
        void Restore()
        {
            if (!active) return;
            active = false;
            Time.timeScale = previousTime;
            if (player) player.InputEnabled = previousInput;
            Cursor.lockState = previousLock;
            Cursor.visible = previousCursor;
            if (receiver) { receiver.Stop(); Destroy(receiver); }
            if (transmission) Destroy(transmission);
        }
    }
}
