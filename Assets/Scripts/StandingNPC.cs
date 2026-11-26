using UnityEngine;

/// Keeps a non-walking NPC in its grounded idle animation.
[DisallowMultipleComponent]
public class StandingNPC : MonoBehaviour
{
    private const string GroundedParameterName = "Grounded";
    private const string MoveSpeedParameterName = "MoveSpeed";

    private static readonly int GroundedParameter = Animator.StringToHash(GroundedParameterName);
    private static readonly int MoveSpeedParameter = Animator.StringToHash(MoveSpeedParameterName);

    [SerializeField] private bool freezeInPlace = true;

    private Animator animator;

    private void Awake()
    {
        animator = GetComponentInChildren<Animator>(true);
        if (animator == null)
        {
            Debug.LogError("StandingNPC requires an Animator on this GameObject or one of its children.", this);
            enabled = false;
            return;
        }

        if (freezeInPlace && TryGetComponent(out Rigidbody body))
        {
            // Stops the player or held objects from pushing the NPC around.
            body.isKinematic = true;
        }
    }

    private void OnEnable()
    {
        if (animator == null)
        {
            return;
        }

        foreach (AnimatorControllerParameter parameter in animator.parameters)
        {
            if (parameter.name == GroundedParameterName && parameter.type == AnimatorControllerParameterType.Bool)
            {
                animator.SetBool(GroundedParameter, true);
            }
            else if (parameter.name == MoveSpeedParameterName && parameter.type == AnimatorControllerParameterType.Float)
            {
                animator.SetFloat(MoveSpeedParameter, 0f);
            }
        }
    }
}
