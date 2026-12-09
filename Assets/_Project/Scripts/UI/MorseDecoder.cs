using System;
using System.Collections.Generic;
using Subject22.Interaction;
using Subject22.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Subject22.UI
{
    public sealed class MorseDecoder : MonoBehaviour
    {
        static readonly string[] Codes = ".- -... -.-. -.. . ..-. --. .... .. .--- -.- .-.. -- -. --- .--. --.- .-. ... - ..- ...- .-- -..- -.-- --..".Split(' ');
        const string Message = "SOS";
        readonly List<string> letters = new List<string>();
        string current = "", feedback = "";
        float pressed = -1, previousTime;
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
        void Mark(char symbol) { if (current.Length < 4 && letters.Count < 24) current += symbol; feedback = ""; }
        void Letter() { if (current.Length > 0) { letters.Add(current); current = ""; } }
        void Undo()
        {
            if (current.Length > 0) current = current.Substring(0,current.Length-1);
            else if (letters.Count > 0) { current = letters[letters.Count-1]; letters.RemoveAt(letters.Count-1); }
            feedback = "";
        }
        string Decode(string code)
        {
            int i = Array.IndexOf(Codes, code);
            return i < 0 ? "?" : ((char)('A'+i)).ToString();
        }
        void Update()
        {
            var k = Keyboard.current;
            if (k == null || !active) return;
            if (k.escapeKey.wasPressedThisFrame) { Close(); return; }
            if (k.spaceKey.wasPressedThisFrame) pressed = Time.unscaledTime;
            if (pressed >= 0 && k.spaceKey.wasReleasedThisFrame)
            { Mark(Time.unscaledTime - pressed >= .28f ? '-' : '.'); pressed = -1; }
            if (k.periodKey.wasPressedThisFrame) Mark('.');
            if (k.minusKey.wasPressedThisFrame) Mark('-');
            if (k.enterKey.wasPressedThisFrame) Letter();
            if (k.backspaceKey.wasPressedThisFrame) Undo();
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
            GUI.Label(new Rect(424,72,390,56),"Tap Space for a dot or hold for a dash. Press Enter after each letter, or use the buttons below.");
            GUI.Label(new Rect(424,139,390,58),"Typed Morse   " + string.Join("  /  ",letters) + "   " + current);
            string decoded = string.Join("",letters.ConvertAll(Decode)) + (current.Length>0 ? Decode(current) : "");
            GUI.Label(new Rect(424,204,388,32),"Decoded   " + decoded);
            if(GUI.Button(new Rect(424,250,76,38),"Dot  .")) Mark('.');
            if(GUI.Button(new Rect(508,250,76,38),"Dash  -")) Mark('-');
            if(GUI.Button(new Rect(592,250,120,38),"Next letter")) Letter();
            if(GUI.Button(new Rect(720,250,92,38),"Undo")) Undo();
            if(GUI.Button(new Rect(424,312,180,40),"Replay signal")) Replay();
            if(GUI.Button(new Rect(616,312,196,40),"Check message"))
            {
                if(decoded==Message) { var complete = solved; Close(); complete(); }
                else feedback = "Signal mismatch. Replay and check the letter gaps.";
            }
            GUI.Label(new Rect(424,368,392,50),feedback);
            if(GUI.Button(new Rect(710,428,102,34),"Close")) Close();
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
