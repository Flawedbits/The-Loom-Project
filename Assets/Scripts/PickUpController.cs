using UnityEngine;

public class PickUpController : MonoBehaviour
{
    [SerializeField] private Transform holdArea;
    [SerializeField] private LayerMask pickupLayerMask;
    [SerializeField] private float pickupRange = 5f;
    [SerializeField, Min(0.1f)] private float npcInteractionRange = 3f;
    [SerializeField, Min(0.1f)] private float maxHoldDistance = 3.5f;
    [SerializeField, Min(0f)] private float maxHoldDistanceGracePeriod = 0.75f;

    private static HeldObject heldObject = new HeldObject();

    private QuantumGoggles quantumGoggles;
    private Transform parallelHoldArea;
    private int realityALayer = -1;
    private int realityBLayer = -1;

    public static bool beingHeld => heldObject.Rigidbody != null;
    public static Rigidbody HeldRigidbody => heldObject.Rigidbody;

    private sealed class HeldObject
    {
        public Rigidbody Rigidbody;
        public PhysicsFollow Follow;
        public Transform PlayerRoot;
        public Transform HoldArea;
        public float DistanceExceededTime;
    }

    public void ConfigureParallelReality(
        QuantumGoggles goggles,
        Transform realityBHoldArea,
        int realityALayer,
        int parallelRealityLayer)
    {
        quantumGoggles = goggles;
        parallelHoldArea = realityBHoldArea;
        this.realityALayer = realityALayer;
        realityBLayer = parallelRealityLayer;
    }

    private void Update()
    {
        KeyCode interactionKey = CustomInputManager.IM != null
            ? CustomInputManager.IM.grab
            : KeyCode.E;
        bool interactionPressed =
            Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(interactionKey);
        if (Time.timeScale <= 0f || !interactionPressed)
        {
            return;
        }

        if (TryStartNpcDialogue())
        {
            return;
        }

        if (TryCollectTaskObject())
        {
            return;
        }

        if (beingHeld)
        {
            DropObject();
            return;
        }

        // Objects cannot be grabbed while viewing reality B
        if (QuantumGoggles.IsRealityBActive && !QuantumGoggles.GrabAllowedInRealityB)
        {
            return;
        }

        bool realityBFirst = quantumGoggles != null && quantumGoggles.GogglesOn;
        if (TryInteractWithReality(realityBFirst))
        {
            return;
        }
    }

    private void FixedUpdate()
    {
        UpdateHeldObject(heldObject);
    }

    private bool TryStartNpcDialogue()
    {
        NPCDialogue targetDialogue = null;
        float bestAlignment = 0.7f;
        Vector3 origin = transform.position;

        foreach (NPCDialogue dialogue in FindObjectsByType<NPCDialogue>(
                     FindObjectsInactive.Exclude,
                     FindObjectsSortMode.None))
        {
            if (dialogue == null || !dialogue.isActiveAndEnabled)
            {
                continue;
            }

            Vector3 targetPosition = dialogue.transform.position + Vector3.up * 0.5f;
            Vector3 toTarget = targetPosition - origin;
            float distance = toTarget.magnitude;
            if (distance <= 0f || distance > npcInteractionRange)
            {
                continue;
            }

            Vector3 direction = toTarget / distance;
            float alignment = Vector3.Dot(transform.forward, direction);
            if (alignment <= bestAlignment)
            {
                continue;
            }

            if (Physics.Raycast(
                    origin,
                    direction,
                    out RaycastHit hit,
                    distance,
                    Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore) &&
                hit.collider.GetComponentInParent<NPCDialogue>() != dialogue)
            {
                continue;
            }

            targetDialogue = dialogue;
            bestAlignment = alignment;
        }

        if (targetDialogue == null)
        {
            return false;
        }

        if (!targetDialogue.BeginDialogue())
        {
            return false;
        }

        return true;
    }

    private bool TryCollectTaskObject()
    {
        // Straight line first, then a slightly thicker one so small objects are easier to hit.
        CollectibleTask collectible = FindCollectible(0f) ?? FindCollectible(CollectAimRadius);
        if (collectible == null)
        {
            return false;
        }

        collectible.Collect();
        return true;
    }

    private const float CollectAimRadius = 0.15f;

