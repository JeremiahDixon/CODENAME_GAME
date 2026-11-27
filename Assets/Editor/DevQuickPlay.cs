using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Tools/CODENAME/Dev Quick Play: start any level with any class in one click.
/// Play mode starts in the MainMenu scene (so GameManager and the real class-select flow run), then
/// DevTools picks the class and loads the level straight away.
///
/// "Play button starts the open level" makes the normal Play button do the same for whichever
/// gameplay scene is open, using the class chosen here.
/// </summary>
public class DevQuickPlay : EditorWindow
{
    const string MAIN_MENU_SCENE = "MainMenu";
    const string PREF_CLASS = "CODENAME.DevQuickPlay.Class";
    const string PREF_SCENE = "CODENAME.DevQuickPlay.Scene";
    const string PREF_CHEATS = "CODENAME.DevQuickPlay.Cheats";
    const string PREF_HIJACK_PLAY = "CODENAME.DevQuickPlay.HijackPlay";
    const string SESSION_SET_START_SCENE = "DevQuickPlay.SetStartScene";

    [MenuItem("Tools/CODENAME/Dev Quick Play")]
    static void Open() => GetWindow<DevQuickPlay>("Quick Play");

    void OnGUI()
    {
        var classes = FindClasses();
        var levels = FindLevelScenes();
        if (classes.Count == 0 || levels.Count == 0)
        {
            EditorGUILayout.HelpBox("Needs at least one ClassSO asset and one gameplay scene in Build Settings.", MessageType.Warning);
            return;
        }

        string[] classNames = classes.ConvertAll(c => c.className).ToArray();
        int classIndex = Mathf.Max(0, System.Array.IndexOf(classNames, EditorPrefs.GetString(PREF_CLASS, "")));
        classIndex = EditorGUILayout.Popup("Class", classIndex, classNames);
        EditorPrefs.SetString(PREF_CLASS, classNames[classIndex]);

        string[] levelNames = levels.ConvertAll(Path.GetFileNameWithoutExtension).ToArray();
        int levelIndex = Mathf.Max(0, System.Array.IndexOf(levelNames, EditorPrefs.GetString(PREF_SCENE, "")));
        levelIndex = EditorGUILayout.Popup("Level", levelIndex, levelNames);
        EditorPrefs.SetString(PREF_SCENE, levelNames[levelIndex]);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Start with", EditorStyles.boldLabel);
        int cheats = EditorPrefs.GetInt(PREF_CHEATS, 0);
        cheats = Flag(cheats, 1, "God mode");
        cheats = Flag(cheats, 2, "One-hit kills");
        cheats = Flag(cheats, 4, "Auto-pick powerups on level up");
        EditorPrefs.SetInt(PREF_CHEATS, cheats);

        EditorGUILayout.Space();
        using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
        {
            if (GUILayout.Button($"▶  Play {levelNames[levelIndex]} as {classNames[classIndex]}", GUILayout.Height(32)))
            {
                Play(levelNames[levelIndex]);
            }
        }

        EditorGUILayout.Space();
        bool hijack = EditorPrefs.GetBool(PREF_HIJACK_PLAY, false);
        hijack = EditorGUILayout.ToggleLeft("Play button starts the open level (via MainMenu)", hijack);
        EditorPrefs.SetBool(PREF_HIJACK_PLAY, hijack);

        EditorGUILayout.HelpBox(
            "In game: F1 dev panel · F2 god mode · F3 level up · F4 kill all · F5 pause spawning · " +
            "F6 game speed · F7 collect XP · F8 jump to boss", MessageType.Info);
    }

    static int Flag(int value, int bit, string label)
    {
        bool on = EditorGUILayout.ToggleLeft(label, (value & bit) != 0);
        return on ? value | bit : value & ~bit;
    }

    static void Play(string scene)
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (!Prepare(scene)) return;
        EditorApplication.isPlaying = true;
    }

    /// <summary>Points play mode at MainMenu and leaves the request for DevTools to pick up.</summary>
    static bool Prepare(string scene)
    {
        string menuPath = FindScenePath(MAIN_MENU_SCENE);
        var menu = menuPath != null ? AssetDatabase.LoadAssetAtPath<SceneAsset>(menuPath) : null;
        if (menu == null)
        {
            Debug.LogError($"[DevQuickPlay] Can't find the {MAIN_MENU_SCENE} scene in Build Settings.");
            return false;
        }

        SessionState.SetString(DevTools.QUICK_PLAY_SCENE_KEY, scene);
        SessionState.SetString(DevTools.QUICK_PLAY_CLASS_KEY, EditorPrefs.GetString(PREF_CLASS, ""));
        SessionState.SetInt(DevTools.QUICK_PLAY_CHEATS_KEY, EditorPrefs.GetInt(PREF_CHEATS, 0));
        EditorSceneManager.playModeStartScene = menu;
        SessionState.SetBool(SESSION_SET_START_SCENE, true);
        return true;
    }

    [InitializeOnLoadMethod]
    static void HookPlayMode()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.ExitingEditMode && EditorPrefs.GetBool(PREF_HIJACK_PLAY, false)
                && !SessionState.GetBool(SESSION_SET_START_SCENE, false))
            {
                // Plain Play button: route through MainMenu if a gameplay scene is open.
                string open = EditorSceneManager.GetActiveScene().name;
                if (open != MAIN_MENU_SCENE && FindScenePath(open) != null) Prepare(open);
            }
            else if (state == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(SESSION_SET_START_SCENE, false))
            {
                EditorSceneManager.playModeStartScene = null;
                SessionState.EraseBool(SESSION_SET_START_SCENE);
                SessionState.EraseString(DevTools.QUICK_PLAY_SCENE_KEY);
            }
        };
    }

    static List<ClassSO> FindClasses()
    {
        var result = new List<ClassSO>();
        foreach (string guid in AssetDatabase.FindAssets("t:ClassSO"))
        {
            var classSo = AssetDatabase.LoadAssetAtPath<ClassSO>(AssetDatabase.GUIDToAssetPath(guid));
            if (classSo != null && classSo.playerPrefab != null && !string.IsNullOrEmpty(classSo.className)) result.Add(classSo);
        }
        return result;
    }

    static List<string> FindLevelScenes()
    {
        var result = new List<string>();
        foreach (var scene in EditorBuildSettings.scenes)
        {
            if (scene.enabled && Path.GetFileNameWithoutExtension(scene.path) != MAIN_MENU_SCENE) result.Add(scene.path);
        }
        return result;
    }

    static string FindScenePath(string sceneName)
    {
        foreach (var scene in EditorBuildSettings.scenes)
        {
            if (scene.enabled && Path.GetFileNameWithoutExtension(scene.path) == sceneName) return scene.path;
        }
        return null;
    }
}
