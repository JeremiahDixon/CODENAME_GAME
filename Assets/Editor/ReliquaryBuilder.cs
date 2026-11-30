using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tools/CODENAME/Build Reliquary. Safe to re-run:
/// - Resources/ReliquaryConfig.asset: created if missing; only ADDS default entries whose id isn't there yet
///   (tuned values are never overwritten), and adds every level's boss to the Crossed Bell's boss pool.
/// - MainMenu: adds the Reliquary screen and a "Reliquary" button under the Constellation one if missing,
///   and spaces the main column evenly.
/// </summary>
public static class ReliquaryBuilder
{
    const string CONFIG_PATH = "Assets/Resources/ReliquaryConfig.asset";
    const string MAIN_MENU = "Assets/Scenes/MainMenu/MainMenu.unity";
    static readonly string[] Column = { "Startbtn", "Constellationbtn", "Reliquarybtn", "Settingsbtn", "Exitbtn" };

    [MenuItem("Tools/CODENAME/Build Reliquary")]
    public static void Build()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != MAIN_MENU)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            scene = EditorSceneManager.OpenScene(MAIN_MENU, OpenSceneMode.Single);
        }

        // Assets are loaded after the scene is open (opening a scene unloads unused assets).
        ReliquaryConfigSO config = BuildConfig();
        BuildMenu();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"Reliquary built: {config.candles.Count} candles, {config.items.Count} items, {config.addons.Count} add-ons, {config.relics.Count} relics, {config.bossPool.Count} bosses in the pool.");
    }

    static ReliquaryConfigSO BuildConfig()
    {
        var config = AssetDatabase.LoadAssetAtPath<ReliquaryConfigSO>(CONFIG_PATH);
        if (config == null)
        {
            if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
            config = ScriptableObject.CreateInstance<ReliquaryConfigSO>();
            AssetDatabase.CreateAsset(config, CONFIG_PATH);
        }

        int added = ReliquaryDefaults.AddMissing(config);

        // Every level's boss (the Legendary tier of each spawner config) can be swapped in by the Crossed Bell.
        foreach (string guid in AssetDatabase.FindAssets("t:MobSpawnerSO"))
        {
            var spawner = AssetDatabase.LoadAssetAtPath<MobSpawnerSO>(AssetDatabase.GUIDToAssetPath(guid));
            if (spawner == null) continue;
            foreach (SpawnTier tier in spawner.Tiers)
            {
                if (tier.level != EnemyLevel.Legendary || tier.prefabs == null) continue;
                foreach (GameObject prefab in tier.prefabs)
                    if (prefab != null && prefab.GetComponent<Boss>() != null && !config.bossPool.Contains(prefab)) { config.bossPool.Add(prefab); added++; }
            }
        }

        EditorUtility.SetDirty(config);
        AssetDatabase.SaveAssets();
        if (added > 0) Debug.Log($"ReliquaryConfig: added {added} missing entries.");
        return config;
    }

    static void BuildMenu()
    {
        GameObject canvas = GameObject.Find("MainMenuCanvas");
        if (canvas == null)
        {
            Debug.LogError("No MainMenuCanvas in the MainMenu scene.");
            return;
        }
        Transform background = canvas.transform.Find("MainBackground");
        Transform constellationButton = background != null ? background.Find("Constellationbtn") : null;
        var constellation = canvas.GetComponentInChildren<ConstellationScreen>(true);
        if (constellationButton == null || constellation == null)
        {
            Debug.LogError("MainMenu needs MainBackground/Constellationbtn and a ConstellationScreen to place the Reliquary next to.");
            return;
        }

        // The screen: a full-screen child of the canvas, built in code when opened.
        var screen = canvas.GetComponentInChildren<ReliquaryScreen>(true);
        if (screen == null)
        {
            var go = new GameObject("ReliquaryScreen", typeof(RectTransform));
            go.layer = canvas.layer;
            go.transform.SetParent(canvas.transform, false);
            go.transform.SetSiblingIndex(constellation.transform.GetSiblingIndex() + 1);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            screen = go.AddComponent<ReliquaryScreen>();
            go.SetActive(false);
        }

        // The button: a copy of the Constellation button that opens the Reliquary instead.
        Transform buttonTransform = background.Find("Reliquarybtn");
        if (buttonTransform == null)
        {
            GameObject copy = Object.Instantiate(constellationButton.gameObject, background);
            copy.name = "Reliquarybtn";
            buttonTransform = copy.transform;
            buttonTransform.SetSiblingIndex(constellationButton.GetSiblingIndex() + 1);
        }
        var button = buttonTransform.GetComponent<Button>();
        for (int i = button.onClick.GetPersistentEventCount() - 1; i >= 0; i--) UnityEventTools.RemovePersistentListener(button.onClick, i);
        UnityEventTools.AddPersistentListener(button.onClick, screen.Open);
        var label = buttonTransform.GetComponentInChildren<TextMeshProUGUI>(true);
        if (label != null) label.text = "Reliquary";

        // Same wiring as the Constellation screen: hide the same menu objects, come back to this button.
        var source = new SerializedObject(constellation);
        var target = new SerializedObject(screen);
        SerializedProperty from = source.FindProperty("hideWhileOpen");
        SerializedProperty to = target.FindProperty("hideWhileOpen");
        to.arraySize = from.arraySize;
        for (int i = 0; i < from.arraySize; i++) to.GetArrayElementAtIndex(i).objectReferenceValue = from.GetArrayElementAtIndex(i).objectReferenceValue;
        target.FindProperty("returnSelection").objectReferenceValue = buttonTransform.gameObject;
        target.ApplyModifiedPropertiesWithoutUndo();

        // Five buttons, evenly spaced down the left column.
        var present = new List<RectTransform>();
        foreach (string name in Column)
        {
            Transform t = background.Find(name);
            if (t != null) present.Add((RectTransform)t);
        }
        float top = 240f, step = 160f;
        for (int i = 0; i < present.Count; i++)
            present[i].anchoredPosition = new Vector2(present[i].anchoredPosition.x, top - i * step);
    }
}
