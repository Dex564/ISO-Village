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
    private SettlerInfoPanel settlerPanel;

    private bool IsMenuOpen => pauseMenuPanel.activeSelf;

    private void Awake()
    {
        GamePause.Reset();
        placement = FindAnyObjectByType<PlacementSystem>();
        areaSelector = FindAnyObjectByType<AreaSelector>();
        settlerPanel = FindAnyObjectByType<SettlerInfoPanel>();

        PixelUiStyle.ApplyButton(resumeButton.GetComponent<Image>(), resumeButton, buttonTint);
        PixelUiStyle.ApplyButton(mainMenuButton.GetComponent<Image>(), mainMenuButton, buttonTint);
        pauseMenuPanel.transform.SetAsLastSibling();
    }

    private void Update()
    {
        if (ControlsHelp.IsOpen || ColonyHud.IsModalOpen) return;
        if (!Input.GetKeyDown(KeyCode.Escape)) return;

        // Ориентируемся на само меню, а не на паузу: пауза могла быть поставлена Пробелом
        if (!IsMenuOpen && IsEscapeTaken()) return;
        if (!UiGate.TryTakeEscape()) return;

        if (IsMenuOpen) ResumeGame();
        else PauseGame();
    }

    // Esc сначала закрывает то, что открыто поверх игры
    private bool IsEscapeTaken()
    {
        return (placement != null && placement.IsPlacing)
            || (areaSelector != null && areaSelector.IsModeActive)
            || BuildingInteractionUI.IsAnyOpen
            || (settlerPanel != null && settlerPanel.IsRosterOpen)
            || (SelectionManager.Instance != null && SelectionManager.Instance.Selected != null);
    }

    public void PauseGame()
    {
        pauseMenuPanel.SetActive(true);
        GamePause.Lock(this);
    }

    public void ResumeGame()
    {
        pauseMenuPanel.SetActive(false);
        GamePause.Unlock(this);
    }

    public void GoToMainMenu()
    {
        SaveManager.Save();
        GamePause.Reset();
        SceneManager.LoadScene(mainMenuSceneName);
    }

    private void OnDestroy()
    {
        GamePause.Reset();
    }
}
