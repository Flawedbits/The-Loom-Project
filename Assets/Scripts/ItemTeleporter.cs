using UnityEngine;

/// Put on the Teleporter. As soon as a grabbable item from reality A touches any of the
/// teleporter's colliders (its own or its children's), the item is turned into a reality B item
/// (moved to the RealityB layer) and sent to the destination (TeleportationArea).
[DisallowMultipleComponent]
public class ItemTeleporter : MonoBehaviour
{
    private const string RealityALayerName = "RealityA";
    private const string RealityBLayerName = "RealityB";

    [Tooltip("Where items arrive (e.g. TeleportationArea).")]
    [SerializeField] private Transform destination;

    [Header("Effects")]
    [Tooltip("Optional sound played at the teleporter when an item is sent.")]
    [SerializeField] private AudioClip teleportSound;
    [Tooltip("Optional sound played at the destination when the item arrives.")]
    [SerializeField] private AudioClip arriveSound;
    [SerializeField, Range(0f, 1f)] private float soundVolume = 1f;

    [Tooltip("Task list UI, for items with a Teleport Task. Found automatically in the scene if left empty.")]
    [SerializeField] private MindCanvasUI taskUI;

    private int realityALayer;
    private int realityBLayer;
    private Collider[] teleporterColliders;

    private void Awake()
    {
        realityALayer = LayerMask.NameToLayer(RealityALayerName);
        realityBLayer = LayerMask.NameToLayer(RealityBLayerName);
        if (realityALayer < 0 || realityBLayer < 0)
        {
            Debug.LogError("ItemTeleporter needs the 'RealityA' and 'RealityB' layers.", this);
            enabled = false;
            return;
        }

        if (destination == null)
        {
            Debug.LogError("ItemTeleporter has no Destination (e.g. TeleportationArea).", this);
            enabled = false;
            return;
        }

        if (taskUI == null)
        {
            taskUI = FindFirstObjectByType<MindCanvasUI>(FindObjectsInactive.Include);
        }

        // Unity only reports touches to the object that owns the collider, so every object of the
        // teleporter with a collider gets a small helper that passes the touch on to this script.
        Collider[] colliders = GetComponentsInChildren<Collider>(true);
        teleporterColliders = colliders;
        if (colliders.Length == 0)
        {
            Debug.LogError("ItemTeleporter: the teleporter has no colliders for items to touch.", this);
        }

        foreach (Collider teleporterCollider in colliders)
        {
            GameObject owner = teleporterCollider.gameObject;
            if (owner.GetComponent<TeleporterContact>() == null)
            {
                owner.AddComponent<TeleporterContact>().teleporter = this;
            }
        }
    }

    // Called by the teleporter's colliders whenever something touches them.
    internal void OnTouched(Collider other)
    {
        if (!enabled || other == null)
        {
            return;
        }

        TryTeleport(other.attachedRigidbody, other);
    }

    private void TryTeleport(Rigidbody item, Collider touchingCollider)
    {
        if (item == null || !IsTeleportableItem(item, touchingCollider) || !IsRealityAItem(item, touchingCollider))
        {
            return; // not a grabbable reality A item (or already teleported)
        }

        // An item with a task only goes through while that task is on the list.
        TeleportTask task = item.GetComponent<TeleportTask>();
        if (task != null && taskUI != null && !taskUI.IsTaskAvailable(task.TaskIndex))
        {
            return;
        }

        Teleport(item, task);
    }

    // Only real grabbable items: never the player (or anything carried as part of the player,
    // like the remote in the hand).
    private static bool IsTeleportableItem(Rigidbody item, Collider touchingCollider)
    {
        if (item.GetComponentInParent<Fragsurf.Movement.SurfCharacter>() != null ||
            item.GetComponentInChildren<Fragsurf.Movement.SurfCharacter>() != null ||
            item.GetComponentInParent<QuantumGoggles>() != null ||
            (touchingCollider != null && touchingCollider.GetComponentInParent<Fragsurf.Movement.SurfCharacter>() != null))
        {
            return false;
        }

        HandItem handItem = item.GetComponent<HandItem>();
        if (handItem != null && handItem.IsInHand)
        {
            return false;
        }

        // The touching part must belong to a grabbable item whose Rigidbody is this one.
        HoldableObject holdable = touchingCollider != null
            ? touchingCollider.GetComponentInParent<HoldableObject>()
            : item.GetComponent<HoldableObject>();
        return holdable != null && holdable.GetComponentInParent<Rigidbody>() == item;
    }

