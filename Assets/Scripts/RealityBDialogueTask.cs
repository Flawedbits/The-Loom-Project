using UnityEngine;

/// Completes a task when the player is in Reality B while this NPC's dialogue line is showing.
[DisallowMultipleComponent]
[RequireComponent(typeof(NPCDialogue))]
public class RealityBDialogueTask : MonoBehaviour
{
    [Tooltip("Task this completes: 1, 2 or 3 (as shown in the task list).")]
    [SerializeField, Range(1, 3)] private int taskNumber = 3;

    [Tooltip("Task list UI. Found automatically in the scene if left empty.")]
    [SerializeField] private MindCanvasUI taskUI;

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
        if (completed || !dialogue.IsDialogueOpen || !QuantumGoggles.IsRealityBActive)
        {
            return;
        }

        completed = true;
        taskUI.CompleteTask(taskNumber - 1);
        Debug.Log($"RealityBDialogueTask: '{name}' completed task {taskNumber}.", this);
        enabled = false;
    }
}
