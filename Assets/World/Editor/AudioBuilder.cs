using System.Collections.Generic;
using Subject22.Audio;
using UnityEditor;
using UnityEngine;

namespace Subject22.World
{
    /// <summary>
    /// The audio pass with the recorded sounds in Assets/Audio/Sounds (Pixabay, see SOURCES.txt):
    /// - fills Resources/SoundBank (animals, combat, player), which AnimalVoices and CombatSounds use before their
    ///   generated placeholders
    /// - ambience: the waterfall roar sources get the real waterfall, lake waves along the shore, abandoned-house
    ///   atmosphere in both bunkers, nature sounds in the woods, a quiet night bed everywhere
    /// - PlayerSounds on the Player (splash, breathing)
    /// Long loops stream from disk. Runs at the end of step 6. Safe to run again.
    /// </summary>
    public static class AudioBuilder
    {
        const string Dir = "Assets/Audio/Sounds/";

        static AudioClip C(string file) => AssetDatabase.LoadAssetAtPath<AudioClip>(Dir + file);

        public static string Build()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Audio/Sounds")) return "AudioBuilder: no sounds";
            ImportSettings();
            BuildBank();
            int n = Ambience();
            var player = GameObject.FindWithTag("Player");
            if (player != null)
            {
                Add<PlayerSounds>(player);
                Add<AmbienceDirector>(player);
                Add<Subject22.UI.DefenseSlowMo>(player);
                Add<Subject22.UI.PauseMenu>(player);
            }
            // Metal door sound on both bunker hatches.
            foreach (var o in Object.FindObjectsByType<Subject22.Interaction.Openable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (o.name.Contains("Hatch")) Add<HatchSound>(o.gameObject);
            // The day and night clock, on the sun.
            var sun = GameObject.Find("DirectionalLight_Sun");
            if (sun != null) { var c = Add<Subject22.World.DayNightCycle>(sun); c.sun = sun.GetComponent<Light>(); EditorUtility.SetDirty(c); }
            return $"AudioBuilder: sound bank filled, {n} ambience sources";
        }

        static T Add<T>(GameObject go) where T : Component
        {
            var c = go.GetComponent<T>();
            if (c == null) c = go.AddComponent<T>();
            return c;
        }

