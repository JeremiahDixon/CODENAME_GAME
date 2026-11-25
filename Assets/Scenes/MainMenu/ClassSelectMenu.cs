using TMPro;
using UnityEngine;

public class ClassSelectMenu : MonoBehaviour
{
    [Tooltip("Scene loaded directly if there is no level select.")]
    [SerializeField] string playSceneName = "VS";
    [Tooltip("If set, the Start button opens the level select instead of loading a scene.")]
    [SerializeField] LevelSelectMenu levelSelect;
    [Tooltip("Optional label showing which class is picked.")]
    [SerializeField] TextMeshProUGUI selectedClassText;

    bool classSelected;

    /// <summary>Called by the class buttons with the ClassSO.className to play.</summary>
    public void SelectClass(string className)
    {
        GameManager.Instance.SelectClass(className);
        classSelected = true;
        if (selectedClassText != null) selectedClassText.text = $"Selected: {className}";
    }

    public void LoadPlayScene()
    {
        if (!classSelected)
        {
            if (selectedClassText != null) selectedClassText.text = "Pick a class first!";
            Debug.Log("Select a class first.");
            return;
        }

        if (levelSelect != null) levelSelect.Open();
        else GameManager.Instance.LoadScene(playSceneName);
    }
}
