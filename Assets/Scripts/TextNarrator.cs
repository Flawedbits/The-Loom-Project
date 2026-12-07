using System;
using UnityEngine;
using UnityEngine.UI;

/// Watches a UI Text label. Whenever a message appears on it, plays the voice line
/// recorded for that exact message (if there is one), whichever script showed the text.
[DisallowMultipleComponent]
public class TextNarrator : MonoBehaviour
{
    [Serializable]
    private class VoiceLine
    {
        [TextArea] public string message;
        public AudioClip clip;
    }

    [Tooltip("The label to read out (GameCanvas/GUI/Text). Leave empty to use the Text on this object.")]
    [SerializeField] private Text label;
    [Tooltip("Each message and its voice clip. The text must match what appears on screen " +
             "(capital letters and spaces at the ends are ignored).")]
    [SerializeField] private VoiceLine[] voiceLines = new VoiceLine[0];
    [SerializeField, Range(0f, 1f)] private float volume = 1f;

    private const float VisibleAlpha = 0.01f;
    // Short pause after the voice ends before the text starts fading out.
    private const float EndPadding = 0.3f;

    private AudioSource voiceSource;
    private bool wasVisible;
    private string lastText;
    private bool pausedByGame;

    private void Awake()
    {
        if (label == null)
        {
            label = GetComponent<Text>();
        }

        if (label == null)
        {
            Debug.LogError("TextNarrator has no Text label to watch. Assign the Label field.", this);
            enabled = false;
        }

        voiceSource = gameObject.AddComponent<AudioSource>();
        voiceSource.playOnAwake = false;
        voiceSource.spatialBlend = 0f; // 2D: same volume wherever the player is
    }

    private void Update()
    {
        if (voiceSource != null)
        {
            voiceSource.volume = volume * GameVolume.SoundEffects; // follows the SFX slider live
        }

        // Follow the pause menu (timeScale 0) so the voice stops and resumes with the game.
        bool gamePaused = Time.timeScale <= 0f;
        if (gamePaused)
        {
            if (voiceSource.isPlaying)
            {
                voiceSource.Pause();
                pausedByGame = true;
            }

            return;
        }

        if (pausedByGame)
        {
            voiceSource.UnPause();
            pausedByGame = false;
        }

        bool visible = label.isActiveAndEnabled && label.color.a > VisibleAlpha &&
                       !string.IsNullOrWhiteSpace(label.text);

        // A message "appears" when the label becomes visible, or its text changes while visible.
        if (visible && (!wasVisible || label.text != lastText))
        {
            Speak(label.text);
        }

        wasVisible = visible;
        lastText = label.text;
    }

    private void Speak(string message)
    {
        AudioClip clip = FindClip(message);
        if (clip == null)
        {
            return;
        }

        voiceSource.Stop();
        voiceSource.clip = clip;
        voiceSource.volume = volume * GameVolume.SoundEffects;
        voiceSource.Play();
    }

    private AudioClip FindClip(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return null;
        }

        string wanted = message.Trim();
        foreach (VoiceLine line in voiceLines)
        {
            if (line != null && line.clip != null && line.message != null &&
                string.Equals(line.message.Trim(), wanted, StringComparison.OrdinalIgnoreCase))
            {
                return line.clip;
            }
        }

        // Not set on this narrator: look in the shared library (Resources/VoiceLineLibrary).
        VoiceLineLibrary library = VoiceLineLibrary.Shared;
        return library != null ? library.FindClip(message) : null;
    }

    private bool Watches(Text target)
    {
        Text watched = label != null ? label : GetComponent<Text>();
        return watched == target;
    }

    /// Stops the current voice line straight away.
    public void StopVoice()
    {
        voiceSource.Stop();
        pausedByGame = false;
    }

    /// Stops whatever voice line is playing for the given label.
    public static void StopVoiceOn(Text target)
    {
        foreach (TextNarrator narrator in FindObjectsByType<TextNarrator>(FindObjectsSortMode.None))
        {
            if (narrator.Watches(target))
            {
                narrator.StopVoice();
            }
        }
    }

    /// Length of the voice line for a message on this label, or 0 if there is none.
    /// Scripts that show messages use it to keep the text up until the voice has finished.
    public static float GetVoiceLength(Text label, string message)
    {
        if (label == null)
        {
            return 0f;
        }

        foreach (TextNarrator narrator in FindObjectsByType<TextNarrator>(FindObjectsSortMode.None))
        {
            if (narrator.Watches(label))
            {
                AudioClip clip = narrator.FindClip(message);
                return clip != null ? clip.length : 0f;
            }
        }

        return 0f;
    }

    /// How long a message stays fully visible. With a voice line, that is the length of the
    /// audio (the voice starts as the text fades in, and the text fades out once it ends);
    /// without one, the given hold time is used.
    public static float HoldForVoice(Text label, string message, float fadeTime, float hold)
    {
        float voiceLength = GetVoiceLength(label, message);
        if (voiceLength <= 0f)
        {
            return hold;
        }

        return Mathf.Max(0f, voiceLength - fadeTime + EndPadding);
    }
}
