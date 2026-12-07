using System.Collections;
using UnityEngine;

/// Put on a UI object (e.g. the "Use goggles" text box). A moment after the level starts it fades in,
/// stays for a few seconds, then fades out (together with everything inside it) and hides.
[DisallowMultipleComponent]
public class ShowThenFadeOut : MonoBehaviour
{
    [Tooltip("Seconds after the level loads before it appears.")]
    [SerializeField, Min(0f)] private float delay = 2f;
    [Tooltip("Seconds the fade in takes.")]
    [SerializeField, Min(0f)] private float fadeInTime = 1f;
    [Tooltip("Seconds it stays fully visible.")]
    [SerializeField, Min(0f)] private float visibleTime = 5f;
    [Tooltip("Seconds the fade out takes.")]
    [SerializeField, Min(0f)] private float fadeTime = 1f;

    private CanvasGroup group;

    private void Awake()
    {
        group = GetComponent<CanvasGroup>();
        if (group == null)
        {
            group = gameObject.AddComponent<CanvasGroup>();
        }

        group.blocksRaycasts = false;
        group.interactable = false;
        group.alpha = 0f;
    }

    private IEnumerator Start()
    {
        // Scaled time: the countdown stops while the game is paused.
        yield return new WaitForSeconds(delay);
        yield return Fade(0f, 1f, fadeInTime);
        yield return new WaitForSeconds(visibleTime);
        yield return Fade(1f, 0f, fadeTime);
        gameObject.SetActive(false);
    }

    private IEnumerator Fade(float from, float to, float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            group.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / duration));
            yield return null;
        }

        group.alpha = to;
    }
}
