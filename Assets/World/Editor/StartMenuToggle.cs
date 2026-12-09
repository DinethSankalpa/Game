using Subject22.UI;
using UnityEditor;

namespace Subject22.World
{
    /// <summary>
    /// Subject 22 > Start Menu On Play: when ticked (the default) Play mode opens like the built game, with the
    /// intro cutscene, the title and the start menu; untick it to drop straight into the world while testing.
    /// A per-computer editor setting (EditorPrefs); builds always show the menu.
    /// </summary>
    public static class StartMenuToggle
    {
        const string Menu = "Subject 22/Start Menu On Play";

        [MenuItem(Menu, priority = 300)]
        static void Toggle() => EditorPrefs.SetBool(StartMenu.EditorPrefKey, !EditorPrefs.GetBool(StartMenu.EditorPrefKey, true));

        [MenuItem(Menu, true)]
        static bool Validate()
        {
            UnityEditor.Menu.SetChecked(Menu, EditorPrefs.GetBool(StartMenu.EditorPrefKey, true));
            return true;
        }
    }
}
