using UnityEngine;

/// Trigger zone: any TaskProduct that enters it completes its associated task.
[DisallowMultipleComponent]
[RequireComponent(typeof(Collider))]
public class CashierArea : MonoBehaviour
{
    [Tooltip("Task list UI. Found automatically in the scene if left empty.")]
    [SerializeField] private MindCanvasUI taskUI;

    private void Awake()
    {
        Collider area = GetComponent<Collider>();
        if (!area.isTrigger)
        {
            Debug.LogWarning("CashierArea collider was not a trigger; setting Is Trigger to true.", this);
            area.isTrigger = true;
        }

        if (taskUI == null)
        {
            taskUI = FindFirstObjectByType<MindCanvasUI>(FindObjectsInactive.Include);
        }

        if (taskUI == null)
        {
            Debug.LogError("CashierArea could not find a MindCanvasUI in the scene.", this);
            enabled = false;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!enabled)
        {
            return;
        }

        TaskProduct product = other.GetComponentInParent<TaskProduct>();
        if (product == null || product.HasBeenDelivered || !taskUI.IsTaskAvailable(product.TaskIndex))
        {
            return;
        }

        product.MarkDelivered();
        taskUI.CompleteTask(product.TaskIndex);
        product.PlayCompleteSound();
        Debug.Log($"CashierArea: '{product.name}' completed task {product.TaskIndex + 1}.", product);
    }
}