    // Looks along the view for a collectible. Trigger areas (task areas, the cashier area...) and
    // the player's own colliders are looked through instead of blocking the ray; a solid object
    // in front of the collectible (a wall, a shelf) still blocks it.
    private CollectibleTask FindCollectible(float radius)
    {
        Ray ray = new Ray(transform.position, transform.forward);
        RaycastHit[] hits = radius > 0f
            ? Physics.SphereCastAll(ray, radius, pickupRange, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide)
            : Physics.RaycastAll(ray, pickupRange, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        foreach (RaycastHit hit in hits)
        {
            Collider hitCollider = hit.collider;
            if (hitCollider.GetComponentInParent<Fragsurf.Movement.SurfCharacter>() != null)
            {
                continue; // the player's own body
            }

            CollectibleTask collectible = hitCollider.GetComponentInParent<CollectibleTask>();
            if (collectible != null)
            {
                // Already used (e.g. a notebook that stays in place): E works as normal again.
                return collectible.IsUsed ? null : collectible;
            }

            if (hitCollider.isTrigger)
            {
                continue; // an invisible area, not something in the way
            }

            // SphereCast reports 0 for colliders it starts inside; ignore those too.
            if (radius > 0f && hit.distance <= 0f)
            {
                continue;
            }

            return null; // something solid is in front
        }

        return null;
    }

    private bool TryInteractWithReality(bool realityBFirst)
    {
        if (realityBFirst)
        {
            if (TryRaycastRealityB(transform.position, transform.forward, out Rigidbody target))
            {
                ToggleHeldObject(target, true);
                return true;
            }

            return TryRaycastRealityA(quantumGoggles.GetRealityAInteractionOrigin(), out target) &&
                   ToggleHeldObject(target, false);
        }

        if (TryRaycastRealityA(transform.position, out Rigidbody realityATarget))
        {
            ToggleHeldObject(realityATarget, false);
            return true;
        }

        if (quantumGoggles != null &&
            TryRaycastRealityB(
                quantumGoggles.GetParallelInteractionOrigin(),
                transform.forward,
                out Rigidbody realityBTarget))
        {
            ToggleHeldObject(realityBTarget, true);
            return true;
        }

        return false;
    }

    private bool TryRaycastRealityA(Vector3 origin, out Rigidbody targetRigidbody)
    {
        targetRigidbody = null;
        int realityAMask = pickupLayerMask.value;
        int ignoreRaycastLayer = LayerMask.NameToLayer("Ignore Raycast");
        if (ignoreRaycastLayer >= 0)
        {
            realityAMask &= ~(1 << ignoreRaycastLayer);
        }

        if (realityALayer >= 0)
        {
            realityAMask |= 1 << realityALayer;
        }
        if (realityBLayer >= 0)
        {
            realityAMask &= ~(1 << realityBLayer);
        }

        if (!Physics.Raycast(
                origin,
                transform.forward,
                out RaycastHit hit,
                pickupRange,
                realityAMask,
                QueryTriggerInteraction.Ignore))
        {
            return false;
        }

        targetRigidbody = hit.rigidbody;
        return targetRigidbody != null &&
               hit.collider.GetComponentInParent<HoldableObject>() != null;
    }

    private bool TryRaycastRealityB(Vector3 origin, Vector3 direction, out Rigidbody targetRigidbody)
    {
        targetRigidbody = null;
        if (realityBLayer < 0 ||
            !Physics.Raycast(
                origin,
                direction,
                out RaycastHit hit,
                pickupRange,
                1 << realityBLayer,
                QueryTriggerInteraction.Ignore))
        {
            return false;
        }

        targetRigidbody = hit.rigidbody;
        return targetRigidbody != null &&
               hit.collider.GetComponentInParent<HoldableObject>() != null;
    }

    private bool ToggleHeldObject(Rigidbody targetRigidbody, bool isRealityBObject)
    {
        if (heldObject.Rigidbody != null)
        {
            return true;
        }

        // Items like the TV remote go into the hand (stuck to the view) instead of being carried.
        HandItem handItem = targetRigidbody.GetComponent<HandItem>();
        if (handItem != null && handItem.GoesToHand(isRealityBObject))
        {
            handItem.PutInHand(transform);
            return true;
        }

        Transform targetHoldArea = isRealityBObject ? parallelHoldArea : holdArea;
        Transform targetPlayerRoot = isRealityBObject && quantumGoggles != null
            ? quantumGoggles.ParallelBody
            : transform.root;
        if (targetHoldArea == null || targetPlayerRoot == null)
        {
            Debug.LogError("PickUpController requires a hold area and player body for the target reality.", this);
            return true;
        }

        heldObject.Rigidbody = targetRigidbody;
        heldObject.PlayerRoot = targetPlayerRoot;
        heldObject.HoldArea = targetHoldArea;
        heldObject.Follow = targetRigidbody.gameObject.AddComponent<PhysicsFollow>();
        heldObject.Follow.Initialize(
            targetHoldArea,
            targetRigidbody,
            targetPlayerRoot.GetComponentsInChildren<Collider>(true),
            isRealityBObject);
        heldObject.DistanceExceededTime = 0f;
        return true;
    }

    private void UpdateHeldObject(HeldObject heldObject)
    {
        if (heldObject.Rigidbody == null)
        {
            ClearHeldObject(heldObject);
            return;
        }

        Transform distanceReference = heldObject.PlayerRoot;
        if (heldObject.HoldArea == null ||
            distanceReference == null ||
            (heldObject.Rigidbody.worldCenterOfMass - distanceReference.position).sqrMagnitude >
            maxHoldDistance * maxHoldDistance)
        {
            heldObject.DistanceExceededTime += Time.fixedDeltaTime;
            if (heldObject.DistanceExceededTime >= maxHoldDistanceGracePeriod)
            {
                DropHeldObject(heldObject);
            }
        }
        else
        {
            heldObject.DistanceExceededTime = 0f;
        }
    }

    public static void DropObject()
    {
        DropHeldObject(heldObject);
    }

    private static void DropHeldObject(HeldObject heldObject)
    {
        if (heldObject.Rigidbody == null)
        {
            ClearHeldObject(heldObject);
            return;
        }

        if (heldObject.Follow != null)
        {
            heldObject.Follow.StopFollowing();
            Destroy(heldObject.Follow);
        }
        ClearHeldObject(heldObject);
    }

    private static void ClearHeldObject(HeldObject heldObject)
    {
        heldObject.Rigidbody = null;
        heldObject.Follow = null;
        heldObject.PlayerRoot = null;
        heldObject.HoldArea = null;
        heldObject.DistanceExceededTime = 0f;
    }

}
