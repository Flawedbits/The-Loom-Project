using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using TMPro;

public class MainMenu : MonoBehaviour
{
    public GameObject mainMenuUi;
    public GameObject settingsMenuUI;
    public GameObject controlsUi;
    public TMP_Text[] text;
    public Image[] image;
    [Tooltip("Extra things that fade out when Play is clicked (Raw Images, Images, Texts...).")]
    public Graphic[] fadeOutOnPlay = new Graphic[0];

    public static bool settingsOpen = false;
    public static bool gameStarted = false;

    public void Play()
    {
        StartCoroutine(fadeInOut.FadeImageIn(image[0], 1f));

        gameStarted = true;

        //Hide buttons
        StartCoroutine(fadeInOut.FadeImageOut(image[1], 1f));
        StartCoroutine(fadeInOut.FadeImageOut(image[2], 1f));
        StartCoroutine(fadeInOut.FadeImageOut(image[3], 1f));
        StartCoroutine(fadeInOut.FadeImageOut(image[4], 1f));
        StartCoroutine(fadeInOut.FadeTextProOut(text[0], 1f));
        StartCoroutine(fadeInOut.FadeTextProOut(text[1], 1f));
        StartCoroutine(fadeInOut.FadeTextProOut(text[2], 1f));
        StartCoroutine(fadeInOut.FadeTextProOut(text[3], 1f));
        foreach (Graphic graphic in fadeOutOnPlay)
        {
            if (graphic != null)
            {
                StartCoroutine(FadeGraphicOut(graphic, 1f));
            }
        }

        controlsUi.SetActive(true);

        StartCoroutine(fadeInOut.FadeImageInAndOut(image[5], 1f, 2f, 1f));
        StartCoroutine(fadeInOut.FadeImageInAndOut(image[6], 1f, 2f, 1f));
        StartCoroutine(fadeInOut.FadeImageInAndOut(image[7], 1f, 2f, 1f));
        StartCoroutine(fadeInOut.FadeImageInAndOut(image[8], 1f, 2f, 1f));
        StartCoroutine(fadeInOut.FadeImageInAndOut(image[9], 1f, 2f, 1f));
        StartCoroutine(fadeInOut.FadeTextProInAndOut(text[4], 1f, 2f, 1f));
        StartCoroutine(fadeInOut.FadeTextProInAndOut(text[5], 1f, 2f, 1f));
        StartCoroutine(fadeInOut.FadeTextProInAndOut(text[6], 1f, 2f, 1f));
        StartCoroutine(fadeInOut.FadeTextProInAndOut(text[7], 1f, 2f, 1f));
        StartCoroutine(fadeInOut.FadeTextProInAndOut(text[8], 1f, 2f, 1f));

        StartCoroutine(fadeInOut.LoadScene(5f));
    }

    private static IEnumerator FadeGraphicOut(Graphic graphic, float duration)
    {
        Color color = graphic.color;
        float startAlpha = color.a;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            color.a = Mathf.Lerp(startAlpha, 0f, Mathf.Clamp01(elapsed / duration));
            graphic.color = color;
            yield return null;
        }

        color.a = 0f;
        graphic.color = color;
    }

    public void Choose()
    {
        
    }

    public void Settings()
    {
        mainMenuUi.SetActive(false);
        settingsMenuUI.SetActive(true);
        settingsOpen = true;
    }

    public void QuitGame()
    {
        Application.Quit();
    }
}
