using UnityEngine;

[DisallowMultipleComponent]
public class HoldableObject : MonoBehaviour
{
    private Collider[] colliders;

    private void Awake()
    {
        colliders = GetComponentsInChildren<Collider>(true);
        if (colliders.Length == 0)
        {
            Debug.LogError("HoldableObject requires at least one Collider.", this);
        }
    }

    private void OnEnable()
    {
        foreach (NPCDialogue npc in FindObjectsByType<NPCDialogue>(
                     FindObjectsInactive.Exclude,
                     FindObjectsSortMode.None))
        {
            IgnoreCollisionsWith(npc);
        }
    }

    public void IgnoreCollisionsWith(NPCDialogue npc)
    {
        if (npc == null)
        {
            return;
        }

        if (colliders == null)
        {
            colliders = GetComponentsInChildren<Collider>(true);
        }

        Collider[] npcColliders = npc.GetComponentsInChildren<Collider>(true);
        foreach (Collider holdableCollider in colliders)
        {
            if (holdableCollider == null)
            {
                continue;
            }

            foreach (Collider npcCollider in npcColliders)
            {
                if (npcCollider != null && npcCollider != holdableCollider)
                {
                    Physics.IgnoreCollision(holdableCollider, npcCollider, true);
                }
            }
        }
    }
}
