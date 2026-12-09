using System.Collections.Generic;
using System.IO;
using System.Linq;
using Subject22.Cinematics;
using UnityEditor;
using UnityEngine;

namespace Subject22.World
{
    /// <summary>
    /// Records the start-menu videos from the running game: the title zoom (behind the animated 2042 title) and the
    /// fast drone-shot montage (vegetation, radio tower, town, animals, campfire, toxic pond, cave, lake, waterfall,
    /// church, lighthouse, port and bunker interiors, trees in the wind, a day-to-night time-lapse).
    /// Subject 22 > Record Menu Videos enters Play mode, adds a CinematicRecorder with the clips below, wakes every
    /// animal (act gates off) and leaves Play mode when it is done. Frames go to Recordings/frames/&lt;clip&gt;/ (not
    /// committed); then run  python Tools/make_videos.py  to grade, cut and encode them into
    /// Assets/_Project/Art/Menu/Video/*.mp4.
    /// Clip positions: x / z are world positions; y is metres above the terrain unless relative = false.
    /// </summary>
    [InitializeOnLoad]
    public static class MenuVideos
    {
        public static string OutDir => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Recordings", "frames"));

        static CinematicRecorder.Clip Move(string name, float secs, Vector3 eyeA, Vector3 eyeB, Vector3 lookA, Vector3 lookB,
                                           float hour, float fov = 50f, bool relative = true, bool lamp = false) =>
            new CinematicRecorder.Clip { name = name, seconds = secs, eyeA = eyeA, eyeB = eyeB, lookA = lookA, lookB = lookB,
                                         hourA = hour, fov = fov, relative = relative, lamp = lamp };

        static CinematicRecorder.Clip Orbit(string name, float secs, Vector3 centre, float radius, float height, float angA, float angB,
                                            float hour, float fov = 50f, bool relative = true, bool lamp = false) =>
            new CinematicRecorder.Clip { name = name, seconds = secs, orbit = true, centre = centre, radius = radius, height = height,
                                         angA = angA, angB = angB, hourA = hour, fov = fov, relative = relative, lamp = lamp };

        // The aerial poster framing (MenuShots "shot_island"): the title zoom ends exactly there.
        static readonly Vector3 IslandEye = new Vector3(-420f, 150f, -330f), IslandLook = new Vector3(20f, 10f, 40f);

