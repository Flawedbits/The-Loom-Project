using UnityEngine;

/// Marks a product that completes a task when it is brought into a CashierArea.
[DisallowMultipleComponent]
public class TaskProduct : MonoBehaviour
{
    [Tooltip("Task this product completes: 1, 2 or 3 (as shown in the task list).")]
    [SerializeField, Range(1, 3)] private int taskNumber = 1;

    public int TaskIndex => taskNumber - 1;
    public bool HasBeenDelivered { get; private set; }

    public void MarkDelivered()
    {
        HasBeenDelivered = true;
    }
}
