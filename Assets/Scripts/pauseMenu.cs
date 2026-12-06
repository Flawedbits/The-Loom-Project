using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;

public class PauseMenu : MonoBehaviour
{
    public PlayerAiming PlayerCam;
    public GameObject GUIPanel;
    public GameObject pauseMenuUi;
    public GameObject settingsMenuUI;
    public AudioSource ambientAudio;

    public static float musicVolume;
    public static bool gameispaused = false;
    public static bool settingsOpen = false;

    void Start()
    {
        musicVolume = SoundMusic.musicVolume;
        PlayerCam.enabled = true;
        ambientAudio.volume = musicVolume;

        // Draw the pause menu above every other overlay (e.g. the reality B goggles view)
        Canvas pauseCanvas = pauseMenuUi.GetComponentInParent<Canvas>(true);
        if (pauseCanvas != null)
        {
            pauseCanvas.overrideSorting = true;
            pauseCanvas.sortingOrder = 100;
        }
    }

    // Update is called once per frame
    void Update()
    {
        musicVolume = SoundMusic.musicVolume;
        if (Input.GetButtonDown("Pause"))
        {
            if (gameispaused)
            {
                Resume();
            }
            else
            {
                Pause();
            }
        }
    }

    public void Resume()
    {
        pauseMenuUi.SetActive(false);
        if (GUIPanel != null)
        {
            SetGUIVisible(true);
        }
        else
        {
            Debug.LogError("PauseMenu requires a GUIPanel reference to resume its UI.", this);
        }

        ambientAudio.volume = musicVolume;
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        PlayerCam.enabled = true;
        gameispaused = false;
    }

    void Pause()
    {
        pauseMenuUi.SetActive(true);
        if (GUIPanel != null)
        {
            SetGUIVisible(false);
        }
        else
        {
            Debug.LogError("PauseMenu requires a GUIPanel reference to hide its gameplay UI.", this);
        }

        if (ambientAudio.volume > 0.25f)
        {
            ambientAudio.volume = 0.25f;
        }
        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        PlayerCam.enabled = false;
        gameispaused = true;
    }

    // Hides the gameplay UI without deactivating it. Deactivating a GameObject kills the
    // coroutines running on it (intro / completion messages), so they would never resume.
    private void SetGUIVisible(bool visible)
    {
        if (!GUIPanel.activeSelf)
        {
            GUIPanel.SetActive(true);
        }

        Canvas guiCanvas = GUIPanel.GetComponent<Canvas>();
        if (guiCanvas != null)
        {
            guiCanvas.enabled = visible;
            return;
        }

        CanvasGroup group = GUIPanel.GetComponent<CanvasGroup>();
        if (group == null)
        {
            group = GUIPanel.AddComponent<CanvasGroup>();
        }

        group.alpha = visible ? 1f : 0f;
        group.blocksRaycasts = visible;
    }

    public void OpenSettings()
    {
        pauseMenuUi.SetActive(false);
        settingsMenuUI.SetActive(true);
        settingsOpen = true;
    }

    public void ReturnMenu()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene("Scenes/Menu");
    }

    public void QuitGame()
    {
        Application.Quit();
    }
}
