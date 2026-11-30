using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;
using UnityEngine.UI;

/// <summary>Shared behaviour for the game over / game win overlays. Buttons call Restart, MainMenu and Exit.</summary>
public abstract class EndScreen : MonoBehaviour
{
    const string RUN_GOLD_NAME = "RunGoldText";

    [Tooltip("Button selected when the screen opens with a gamepad connected.")]
    [FormerlySerializedAs("_gameOverMenuFirst")]
    [FormerlySerializedAs("_gameWinMenuFirst")]
    [SerializeField] GameObject firstSelected;
    [Tooltip("Where the 'gold earned this run' line sits, relative to the screen centre.")]
    [SerializeField] Vector2 runGoldPosition = new Vector2(0f, -290f);
    [Tooltip("Where the Essence breakdown (four category emblems) sits, relative to the screen centre.")]
    [SerializeField] Vector2 essencePosition = new Vector2(0f, 300f);

    public void Show()
    {
        RaiseAboveHud();
        GetComponent<Image>().enabled = true;
        foreach (Transform child in transform)
        {
            child.gameObject.SetActive(true);
        }
        ShowRunGold();
        EssenceResultsPanel.Show(transform, essencePosition);
        UIInputMode.Focus(firstSelected); // selected straight away only for keyboard/gamepad players
    }

    /// <summary>
    /// The HUD (health bar etc.) lives on other overlay canvases with the same sorting order, so which one
    /// draws on top was down to luck. Give the end screen its own sorting order above the HUD but under
    /// the settings / pause menu (900) and unlock toasts (500).
    /// </summary>
    void RaiseAboveHud()
    {
        const int END_SCREEN_ORDER = 300;
        Canvas canvas = GetComponent<Canvas>();
        if (canvas == null)
        {
            canvas = gameObject.AddComponent<Canvas>();
            if (GetComponent<GraphicRaycaster>() == null) gameObject.AddComponent<GraphicRaycaster>(); // keep buttons clickable
        }
        canvas.overrideSorting = true;
        canvas.sortingOrder = END_SCREEN_ORDER;
    }

    /// <summary>"Gold earned: X (total Y)", created the first time it's needed.</summary>
    void ShowRunGold()
    {
        GameManager manager = GameManager.Instance;
        if (manager == null) return;

        Transform existing = transform.Find(RUN_GOLD_NAME);
        TextMeshProUGUI text = existing != null ? existing.GetComponent<TextMeshProUGUI>() : CreateRunGoldText();
        text.gameObject.SetActive(true);
        text.text = $"Gold earned: <color=#FFD54A>{manager.RunGold:N0}</color>   <size=75%><color=#C8C8C8>(total {manager.Gold:N0})</color></size>";
    }

    TextMeshProUGUI CreateRunGoldText()
    {
        var go = new GameObject(RUN_GOLD_NAME, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.layer = gameObject.layer;
        var rt = (RectTransform)go.transform;
        rt.SetParent(transform, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = runGoldPosition;
        rt.sizeDelta = new Vector2(700f, 60f);

        var text = go.GetComponent<TextMeshProUGUI>();
        var existingText = GetComponentInChildren<TextMeshProUGUI>(true);
        if (existingText != null) text.font = existingText.font;
        text.fontSize = 34;
        text.alignment = TextAlignmentOptions.Center;
        text.color = Color.white;
        text.raycastTarget = false;
        return text;
    }

    public void Restart() => GameManager.Instance.RestartRun();

    public void MainMenu() => GameManager.Instance.LoadMainMenu();

    public void Exit() => Application.Quit();
}
