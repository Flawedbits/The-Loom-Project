using UnityEngine;

/// Put on an item (next to its Rigidbody). When the Item Teleporter sends this item to
/// reality B, it completes this item's task.
[DisallowMultipleComponent]
public class TeleportTask : MonoBehaviour
{
    [Tooltip("Task this item completes when teleported (1 = first task in the list).")]
    [SerializeField, Min(1)] private int taskNumber = 1;
    [Tooltip("Optional sound played when the task is completed.")]
    [SerializeField] private AudioClip completeSound;
    [Tooltip("Volume of the completion sound.")]
    [SerializeField, Range(0f, 1f)] private float completeSoundVolume = 1f;

    public int TaskIndex => taskNumber - 1;

    public void PlayCompleteSound()
    {
        TaskSound.Play(completeSound, completeSoundVolume);
    }
}
