using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
public sealed class MerchantInteraction : MonoBehaviour
{
    [SerializeField] private Animator animator;
    [SerializeField] private CapsuleCollider player;
    [SerializeField, Min(0.1f)] private float interactionRadius = 3f;
    [SerializeField, Min(0.1f)] private float maxHeightDifference = 1.5f;

    private static readonly int Idle = Animator.StringToHash("Idle_Down");
    private static readonly int Interact = Animator.StringToHash("Interact");
    private InputAction interactAction;

    private void Awake()
    {
        interactAction = InputSystem.actions?.FindAction("Player/Interact");
        if (player == null)
        {
            var controller = FindFirstObjectByType<KaoruTopDownController>();
            if (controller != null)
                player = controller.GetComponent<CapsuleCollider>();
        }

        if (player == null || animator == null || interactAction == null)
        {
            Debug.LogWarning("商人交互需要玩家碰撞体、Animator 和 Player/Interact 输入。", this);
            enabled = false;
        }
    }

    private void Update()
    {
        if (Time.timeScale <= 0f || !interactAction.WasPressedThisFrame())
            return;

        if (player == null || !player.enabled || !player.gameObject.activeInHierarchy)
            return;

        var bounds = player.bounds;
        Vector3 offset = bounds.center - transform.position;
        if (Mathf.Abs(bounds.min.y - transform.position.y) > maxHeightDifference ||
            offset.x * offset.x + offset.z * offset.z > interactionRadius * interactionRadius)
            return;

        // Ignore presses during the trade and both blends so they cannot queue a second trade.
        if (!animator.IsInTransition(0) && animator.GetCurrentAnimatorStateInfo(0).shortNameHash == Idle)
            animator.SetTrigger(Interact);
    }
}
