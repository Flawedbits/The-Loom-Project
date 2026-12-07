using UnityEngine;

/// An object the player uses with the interact key (E). Using it completes a task and,
/// if Remove On Interact is on, takes the object away.
[DisallowMultipleComponent]
public class CollectibleTask : MonoBehaviour
{
    [Tooltip("Task this completes: 1 = first task in the list.")]
    [SerializeField, Min(1)] private int taskNumber = 1;

    [Tooltip("Task list UI. Found automatically in the scene if left empty.")]
    [SerializeField] private MindCanvasUI taskUI;

    [Tooltip("Optional sound played where the object was taken.")]
    [SerializeField] private AudioClip collectSound;

    [Tooltip("On: the object disappears when used (e.g. picking up the goggles). " +
             "Off: it stays where it is (e.g. reading a notebook) and just completes the task.")]
    [SerializeField] private bool removeOnInteract = true;

    private bool used;

    /// True once it has completed its task (only matters when it is not removed).
    public bool IsUsed => used;

    private void Awake()
    {
        if (taskUI == null)
        {
            taskUI = FindFirstObjectByType<MindCanvasUI>(FindObjectsInactive.Include);
        }

        if (taskUI == null)
        {
            Debug.LogError("CollectibleTask could not find a MindCanvasUI in the scene.", this);
        }

        EnsureCollider();
    }

    public void Collect()
    {
        if (used)
        {
            return;
        }

        // Not on the task list yet: leave it where it is.
        if (taskUI != null && !taskUI.IsTaskAvailable(taskNumber - 1))
        {
            return;
        }

        if (taskUI != null)
        {
            taskUI.CompleteTask(taskNumber - 1);
        }

        if (collectSound != null)
        {
            AudioSource.PlayClipAtPoint(collectSound, transform.position, GameVolume.SoundEffects);
        }

        used = true;
        if (removeOnInteract)
        {
            Destroy(gameObject);
        }
    }

    // The interact raycast needs a collider. Imported models (e.g. an FBX) often have none,
    // so add a trigger box around the visible mesh: it can be aimed at but never blocks the player.
    private void EnsureCollider()
    {
        if (GetComponentInChildren<Collider>() != null)
        {
            return;
        }

        Renderer[] renderers = GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
        {
            Debug.LogError("CollectibleTask needs a Collider or a visible mesh to build one from.", this);
            return;
        }

        Bounds worldBounds = renderers[0].bounds;
        foreach (Renderer meshRenderer in renderers)
        {
            worldBounds.Encapsulate(meshRenderer.bounds);
        }

        BoxCollider box = gameObject.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.center = transform.InverseTransformPoint(worldBounds.center);
        Vector3 localSize = transform.InverseTransformVector(worldBounds.size);
        box.size = new Vector3(Mathf.Abs(localSize.x), Mathf.Abs(localSize.y), Mathf.Abs(localSize.z));
    }
}
