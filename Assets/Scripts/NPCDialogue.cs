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
        [TextArea] public string realityB;
    }

    private const float FadeDuration = 1f;

    [Tooltip("Seconds the dialogue line stays fully visible before it starts fading out.")]
    [SerializeField, Min(0f)] private float visibleDuration = 5f;
    [SerializeField] private TMP_Text dialogueText;
    [SerializeField] private DialogueLine[] dialogueLines = new DialogueLine[0];

    private int currentLineIndex;
    private bool hasStartedDialogue;
    private bool isRealityBActive;
    private float elapsedDisplayTime;
    private Color originalTextColor;

    public bool IsDialogueOpen { get; private set; }

    private void Awake()
    {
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

    private void Update()
    {
        if (!IsDialogueOpen)
        {
            return;
        }

        elapsedDisplayTime += Time.deltaTime;
        float fadeProgress = Mathf.Clamp01((elapsedDisplayTime - visibleDuration) / FadeDuration);
        Color textColor = originalTextColor;
        textColor.a *= 1f - fadeProgress;
        dialogueText.color = textColor;

        if (elapsedDisplayTime >= visibleDuration + FadeDuration)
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
        elapsedDisplayTime = 0f;
        ShowCurrentLine(lineText);
        return true;
    }

    private void ApplyReality(bool realityBActive)
    {
        isRealityBActive = realityBActive;
        if (IsDialogueOpen && dialogueText != null)
        {
            ShowCurrentLineText();
        }
    }

    private void EndDialogue()
    {
        IsDialogueOpen = false;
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
