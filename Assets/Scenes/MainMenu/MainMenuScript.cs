using UnityEngine;
using UnityEngine.UI;

public class MainMenuScript : MonoBehaviour
{
    [SerializeField] GameObject classSelectMenu;
    [SerializeField] GameObject _mainMenuFirst;
    [SerializeField] GameObject _classMenuFirst;
    [SerializeField] GameObject _settingsMenuFirst;
    [SerializeField] bool isMain;
    [SerializeField] bool isClassSelect;
    [SerializeField] bool isSettings;

    // Selection for keyboard/gamepad (and clearing it for the mouse) is handled by UIInputMode;
    // the menu only says where navigation should start.
    void Start()
    {
        isMain = true;
        UIInputMode.Focus(_mainMenuFirst);
    }

    void OnEnable()
    {
        // Back from a sub-screen (e.g. the constellation): start from the main column again.
        if (isMain) UIInputMode.Focus(_mainMenuFirst);
    }

    public void LoadClassSelectMenu(){
        isMain = false;
        foreach (Transform child in transform) {
            child.gameObject.SetActive(false);
        }
        GetComponent<Image>().enabled = false;
        classSelectMenu.SetActive(true);
        UIInputMode.Focus(_classMenuFirst);
    }

    public void Exit(){
        Application.Quit();
    }

    public void LoadSettingsMenu()
    {
        SettingsMenu.Open();
    }
}
