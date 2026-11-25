using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Builds the experience system: the ExperienceOrb prefab, and in every gameplay scene an experience
/// bar on the HUD plus the orb prefab assigned to PlaySystemManager. Safe to re-run.
/// </summary>
public static class ExperienceBuilder
{
    const string ORB_PREFAB = "Assets/Items/Experience/ExperienceOrb.prefab";
    const string GOLD_PREFAB = "Assets/Items/Gold/OneGold.prefab";
    const string CRYSTALS = "Assets/AssetPacks/PixelItems/Sprite/Item/";
    const string CANVAS_NAME = "ExperienceCanvas";
    static readonly string[] SCENES = { "Assets/Scenes/VS.unity", "Assets/Scenes/VS 2.unity", "Assets/Scenes/VS 3.unity" };

    [MenuItem("Tools/CODENAME/Build Experience System")]
    public static void BuildAll()
    {
        BuildOrbPrefab();
        string startScene = EditorSceneManager.GetActiveScene().path;
        foreach (string scene in SCENES) BuildScene(scene);
        if (!string.IsNullOrEmpty(startScene)) EditorSceneManager.OpenScene(startScene);
        Debug.Log("Experience system built.");
    }

    static void BuildOrbPrefab()
    {
        var go = new GameObject("ExperienceOrb");
        try
        {
            go.transform.localScale = Vector3.one * 0.75f;

            var renderer = go.AddComponent<SpriteRenderer>();
            var gold = AssetDatabase.LoadAssetAtPath<GameObject>(GOLD_PREFAB);
            if (gold != null && gold.TryGetComponent(out SpriteRenderer goldRenderer))
            {
                renderer.sharedMaterial = goldRenderer.sharedMaterial;
                renderer.sortingLayerID = goldRenderer.sortingLayerID;
                renderer.sortingOrder = goldRenderer.sortingOrder;
            }
            Sprite small = LoadSprite("Crystal1");
            renderer.sprite = small;

            var collider = go.AddComponent<CircleCollider2D>();
            collider.isTrigger = true;
            collider.radius = 0.3f;

            var body = go.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;

            var orb = go.AddComponent<ExperienceOrb>();
            var so = new SerializedObject(orb);
            var sprites = so.FindProperty("tierSprites");
            sprites.arraySize = 3;
            sprites.GetArrayElementAtIndex(0).objectReferenceValue = small;               // blue: < 10
            sprites.GetArrayElementAtIndex(1).objectReferenceValue = LoadSprite("Crystal3"); // violet: 10-29
            sprites.GetArrayElementAtIndex(2).objectReferenceValue = LoadSprite("Crystal4"); // red: 30+
            so.ApplyModifiedPropertiesWithoutUndo();

            var collect = go.AddComponent<ItemCollectScript>();
            collect.attractionRadius = 1.25f; // Same as gold and potions.
            collect.attractionSpeed = 5f;

            var bounce = go.AddComponent<DroppedItemBounce>();
            bounce.bounceHeight = 0.25f;
            bounce.horizontalSpeed = 0.8f;

            PrefabUtility.SaveAsPrefabAsset(go, ORB_PREFAB);
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }

    static Sprite LoadSprite(string name) => AssetDatabase.LoadAssetAtPath<Sprite>(CRYSTALS + name + ".png");

    static void BuildScene(string path)
    {
        var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        // Load after opening: a Single-mode open unloads unused assets.
        var orb = AssetDatabase.LoadAssetAtPath<ExperienceOrb>(ORB_PREFAB);

        var system = Object.FindAnyObjectByType<PlaySystemManager>(FindObjectsInactive.Include);
        if (system == null)
        {
            Debug.LogWarning($"No PlaySystemManager in {path}; skipped.");
            return;
        }
        var so = new SerializedObject(system);
        so.FindProperty("experienceOrbPrefab").objectReferenceValue = orb;
        so.ApplyModifiedPropertiesWithoutUndo();

        BuildBar();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    static void BuildBar()
    {
        var old = GameObject.Find(CANVAS_NAME);
        if (old != null) Object.DestroyImmediate(old);

        GameObject scoreCanvas = GameObject.Find("ScoreCanvas");
        var scoreText = Object.FindAnyObjectByType<GameplayContext>(FindObjectsInactive.Include) is GameplayContext ctx && ctx.ScoreText != null
            ? ctx.ScoreText
            : scoreCanvas != null ? scoreCanvas.GetComponentInChildren<TextMeshProUGUI>(true) : null;

        var canvasGo = new GameObject(CANVAS_NAME, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        canvasGo.layer = LayerMask.NameToLayer("UI");
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        if (scoreCanvas != null)
        {
            // Just below the other HUD canvases so menus (powerups, game over) always draw over the bar.
            canvas.sortingOrder = scoreCanvas.GetComponent<Canvas>().sortingOrder - 1;
            EditorUtility.CopySerialized(scoreCanvas.GetComponent<CanvasScaler>(), scaler);
        }
        else
        {
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
        }

        // Bar along the bottom centre of the screen.
        RectTransform back = CreateImage("ExperienceBar", canvasGo.transform, new Color(0.05f, 0.05f, 0.1f, 0.8f));
        back.anchorMin = back.anchorMax = new Vector2(0.5f, 0f);
        back.pivot = new Vector2(0.5f, 0f);
        back.sizeDelta = new Vector2(900f, 22f);
        back.anchoredPosition = new Vector2(0f, 24f);

        RectTransform fill = CreateImage("Fill", back, new Color(0.35f, 0.75f, 1f));
        fill.anchorMin = Vector2.zero;
        fill.anchorMax = new Vector2(0f, 1f);
        fill.pivot = new Vector2(0f, 0.5f);
        fill.offsetMin = new Vector2(3f, 3f);
        fill.offsetMax = new Vector2(-3f, -3f);

        var textGo = new GameObject("LevelText", typeof(RectTransform), typeof(TextMeshProUGUI));
        textGo.layer = canvasGo.layer;
        var textRect = (RectTransform)textGo.transform;
        textRect.SetParent(back, false);
        textRect.anchorMin = textRect.anchorMax = new Vector2(0.5f, 1f);
        textRect.pivot = new Vector2(0.5f, 0f);
        textRect.sizeDelta = new Vector2(300f, 40f);
        textRect.anchoredPosition = new Vector2(0f, 2f);
        var text = textGo.GetComponent<TextMeshProUGUI>();
        if (scoreText != null)
        {
            text.font = scoreText.font;
            text.fontSharedMaterial = scoreText.fontSharedMaterial;
        }
        text.fontSize = 30f;
        text.alignment = TextAlignmentOptions.Bottom;
        text.color = Color.white;
        text.text = "LV 1";
        text.raycastTarget = false;

        var bar = back.gameObject.AddComponent<ExperienceBar>();
        var so = new SerializedObject(bar);
        so.FindProperty("fill").objectReferenceValue = fill;
        so.FindProperty("fillImage").objectReferenceValue = fill.GetComponent<Image>();
        so.FindProperty("levelText").objectReferenceValue = text;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static RectTransform CreateImage(string name, Transform parent, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.layer = parent.gameObject.layer;
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        var image = go.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return rect;
    }
}
