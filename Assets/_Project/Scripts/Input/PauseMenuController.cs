using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class PauseMenuController : MonoBehaviour
{
    public GameObject pauseMenuPanel;
    public string mainMenuSceneName = "MainMenu";

    [SerializeField] private Button resumeButton;
    [SerializeField] private Button mainMenuButton;
    [SerializeField] private Color buttonTint = Color.white;

    private bool isPaused = false;

    private void Awake()
    {
        PixelUiStyle.ApplyButton(resumeButton.GetComponent<Image>(), resumeButton, buttonTint);
        PixelUiStyle.ApplyButton(mainMenuButton.GetComponent<Image>(), mainMenuButton, buttonTint);
        pauseMenuPanel.transform.SetAsLastSibling();
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (isPaused)
                ResumeGame();
            else
                PauseGame();
        }
    }

    public void PauseGame()
    {
        pauseMenuPanel.SetActive(true);
        Time.timeScale = 0f;
        isPaused = true;
    }

    public void ResumeGame()
    {
        pauseMenuPanel.SetActive(false);
        Time.timeScale = 1f;
        isPaused = false;
    }

    public void GoToMainMenu()
    {
        SaveManager.Save();
        Time.timeScale = 1f;
        SceneManager.LoadScene(mainMenuSceneName);
    }
}