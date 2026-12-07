using System;
using TMPro;
using UnityEngine;

[DisallowMultipleComponent]
public class NPCDialogue : MonoBehaviour
{
    [Serializable]
    private class DialogueLine
    {
        [TextArea] public string realityA;
        [Tooltip("Optional voice for the reality A text.")]
        public AudioClip realityAVoice;
        [TextArea] public string realityB;
        [Tooltip("Optional voice for the reality B text.")]
        public AudioClip realityBVoice;
    }

    private const float FadeDuration = 1f;

    [Tooltip("Seconds the dialogue line stays fully visible before it starts fading out.")]
    [SerializeField, Min(0f)] private float visibleDuration = 5f;
    [SerializeField] private TMP_Text dialogueText;
    [SerializeField] private DialogueLine[] dialogueLines = new DialogueLine[0];

    [Header("Voice")]
    [SerializeField, Range(0f, 1f)] private float voiceVolume = 1f;
    [Tooltip("Where the voice comes from, relative to the NPC (e.g. its head height).")]
    [SerializeField] private Vector3 voiceOffset = new Vector3(0f, 1.6f, 0f);
    [Tooltip("Within this distance the voice is at full volume.")]
    [SerializeField, Min(0.1f)] private float fullVolumeDistance = 2f;
    [Tooltip("Beyond this distance the voice can't be heard.")]
    [SerializeField, Min(0.2f)] private float hearingDistance = 15f;
    [Tooltip("Keeps the text on screen at least until the voice line has finished.")]
    [SerializeField] private bool keepTextWhileVoicePlays = true;

    private int currentLineIndex;
    private bool hasStartedDialogue;
    private bool isRealityBActive;
    private float elapsedDisplayTime;
    private Color originalTextColor;
    private AudioSource voiceSource;
    private float currentVisibleDuration;
    private bool voicePausedByGame;

    public bool IsDialogueOpen { get; private set; }

    /// True when the open dialogue was started while in reality B (talking to the reality B NPC).
    public bool OpenedInRealityB { get; private set; }

    private void Awake()
    {
        CreateVoiceSource();

        if (dialogueText == null)
        {
            Debug.LogError("NPCDialogue requires a dialogue text reference.", this);
        }
        else
        {
            originalTextColor = dialogueText.color;
            dialogueText.gameObject.SetActive(false);
        }
    }

    private void OnEnable()
    {
        QuantumGoggles.RealityChanged += ApplyReality;
        ApplyReality(QuantumGoggles.IsRealityBActive);

        foreach (HoldableObject holdable in FindObjectsByType<HoldableObject>(
                     FindObjectsInactive.Exclude,
                     FindObjectsSortMode.None))
        {
            holdable.IgnoreCollisionsWith(this);
        }
    }

    private void OnDisable()
    {
        QuantumGoggles.RealityChanged -= ApplyReality;
    }

    private void CreateVoiceSource()
    {
        var voiceObject = new GameObject("Voice");
        voiceObject.transform.SetParent(transform, false);
        voiceObject.transform.localPosition = voiceOffset;
        voiceSource = voiceObject.AddComponent<AudioSource>();
        voiceSource.playOnAwake = false;
        voiceSource.loop = false;
        voiceSource.spatialBlend = 1f;                      // 3D: comes from the NPC
        voiceSource.rolloffMode = AudioRolloffMode.Linear;  // silent past Hearing Distance
        voiceSource.minDistance = fullVolumeDistance;
        voiceSource.maxDistance = Mathf.Max(hearingDistance, fullVolumeDistance + 0.1f);
        voiceSource.dopplerLevel = 0f;
        voiceSource.volume = voiceVolume * GameVolume.SoundEffects;
    }

    private AudioClip CurrentVoice()
    {
        if (dialogueLines == null || currentLineIndex < 0 || currentLineIndex >= dialogueLines.Length ||
            dialogueLines[currentLineIndex] == null)
        {
            return null;
        }

        DialogueLine line = dialogueLines[currentLineIndex];
        return isRealityBActive ? line.realityBVoice : line.realityAVoice;
    }

