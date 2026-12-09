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
            foreach (char letter in Message)
            {
                foreach (char mark in Codes[letter - 'A'])
                {
                    int length = unit * (mark == '.' ? 1 : 3);
                    for (int i = 0; i < length; i++)
                    {
                        float envelope = Mathf.Clamp01(Mathf.Min(i, length - 1 - i) / 100f);
                        samples.Add(envelope * Mathf.Sin(2 * Mathf.PI * 650 * i / rate));
                    }
                    samples.AddRange(new float[unit]);
                }
                samples.AddRange(new float[2 * unit]);
            }
            var clip = AudioClip.Create("Radio transmission", samples.Count, 1, rate, false);
            clip.SetData(samples.ToArray(), 0);
            return clip;
        }

        void Replay() { receiver.Stop(); receiver.clip = transmission; receiver.Play(); }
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
                : "Signal mismatch. Replay and check the letter gaps.";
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
            GUI.Label(new Rect(30,70,344,68),"Short beep = dot. Long beep = dash. A longer pause ends a letter. Match each group to the chart.");
            for (int i=0;i<26;i++)
                GUI.Label(new Rect(36+(i/9)*116,150+(i%9)*32,110,29), $"{(char)('A'+i)}     {Codes[i]}");
            GUI.Box(new Rect(404,38,432,444),"RECEIVED MESSAGE");
            GUI.Label(new Rect(424,72,390,56),"Listen to the signal, use the chart, then type the decoded letters.");
            var key = Event.current;
            bool submit = key.type == EventType.KeyDown &&
                (key.keyCode == KeyCode.Return || key.keyCode == KeyCode.KeypadEnter);
            bool cancel = key.type == EventType.KeyDown && key.keyCode == KeyCode.Escape;
            if (submit || cancel) key.Use();

            GUI.Label(new Rect(424,133,390,24),"Your answer");
            GUI.SetNextControlName("MorseAnswer");
            string typed = GUI.TextField(new Rect(424,160,388,40), answer, 24);
            string normalized = new string(typed.ToUpperInvariant().Where(c => c >= 'A' && c <= 'Z').ToArray());
            if (normalized != answer)
            {
                answer = normalized;
                feedback = "";
            }

            if (GUI.Button(new Rect(424,229,180,40),"Replay signal"))
            {
                Replay();
                focusAnswer = true;
            }
            if (GUI.Button(new Rect(616,229,196,40),"Check message") || submit) CheckAnswer();
            GUI.Label(new Rect(424,288,392,50),feedback);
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
