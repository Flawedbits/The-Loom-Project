using System.Collections.Generic;
using UnityEngine;

/// Put on the barrel. When the barrel gets close to one of the fences, it explodes
/// (plays the explosion effect, removes the barrel, optionally the fences too) and completes a task.
[DisallowMultipleComponent]
public class ExplodingBarrel : MonoBehaviour
{
    [Header("Fences")]
    [Tooltip("Fences that make the barrel explode. Drag the fence objects (or their parent) here.")]
    [SerializeField] private GameObject[] fences = new GameObject[0];
    [Tooltip("How close (in metres) the barrel has to get to a fence to explode.")]
    [SerializeField, Min(0.1f)] private float triggerDistance = 1.5f;
    [Tooltip("Seconds the barrel has to stay close before exploding (0 = instantly).")]
    [SerializeField, Min(0f)] private float explodeDelay = 0f;
    [Tooltip("Remove the fences in the explosion.")]
    [SerializeField] private bool destroyFences = true;

    [Header("Explosion")]
    [Tooltip("Explosion effect (e.g. the Boom prefab from Cartoon explosion BOOM).")]
    [SerializeField] private GameObject explosionEffect;
    [Tooltip("Size of the explosion effect.")]
    [SerializeField, Min(0.01f)] private float effectScale = 1f;
    [Tooltip("Seconds before the explosion effect is removed.")]
    [SerializeField, Min(0.1f)] private float effectLifetime = 3f;
    [Tooltip("Optional explosion sound, played where the barrel was.")]
    [SerializeField] private AudioClip explosionSound;
    [SerializeField, Range(0f, 1f)] private float explosionVolume = 1f;

    [Header("Task")]
    [Tooltip("Task completed by the explosion (1 = first task in the list). 0 = no task.")]
    [SerializeField, Min(0)] private int taskNumber = 1;
    [Tooltip("On: the barrel only explodes while its task is on the list. Off: it can explode any time.")]
    [SerializeField] private bool onlyWhileTaskAvailable = true;
    [Tooltip("Optional sound played when the task is completed.")]
    [SerializeField] private AudioClip completeSound;
    [SerializeField, Range(0f, 1f)] private float completeSoundVolume = 1f;
    [Tooltip("Task list UI. Found automatically in the scene if left empty.")]
    [SerializeField] private MindCanvasUI taskUI;

    private readonly List<Collider> fenceColliders = new List<Collider>();
    private readonly List<Transform> fenceTransforms = new List<Transform>();
    private float timeNear;
    private bool exploded;

    private void Awake()
    {
        if (taskUI == null)
        {
            taskUI = FindFirstObjectByType<MindCanvasUI>(FindObjectsInactive.Include);
        }

        foreach (GameObject fence in fences)
        {
            if (fence == null)
            {
                continue;
            }

            fenceTransforms.Add(fence.transform);
            fenceColliders.AddRange(fence.GetComponentsInChildren<Collider>(true));
        }

        if (fenceTransforms.Count == 0)
        {
            Debug.LogError("ExplodingBarrel has no fences assigned.", this);
            enabled = false;
        }
    }

    private bool TaskAllowsExplosion()
    {
        if (taskNumber <= 0 || !onlyWhileTaskAvailable || taskUI == null)
        {
            return true;
        }

        return taskUI.IsTaskAvailable(taskNumber - 1);
    }

    private bool IsNearFence()
    {
        Vector3 barrelPosition = transform.position;
        float maxSqr = triggerDistance * triggerDistance;

        // Distance to the fences' surfaces, so long fences work along their whole length.
        foreach (Collider fenceCollider in fenceColliders)
        {
            if (fenceCollider == null || !fenceCollider.enabled || !fenceCollider.gameObject.activeInHierarchy)
            {
                continue;
            }

            // ClosestPoint does not work on non-convex mesh colliders; use their bounds instead.
            bool meshNotConvex = fenceCollider is MeshCollider mesh && !mesh.convex;
            Vector3 closest = meshNotConvex
                ? fenceCollider.bounds.ClosestPoint(barrelPosition)
                : fenceCollider.ClosestPoint(barrelPosition);
            if ((closest - barrelPosition).sqrMagnitude <= maxSqr)
            {
                return true;
            }
        }

        // Fences without colliders: use their position.
        if (fenceColliders.Count == 0)
        {
            foreach (Transform fence in fenceTransforms)
            {
                if (fence != null && (fence.position - barrelPosition).sqrMagnitude <= maxSqr)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private void FixedUpdate()
    {
        if (exploded)
        {
            return;
        }

        if (!TaskAllowsExplosion() || !IsNearFence())
        {
            timeNear = 0f;
            return;
        }

        timeNear += Time.fixedDeltaTime;
        if (timeNear >= explodeDelay)
        {
            Explode();
        }
    }

    public void Explode()
    {
        if (exploded)
        {
            return;
        }

        exploded = true;
        Vector3 position = transform.position;

        // Let go of the barrel if the player is carrying it.
        if (GetComponent<PhysicsFollow>() != null || GetComponentInChildren<PhysicsFollow>() != null)
        {
            PickUpController.DropObject();
        }

        SpawnEffect(position);

        if (explosionSound != null)
        {
            AudioSource.PlayClipAtPoint(explosionSound, position, explosionVolume * GameVolume.SoundEffects);
        }

        if (destroyFences)
        {
            foreach (Transform fence in fenceTransforms)
            {
                if (fence != null)
                {
                    Destroy(fence.gameObject);
                }
            }
        }

        if (taskNumber > 0 && taskUI != null)
        {
            taskUI.CompleteTask(taskNumber - 1);
            TaskSound.Play(completeSound, completeSoundVolume);
        }

        Destroy(gameObject);
    }

    private void SpawnEffect(Vector3 position)
    {
        ExplosionEffect.Spawn(explosionEffect, position, effectScale, effectLifetime);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.5f, 0.1f, 0.6f);
        Gizmos.DrawWireSphere(transform.position, triggerDistance);
    }
}
