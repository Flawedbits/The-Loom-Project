using System.Collections;
using System.Collections.Generic;
using Fragsurf.Movement;
using UnityEngine;
using UnityEngine.UI;

/// Put on a trigger area. When the player walks in while a certain task is not done yet,
/// some dialogue lines are shown on the text label (voice lines from the Text Narrator play as usual).
[DisallowMultipleComponent]
[RequireComponent(typeof(Collider))]
public class AreaTaskDialogue : MonoBehaviour
{
    [Tooltip("The dialogue only shows while this task is NOT completed yet (1 = first task in the list).")]
    [SerializeField, Min(1)] private int taskNumber = 1;
    [Tooltip("Also require the task to be on the task list right now " +
             "(e.g. a 'your reality' task that has not shown up yet does not count).")]
    [SerializeField] private bool onlyWhileTaskOnList;
    [Tooltip("Task list UI. Found automatically in the scene if left empty.")]
    [SerializeField] private MindCanvasUI taskUI;

    [Header("Dialogue")]
    [Tooltip("Label to show the lines on (GameCanvas/GUI/Text). Found automatically if left empty.")]
    [SerializeField] private Text messageText;
    [SerializeField, TextArea] private string[] messages = new string[0];
    [Tooltip("Only for lines WITHOUT a voice line: seconds each line stays on screen.")]
    [SerializeField, Min(0f)] private float holdTime = 3f;
    [Tooltip("On: shows only the first time the player walks in. Off: every time they walk in again.")]
    [SerializeField] private bool onlyOnce = true;
    [Tooltip("Stop the dialogue as soon as the task is completed.")]
    [SerializeField] private bool stopWhenTaskCompleted = true;

    private readonly HashSet<Collider> playerCollidersInside = new HashSet<Collider>();
    private bool playerInside;
    private bool shownOnce;
    private Coroutine playing;
    private string currentMessage;

    private int TaskIndex => taskNumber - 1;

    private void Awake()
    {
        Collider area = GetComponent<Collider>();
        if (!area.isTrigger)
        {
            Debug.LogWarning("AreaTaskDialogue collider was not a trigger; setting Is Trigger to true.", this);
            area.isTrigger = true;
        }

        if (taskUI == null)
        {
            taskUI = FindFirstObjectByType<MindCanvasUI>(FindObjectsInactive.Include);
        }

        if (messageText == null)
        {
            GameObject label = GameObject.Find("GameCanvas/GUI/Text");
            messageText = label != null ? label.GetComponent<Text>() : null;
        }

        if (taskUI == null || messageText == null)
        {
            Debug.LogError("AreaTaskDialogue needs a MindCanvasUI in the scene and a Message Text label.", this);
            enabled = false;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.GetComponentInParent<SurfCharacter>() != null)
        {
            playerCollidersInside.Add(other);
        }
    }

    private void OnTriggerExit(Collider other)
    {
        playerCollidersInside.Remove(other);
    }

    private void Update()
    {
        // Both player bodies (reality A and B) count; the player is inside while any of them is.
        playerCollidersInside.RemoveWhere(c => c == null || !c.enabled || !c.gameObject.activeInHierarchy);
        bool inside = playerCollidersInside.Count > 0;
        bool justEntered = inside && !playerInside;
        playerInside = inside;

        if (playing != null && stopWhenTaskCompleted && taskUI.IsTaskCompleted(TaskIndex))
        {
            StopDialogue();
            return;
        }

        if (justEntered && playing == null && !(onlyOnce && shownOnce) && TaskStillToDo())
        {
            shownOnce = true;
            playing = StartCoroutine(PlayDialogue());
        }
    }

    private bool TaskStillToDo()
    {
        if (taskUI.IsTaskCompleted(TaskIndex))
        {
            return false;
        }

        return !onlyWhileTaskOnList || taskUI.IsTaskAvailable(TaskIndex);
    }

    private IEnumerator PlayDialogue()
    {
        IntroMessages.Cancel();
        messageText.gameObject.SetActive(true);

        foreach (string message in messages)
        {
            if (!string.IsNullOrWhiteSpace(message))
            {
                currentMessage = message;
                yield return fadeInOut.ShowText(messageText, message, holdTime);
            }
        }

        fadeInOut.HideText(messageText);
        playing = null;
        currentMessage = null;
    }

    private void StopDialogue()
    {
        StopCoroutine(playing);
        playing = null;

        // Only clear the label if it still shows our line; another script (e.g. the dialogue
        // after completing the task) may already be using it.
        if (messageText.text == currentMessage)
        {
            fadeInOut.HideText(messageText);
            TextNarrator.StopVoiceOn(messageText);
        }

        currentMessage = null;
    }

    private void OnDisable()
    {
        if (playing != null)
        {
            StopDialogue();
        }
    }
}
