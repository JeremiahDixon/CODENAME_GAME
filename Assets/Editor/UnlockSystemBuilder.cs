#if UNITY_EDITOR
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Sets up the unlock system: creates Assets/Resources/UnlockConfig.asset (only if missing, so tuning is kept)
/// and adds lock captions under the class buttons in the MainMenu. Safe to run again.
/// </summary>
public static class UnlockSystemBuilder
{
    const string CONFIG_PATH = "Assets/Resources/UnlockConfig.asset";
    const string MAIN_MENU_SCENE = "Assets/Scenes/MainMenu/MainMenu.unity";
    const string CAPTION_SUFFIX = "_Unlock";

    [MenuItem("Tools/CODENAME/Build Unlock System")]
    public static void Build()
    {
        EnsureConfig();
        BuildClassMenu();
        Debug.Log("Unlock system built. Tune requirements in " + CONFIG_PATH);
    }

    static void EnsureConfig()
    {
        if (AssetDatabase.LoadAssetAtPath<UnlockConfig>(CONFIG_PATH) != null) return;
        if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
        AssetDatabase.CreateAsset(UnlockConfig.CreateDefault(), CONFIG_PATH);
        AssetDatabase.SaveAssets();
    }

    static void BuildClassMenu()
    {
        var scene = EditorSceneManager.OpenScene(MAIN_MENU_SCENE, OpenSceneMode.Single);
        var menu = Object.FindAnyObjectByType<ClassSelectMenu>(FindObjectsInactive.Include);
        if (menu == null)
        {
            Debug.LogError("No ClassSelectMenu in the MainMenu scene.");
            return;
        }
        Transform panel = menu.transform;

        // "Selected: X" moves up under the title to make room for the captions below the classes.
        Transform selected = panel.Find("SelectedClassText");
        if (selected != null)
        {
            var rect = (RectTransform)selected;
            rect.anchoredPosition = new Vector2(0f, 270f);
            rect.sizeDelta = new Vector2(1500f, 80f);
        }

        var slots = new List<(string className, Button button)>();
        foreach (Button button in panel.GetComponentsInChildren<Button>(true))
        {
            string className = SelectClassArgument(button);
            if (!string.IsNullOrEmpty(className)) slots.Add((className, button));
        }

        var menuSo = new SerializedObject(menu);
        SerializedProperty slotsProp = menuSo.FindProperty("classSlots");
        slotsProp.arraySize = slots.Count;
        for (int i = 0; i < slots.Count; i++)
        {
            (string className, Button button) = slots[i];
            TextMeshProUGUI caption = FindOrCreateCaption(panel, button);

            SerializedProperty slot = slotsProp.GetArrayElementAtIndex(i);
            slot.FindPropertyRelative("className").stringValue = className;
            slot.FindPropertyRelative("button").objectReferenceValue = button;
            slot.FindPropertyRelative("portrait").objectReferenceValue = button.GetComponent<Image>();
            slot.FindPropertyRelative("requirementLabel").objectReferenceValue = caption;
        }
        menuSo.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    /// <summary>The string a class button passes to ClassSelectMenu.SelectClass, or null.</summary>
    static string SelectClassArgument(Button button)
    {
        var so = new SerializedObject(button);
        SerializedProperty calls = so.FindProperty("m_OnClick.m_PersistentCalls.m_Calls");
        for (int i = 0; i < calls.arraySize; i++)
        {
            SerializedProperty call = calls.GetArrayElementAtIndex(i);
            if (call.FindPropertyRelative("m_MethodName").stringValue != nameof(ClassSelectMenu.SelectClass)) continue;
            if (!(call.FindPropertyRelative("m_Target").objectReferenceValue is ClassSelectMenu)) continue;
            return call.FindPropertyRelative("m_Arguments.m_StringArgument").stringValue;
        }
        return null;
    }

    /// <summary>Caption below the class's name label. A sibling of the button (the buttons are scaled 10x).</summary>
    static TextMeshProUGUI FindOrCreateCaption(Transform panel, Button button)
    {
        string name = button.name + CAPTION_SUFFIX;
        Transform existing = panel.Find(name);
        GameObject go = existing != null ? existing.gameObject : new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(panel, false);
        go.layer = panel.gameObject.layer;
        go.transform.SetSiblingIndex(button.transform.GetSiblingIndex() + 1);

        var rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(((RectTransform)button.transform).anchoredPosition.x, -135f);
        rect.sizeDelta = new Vector2(390f, 140f);

        var text = go.GetComponent<TextMeshProUGUI>();
        text.fontSize = 34f;
        text.alignment = TextAlignmentOptions.Top;
        text.color = new Color(0.42f, 0.07f, 0.04f);
        text.textWrappingMode = TextWrappingModes.Normal;
        text.raycastTarget = false;
        text.text = "<b>LOCKED</b>\n<size=85%>requirement</size>";
        return text;
    }
}
#endif
