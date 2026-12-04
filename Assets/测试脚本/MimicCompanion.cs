using UnityEngine;
using UnityEngine.AI;

[DisallowMultipleComponent]
[RequireComponent(typeof(NavMeshAgent))]
[DefaultExecutionOrder(-50)]
public sealed class MimicCompanion : MonoBehaviour
{
    private const float DestinationUpdateDistance = 0.2f;
    private const float AgentRecoveryDistance = 0.45f;
    private const float MinimumHopSpeed = 0.08f;

    [Header("Follow")]
    [SerializeField] private Transform target;
    [SerializeField, Min(0.1f)] private float followDistance = 1.7f;
    [SerializeField, Min(0.05f)] private float repathInterval = 0.2f;
    [SerializeField, Min(0.1f)] private float targetSampleDistance = 1.25f;

    [Header("Hop")]
    [SerializeField] private Transform bodyAnchor;
    [SerializeField, Min(0.1f)] private float hopDistance = 1.85f;
    [SerializeField, Min(0f)] private float hopHeight = 0.22f;
    [SerializeField, Range(0f, 45f)] private float rollAngle = 18f;

    private NavMeshAgent agent;
    private float nextRepathTime;
    private bool hasDestination;
    private Vector3 lastDestination;
    private Vector3 lastPosition;
    private Vector3 restPosition;
    private Quaternion restRotation;
    private float hopPhase;
    private float hopBlend;

    private void Reset()
    {
        bodyAnchor = FindBodyAnchor();
    }

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        if (bodyAnchor == null)
            bodyAnchor = FindBodyAnchor();
    }

    private void OnEnable()
    {
        agent.stoppingDistance = followDistance;
        nextRepathTime = 0f;
        hasDestination = false;
        lastPosition = transform.position;
        hopPhase = 0f;
        hopBlend = 0f;

        if (bodyAnchor != null)
        {
            restPosition = bodyAnchor.localPosition;
            restRotation = bodyAnchor.localRotation;
        }
    }

    private void OnDisable()
    {
        if (agent != null && agent.isOnNavMesh)
            ClearPath();

        if (bodyAnchor != null)
            bodyAnchor.SetLocalPositionAndRotation(restPosition, restRotation);
    }

    private void Update()
    {
        if (!agent.isActiveAndEnabled || Time.time < nextRepathTime)
            return;

        nextRepathTime = Time.time + repathInterval;
        var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };

        if (!agent.isOnNavMesh)
        {
            Vector3 feet = transform.position - Vector3.up * agent.baseOffset;
            if (!NavMesh.SamplePosition(feet, out NavMeshHit ground, AgentRecoveryDistance, filter) ||
                !agent.Warp(ground.position))
                return;

            hasDestination = false;
            lastPosition = transform.position;
        }

        if (agent.isOnOffMeshLink)
            return;

        if (target == null)
        {
            var player = FindFirstObjectByType<KaoruTopDownController>();
            if (player != null)
                target = player.transform;
        }

        if (target == null || !target.gameObject.activeInHierarchy ||
            !NavMesh.SamplePosition(target.position, out NavMeshHit goal, targetSampleDistance, filter))
        {
            ClearPath();
            return;
        }

        if (agent.pathPending)
            return;

        bool targetMoved = (goal.position - lastDestination).sqrMagnitude >=
            DestinationUpdateDistance * DestinationUpdateDistance;
        if (hasDestination && !targetMoved && agent.hasPath && !agent.isPathStale &&
            agent.pathStatus == NavMeshPathStatus.PathComplete)
            return;

        // Retry partial paths so the companion can resume when a passage opens.
        hasDestination = agent.SetDestination(goal.position);
        if (hasDestination)
            lastDestination = goal.position;
        else
            ClearPath();
    }

    private void LateUpdate()
    {
        Vector3 movement = transform.position - lastPosition;
        lastPosition = transform.position;
        if (bodyAnchor == null || Time.deltaTime <= 0f)
            return;

        movement.y = 0f;
        float distance = movement.magnitude;
        bool moving = agent.isOnNavMesh && distance > MinimumHopSpeed * Time.deltaTime;
        if (!moving && hopBlend == 0f)
            return;

        if (moving)
            hopPhase = Mathf.Repeat(hopPhase + distance / (2f * hopDistance), 1f);

        hopBlend = Mathf.MoveTowards(hopBlend, moving ? 1f : 0f, 8f * Time.deltaTime);
        float swing = Mathf.Sin(hopPhase * (2f * Mathf.PI)) * hopBlend;
        Vector3 lift = bodyAnchor.parent.InverseTransformVector(Vector3.up * (Mathf.Abs(swing) * hopHeight));
        Quaternion roll = Quaternion.AngleAxis(swing * rollAngle, Vector3.forward);
        bodyAnchor.SetLocalPositionAndRotation(restPosition + lift, restRotation * roll);

        if (hopBlend == 0f)
            hopPhase = 0f;
    }

    private void ClearPath()
    {
        if (agent.hasPath || agent.pathPending)
            agent.ResetPath();

        hasDestination = false;
    }

    private Transform FindBodyAnchor()
    {
        foreach (Transform child in GetComponentsInChildren<Transform>(true))
            if (child != transform && child.name == "BodyAnchor")
                return child;

        return null;
    }
}
