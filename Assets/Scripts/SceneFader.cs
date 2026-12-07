using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// Fades the screen to black, loads a scene, then fades back in from black.
/// Creates its own overlay at runtime and survives the scene change.
public class SceneFader : MonoBehaviour
{
    private const float MaxFadeStep = 1f / 30f;
    private const float BlackHoldTime = 0.3f;

    private static SceneFader instance;

    private Image overlay;

    public static void FadeToScene(string sceneName, float fadeOutDuration = 1f, float fadeInDuration = 1f)
    {
        if (instance == null)
        {
            instance = CreateInstance();
        }

        instance.StopAllCoroutines();
        instance.StartCoroutine(instance.FadeAndLoad(sceneName, fadeOutDuration, fadeInDuration));
    }

    /// Fades the screen to black, plays a sound in the dark (e.g. a gunshot) and closes the game.
    public static void FadeOutAndQuit(
        float fadeOutDuration, AudioClip sound, float volume, float silenceBeforeSound,
        float waitAfterSound, bool stopOtherSounds)
    {
        if (instance == null)
        {
            instance = CreateInstance();
        }

        instance.StopAllCoroutines();
        instance.StartCoroutine(instance.FadeAndQuit(
            fadeOutDuration, sound, volume, silenceBeforeSound, waitAfterSound, stopOtherSounds));
    }

    private IEnumerator FadeAndQuit(
        float fadeOutDuration, AudioClip sound, float volume, float silenceBeforeSound,
        float waitAfterSound, bool stopOtherSounds)
    {
        overlay.raycastTarget = true;
        float originalVolume = AudioListener.volume;
        yield return Fade(1f, fadeOutDuration, stopOtherSounds);

        if (stopOtherSounds)
        {
            // Every game sound stays silent from here on, even ones that try to start again
            // (like the goggles loop); only the end sound below ignores this pause.
            AudioListener.pause = true;
            foreach (AudioSource source in FindObjectsByType<AudioSource>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                source.Stop();
            }
        }

        AudioListener.volume = originalVolume; // full volume again for the end sound

        yield return new WaitForSecondsRealtime(silenceBeforeSound);

        float soundLength = 0f;
        if (sound != null)
        {
            AudioSource player = gameObject.AddComponent<AudioSource>();
            player.spatialBlend = 0f;
            player.ignoreListenerPause = true;
            player.ignoreListenerVolume = false;
            player.volume = volume * GameVolume.SoundEffects;
            player.PlayOneShot(sound);
            soundLength = sound.length;
        }

        yield return new WaitForSecondsRealtime(soundLength + waitAfterSound);

        Debug.Log("SceneFader: the game ends here; closing.");
        AudioListener.pause = false; // so the Editor is not left silent after Play mode
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false; // Application.Quit does nothing in the Editor
#else
        Application.Quit();
#endif
    }

    private static SceneFader CreateInstance()
    {
        var root = new GameObject("SceneFader");
        DontDestroyOnLoad(root);

        Canvas canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = short.MaxValue; // above every other UI, the pause menu included

        var imageObject = new GameObject("Black", typeof(RectTransform));
        imageObject.transform.SetParent(root.transform, false);
        RectTransform rect = (RectTransform)imageObject.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        SceneFader fader = root.AddComponent<SceneFader>();
        fader.overlay = imageObject.AddComponent<Image>();
        fader.overlay.color = new Color(0f, 0f, 0f, 0f);
        fader.overlay.raycastTarget = false;
        return fader;
    }

    private IEnumerator FadeAndLoad(string sceneName, float fadeOutDuration, float fadeInDuration)
    {
        overlay.raycastTarget = true; // block clicks while the screen is dark
        yield return Fade(1f, fadeOutDuration);

        AsyncOperation load = SceneManager.LoadSceneAsync(sceneName);
        if (load == null)
        {
            Debug.LogError($"SceneFader could not load scene '{sceneName}'. Is it in the build's scene list?", this);
            yield return Fade(0f, fadeInDuration);
            overlay.raycastTarget = false;
            yield break;
        }

        while (!load.isDone)
        {
            yield return null;
        }

        // The first frames after a load are long (the load stalls the game), which would make
        // the fade jump straight to the end. Wait for them to pass, holding the screen black.
        for (int i = 0; i < 3; i++)
        {
            yield return null;
        }

        yield return new WaitForSecondsRealtime(BlackHoldTime);
        yield return Fade(0f, fadeInDuration);
        overlay.raycastTarget = false;
    }

    private IEnumerator Fade(float targetAlpha, float duration, bool fadeSound = false)
    {
        Color color = overlay.color;
        float startAlpha = color.a;
        float startVolume = AudioListener.volume;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            // Unscaled, so it still works if the game is paused (timeScale 0).
            // Clamped so one slow frame cannot skip most of the fade.
            elapsed += Mathf.Min(Time.unscaledDeltaTime, MaxFadeStep);
            float t = Mathf.Clamp01(elapsed / duration);
            color.a = Mathf.Lerp(startAlpha, targetAlpha, t);
            overlay.color = color;
            if (fadeSound)
            {
                AudioListener.volume = Mathf.Lerp(startVolume, 0f, t); // all game sounds fade with the screen
            }

            yield return null;
        }

        color.a = targetAlpha;
        overlay.color = color;
        if (fadeSound)
        {
            AudioListener.volume = 0f;
        }
    }
}
