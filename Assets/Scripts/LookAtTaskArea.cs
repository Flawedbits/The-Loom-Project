using System.Collections.Generic;
using Fragsurf.Movement;
using UnityEngine;

/// Put on a trigger area. While the player is inside it and looks at the target object,
/// the chosen task is completed.
[DisallowMultipleComponent]
[RequireComponent(typeof(Collider))]
public class LookAtTaskArea : MonoBehaviour
{
    private enum Reality
    {
        Any,
        RealityA,
        RealityB,
    }

    [Tooltip("Object the player has to look at (e.g. Plan of Nagasaki).")]
    [SerializeField] private Transform target;
    [Tooltip("Task this completes: 1 = first task in the list.")]
    [SerializeField, Min(1)] private int taskNumber = 1;
    [Tooltip("Task list UI. Found automatically in the scene if left empty.")]
    [SerializeField] private MindCanvasUI taskUI;
    [Tooltip("Optional sound played when the task is completed.")]
    [SerializeField] private AudioClip completeSound;
    [Tooltip("Volume of the completion sound.")]
    [SerializeField, Range(0f, 1f)] private float completeSoundVolume = 1f;

    [Header("Looking")]
    [Tooltip("How far (in degrees) from the centre of the screen the target may be and still count.")]
    [SerializeField, Range(1f, 45f)] private float maxLookAngle = 12f;
    [Tooltip("Seconds the player must keep looking at the target.")]
    [SerializeField, Min(0f)] private float lookTime = 0.5f;
    [Tooltip("When on, walls and other objects between the player and the target block the look.")]
    [SerializeField] private bool requireLineOfSight = true;
    [Tooltip("Which reality the player has to be viewing for it to count.")]
    [SerializeField] private Reality requiredReality = Reality.Any;

    private readonly HashSet<Collider> playerCollidersInside = new HashSet<Collider>();
    private Transform viewCamera;
    private Renderer[] targetRenderers;
    private float lookedTime;
    private bool completed;

    private void Awake()
    {
        Collider area = GetComponent<Collider>();
        if (!area.isTrigger)
        {
            Debug.LogWarning("LookAtTaskArea collider was not a trigger; setting Is Trigger to true.", this);
            area.isTrigger = true;
        }

        if (taskUI == null)
        {
            taskUI = FindFirstObjectByType<MindCanvasUI>(FindObjectsInactive.Include);
        }

        if (target == null)
        {
            Debug.LogError("LookAtTaskArea has no target to look at.", this);
            enabled = false;
            return;
        }

        if (taskUI == null)
        {
            Debug.LogError("LookAtTaskArea could not find a MindCanvasUI in the scene.", this);
            enabled = false;
            return;
        }

        targetRenderers = target.GetComponentsInChildren<Renderer>();
    }

    private void Start()
    {
        // The player camera carries the PickUpController.
        PickUpController playerView = FindFirstObjectByType<PickUpController>();
        viewCamera = playerView != null ? playerView.transform
            : Camera.main != null ? Camera.main.transform : null;

        if (viewCamera == null)
        {
            Debug.LogError("LookAtTaskArea could not find the player camera.", this);
            enabled = false;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (IsPlayer(other))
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
        if (completed || !taskUI.IsTaskAvailable(taskNumber - 1))
        {
            lookedTime = 0f;
            return;
        }

        playerCollidersInside.RemoveWhere(c => c == null || !c.enabled || !c.gameObject.activeInHierarchy);

        if (playerCollidersInside.Count > 0 && IsRightReality() && IsLookingAtTarget())
        {
            lookedTime += Time.deltaTime;
            if (lookedTime >= lookTime)
            {
                completed = true;
                taskUI.CompleteTask(taskNumber - 1);
                TaskSound.Play(completeSound, completeSoundVolume);

                Debug.Log($"LookAtTaskArea '{name}': looked at '{target.name}', completed task {taskNumber}.", this);
                enabled = false;
            }
        }
        else
        {
            lookedTime = 0f;
        }
    }

    // Both player bodies (reality A and the reality B copy) have a SurfCharacter.
    private static bool IsPlayer(Collider other)
    {
        return other.GetComponentInParent<SurfCharacter>() != null;
    }

    private bool IsRightReality()
    {
        switch (requiredReality)
        {
            case Reality.RealityA:
                return !QuantumGoggles.IsRealityBActive;
            case Reality.RealityB:
                return QuantumGoggles.IsRealityBActive;
            default:
                return true;
        }
    }

    private bool IsLookingAtTarget()
    {
        Vector3 targetPoint = GetTargetCenter();
        Vector3 toTarget = targetPoint - viewCamera.position;
        float distance = toTarget.magnitude;
        if (distance < 0.001f)
        {
            return true;
        }

        if (Vector3.Angle(viewCamera.forward, toTarget) > maxLookAngle)
        {
            return false;
        }

        if (!requireLineOfSight)
        {
            return true;
        }

        // Blocked if something that is not the target (or the player) is in the way.
        RaycastHit[] hits = Physics.RaycastAll(
            viewCamera.position,
            toTarget / distance,
            distance,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore);
        foreach (RaycastHit hit in hits)
        {
            Transform hitTransform = hit.collider.transform;
            if (hitTransform.IsChildOf(target) || hit.collider.GetComponentInParent<SurfCharacter>() != null)
            {
                continue;
            }

            // Ignore hits just in front of the target (e.g. a frame around the plan).
            if (distance - hit.distance > 0.2f)
            {
                return false;
            }
        }

        return true;
    }

    private Vector3 GetTargetCenter()
    {
        if (targetRenderers == null || targetRenderers.Length == 0)
        {
            return target.position;
        }

        Bounds bounds = targetRenderers[0].bounds;
        foreach (Renderer targetRenderer in targetRenderers)
        {
            bounds.Encapsulate(targetRenderer.bounds);
        }

        return bounds.center;
    }
}
