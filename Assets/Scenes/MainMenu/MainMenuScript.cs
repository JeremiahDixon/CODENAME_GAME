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

    // Main-menu children that were showing when the class select opened, so Back restores exactly those.
    readonly System.Collections.Generic.List<GameObject> hiddenForClassSelect = new System.Collections.Generic.List<GameObject>();

    public void LoadClassSelectMenu(){
        isMain = false;
        hiddenForClassSelect.Clear();
        foreach (Transform child in transform) {
            if (!child.gameObject.activeSelf) continue;
            hiddenForClassSelect.Add(child.gameObject);
            child.gameObject.SetActive(false);
        }
        GetComponent<Image>().enabled = false;
        classSelectMenu.SetActive(true);
        UIInputMode.Focus(_classMenuFirst);
    }

    /// <summary>Back from the class select (its Back button, Esc or gamepad B).</summary>
    public void ReturnFromClassSelect(){
        classSelectMenu.SetActive(false);
        GetComponent<Image>().enabled = true;
        foreach (GameObject go in hiddenForClassSelect) {
            if (go != null) go.SetActive(true);
        }
        hiddenForClassSelect.Clear();
        isMain = true;
        UIInputMode.Focus(_mainMenuFirst);
    }

    public void Exit(){
        Application.Quit();
    }

    public void LoadSettingsMenu()
    {
        SettingsMenu.Open();
    }
}