        public static List<CinematicRecorder.Clip> Clips()
        {
            var back = IslandEye - IslandLook;
            var list = new List<CinematicRecorder.Clip>
            {
                // ---- Title: zoom in to the poster framing, then hold with a slow drift while the title animates.
                Move("title_zoom", 3.5f, IslandLook + back * 1.9f, IslandEye, IslandLook, IslandLook, 17f, 45f, false),
                Move("title_hold", 6f, IslandEye, IslandLook + back * 0.965f, IslandLook, IslandLook, 17f, 45f, false),

                // ---- Montage (fast cuts, 2-3 s each), in edit order.
                Orbit("m01_island",     2.6f, new Vector3(0f, 10f, 40f), 560f, 190f, 212f, 228f, 17f, 45f, false),
                Move("m02_vegetation",  2.4f, new Vector3(-182f, 0.7f, -181f), new Vector3(-212f, 0.9f, -184f),
                                              new Vector3(-262f, 0.4f, -188f), new Vector3(-262f, 0.4f, -188f), 10f, 55f),
                Orbit("m03_radiotower", 2.6f, new Vector3(-171f, 16f, -172f), 17f, -14f, 200f, 255f, 11f, 60f),
                Move("m04_town",        2.6f, new Vector3(-200f, 2f, -88f), new Vector3(-182f, 2.6f, -82f),
                                              new Vector3(-150f, 4f, -70f), new Vector3(-132f, 4f, -66f), 16.5f),
                Orbit("m05_wolf",       2.4f, new Vector3(-105f, 0.7f, 34f), 5.5f, 0.5f, 200f, 245f, 15f, 45f),
                Move("m06_toxicpond",   2.6f, new Vector3(-56f, 12.8f, 31f), new Vector3(-55f, 11.6f, 45f),
                                              new Vector3(-55f, 14.5f, 70f), new Vector3(-55f, 14f, 70f), 18.6f, 50f, false),
                // From inside, backing out toward the mouth: the daylight opening against the dark rock.
                Move("m07_cave",        2.8f, new Vector3(-49.5f, 14.6f, 88f), new Vector3(-52.5f, 14.2f, 80f),
                                              new Vector3(-55f, 13.8f, 66f), new Vector3(-55.5f, 13.6f, 64f), 12f, 62f, false, true),
                Orbit("m08_bear",       2.4f, new Vector3(9.7f, 1.4f, 109f), 8f, 0.4f, 150f, 200f, 16f, 45f),
                Move("m09_lake",        2.6f, new Vector3(52f, 9.2f, 124f), new Vector3(38f, 8.9f, 117f),
                                              new Vector3(14f, 8.5f, 104f), new Vector3(12f, 8.5f, 103f), 17.4f, 50f, false),
                Move("m10_waterfall",   2.6f, new Vector3(258f, 9.5f, 115f), new Vector3(256.5f, 9.5f, 112f),
                                              new Vector3(229f, 17f, 96f), new Vector3(229f, 19f, 96f), 9f, 55f, false),
                Orbit("m11_church",     2.8f, new Vector3(167f, 124f, 93f), 48f, 19f, 186f, 210f, 18.2f, 60f, false),
                Orbit("m12_lighthouse", 2.8f, new Vector3(427f, 66f, 255f), 50f, -8f, 205f, 240f, 17.6f, 50f, false),
                Move("m13_port_inside", 2.6f, new Vector3(386f, 22f, 150f), new Vector3(393f, 22.3f, 150.5f),
                                              new Vector3(410f, 22f, 152f), new Vector3(420f, 22f, 152f), 11f, 60f, false, true),
                Move("m14_bunker_inside", 2.6f, new Vector3(-182.5f, 5.7f, -184f), new Vector3(-181.3f, 5.5f, -181.6f),
                                              new Vector3(-183f, 5f, -179f), new Vector3(-183.5f, 5f, -178.6f), 22f, 65f, false),
                Move("m15_trees_wind",  2.6f, new Vector3(-106f, 1.3f, 29f), new Vector3(-105f, 1.6f, 31f),
                                              new Vector3(-104f, 12f, 42f), new Vector3(-103f, 15f, 43f), 13f, 60f),
                Orbit("m16_campfire",   2.6f, new Vector3(1f, 0.7f, 123f), 3.4f, 0.5f, 228f, 252f, 21.5f, 55f),
                // Day to night over the sea of clouds: the clock runs 16:00 -> 20:36 in 4 s.
                Move("m17_daynight",    4f, new Vector3(-264f, 5f, -189f), new Vector3(-266f, 5.5f, -190f),
                                              new Vector3(-360f, -8f, -205f), new Vector3(-360f, -4f, -215f), 16f, 50f),
            };
            list.Find(c => c.name == "m17_daynight").hourB = 20.6f;
            list.Find(c => c.name == "m05_wolf").follow = "Creature_WhiteWolf";
            list.Find(c => c.name == "m08_bear").follow = "Creature_BearBoss";
            return list;
        }

        static bool _pending;
        static string[] _only;

        static MenuVideos()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            EditorApplication.update += Poll;
        }

        [MenuItem("Subject 22/Record Menu Videos", priority = 212)]
        public static void RecordMenu() => Record(null);

        /// <summary>Records every clip, or only the named ones. Enters Play mode; leaves it when done.</summary>
        public static string Record(string[] only)
        {
            if (EditorApplication.isPlaying) return "MenuVideos: stop Play mode first";
            _only = only;
            _pending = true;
            UnityEditor.SessionState.SetBool(Subject22.UI.StartMenu.SkipOnceKey, true);   // straight into the world
            EditorApplication.isPlaying = true;
            return "MenuVideos: entering Play mode to record to " + OutDir;
        }

        static void OnPlayMode(PlayModeStateChange s)
        {
            if (s != PlayModeStateChange.EnteredPlayMode || !_pending) return;
            Subject22.Story.ActGate.Enforced = false;   // wake every animal for the shots
            var rec = new GameObject("__CinematicRecorder").AddComponent<CinematicRecorder>();
            rec.outDir = OutDir;
            rec.clips = Clips().Where(c => _only == null || _only.Contains(c.name)).ToList();
        }

        static void Poll()
        {
            if (!_pending || !EditorApplication.isPlaying || !CinematicRecorder.Done) return;
            _pending = false;
            Debug.Log("MenuVideos: recorded to " + OutDir);
            EditorApplication.isPlaying = false;
        }
    }
}
