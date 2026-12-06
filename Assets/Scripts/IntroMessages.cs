using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// Shows a sequence of messages on a GUI text label when the scene starts,
/// each one fading in and out.
[DisallowMultipleComponent]
public class IntroMessages : MonoBehaviour
{
    [Tooltip("Label to show the messages on (GameCanvas/GUI/Text).")]
    [SerializeField] private Text messageText;
    [SerializeField, TextArea] private string[] messages =
    {
        "Welcome to the government laboratory",
        "You have been selected to test our newest invention",
        "The Interdimensional Goggles",
        "This device was made to see into other realities, as we found a way for you to control a version of yourself from that other world",
        "Please grab the goggles and you will understand it better as the testing begins",
    };

    [Tooltip("Seconds to wait after the scene starts before the first message.")]
    [SerializeField, Min(0f)] private float startDelay = 1.5f;
    [Tooltip("Only for messages WITHOUT a voice line: seconds every message stays on screen.")]
    [SerializeField, Min(0f)] private float holdTime = 2.5f;
    [Tooltip("Only for messages WITHOUT a voice line: extra seconds per character.")]
    [SerializeField, Min(0f)] private float extraTimePerCharacter = 0.04f;

    private static IntroMessages current;

    private void OnEnable()
    {
        current = this;
    }

    private void OnDisable()
    {
        if (current == this)
        {
            current = null;
        }
    }

    private void Start()
    {
        if (messageText == null)
        {
            Debug.LogError("IntroMessages has no Text assigned.", this);
            return;
        }

        StartCoroutine(PlayMessages());
    }

    private IEnumerator PlayMessages()
    {
        messageText.gameObject.SetActive(true);
        SetAlpha(0f);
        yield return new WaitForSeconds(startDelay);

        foreach (string message in messages)
        {
            if (string.IsNullOrWhiteSpace(message))
            {
                continue;
            }

            // Used only when the message has no voice line; otherwise the audio length decides.
            float hold = holdTime + message.Length * extraTimePerCharacter;
            yield return fadeInOut.ShowText(messageText, message, hold);
        }

        SetAlpha(0f);
    }

    /// Stops the intro immediately (e.g. when other messages need the same label).
    public static void Cancel()
    {
        if (current == null)
        {
            return;
        }

        current.StopAllCoroutines();
        if (current.messageText != null)
        {
            current.SetAlpha(0f);
            TextNarrator.StopVoiceOn(current.messageText);
        }
    }

    private void SetAlpha(float alpha)
    {
        Color color = messageText.color;
        color.a = alpha;
        messageText.color = color;
    }
}
