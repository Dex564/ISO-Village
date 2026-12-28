using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Выполняется раньше остальных скриптов: пока режим стройки или панель здания ещё открыты,
// мы это видим и не открываем паузу тем же нажатием Esc.
[DefaultExecutionOrder(-100)]
public class PauseMenuController : MonoBehaviour
{
    public GameObject pauseMenuPanel;
    public string mainMenuSceneName = "MainMenu";

    [SerializeField] private Button resumeButton;
    [SerializeField] private Button mainMenuButton;
    [SerializeField] private Color buttonTint = Color.white;

    private PlacementSystem placement;
    private AreaSelector areaSelector;

    private void Awake()
    {
        GamePause.Set(false);
        placement = FindAnyObjectByType<PlacementSystem>();
        areaSelector = FindAnyObjectByType<AreaSelector>();

        PixelUiStyle.ApplyButton(resumeButton.GetComponent<Image>(), resumeButton, buttonTint);
        PixelUiStyle.ApplyButton(mainMenuButton.GetComponent<Image>(), mainMenuButton, buttonTint);
        pauseMenuPanel.transform.SetAsLastSibling();
    }

    private void Update()
    {
        if (ControlsHelp.IsOpen || ColonyHud.IsModalOpen) return;
        if (!Input.GetKeyDown(KeyCode.Escape)) return;

        if (GamePause.IsPaused) ResumeGame();
        else if (!IsEscapeTaken()) PauseGame();
    }

    // Esc сначала закрывает то, что открыто поверх игры
    private bool IsEscapeTaken()
    {
        return (placement != null && placement.IsPlacing)
            || (areaSelector != null && areaSelector.IsModeActive)
            || BuildingInteractionUI.IsAnyOpen;
    }

    public void PauseGame()
    {
        pauseMenuPanel.SetActive(true);
        GamePause.Set(true);
    }

    public void ResumeGame()
    {
        pauseMenuPanel.SetActive(false);
        GamePause.Set(false);
    }

    public void GoToMainMenu()
    {
        SaveManager.Save();
        GamePause.Set(false);
        SceneManager.LoadScene(mainMenuSceneName);
    }

    private void OnDestroy()
    {
        GamePause.SetSpeed(1);
        GamePause.Set(false);
    }
}
