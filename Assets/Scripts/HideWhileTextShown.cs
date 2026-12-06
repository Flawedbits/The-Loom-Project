using UnityEngine;
using UnityEngine.UI;

/// Fades this UI element (e.g. the aim dot) out while a text label is visible,
/// and back in once the text has been gone for a moment.
[DisallowMultipleComponent]
[RequireComponent(typeof(Graphic))]
public class HideWhileTextShown : MonoBehaviour
{
    [Tooltip("Text to watch. If empty, uses a sibling object named \"Text\".")]
    [SerializeField] private Text watchedText;
    [Tooltip("Seconds this element takes to fade out / in.")]
    [SerializeField, Min(0.01f)] private float fadeDuration = 0.3f;
    [Tooltip("Seconds the text must stay hidden before this element comes back. " +
             "Stops it flickering in between messages shown back to back.")]
    [SerializeField, Min(0f)] private float showDelay = 0.5f;

    private Graphic graphic;
    private float originalAlpha;
    private float hiddenTextTime;

    private void Awake()
    {
        graphic = GetComponent<Graphic>();
        originalAlpha = graphic.color.a;

        if (watchedText == null && transform.parent != null)
        {
            Transform sibling = transform.parent.Find("Text");
            watchedText = sibling != null ? sibling.GetComponent<Text>() : null;
        }

        if (watchedText == null)
        {
            Debug.LogError("HideWhileTextShown has no Text to watch.", this);
            enabled = false;
        }
    }

    private void Update()
    {
        if (IsTextVisible())
        {
            hiddenTextTime = 0f;
        }
        else
        {
            hiddenTextTime += Time.unscaledDeltaTime;
        }

        float targetAlpha = hiddenTextTime >= showDelay ? originalAlpha : 0f;
        Color color = graphic.color;
        float step = originalAlpha / fadeDuration * Time.unscaledDeltaTime;
        color.a = Mathf.MoveTowards(color.a, targetAlpha, step);
        graphic.color = color;
    }

    private bool IsTextVisible()
    {
        return watchedText.isActiveAndEnabled &&
               watchedText.color.a > 0.01f &&
               !string.IsNullOrWhiteSpace(watchedText.text);
    }
}