    private bool IsRealityAItem(Rigidbody item, Collider touchingCollider)
    {
        // While held, the item's colliders are moved to "Ignore Raycast", so ask the holder instead.
        PhysicsFollow holder = item.GetComponent<PhysicsFollow>();
        if (holder != null && holder.enabled)
        {
            return !holder.IsRealityBObject;
        }

        return item.gameObject.layer == realityALayer ||
               touchingCollider != null && touchingCollider.gameObject.layer == realityALayer;
    }

    // Backup for the item in the player's hands: checks every physics step whether it touches the
    // teleporter, even if the layers are set up not to collide.
    private void FixedUpdate()
    {
        Rigidbody held = PickUpController.HeldRigidbody;
        if (held == null || teleporterColliders == null)
        {
            return;
        }

        foreach (Collider itemCollider in held.GetComponentsInChildren<Collider>())
        {
            if (!itemCollider.enabled)
            {
                continue;
            }

            foreach (Collider teleporterCollider in teleporterColliders)
            {
                if (teleporterCollider == null || !teleporterCollider.enabled ||
                    !teleporterCollider.gameObject.activeInHierarchy)
                {
                    continue;
                }

                if (Touching(itemCollider, teleporterCollider))
                {
                    TryTeleport(held, itemCollider);
                    return;
                }
            }
        }
    }

    private const float TouchMargin = 0.02f;

    private static bool Touching(Collider a, Collider b)
    {
        Bounds expanded = a.bounds;
        expanded.Expand(TouchMargin * 2f);
        if (!expanded.Intersects(b.bounds))
        {
            return false;
        }

        // Non-convex mesh colliders cannot be tested exactly; the bounds overlap is enough there.
        if (a is MeshCollider meshA && !meshA.convex || b is MeshCollider meshB && !meshB.convex)
        {
            return true;
        }

        return Physics.ComputePenetration(
                   a, a.transform.position, a.transform.rotation,
                   b, b.transform.position, b.transform.rotation,
                   out _, out _) ||
               (b.ClosestPoint(a.bounds.center) - a.ClosestPoint(b.bounds.center)).sqrMagnitude <=
               TouchMargin * TouchMargin;
    }

    private void Teleport(Rigidbody item, TeleportTask task)
    {
        // The player can carry it in; it is let go of as it leaves for the other reality.
        if (item.GetComponent<PhysicsFollow>() != null)
        {
            PickUpController.DropObject();
        }

        if (teleportSound != null)
        {
            AudioSource.PlayClipAtPoint(teleportSound, item.position, soundVolume * GameVolume.SoundEffects);
        }

        // Reality A -> reality B: every part of the item moves to the RealityB layer
        // (seen only through the goggles, collides only with reality B).
        foreach (Transform part in item.GetComponentsInChildren<Transform>(true))
        {
            if (part.gameObject.layer == realityALayer)
            {
                part.gameObject.layer = realityBLayer;
            }
        }

        item.linearVelocity = Vector3.zero;
        item.angularVelocity = Vector3.zero;
        item.position = destination.position;
        item.transform.position = destination.position;
        Physics.SyncTransforms();

        if (arriveSound != null)
        {
            AudioSource.PlayClipAtPoint(arriveSound, destination.position, soundVolume * GameVolume.SoundEffects);
        }

        if (task != null && taskUI != null)
        {
            taskUI.CompleteTask(task.TaskIndex);
            task.PlayCompleteSound();
        }

        Debug.Log($"ItemTeleporter: sent '{item.name}' to reality B at '{destination.name}'.", item);
    }

    private void OnDrawGizmosSelected()
    {
        if (destination != null)
        {
            Gizmos.color = new Color(0.4f, 0.8f, 1f, 0.6f);
            Gizmos.DrawLine(transform.position, destination.position);
            Gizmos.DrawWireSphere(destination.position, 0.2f);
        }
    }
}

/// Added automatically by ItemTeleporter to each of the teleporter's colliders.
/// Works with solid colliders and with trigger colliders.
[AddComponentMenu("")]
public class TeleporterContact : MonoBehaviour
{
    [HideInInspector] public ItemTeleporter teleporter;

    private void OnCollisionEnter(Collision collision) => Pass(collision.collider);
    private void OnCollisionStay(Collision collision) => Pass(collision.collider);
    private void OnTriggerEnter(Collider other) => Pass(other);
    private void OnTriggerStay(Collider other) => Pass(other);

    private void Pass(Collider other)
    {
        if (teleporter != null)
        {
            teleporter.OnTouched(other);
        }
    }
}