        static void ImportSettings()
        {
            foreach (var g in AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Audio/Sounds" }))
            {
                var p = AssetDatabase.GUIDToAssetPath(g);
                var imp = (AudioImporter)AssetImporter.GetAtPath(p);
                var s = imp.defaultSampleSettings;
                var fn = System.IO.Path.GetFileName(p);
                bool loop = fn.StartsWith("Amb_") || fn.StartsWith("Radio_") || fn.StartsWith("Clock_") || fn.StartsWith("Generator_") || fn.StartsWith("Fire_") || fn.StartsWith("Heli_");
                var want = loop ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
                if (s.loadType == want && imp.forceToMono == !loop) continue;
                s.loadType = want;
                imp.defaultSampleSettings = s;
                imp.forceToMono = !loop;   // effects are placed in 3D; mono is right for them
                imp.SaveAndReimport();
            }
        }

        static void BuildBank()
        {
            const string path = "Assets/_Project/Resources/SoundBank.asset";
            var bank = AssetDatabase.LoadAssetAtPath<SoundBank>(path);
            if (bank == null) { bank = ScriptableObject.CreateInstance<SoundBank>(); AssetDatabase.CreateAsset(bank, path); }
            var map = new (string key, string[] files)[]
            {
                ("Wolf.Alert", new[] { "Wolf_Howl_1.mp3", "Wolf_Howl_2.mp3" }),
                ("Wolf.Idle", new[] { "Wolf_Howl_2.mp3" }),
                ("Wolf.Snarl", new[] { "Wolf_Growl.mp3" }),
                ("Wolf.Chase", new[] { "Wolf_Growl.mp3" }),
                ("Wolf.Hurt", new[] { "Wolf_Growl.mp3" }),
                ("Dog.Alert", new[] { "Dog_Bark.mp3", "Dog_Aggressive.mp3" }),
                ("Dog.Snarl", new[] { "Dog_Aggressive.mp3" }),
                ("Dog.Chase", new[] { "Dog_Bark.mp3" }),
                ("Dog.Idle", new[] { "Dog_Howl.mp3" }),
                ("Bear.Alert", new[] { "Bear_Roar.mp3" }),
                ("Bear.Snarl", new[] { "Bear_Attack.mp3" }),
                ("Bear.Chase", new[] { "Bear_Growl.mp3" }),
                ("Bear.Hurt", new[] { "Bear_Growl.mp3" }),
                ("Bear.Idle", new[] { "Bear_Growl.mp3" }),
                ("Eagle.Alert", new[] { "Eagle_Squawk_1.mp3", "Eagle_Squawk_2.mp3" }),
                ("Combat.Swing", new[] { "Combat_Swing_1.mp3", "Combat_Swing_2.mp3", "Knife_Slice.mp3" }),
                ("Combat.Hit", new[] { "Combat_Hit.mp3" }),
                ("Combat.Clang", new[] { "Combat_Parry_Clang.mp3" }),
                ("Combat.Growl", new[] { "Wolf_Growl.mp3" }),
                ("Combat.Roar", new[] { "Bear_Roar.mp3" }),
                ("Combat.Draw", new[] { "Knife_Draw.mp3" }),
                ("Bow.Twang", new[] { "Bow_Twang.mp3" }),
                ("Bow.Impact", new[] { "Bow_Impact.mp3" }),
                ("Player.Splash", new[] { "Water_Splash.mp3" }),
                ("Player.Breathing", new[] { "Player_BreathingFast.mp3" }),
                ("Boat.Paddle", new[] { "Boat_Paddle.mp3" }),
                ("World.FloorCreak", new[] { "Floor_Creak.mp3" }),
                ("World.Stairs", new[] { "Stairs_Down.mp3" }),
                ("World.MetalDoor", new[] { "Metal_Door.mp3" }),
                ("Amb.Day", new[] { "Amb_WoodsNature.mp3" }),
                ("Amb.Night", new[] { "Amb_Night.mp3" }),
                ("Amb.Wind", new[] { "Amb_Wind.mp3" }),
                ("Amb.Underwater", new[] { "Amb_Underwater.mp3" }),
                ("Amb.Rain", new[] { "Amb_Rain.mp3" }),
                ("Radio.Static", new[] { "Radio_Static.mp3", "Radio_Interference.mp3" }),
                ("Radio.Morse", new[] { "Radio_Morse.mp3" }),
                ("Music.Drum", new[] { "Music_Drum.mp3" }),
                ("World.ClockTick", new[] { "Clock_Ticking.mp3" }),
                ("World.Generator", new[] { "Generator_Running.mp3" }),   // the church generator once started (FlagLoop)
                ("World.Rat", new[] { "Rat_Squeak.mp3" }),                 // rats bolting in the Act I building (Rat)
                ("World.GlassBreak", new[] { "Glass_Break.mp3" }),         // the lighthouse lamp smashed
                ("World.BigFire", new[] { "Fire_Blazing.mp3" }),           // the signal fire on the lighthouse gallery
                ("World.FireIgnite", new[] { "Fire_Ignite.mp3" }),         // optional: lighting a fire
                // Optional: the pause menu's hover tick and click (generated ones play until these files are added).
                ("UI.Hover", new[] { "UI_Click.mp3" }),   // the same mouse click as select, played quieter on hover
                ("UI.Click", new[] { "UI_Click.mp3" }),
            };
            var list = new List<SoundBank.Entry>();
            foreach (var (key, files) in map)
            {
                var clips = new List<AudioClip>();
                foreach (var f in files) { var c = C(f); if (c != null) clips.Add(c); }
                if (clips.Count > 0) list.Add(new SoundBank.Entry { key = key, clips = clips.ToArray() });
            }
            bank.Set(list);
            EditorUtility.SetDirty(bank);
            AssetDatabase.SaveAssets();
        }

        static int Ambience()
        {
            int n = 0;
            // The waterfall: swap the generated roar for the recording on every roar source.
            var fall = C("Amb_Waterfall.mp3");
            if (fall != null)
                foreach (var a in Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (a.name.StartsWith("Roar_")) { a.clip = fall; a.loop = true; a.playOnAwake = true; n++; }

            var root = GameObject.Find("World_Root");
            if (root == null) return n;
            var old = root.transform.Find("Ambience");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var g = new GameObject("Ambience").transform;
            g.SetParent(root.transform, false);

            // Day, night, wind and underwater beds are 2D and follow the clock and the player (AmbienceDirector).
            // Lake waves along the Great Lake shore.
            // None within earshot of the cave-exit camp: it sits on a ledge above the water, and the lapping read as
            // splashes there (play-test). The shore further round still has them.
            foreach (var at in new[] { new Vector3(16f, 8f, 104f), new Vector3(30f, 8f, 120f), new Vector3(60f, 8f, 70f), new Vector3(88f, 9f, 70f), new Vector3(140f, 8f, 40f) })
            {
                var camp = WorldLayout.RockShelter;
                if (new Vector2(at.x - camp.x, at.z - camp.z).magnitude < ShoreQuietRadius) continue;
                n += Src(g, "Amb_LakeShore", at, C("Amb_LakeWaves.mp3"), 0.55f, 1f, 6f, 38f);
            }
            // Abandoned-house atmosphere inside both bunkers.
            var b1 = GameObject.Find("Zone01_StartingBunker");
            if (b1 != null) n += Src(g, "Amb_Bunker1", new Vector3(b1.transform.position.x, WorldLayout.BunkerFloorY + 1.5f, b1.transform.position.z), C("Amb_AbandonedHouse.mp3"), 0.5f, 1f, 3f, 11f);
            var room = GameObject.Find("Zone06_ChurchBunker_Campsite3")?.transform.Find("Room_Floor");
            if (room != null) n += Src(g, "Amb_Bunker2", room.position + Vector3.up * 1.5f, C("Amb_AbandonedHouse.mp3"), 0.5f, 1f, 3f, 14f);
            // Water: lapping at the radioactive pond and its pools, and on the moat.
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (t.name == "RadPond_Main" || t.name.StartsWith("RadPool_"))
                    n += Src(g, "Amb_Water_" + t.name, t.position + Vector3.up * 0.5f, C("Amb_LakeWaves.mp3"), t.name == "RadPond_Main" ? 0.5f : 0.35f, 1f, 3f, t.name == "RadPond_Main" ? 26f : 14f);
            // The Act I clock ticks until its batteries are taken (the source sits on the pickup, which hides).
            var clock = GameObject.Find("Prop_WallClock_2Batteries");
            if (clock != null)
            {
                foreach (var oldTick in clock.GetComponentsInChildren<Transform>(true))
                    if (oldTick != null && oldTick.name == "Amb_ClockTick") Object.DestroyImmediate(oldTick.gameObject);
                var holder = clock.transform;   // ClockBeat stops it when the batteries come out
                // Loud enough to be heard from the ground floor below (the playtest couldn't hear it from downstairs).
                if (Src(holder, "Amb_ClockTick", holder.position + Vector3.up * 0.1f, C("Clock_Ticking.mp3"), 1f, 1f, 5f, 20f) > 0) n++;
            }
            var moat = GameObject.Find("Water_GreatLake_Moat");
            if (moat != null) n += Src(g, "Amb_Water_Moat", moat.transform.position + Vector3.up * 0.5f, C("Amb_LakeWaves.mp3"), 0.4f, 1f, 6f, 30f);
            return n;
        }

        /// <summary>Lake-shore sounds (heard to 38 m) are left out this close to the cave-exit camp.</summary>
        public const float ShoreQuietRadius = 42f;

        static int Src(Transform parent, string name, Vector3 pos, AudioClip clip, float volume, float spatial, float minD, float maxD)
        {
            if (clip == null) return 0;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var a = go.AddComponent<AudioSource>();
            a.clip = clip; a.loop = true; a.playOnAwake = true; a.volume = volume;
            a.spatialBlend = spatial; a.rolloffMode = AudioRolloffMode.Linear; a.minDistance = minD; a.maxDistance = maxD;
            a.dopplerLevel = 0f;
            a.time = 0f;
            return 1;
        }
    }
}
