using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public class MoveToTarget : MonoBehaviour
{
    private const string PickupTriggerName = "Pickup";
    private const string MoveSpeedParameterName = "MoveSpeed";
    private const string GroundedParameterName = "Grounded";
    private const float PickupDurationFallback = 4.1f;
    private const float DestinationTimeout = 5f;
    private const float ArrivalTolerance = 0.1f;
    private const float WalkingBlendValue = 0.33333334f;
    private const float MovementSpeedThreshold = 0.05f;
    private const float StuckProgressCheckInterval = 1f;
    private const float StuckProgressThreshold = 0.2f;
    private const float StuckTimeout = 5f;

    private static readonly int PickupTrigger = Animator.StringToHash(PickupTriggerName);
    private static readonly int PickupState = Animator.StringToHash("Pickup");
    private static readonly int MoveSpeedParameter = Animator.StringToHash(MoveSpeedParameterName);
    private static readonly int GroundedParameter = Animator.StringToHash(GroundedParameterName);
    private static readonly Dictionary<Transform, MoveToTarget> TargetReservations =
        new Dictionary<Transform, MoveToTarget>();

    [SerializeField] private Transform[] targets = new Transform[0];

    private NavMeshAgent agent;
    private Animator animator;
    private Transform reservedTarget;
    private int currentTargetIndex = -1;
    private bool hasDestination;
    private bool waitingForPickup;
    private bool pickupStateEntered;
    private bool hasMoveSpeedParameter;
    private bool hasGroundedParameter;
    private float previousRemainingDistance = float.PositiveInfinity;
    private float timeWithoutProgress;
    private float lastProgressCheckTime;
    private float pickupTimeRemaining;
    private float pickupAnimationDuration;
    private float destinationRequestedAt;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetTargetReservations()
    {
        TargetReservations.Clear();
    }

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        agent.avoidancePriority = Random.Range(0, 100);
        animator = GetComponentInChildren<Animator>(true);

        if (animator == null)
        {
            Debug.LogError("MoveToTarget requires an Animator on this GameObject or one of its children.", this);
            enabled = false;
            return;
        }

        if (!HasAnimatorParameter(animator, PickupTriggerName, AnimatorControllerParameterType.Trigger))
        {
            Debug.LogError(
                $"MoveToTarget requires an Animator Controller with a '{PickupTriggerName}' trigger.",
                this);
            enabled = false;
            return;
        }

        hasMoveSpeedParameter =
            HasAnimatorParameter(animator, MoveSpeedParameterName, AnimatorControllerParameterType.Float);
        if (!hasMoveSpeedParameter)
        {
            Debug.LogWarning(
                $"Animator Controller has no '{MoveSpeedParameterName}' float parameter; movement animation will not be driven.",
                this);
        }

        hasGroundedParameter =
            HasAnimatorParameter(animator, GroundedParameterName, AnimatorControllerParameterType.Bool);
        if (!hasGroundedParameter)
        {
            Debug.LogWarning(
                $"Animator Controller has no '{GroundedParameterName}' bool parameter; grounded animation transitions will not be driven.",
                this);
        }

        float pickupClipLength = FindPickupClipLength(animator.runtimeAnimatorController);
        pickupAnimationDuration = pickupClipLength > 0f
            ? pickupClipLength + 0.2f
            : PickupDurationFallback;
        if (pickupClipLength <= 0f)
        {
            Debug.LogWarning(
                $"Could not find a Pickup animation clip; using a {PickupDurationFallback:F1}-second fallback.",
                this);
        }
    }

    private void Update()
    {
        if (hasGroundedParameter && agent.isOnNavMesh)
        {
            animator.SetBool(GroundedParameter, true);
        }

        if (!agent.isOnNavMesh)
        {
            return;
        }

        if (waitingForPickup)
        {
            UpdatePickupAnimation();
            return;
        }

        if (targets == null || targets.Length == 0)
        {
            agent.isStopped = true;
            SetMoveSpeed(0f);
            return;
        }

        if (!hasDestination && !SetRandomDestination())
        {
            SetMoveSpeed(0f);
            return;
        }

        SetMoveSpeed(agent.velocity.magnitude > MovementSpeedThreshold ? WalkingBlendValue : 0f);

        if (agent.pathPending)
        {
            return;
        }

        Transform currentTarget = targets[currentTargetIndex];
        if (currentTarget == null)
        {
            Debug.LogError("The current target was removed while the agent was moving.", this);
            enabled = false;
            return;
        }

        float arrivalDistance = Mathf.Max(agent.stoppingDistance, ArrivalTolerance);
        if (!agent.hasPath)
        {
            if (Vector3.Distance(agent.nextPosition, currentTarget.position) <= arrivalDistance)
            {
                BeginPickupAnimation();
            }
            else if (Time.time - destinationRequestedAt > DestinationTimeout)
            {
                Debug.LogError($"NavMeshAgent did not find a path to target '{currentTarget.name}'.", this);
                enabled = false;
            }

            return;
        }

        if (agent.pathStatus != NavMeshPathStatus.PathComplete)
        {
            Debug.LogError(
                $"NavMeshAgent cannot reach target '{currentTarget.name}' (path status: {agent.pathStatus}).",
                this);
            enabled = false;
            return;
        }

        if (float.IsInfinity(agent.remainingDistance) || agent.remainingDistance > arrivalDistance)
        {
            if (IsStuck())
            {
                RecoverFromStuck(currentTarget);
            }

            return;
        }

        BeginPickupAnimation();
    }

    private void OnDisable()
    {
        ReleaseReservedTarget();
    }

    private void BeginPickupAnimation()
    {
        agent.isStopped = true;
        hasDestination = false;
        ResetStuckTracking();
        SetMoveSpeed(0f);

        waitingForPickup = true;
        pickupStateEntered = false;
        pickupTimeRemaining = pickupAnimationDuration / Mathf.Max(animator.speed, 0.01f);
        animator.ResetTrigger(PickupTrigger);
        animator.SetTrigger(PickupTrigger);
    }

    private void UpdatePickupAnimation()
    {
        pickupTimeRemaining -= Time.deltaTime;
        AnimatorStateInfo currentState = animator.GetCurrentAnimatorStateInfo(0);
        bool isTransitioning = animator.IsInTransition(0);

        if (currentState.shortNameHash == PickupState ||
            (isTransitioning && animator.GetNextAnimatorStateInfo(0).shortNameHash == PickupState))
        {
            pickupStateEntered = true;
        }

        bool pickupAnimationFinished =
            currentState.shortNameHash == PickupState && currentState.normalizedTime >= 1f;
        bool returnedFromPickup =
            !isTransitioning && currentState.shortNameHash != PickupState;

        if ((pickupStateEntered && (pickupAnimationFinished || returnedFromPickup)) ||
            pickupTimeRemaining <= 0f)
        {
            waitingForPickup = false;
            ReleaseReservedTarget();
            SetRandomDestination();
        }
    }

    private bool SetRandomDestination()
    {
        if (targets == null || targets.Length == 0)
        {
            agent.isStopped = true;
            return false;
        }

        int validTargetCount = 0;
        for (int i = 0; i < targets.Length; i++)
        {
            if (targets[i] != null)
            {
                validTargetCount++;
            }
        }

        if (validTargetCount == 0)
        {
            agent.isStopped = true;
            return false;
        }

        bool avoidCurrentTarget = validTargetCount > 1 &&
            currentTargetIndex >= 0 &&
            currentTargetIndex < targets.Length &&
            targets[currentTargetIndex] != null;
        List<int> availableTargetIndices = new List<int>();

        for (int i = 0; i < targets.Length; i++)
        {
            if (targets[i] == null || (avoidCurrentTarget && i == currentTargetIndex))
            {
                continue;
            }

            if (TargetReservations.TryGetValue(targets[i], out MoveToTarget reservation))
            {
                if (reservation == null)
                {
                    TargetReservations.Remove(targets[i]);
                }
                else if (reservation != this)
                {
                    continue;
                }
            }

            availableTargetIndices.Add(i);
        }

        if (availableTargetIndices.Count == 0)
        {
            agent.isStopped = true;
            return false;
        }

        int selectedTargetIndex =
            availableTargetIndices[Random.Range(0, availableTargetIndices.Count)];
        Transform selectedTarget = targets[selectedTargetIndex];
        TargetReservations[selectedTarget] = this;
        agent.isStopped = false;
        if (!agent.SetDestination(selectedTarget.position))
        {
            ReleaseTarget(selectedTarget);
            Debug.LogError($"NavMeshAgent could not move to target '{selectedTarget.name}'.", this);
            agent.isStopped = true;
            enabled = false;
            return false;
        }

        if (reservedTarget != selectedTarget)
        {
            ReleaseReservedTarget();
            reservedTarget = selectedTarget;
        }

        currentTargetIndex = selectedTargetIndex;
        hasDestination = true;
        destinationRequestedAt = Time.time;
        ResetStuckTracking();
        return true;
    }

    private bool IsStuck()
    {
        float remainingDistance = agent.remainingDistance;
        if (agent.pathPending ||
            agent.isStopped ||
            !agent.hasPath ||
            float.IsInfinity(remainingDistance))
        {
            ResetStuckTracking();
            return false;
        }

        if (float.IsPositiveInfinity(previousRemainingDistance))
        {
            previousRemainingDistance = remainingDistance;
            lastProgressCheckTime = Time.time;
            return false;
        }

        float elapsed = Time.time - lastProgressCheckTime;
        if (elapsed < StuckProgressCheckInterval)
        {
            return false;
        }

        if (previousRemainingDistance - remainingDistance >= StuckProgressThreshold)
        {
            timeWithoutProgress = 0f;
        }
        else
        {
            timeWithoutProgress += elapsed;
        }

        previousRemainingDistance = remainingDistance;
        lastProgressCheckTime = Time.time;
        return timeWithoutProgress >= StuckTimeout;
    }

    private void RecoverFromStuck(Transform previousTarget)
    {
        Debug.LogWarning(
            $"MoveToTarget made no progress toward '{previousTarget.name}' for {StuckTimeout:F0} seconds. Releasing it and trying another target.",
            this);
        agent.ResetPath();
        hasDestination = false;
        ResetStuckTracking();
        ReleaseReservedTarget();
        SetRandomDestination();
    }

    private void ResetStuckTracking()
    {
        previousRemainingDistance = float.PositiveInfinity;
        timeWithoutProgress = 0f;
        lastProgressCheckTime = Time.time;
    }

    private void ReleaseReservedTarget()
    {
        if (reservedTarget != null)
        {
            ReleaseTarget(reservedTarget);
            reservedTarget = null;
        }
    }

    private void ReleaseTarget(Transform target)
    {
        if (TargetReservations.TryGetValue(target, out MoveToTarget reservation) &&
            reservation == this)
        {
            TargetReservations.Remove(target);
        }
    }

    private static float FindPickupClipLength(RuntimeAnimatorController controller)
    {
        if (controller == null)
        {
            return 0f;
        }

        foreach (AnimationClip clip in controller.animationClips)
        {
            if (clip != null &&
                clip.name.IndexOf(PickupTriggerName, System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return clip.length;
            }
        }

        return 0f;
    }

    private void SetMoveSpeed(float speed)
    {
        if (hasMoveSpeedParameter)
        {
            animator.SetFloat(MoveSpeedParameter, speed);
        }
    }

    private static bool HasAnimatorParameter(
        Animator targetAnimator,
        string parameterName,
        AnimatorControllerParameterType parameterType)
    {
        foreach (AnimatorControllerParameter parameter in targetAnimator.parameters)
        {
            if (parameter.name == parameterName && parameter.type == parameterType)
            {
                return true;
            }
        }

        return false;
    }
}
