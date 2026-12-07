using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;

/// <summary>
/// Tools/CODENAME/Tester Build: adds or removes the TESTER_BUILD scripting define for WebGL and
/// Standalone. With it on, builds include the F1 / ` dev menu (and the pause menu's Dev Tools button)
/// without needing a slower Development Build. Turn it off before a public release.
/// </summary>
public static class TesterBuildToggle
{
    const string MENU = "Tools/CODENAME/Tester Build (dev menu in builds)";
    const string DEFINE = "TESTER_BUILD";
    static readonly NamedBuildTarget[] Targets = { NamedBuildTarget.WebGL, NamedBuildTarget.Standalone };

    public static bool IsOn
    {
        get
        {
            PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.WebGL, out string[] defines);
            return System.Array.IndexOf(defines, DEFINE) >= 0;
        }
    }

    [MenuItem(MENU)]
    static void Toggle() => Set(!IsOn);

    [MenuItem(MENU, true)]
    static bool ToggleValidate()
    {
        Menu.SetChecked(MENU, IsOn);
        return true;
    }

    public static void Set(bool on)
    {
        foreach (NamedBuildTarget target in Targets)
        {
            PlayerSettings.GetScriptingDefineSymbols(target, out string[] current);
            var defines = new List<string>(current);
            defines.Remove(DEFINE);
            if (on) defines.Add(DEFINE);
            PlayerSettings.SetScriptingDefineSymbols(target, defines.ToArray());
        }
        UnityEngine.Debug.Log(on
            ? "Tester Build ON: builds include the dev menu (F1 or ` key, or Pause > Dev Tools). Turn it off for the public release."
            : "Tester Build OFF: release builds won't include the dev menu.");
    }
}
