using UnityEngine;

/// Marks a product that completes a task when it is brought into a CashierArea.
[DisallowMultipleComponent]
public class TaskProduct : MonoBehaviour
{
    [Tooltip("Task this product completes (1 = first task in the list).")]
    [SerializeField, Min(1)] private int taskNumber = 1;
    [Tooltip("Optional sound played when this product completes its task at the cashier.")]
    [SerializeField] private AudioClip completeSound;
    [Tooltip("Volume of the completion sound.")]
    [SerializeField, Range(0f, 1f)] private float completeSoundVolume = 1f;

    public int TaskIndex => taskNumber - 1;
    public bool HasBeenDelivered { get; private set; }

    public void MarkDelivered()
    {
        HasBeenDelivered = true;
    }

    public void PlayCompleteSound()
    {
        TaskSound.Play(completeSound, completeSoundVolume);
    }
}
