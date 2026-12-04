using System;
using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
[AddComponentMenu("Kaoru/Double Swing Door")]
public sealed class DoubleSwingDoor : MonoBehaviour
{
    [Serializable]
    private sealed class Leaf
    {
        [SerializeField] private BoxCollider panel;
        [SerializeField] private float closedAngle;

        private Transform hinge;
        private Quaternion openRotation;

        public bool Initialize()
        {
            if (panel == null || panel.transform.parent == null)
                return false;

            hinge = panel.transform.parent;
            openRotation = hinge.localRotation;
            return true;
        }

        private Quaternion RotationAt(float closure)
        {
            return openRotation * Quaternion.AngleAxis(closedAngle * closure, Vector3.up);
        }

        public bool WouldHit(CapsuleCollider actor, float closure)
        {
            Quaternion parentRotation = hinge.rotation * Quaternion.Inverse(hinge.localRotation);
            Quaternion delta = parentRotation * RotationAt(closure) * Quaternion.Inverse(hinge.rotation);
            Transform panelTransform = panel.transform;
            Vector3 position = hinge.position + delta * (panelTransform.position - hinge.position);
            return Physics.ComputePenetration(
                panel, position, delta * panelTransform.rotation,
                actor, actor.transform.position, actor.transform.rotation, out _, out _);
        }

        public void SetClosure(float closure)
        {
            hinge.localRotation = RotationAt(closure);
        }
    }

    [SerializeField] private Leaf left = new Leaf();
    [SerializeField] private Leaf right = new Leaf();
    [SerializeField] private CapsuleCollider player;
    [SerializeField] private Vector3 interactionCenter;
    [SerializeField, Min(0.1f)] private float interactionRadius = 3f;
    [SerializeField, Min(0.1f)] private float interactionHeight = 1.8f;
    [SerializeField, Min(0.1f)] private float swingDuration = 0.75f;

    private InputAction interact;
    private float progress;
    private bool targetClosed;

    private bool PlayerIsActive => player != null && player.enabled && player.gameObject.activeInHierarchy;

    private void Awake()
    {
        interact = InputSystem.actions?.FindAction("Player/Interact");
        if (player == null || !left.Initialize() || !right.Initialize() || interact == null)
        {
            Debug.LogWarning("Double Swing Door requires two hinged panels, a player capsule and Player/Interact.", this);
            enabled = false;
        }
    }

    private void Update()
    {
        if (Time.timeScale > 0f && interact.WasPressedThisFrame() && PlayerCanReach())
            targetClosed = !targetClosed;
    }

    private bool PlayerCanReach()
    {
        if (!PlayerIsActive)
            return false;

        Vector3 offset = player.bounds.center - transform.TransformPoint(interactionCenter);
        return Mathf.Abs(offset.y) <= interactionHeight &&
            offset.x * offset.x + offset.z * offset.z <= interactionRadius * interactionRadius;
    }

    private void FixedUpdate()
    {
        float target = targetClosed ? 1f : 0f;
        if (progress == target)
            return;

        float next = Mathf.MoveTowards(progress, target, Time.fixedDeltaTime / swingDuration);
        float closure = Mathf.SmoothStep(0f, 1f, next);
        if (PlayerIsActive && (left.WouldHit(player, closure) || right.WouldHit(player, closure)))
            return;

        left.SetClosure(closure);
        right.SetClosure(closure);
        progress = next;
    }
}
