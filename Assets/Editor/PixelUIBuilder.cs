using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Builds the shared pixel-art button style (Resources/PixelUIStyle + Assets/UI/PixelButtons/*.png) and applies it
/// to the menu buttons in the MainMenu and level scenes, so every text button matches the Constellation button.
/// Runtime-built menus (settings, level-up, constellation) style their buttons with PixelUI.Style themselves.
/// Safe to re-run.
/// </summary>
public static class PixelUIBuilder
{
    const string SPRITE_DIR = "Assets/UI/PixelButtons";
    const string STYLE_PATH = "Assets/Resources/PixelUIStyle.asset";
    const string MAIN_MENU = "Assets/Scenes/MainMenu/MainMenu.unity";
    const string TMP_SETTINGS_PATH = "Assets/TextMesh Pro/Resources/TMP Settings.asset";
    const float FONT_SCALE = 1.45f;
    const float POWERUP_TEXT_SIZE = 30f;
    static readonly string[] LEVEL_SCENES = { "Assets/Scenes/VS.unity", "Assets/Scenes/VS 2.unity", "Assets/Scenes/VS 3.unity" };

    // Main menu column: same size for Start / Settings / Exit / Constellation.
    static readonly Vector2 MainButtonSize = new Vector2(380f, 104f);
    static readonly Vector2 EndScreenButtonSize = new Vector2(320f, 84f);

    struct Palette
    {
        public Color32 highlight, face, shade, deepShade;
    }

    static readonly Color32 OutlineColour = new Color32(26, 22, 38, 255);
    static readonly Color32 SelectedOutlineColour = new Color32(255, 214, 74, 255);
    static readonly Palette Blue = new Palette
    {
        highlight = new Color32(150, 200, 236, 255), face = new Color32(88, 138, 190, 255),
        shade = new Color32(62, 100, 146, 255), deepShade = new Color32(44, 74, 112, 255),
    };
    static readonly Palette Red = new Palette
    {
        highlight = new Color32(226, 104, 88, 255), face = new Color32(164, 38, 36, 255),
        shade = new Color32(118, 24, 28, 255), deepShade = new Color32(84, 14, 22, 255),
    };

    [MenuItem("Tools/CODENAME/Build Pixel UI")]
    public static void Build()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogError("Stop play mode before building the pixel UI.");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        string startScene = EditorSceneManager.GetActiveScene().path;

        EnsureStyle();

        // Open each scene first, then load the style (opening a scene unloads unused assets).
        StyleScene(MAIN_MENU, StyleMainMenu);
        foreach (string scene in LEVEL_SCENES) StyleScene(scene, StyleLevelScene);

        if (!string.IsNullOrEmpty(startScene) && EditorSceneManager.GetActiveScene().path != startScene)
            EditorSceneManager.OpenScene(startScene, OpenSceneMode.Single);
        Debug.Log("Pixel UI: buttons restyled.");
    }

    /// <summary>Creates the button sprites and the style asset if they're missing. Returns the style.</summary>
    public static PixelUIStyle EnsureStyle()
    {
        Directory.CreateDirectory(SPRITE_DIR);
        Directory.CreateDirectory(Path.GetDirectoryName(STYLE_PATH));

        var style = AssetDatabase.LoadAssetAtPath<PixelUIStyle>(STYLE_PATH);
        if (style == null)
        {
            style = ScriptableObject.CreateInstance<PixelUIStyle>();
            AssetDatabase.CreateAsset(style, STYLE_PATH);
        }
        style.blue = Skin("Blue", Blue);
        style.red = Skin("Red", Red);
        style.font = ConstellationBuilder.PixelFont();
        EditorUtility.SetDirty(style);
        ConfigureFont(style.font);
        AssetDatabase.SaveAssets();
        return style;
    }

    /// <summary>
    /// Jersey 10's letters are small for their point size. Scaling the font asset itself (TMP multiplies glyph size
    /// by FaceInfo.scale) makes it read like a normal font at any size, so text can swap to it without resizing.
    /// It also becomes TextMeshPro's default font, so text created in code without a font uses it too.
    /// </summary>
    static void ConfigureFont(TMP_FontAsset font)
    {
        if (font == null) return;
        var fontObject = new SerializedObject(font);
        SerializedProperty scale = fontObject.FindProperty("m_FaceInfo.m_Scale");
        if (scale != null && !Mathf.Approximately(scale.floatValue, FONT_SCALE))
        {
            scale.floatValue = FONT_SCALE;
            fontObject.ApplyModifiedPropertiesWithoutUndo();
            font.ReadFontAssetDefinition();
            EditorUtility.SetDirty(font);
        }

        var settings = AssetDatabase.LoadAssetAtPath<TMP_Settings>(TMP_SETTINGS_PATH);
        if (settings != null)
        {
            var settingsObject = new SerializedObject(settings);
            SerializedProperty defaultFont = settingsObject.FindProperty("m_defaultFontAsset");
            if (defaultFont != null && defaultFont.objectReferenceValue != font)
            {
                defaultFont.objectReferenceValue = font;
                settingsObject.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(settings);
            }
        }
    }

    /// <summary>Every TextMeshPro text in the open scene uses the pixel font (no faux bold/italic: it smears pixel glyphs).</summary>
    static void ConvertTexts()
    {
        TMP_FontAsset font = PixelUIStyle.Instance != null ? PixelUIStyle.Instance.font : AssetDatabase.LoadAssetAtPath<PixelUIStyle>(STYLE_PATH)?.font;
        if (font == null) return;
        foreach (GameObject root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
        {
            foreach (TMP_Text text in root.GetComponentsInChildren<TMP_Text>(true))
            {
                bool changed = false;
                if (text.font != font) { text.font = font; changed = true; }
                if (text.fontSharedMaterial != font.material) { text.fontSharedMaterial = font.material; changed = true; }
                FontStyles cleaned = text.fontStyle & ~(FontStyles.Bold | FontStyles.Italic);
                if (cleaned != text.fontStyle) { text.fontStyle = cleaned; changed = true; }
                if (changed) EditorUtility.SetDirty(text);
            }
        }
    }

    #region Sprites

    enum State { Normal, Highlighted, Pressed, Disabled }

    static PixelUIStyle.ButtonSkin Skin(string name, Palette palette) => new PixelUIStyle.ButtonSkin
    {
        normal = ButtonSprite(name, State.Normal, palette),
        highlighted = ButtonSprite(name, State.Highlighted, palette),
        pressed = ButtonSprite(name, State.Pressed, palette),
        disabled = ButtonSprite(name, State.Disabled, palette),
    };

    /// <summary>
    /// 12×12 9-slice button: thick dark outline with rounded corners, light top edge, shaded bottom.
    /// Hover is brighter; pressed flips the bevel (dark top, no shade) so it looks pushed in; disabled is grey.
    /// </summary>
    static Sprite ButtonSprite(string skin, State state, Palette p)
    {
        string path = $"{SPRITE_DIR}/Button{skin}_{state}.png";
        if (!File.Exists(path))
        {
            Palette c = p;
            if (state == State.Highlighted) c = new Palette
            {
                highlight = Lighten(p.highlight, 0.45f), face = Lighten(p.face, 0.22f),
                shade = Lighten(p.shade, 0.2f), deepShade = Lighten(p.deepShade, 0.15f),
            };
            else if (state == State.Disabled) c = new Palette
            {
                highlight = Grey(p.highlight, 0.75f), face = Grey(p.face, 0.7f), shade = Grey(p.shade, 0.7f), deepShade = Grey(p.deepShade, 0.7f),
            };

            const int n = 12;
            var texture = new Texture2D(n, n, TextureFormat.RGBA32, false);
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    int cx = Mathf.Min(x, n - 1 - x), cy = Mathf.Min(y, n - 1 - y);
                    Color32 colour;
                    if (cx + cy < 2) colour = new Color32(0, 0, 0, 0);                       // cut corners
                    else if (cx == 0 || cy == 0 || (cx == 1 && cy == 1))
                        // Rounded outline; gold on the hover/selected state so there's no doubt which button is chosen.
                        colour = state == State.Highlighted ? SelectedOutlineColour : OutlineColour;
                    else if (state == State.Pressed)
                    {
                        // Pushed in: shadow along the top, flat face, no bottom shade.
                        if (y == n - 2) colour = c.deepShade;
                        else if (y == n - 3) colour = c.shade;
                        else colour = Darken(c.face, 0.1f);
                    }
                    else if (y == n - 2) colour = c.highlight;
                    else if (y == 1) colour = c.deepShade;
                    else if (y == 2) colour = c.shade;
                    else colour = c.face;
                    texture.SetPixel(x, y, colour);
                }
            }
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path);
        }

        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        if (importer != null && (importer.textureType != TextureImporterType.Sprite || importer.filterMode != FilterMode.Point
            || importer.spriteBorder != new Vector4(4, 4, 4, 4)))
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.spritePixelsPerUnit = 100f;
            importer.spriteBorder = new Vector4(4, 4, 4, 4);
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    static Color32 Lighten(Color32 c, float t) => Color32.Lerp(c, new Color32(255, 255, 255, 255), t);
    static Color32 Darken(Color32 c, float t) => Color32.Lerp(c, new Color32(0, 0, 0, 255), t);

    static Color32 Grey(Color32 c, float brightness)
    {
        byte v = (byte)Mathf.Clamp((0.3f * c.r + 0.59f * c.g + 0.11f * c.b) * brightness, 0f, 255f);
        return new Color32(v, v, (byte)Mathf.Min(255, v + 8), c.a);
    }

    #endregion

    #region Scenes

    static void StyleScene(string path, System.Action styler)
    {
        var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        ConvertTexts();
        styler();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    static void StyleMainMenu()
    {
        // The old Start / Settings / Exit were painted images with the words baked in (their text objects were off).
        // Evenly spaced column, from where Start always was down to where Constellation was added.
        MainButton("MainMenuCanvas/MainBackground/Startbtn", "Start", PixelUI.Skin.Blue, 165f);
        MainButton("MainMenuCanvas/MainBackground/Settingsbtn", "Settings", PixelUI.Skin.Blue, -20f);
        MainButton("MainMenuCanvas/MainBackground/Exitbtn", "Exit", PixelUI.Skin.Blue, -205f);
        MainButton("MainMenuCanvas/MainBackground/Constellationbtn", "Constellation", PixelUI.Skin.Blue, -390f);
        // Low enough to clear the classes' "LOCKED / requirement" text.
        MainButton("MainMenuCanvas/ClassSelectSubmenuBackground/Startbtn", "Start", PixelUI.Skin.Blue, -380f);

        // Level select: keep their sizes; the menu script writes the labels.
        foreach (string name in new[] { "Level1btn", "Level2btn", "Level3btn" })
            Restyle("MainMenuCanvas/LevelSelectSubmenuBackground/" + name, PixelUI.Skin.Blue, null, maxFont: 36f);
        Restyle("MainMenuCanvas/LevelSelectSubmenuBackground/Backbtn", PixelUI.Skin.Blue, "Back");

        // The font asset now does the 1.45× size-up for Jersey 10, so the constellation screen mustn't do it again.
        foreach (GameObject root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
        {
            foreach (ConstellationScreen screen in root.GetComponentsInChildren<ConstellationScreen>(true))
            {
                var so = new SerializedObject(screen);
                so.FindProperty("fontScale").floatValue = 1f;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }

    static void StyleLevelScene()
    {
        foreach (string screen in new[] { "DeadCanvas/GameOverScreen", "GameWinCanvas/GameWinScreen" })
        {
            EndButton(screen + "/RestartButton", "Restart", PixelUI.Skin.Blue);
            EndButton(screen + "/MainMenuButton", "Main Menu", PixelUI.Skin.Blue);
            EndButton(screen + "/ExitButton", "Exit", PixelUI.Skin.Blue);
        }

        // Level-up descriptions: the pixel font is wider than the old condensed one, so it needs a smaller size
        // for three (or four) options to fit the scroll.
        foreach (GameObject root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
        {
            foreach (PowerupMenu menu in root.GetComponentsInChildren<PowerupMenu>(true))
            {
                foreach (TextMeshProUGUI text in menu.GetComponentsInChildren<TextMeshProUGUI>(true))
                {
                    if (!text.name.StartsWith("Option")) continue;
                    text.fontSize = POWERUP_TEXT_SIZE;
                    text.lineSpacing = -10f; // the font's tall line height wastes space in a list
                    EditorUtility.SetDirty(text);
                }
            }
        }
    }

    static void MainButton(string path, string label, PixelUI.Skin skin, float y)
    {
        Button button = FindButton(path);
        if (button == null) return;
        var rt = (RectTransform)button.transform;
        rt.localScale = Vector3.one; // the old art buttons were 1920×660 scaled down to 0.2
        rt.sizeDelta = MainButtonSize;
        // The main menu column shares one x (Constellation was 3 units off).
        float x = path.Contains("/MainBackground/") ? -525f : rt.anchoredPosition.x;
        rt.anchoredPosition = new Vector2(x, y);
        Restyle(button, skin, label, maxFont: 44f);
    }

    static void EndButton(string path, string label, PixelUI.Skin skin)
    {
        Button button = FindButton(path);
        if (button == null) return;
        ((RectTransform)button.transform).sizeDelta = EndScreenButtonSize;
        Restyle(button, skin, label, maxFont: 36f);
    }

    static void Restyle(string path, PixelUI.Skin skin, string label, float maxFont = 0f)
    {
        Button button = FindButton(path);
        if (button != null) Restyle(button, skin, label, maxFont);
    }

    static void Restyle(Button button, PixelUI.Skin skin, string label, float maxFont)
    {
        var text = button.GetComponentInChildren<TextMeshProUGUI>(true);
        if (text == null)
        {
            var go = new GameObject("Text (TMP)", typeof(RectTransform), typeof(TextMeshProUGUI));
            go.layer = button.gameObject.layer;
            go.transform.SetParent(button.transform, false);
            text = go.GetComponent<TextMeshProUGUI>();
        }
        text.gameObject.SetActive(true);
        if (label != null) text.text = label;
        var outline = button.GetComponent<Outline>();
        if (outline != null) Object.DestroyImmediate(outline); // the sprite has its own outline

        if (!PixelUI.Style(button, skin, ((RectTransform)button.transform).sizeDelta.y, maxFont))
            Debug.LogWarning($"Pixel UI: couldn't style {button.name} (style asset missing?).", button);
        EditorUtility.SetDirty(button.gameObject);
        EditorUtility.SetDirty(text);
    }

    /// <summary>Finds a button by hierarchy path, including inactive objects.</summary>
    static Button FindButton(string path)
    {
        string[] parts = path.Split('/');
        foreach (GameObject root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
        {
            if (root.name != parts[0]) continue;
            Transform t = root.transform;
            for (int i = 1; i < parts.Length && t != null; i++) t = t.Find(parts[i]);
            if (t != null && t.TryGetComponent(out Button button)) return button;
        }
        Debug.LogWarning($"Pixel UI: no button at {path} in {EditorSceneManager.GetActiveScene().name}.");
        return null;
    }

    #endregion
}
