using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;
using UnityEngine.UI;

/// <summary>Shared behaviour for the game over / game win overlays. Buttons call Restart, MainMenu and Exit.</summary>
public abstract class EndScreen : MonoBehaviour
{
    [Tooltip("Button selected when the screen opens with a gamepad connected.")]
    [FormerlySerializedAs("_gameOverMenuFirst")]
    [FormerlySerializedAs("_gameWinMenuFirst")]
    [SerializeField] GameObject firstSelected;

    public void Show()
    {
        GetComponent<Image>().enabled = true;
        foreach (Transform child in transform)
        {
            child.gameObject.SetActive(true);
        }
        if (Gamepad.current != null)
        {
            EventSystem.current.SetSelectedGameObject(firstSelected);
        }
    }

    public void Restart() => GameManager.Instance.RestartRun();

    public void MainMenu() => GameManager.Instance.LoadMainMenu();

    public void Exit() => Application.Quit();
}
