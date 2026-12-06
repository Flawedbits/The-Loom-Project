using UnityEngine;

/// Completes a task when the player talks to this NPC while in Reality B
/// (a conversation started in reality A does not count, even if the player switches afterwards).
[DisallowMultipleComponent]
[RequireComponent(typeof(NPCDialogue))]
public class RealityBDialogueTask : MonoBehaviour
{
    [Tooltip("Task this completes (1 = first task in the list).")]
    [SerializeField, Min(1)] private int taskNumber = 3;

    [Tooltip("Task list UI. Found automatically in the scene if left empty.")]
    [SerializeField] private MindCanvasUI taskUI;
    [Tooltip("Optional sound played when the task is completed.")]
    [SerializeField] private AudioClip completeSound;
    [Tooltip("Volume of the completion sound.")]
    [SerializeField, Range(0f, 1f)] private float completeSoundVolume = 1f;

    private NPCDialogue dialogue;
    private bool completed;

    private void Awake()
    {
        dialogue = GetComponent<NPCDialogue>();

        if (taskUI == null)
        {
            taskUI = FindFirstObjectByType<MindCanvasUI>(FindObjectsInactive.Include);
        }

        if (taskUI == null)
        {
            Debug.LogError("RealityBDialogueTask could not find a MindCanvasUI in the scene.", this);
            enabled = false;
        }
    }

    private void Update()
    {
        if (completed || !dialogue.IsDialogueOpen || !dialogue.OpenedInRealityB || !QuantumGoggles.IsRealityBActive ||
            !taskUI.IsTaskAvailable(taskNumber - 1))
        {
            return;
        }

        completed = true;
        taskUI.CompleteTask(taskNumber - 1);
        TaskSound.Play(completeSound, completeSoundVolume);
        Debug.Log($"RealityBDialogueTask: '{name}' completed task {taskNumber}.", this);
        enabled = false;
    }
}