    private void PlayCurrentVoice()
    {
        if (voiceSource == null)
        {
            return;
        }

        voiceSource.Stop();
        AudioClip clip = CurrentVoice();
        currentVisibleDuration = visibleDuration;
        if (clip == null)
        {
            return;
        }

        voiceSource.clip = clip;
        voiceSource.volume = voiceVolume * GameVolume.SoundEffects;
        voiceSource.Play();

        if (keepTextWhileVoicePlays)
        {
            currentVisibleDuration = Mathf.Max(visibleDuration, elapsedDisplayTime + clip.length);
        }
    }

    private void Update()
    {
        // Voice pauses with the game (pause menu sets timeScale to 0).
        if (voiceSource != null)
        {
            voiceSource.volume = voiceVolume * GameVolume.SoundEffects; // follows the SFX slider live

            if (Time.timeScale <= 0f && voiceSource.isPlaying)
            {
                voiceSource.Pause();
                voicePausedByGame = true;
            }
            else if (Time.timeScale > 0f && voicePausedByGame)
            {
                voiceSource.UnPause();
                voicePausedByGame = false;
            }
        }

        if (!IsDialogueOpen)
        {
            return;
        }

        elapsedDisplayTime += Time.deltaTime;
        float fadeProgress = Mathf.Clamp01((elapsedDisplayTime - currentVisibleDuration) / FadeDuration);
        Color textColor = originalTextColor;
        textColor.a *= 1f - fadeProgress;
        dialogueText.color = textColor;

        if (elapsedDisplayTime >= currentVisibleDuration + FadeDuration)
        {
            EndDialogue();
        }
    }

    public bool BeginDialogue()
    {
        if (dialogueText == null)
        {
            Debug.LogError("NPCDialogue cannot start without a dialogue text reference.", this);
            return false;
        }

        if (dialogueLines == null || dialogueLines.Length == 0)
        {
            Debug.LogError("NPCDialogue requires at least one dialogue line.", this);
            return false;
        }

        if (IsDialogueOpen)
        {
            return true;
        }

        int nextLineIndex = hasStartedDialogue
            ? (currentLineIndex + 1) % dialogueLines.Length
            : 0;
        if (!TryGetLineText(nextLineIndex, out string lineText))
        {
            return false;
        }

        currentLineIndex = nextLineIndex;
        hasStartedDialogue = true;
        IsDialogueOpen = true;
        OpenedInRealityB = isRealityBActive;
        elapsedDisplayTime = 0f;
        ShowCurrentLine(lineText);
        PlayCurrentVoice();
        return true;
    }

    private void ApplyReality(bool realityBActive)
    {
        isRealityBActive = realityBActive;
        // A conversation belongs to the reality it was started in: leaving that reality ends it
        // (the other reality's line only shows if the player talks to the NPC there).
        if (IsDialogueOpen && OpenedInRealityB != realityBActive)
        {
            EndDialogue();
        }
    }

    private void EndDialogue()
    {
        IsDialogueOpen = false;
        if (voiceSource != null)
        {
            voiceSource.Stop();
            voicePausedByGame = false;
        }

        if (dialogueText != null)
        {
            dialogueText.color = originalTextColor;
            dialogueText.gameObject.SetActive(false);
        }
    }

    private bool TryGetLineText(int lineIndex, out string lineText)
    {
        lineText = null;
        DialogueLine line = dialogueLines[lineIndex];
        if (line == null)
        {
            Debug.LogError($"NPCDialogue line {lineIndex + 1} is not configured.", this);
            return false;
        }

        lineText = isRealityBActive ? line.realityB : line.realityA;
        if (!string.IsNullOrWhiteSpace(lineText))
        {
            return true;
        }

        string reality = isRealityBActive ? "Reality B" : "Reality A";
        Debug.LogError(
            $"NPCDialogue line {lineIndex + 1} has no text for {reality}.",
            this);
        return false;
    }

    private void ShowCurrentLine(string lineText)
    {
        dialogueText.gameObject.SetActive(true);
        dialogueText.color = originalTextColor;
        dialogueText.text = lineText;
        dialogueText.ForceMeshUpdate();
    }

    private void ShowCurrentLineText()
    {
        dialogueText.text = TryGetLineText(currentLineIndex, out string lineText)
            ? lineText
            : string.Empty;
        dialogueText.ForceMeshUpdate();
    }
}
