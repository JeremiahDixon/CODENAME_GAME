using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The run's build, top-left of the HUD: a row of weapon slots and a row of passive slots (empty ones
/// show as dark frames), with each powerup's level. Evolved weapons and Class Ascensions get a gold
/// frame; free Constellation powerups get a blue frame and sit outside the slot count. Stays up while the level-up menu is open so the player can plan around it.
/// Created by <see cref="PowerupMenu"/> and rebuilt on <see cref="PowerupMenu.BuildChanged"/>.
/// </summary>
public class PowerupSlotsHud : MonoBehaviour
{
    const float WEAPON_SIZE = 68f;
    const float PASSIVE_SIZE = 54f;
    const float GAP = 8f;
    const float MARGIN_LEFT = 28f;
    const float TOP = -168f; // below the health bar
    const int SORT_ORDER = 30; // above the level-up menu's backdrop so the build is visible while choosing

    static readonly Color FrameColor = new Color(0.16f, 0.12f, 0.22f, 0.9f);
    static readonly Color EmptyColor = new Color(0.08f, 0.06f, 0.11f, 0.55f);
    static readonly Color StarFrame = new Color(0.18f, 0.32f, 0.62f, 0.95f);
    static readonly Color GoldFrame = new Color(0.62f, 0.45f, 0.1f, 0.95f);
    static readonly Color LevelColor = new Color(0.95f, 0.92f, 0.85f);
    static readonly Color MaxColor = new Color(1f, 0.84f, 0.3f);

    PowerupMenu menu;
    RectTransform root;
    readonly List<GameObject> cells = new List<GameObject>();

    public static void Create(PowerupMenu menu)
    {
        Canvas canvas = PixelUIKit.OverlayCanvas("PowerupSlotsHud", SORT_ORDER);
        var hud = canvas.gameObject.AddComponent<PowerupSlotsHud>();
        hud.menu = menu;
        hud.root = PixelUIKit.Rect("Slots", canvas.transform);
        PixelUIKit.Place(hud.root, new Vector2(0f, 1f), new Vector2(MARGIN_LEFT, TOP), new Vector2(600f, 140f), new Vector2(0f, 1f));
        menu.BuildChanged += hud.Rebuild;
        hud.Rebuild();
    }

    void OnDestroy()
    {
        if (menu != null) menu.BuildChanged -= Rebuild;
    }

    void Update()
    {
        // Follow the menu's lifetime and hide on end screens.
        if (menu == null) { Destroy(gameObject); return; }
        bool show = GameManager.Instance == null || GameManager.IsPlaying || GameManager.Instance.CurrentState == GameManager.GameState.PoweringUp;
        if (root.gameObject.activeSelf != show) root.gameObject.SetActive(show);
    }

    void Rebuild()
    {
        foreach (GameObject cell in cells) Destroy(cell);
        cells.Clear();
        if (menu == null) return;

        float x = 0f;
        for (int i = 0; i < menu.WeaponSlots + menu.FreeWeaponCount; i++)
        {
            PowerupSO weapon = i < menu.OwnedWeapons.Count ? menu.OwnedWeapons[i] : null;
            AddCell(weapon, x, 0f, WEAPON_SIZE);
            x += WEAPON_SIZE + GAP;
        }
        // Class Ascensions sit after the weapons: they evolve the class's own weapon.
        foreach (PowerupSO ascension in menu.Ascensions)
        {
            AddCell(ascension, x + GAP, 0f, WEAPON_SIZE);
            x += WEAPON_SIZE + GAP;
        }

        x = 0f;
        float y = -(WEAPON_SIZE + GAP);
        for (int i = 0; i < menu.PassiveSlots + menu.FreePassiveCount; i++)
        {
            PowerupSO passive = i < menu.OwnedPassives.Count ? menu.OwnedPassives[i] : null;
            AddCell(passive, x, y, PASSIVE_SIZE);
            x += PASSIVE_SIZE + GAP;
        }
    }

    void AddCell(PowerupSO powerup, float x, float y, float size)
    {
        bool gold = powerup != null && powerup.IsEvolution;
        Image frame = PixelUIKit.Panel(powerup != null ? powerup.powerupName : "Empty", root,
            powerup == null ? EmptyColor : gold ? GoldFrame : menu.IsFree(powerup) ? StarFrame : FrameColor, 4f, raycast: false);
        PixelUIKit.Place(frame.rectTransform, new Vector2(0f, 1f), new Vector2(x, y), new Vector2(size, size), new Vector2(0f, 1f));
        cells.Add(frame.gameObject);
        if (powerup == null) return;

        float iconSize = Mathf.Floor((size - 14f) / 16f) * 16f; // whole multiples of the 16px art
        Image icon = PixelUIKit.Icon("Icon", frame.rectTransform, powerup.sprite, iconSize);
        PixelUIKit.Place(icon.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(iconSize, iconSize));

        if (gold) return; // evolutions have a single level
        int level = menu.GetLevel(powerup);
        bool maxed = level >= powerup.MaxLevel;
        TextMeshProUGUI label = PixelUIKit.Text("Level", frame.rectTransform, maxed ? "MAX" : level.ToString(),
            size * 0.32f, TextAlignmentOptions.BottomRight, maxed ? MaxColor : LevelColor);
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.outlineWidth = 0.25f;
        label.outlineColor = Color.black;
        PixelUIKit.Stretch(label.rectTransform);
        label.rectTransform.offsetMax = new Vector2(-4f, 0f);
        label.rectTransform.offsetMin = new Vector2(0f, 1f);
    }
}
