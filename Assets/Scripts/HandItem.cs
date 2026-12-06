using UnityEngine;

/// Put on an item (next to its Rigidbody, e.g. the TV remote). When the player grabs it, instead of
/// carrying it in front of them it goes into their hand: stuck to the view, always visible, and kept.
/// With "Only In Reality B" on, that only happens once the item is in reality B (e.g. after the
/// teleporter); while it is still in reality A it is grabbed like any other object.
[DisallowMultipleComponent]
public class HandItem : MonoBehaviour
{
    private const string RealityBLayerName = "RealityB";

    [Tooltip("On: only goes into the hand once the item is a reality B item (teleported). " +
             "Off: always goes into the hand when grabbed.")]
    [SerializeField] private bool onlyInRealityB = true;

    [Header("Position in the view")]
    [Tooltip("Where the item sits relative to the camera (x = right, y = up, z = forward). " +
             "Can be adjusted while playing to find the right spot.")]
    [SerializeField] private Vector3 handPosition = new Vector3(0.25f, -0.22f, 0.45f);
    [Tooltip("Rotation of the item in the hand, in degrees.")]
    [SerializeField] private Vector3 handRotation = new Vector3(0f, 0f, 0f);
    [Tooltip("Size in the hand compared to its size in the world (1 = same).")]
    [SerializeField, Min(0.01f)] private float handScale = 1f;
    [Tooltip("On: visible in the hand in both realities (goggles on or off). " +
             "Off: only visible in the reality it belongs to.")]
    [SerializeField] private bool visibleInBothRealities = true;

    [Header("Sound")]
    [Tooltip("Optional sound when the item goes into the hand.")]
    [SerializeField] private AudioClip equipSound;
    [SerializeField, Range(0f, 1f)] private float equipVolume = 1f;

    /// The item the player has in their hand right now (null = none).
    public static HandItem Current { get; private set; }

    public bool IsInHand { get; private set; }

    /// The view (camera) the item is attached to while in the hand.
    public Transform View { get; private set; }

    private Vector3 worldScale;

    public bool GoesToHand(bool isRealityBObject)
    {
        if (IsInHand)
        {
            return false;
        }

        if (!onlyInRealityB)
        {
            return true;
        }

        int realityBLayer = LayerMask.NameToLayer(RealityBLayerName);
        return isRealityBObject || (realityBLayer >= 0 && gameObject.layer == realityBLayer);
    }

    /// Puts the item in the hand: attached to the given view (the player camera).
    public void PutInHand(Transform view)
    {
        if (IsInHand || view == null)
        {
            return;
        }

        if (Current != null && Current != this)
        {
            Debug.LogWarning($"HandItem: '{Current.name}' is already in the hand; replacing it with '{name}'.", this);
        }

        IsInHand = true;
        Current = this;
        View = view;
        worldScale = transform.lossyScale;

        // No more physics: it moves with the view.
        Rigidbody body = GetComponent<Rigidbody>();
        if (body != null)
        {
            if (!body.isKinematic)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }

            body.isKinematic = true;
            body.detectCollisions = false;
            body.interpolation = RigidbodyInterpolation.None;
        }

        foreach (Collider itemCollider in GetComponentsInChildren<Collider>(true))
        {
            itemCollider.enabled = false;
        }

        // Things that would move it or light it up in the world.
        foreach (FloatingGlow glow in GetComponentsInChildren<FloatingGlow>(true))
        {
            glow.enabled = false;
        }

        int handLayer = visibleInBothRealities ? 0 : gameObject.layer; // 0 = Default, seen in both realities
        foreach (Transform part in GetComponentsInChildren<Transform>(true))
        {
            part.gameObject.layer = handLayer;
        }

        foreach (Renderer itemRenderer in GetComponentsInChildren<Renderer>(true))
        {
            itemRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            itemRenderer.forceRenderingOff = false;
        }

        transform.SetParent(view, true);
        PlaceInHand();

        TaskSound.Play(equipSound, equipVolume);
    }

    private void PlaceInHand()
    {
        transform.localPosition = handPosition;
        transform.localRotation = Quaternion.Euler(handRotation);

        // Keep its world size (times Hand Scale), whatever the camera's own scale is.
        Vector3 parentScale = View.lossyScale;
        transform.localScale = new Vector3(
            worldScale.x * handScale / Mathf.Max(parentScale.x, 0.0001f),
            worldScale.y * handScale / Mathf.Max(parentScale.y, 0.0001f),
            worldScale.z * handScale / Mathf.Max(parentScale.z, 0.0001f));
    }

    private void LateUpdate()
    {
        if (IsInHand && View != null)
        {
            PlaceInHand(); // follows Inspector changes while playing
        }
    }

    private void OnDestroy()
    {
        if (Current == this)
        {
            Current = null;
        }
    }
}
