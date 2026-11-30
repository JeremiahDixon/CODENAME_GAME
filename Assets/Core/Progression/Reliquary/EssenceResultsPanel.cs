using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// End-of-run Essence breakdown on the game over / win screens: four category emblems that count up
/// one after another, then the total and what happened to the brought item. Built in code under the
/// end screen the first time it's needed.
/// </summary>
public class EssenceResultsPanel : MonoBehaviour
{
    const float COUNT_SECONDS = 0.55f;

    readonly TextMeshProUGUI[] values = new TextMeshProUGUI[4];
    readonly TextMeshProUGUI[] grades = new TextMeshProUGUI[4];
    readonly Image[] emblems = new Image[4];
    TextMeshProUGUI totalText, footerText;
    AudioSource audioSource;

    public static void Show(Transform endScreen, Vector2 position)
    {
        RunSession.Results results = RunSession.Last;
        Transform existing = endScreen.Find("EssenceResults");
        EssenceResultsPanel panel = existing != null ? existing.GetComponent<EssenceResultsPanel>() : Create(endScreen, position);
        if (results == null)
        {
            panel.gameObject.SetActive(false);
            return;
        }
        panel.gameObject.SetActive(true);
        panel.StopAllCoroutines();
        panel.StartCoroutine(panel.Reveal(results));
    }

    static EssenceResultsPanel Create(Transform endScreen, Vector2 position)
    {
        Image frame = PixelUIKit.Panel("EssenceResults", endScreen, new Color(0.1f, 0.07f, 0.14f, 1f), 5f, raycast: false);
        var rt = frame.rectTransform;
        PixelUIKit.Place(rt, new Vector2(0.5f, 0.5f), position, new Vector2(1160f, 270f));
        var panel = frame.gameObject.AddComponent<EssenceResultsPanel>();
        panel.audioSource = PixelUIKit.AudioOn(frame.gameObject);

        for (int i = 0; i < 4; i++)
        {
            var category = (EssenceCategory)i;
            float x = -435f + i * 290f;
            var name = PixelUIKit.Text("Name", rt, category.ToString().ToUpperInvariant(), 26f, TextAlignmentOptions.Center, ReliquaryText.CategoryColor(category));
            PixelUIKit.Place(name.rectTransform, new Vector2(0.5f, 1f), new Vector2(x, -18f), new Vector2(270f, 34f), new Vector2(0.5f, 1f));
            panel.emblems[i] = PixelUIKit.Image("Emblem", rt, ConstellationPixelArt.Gem(14, ConstellationPixelArt.Shape.Diamond), GradeColor(RunSession.Grade.None));
            PixelUIKit.Place(panel.emblems[i].rectTransform, new Vector2(0.5f, 1f), new Vector2(x, -56f), new Vector2(56f, 56f), new Vector2(0.5f, 1f));
            panel.values[i] = PixelUIKit.Text("Value", rt, "0", 30f, TextAlignmentOptions.Center);
            PixelUIKit.Place(panel.values[i].rectTransform, new Vector2(0.5f, 1f), new Vector2(x, -116f), new Vector2(270f, 38f), new Vector2(0.5f, 1f));
            panel.grades[i] = PixelUIKit.Text("Grade", rt, "", 20f, TextAlignmentOptions.Center, PixelUIKit.QuietText);
            PixelUIKit.Place(panel.grades[i].rectTransform, new Vector2(0.5f, 1f), new Vector2(x, -152f), new Vector2(270f, 28f), new Vector2(0.5f, 1f));
        }

        panel.totalText = PixelUIKit.Text("Total", rt, "", 34f, TextAlignmentOptions.Center, ReliquaryText.EssenceColor);
        PixelUIKit.Place(panel.totalText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 44f), new Vector2(1100f, 44f), new Vector2(0.5f, 0f));
        panel.footerText = PixelUIKit.Text("Footer", rt, "", 21f, TextAlignmentOptions.Center, PixelUIKit.QuietText);
        PixelUIKit.Place(panel.footerText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(1100f, 30f), new Vector2(0.5f, 0f));
        return panel;
    }

    IEnumerator Reveal(RunSession.Results results)
    {
        for (int i = 0; i < 4; i++)
        {
            values[i].text = "0";
            grades[i].text = "";
            emblems[i].color = GradeColor(RunSession.Grade.None);
            emblems[i].rectTransform.localScale = Vector3.one;
        }
        totalText.text = "";
        footerText.text = Footer(results);

        int shownTotal = 0;
        for (int i = 0; i < results.categories.Count && i < 4; i++)
        {
            RunSession.CategoryResult category = results.categories[i];
            for (float t = 0f; t < COUNT_SECONDS; t += Time.unscaledDeltaTime)
            {
                int value = Mathf.RoundToInt(category.essence * (t / COUNT_SECONDS));
                values[i].text = $"{value} <size=70%><color=#8A7F9C>/ {category.cap}</color></size>";
                totalText.text = $"+{shownTotal + value:N0} Essence";
                yield return null;
            }
            values[i].text = $"{category.essence} <size=70%><color=#8A7F9C>/ {category.cap}</color></size>";
            shownTotal += category.essence;
            totalText.text = $"+{shownTotal:N0} Essence";

            emblems[i].color = GradeColor(category.grade);
            string bonus = category.bonus > 0.001f ? $"  <color=#FFD54A>+{Mathf.RoundToInt(category.bonus * 100f)}%</color>" : "";
            grades[i].text = (category.grade == RunSession.Grade.None ? "No emblem" : category.grade.ToString()) + bonus;
            if (category.grade != RunSession.Grade.None)
            {
                PixelUIKit.Play(audioSource, ConstellationSfx.Light(category.grade >= RunSession.Grade.Gold ? StarKind.Notable : StarKind.Minor), 0.55f);
                StartCoroutine(Pop(emblems[i].rectTransform));
            }
        }
        totalText.text = $"+{results.total:N0} Essence   <size=70%><color=#8A7F9C>(total {Reliquary.Essence:N0})</color></size>";
    }

    static IEnumerator Pop(RectTransform rt)
    {
        for (float t = 0f; t < 0.3f; t += Time.unscaledDeltaTime)
        {
            float k = 1f - t / 0.3f;
            rt.localScale = Vector3.one * (1f + 0.5f * k * k);
            yield return null;
        }
        rt.localScale = Vector3.one;
    }

    static string Footer(RunSession.Results results)
    {
        var parts = new System.Collections.Generic.List<string>();
        if (results.candle != null) parts.Add($"Burned: {results.candle.displayName}");
        if (results.item != null)
            parts.Add(results.itemKept ? $"<color=#7CFF9A>{results.item.displayName} kept</color>" : $"<color=#FF8A8A>{results.item.displayName} lost</color>");
        return string.Join("   ·   ", parts);
    }

    public static Color GradeColor(RunSession.Grade grade)
    {
        switch (grade)
        {
            case RunSession.Grade.Bronze: return new Color(0.8f, 0.52f, 0.28f);
            case RunSession.Grade.Silver: return new Color(0.78f, 0.82f, 0.9f);
            case RunSession.Grade.Gold: return new Color(1f, 0.8f, 0.28f);
            case RunSession.Grade.Radiant: return new Color(1f, 0.45f, 0.6f);
            default: return new Color(0.25f, 0.21f, 0.3f);
        }
    }
}
