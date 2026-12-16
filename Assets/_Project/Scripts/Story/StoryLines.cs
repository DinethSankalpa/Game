using Subject22.Items;
using Subject22.Player;
using Subject22.UI;
using UnityEngine;

namespace Subject22.Story
{
    /// <summary>
    /// The hero's discovery lines from Docs/VOICE_LINES.md that no other script says (play-test: "add the subtitles so
    /// the player understands the story"). Each plays once, as a subtitle, when its flag is set, its item is first
    /// carried, or the player first comes near its place. The IDs match the voice clips (TODO C6 plays them).
    /// Installs itself.
    /// </summary>
    public sealed class StoryLines : MonoBehaviour
    {
        enum When { Flag, Item, Near }

        // (id, when, key, radius for Near, the act it can happen from, text)
        static readonly (string id, When when, string key, float r, int act, string text)[] Lines =
        {
            ("A1_01", When.Near, "Prop_WarRadio", 6f, 1, "The radio. Let's see if anyone's still out there."),
            ("A1_12", When.Near, "Creature_MutatedDog", 16f, 1, "That's no dog. Not anymore."),
            ("A1_14", When.Flag, "act1_dog_defeated", 0f, 1, "Rest easy, boy. You didn't ask for this."),
            ("A1_17", When.Flag, "area_town", 0f, 1, "If there's power anywhere in this town, it's inside one of these."),
            ("A2_01", When.Flag, "act1_complete", 0f, 2, "Power's fine. So it's the antenna. I need wire, and scrap to patch it."),
            ("A2_02", When.Flag, "area_camp", 0f, 2, "Hello? Anyone out here?"),
            ("A2_04", When.Flag, "act2_white_wolf_defeated", 0f, 2, "Damn thing nearly had me."),
            ("A2_05", When.Near, "Body_CampSkeleton", 5f, 2, "Poor bastard. Been here a while."),
            ("A2_07", When.Item, "RustySword", 0f, 2, "Rusty, but it'll cut."),
            ("A2_09", When.Flag, "antennajunction_done", 0f, 2, "Antenna's fixed. Radio's still dead. ...Tomorrow."),
            ("A3_08", When.Near, "RadPond_SteppingStones", 9f, 3, "Don't touch the water. Stones only."),
            ("A3_09", When.Item, "Firetorch", 0f, 3, "A torch. No way to light it... yet."),
            ("A3_10", When.Flag, "area_cave", 0f, 3, "Blood trail. Someone came in here hurt."),
            ("A3_11", When.Near, "Body_CaveSurvivor", 5f, 3, "This must be the guy from the camp... whoever got him wasn't human."),
            ("A3_12", When.Item, "Lighter", 0f, 3, "A lighter. Thanks, friend."),
            ("A3_13", When.Near, "Marker_TorchPuzzle_Brambles", 7f, 3, "Dry wood. It'll burn."),
            ("A3_19", When.Flag, "act3_bear_defeated", 0f, 3, "Still breathing. ...Barely."),
            ("A3_20", When.Flag, "camp_rock_shelter", 0f, 3, "Someone camped here once. I'll rest a while."),
            ("A4_01", When.Near, "Boat_ActIV", 12f, 4, "A boat. No paddles though."),
            ("A4_02", When.Flag, "obj_a4_shelter", 0f, 4, "Some wood and tape, I can make a paddle."),
            ("A4_03", When.Item, "Paddle", 0f, 4, "That'll row."),
            ("A4_04", When.Flag, "act4_boat_boarded", 0f, 4, "Dark water. Keep rowing."),
            ("A4_09", When.Near, "Pickup_MakeshiftBow_ShoreCorpse", 6f, 4, "Another one. ...He had a bow. Sorry, friend, I need it more than you now."),
            ("A4_10", When.Item, "MakeshiftBow", 0f, 4, "Ten arrows. Don't waste them."),
            ("A4_11", When.Flag, "obj_a4_bow", 0f, 4, "The only way is up."),
            ("A4_14", When.Flag, "area_summit_church", 0f, 4, "A church. Up here?"),
            ("A4_20", When.Near, "Interact_ElectricBox", 4f, 4, "Fuse box. Wire it up, start the generator, and this place has light."),
            ("A4_25", When.Item, "Crowbar", 0f, 4, "A crowbar. That'll open a few doors."),
            ("A4_26", When.Flag, "obj_a4_crowbar", 0f, 4, "Long way down. I'll make for the camp by the cave and rest there."),
            ("A5_05", When.Flag, "obj_a5_flood", 0f, 5, "Through. Almost home."),
            ("A6_05", When.Item, "GrapplingHook", 0f, 6, "A grappling hook. That'll get me down."),
            ("A6_06", When.Flag, "area_lower_falls", 0f, 6, "Down. Never doing that again."),
            ("A6_07", When.Near, "ActGate_Bridge_Island2", 25f, 6, "A bridge. Somebody wanted people to cross."),
            ("A6_08", When.Flag, "act6_eagle_defeated", 0f, 6, "Last one, I hope."),
            ("A7_01", When.Near, "Gate_Locked_CrowbarT1", 7f, 7, "Chained shut. ...That's what the crowbar's for."),
            ("G_10", When.Item, "CanOfFood", 0f, 1, "Food. Still sealed."),
            ("G_11", When.Item, "Bandage", 0f, 1, "A bandage. Lucky."),
        };

        Transform _player;
        Inventory _bag;
        int _next;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (FindAnyObjectByType<StoryLines>() != null || FindAnyObjectByType<FirstPersonController>() == null) return;
            new GameObject("StoryLines").AddComponent<StoryLines>();
        }

        void Update()
        {
            if (CutsceneVideo.Active || StartMenu.Active) return;
            if (_player == null)
            {
                var f = FindAnyObjectByType<FirstPersonController>();
                if (f == null) return;
                _player = f.transform;
                _bag = f.GetComponent<Inventory>();
            }
            // A few lines a frame; one new line at a time, after the one being said.
            for (int k = 0; k < 4; k++)
            {
                _next = (_next + 1) % Lines.Length;
                var l = Lines[_next];
                string said = "said_" + l.id;
                if (StoryState.Has(said) || !ActGate.ActReached(l.act) && ActGate.Enforced) continue;
                if (!Met(l.when, l.key, l.r)) continue;
                if (ScreenUI.IsSpeaking) return;
                StoryState.Set(said);
                ScreenUI.Say(l.text);
                return;
            }
        }

        bool Met(When when, string key, float r)
        {
            switch (when)
            {
                case When.Flag: return StoryState.Has(key);
                case When.Item:
                    if (_bag == null) return false;
                    foreach (var kv in _bag.Items) if (kv.Key != null && kv.Key.name == key && kv.Value > 0) return true;
                    return false;
                default:
                    var go = GameObject.Find(key);
                    if (go == null) return false;
                    var d = _player.position - go.transform.position;
                    return Mathf.Abs(d.y) < 8f && new Vector2(d.x, d.z).magnitude < r;
            }
        }
    }
}
