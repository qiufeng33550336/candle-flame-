using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 玩家交互检测：从视线相机中心发一条射线，在最大交互距离内找可交互物。
/// 有目标时 CurrentInteractable 给 InteractionPromptUI 显示提示；
/// 按交互键（键盘 F / 手柄 A）触发目标的 OnInteract()。
/// 思路从 PAW 的 PlayerInteraction 搬来，改成 Input System，并去掉 PAW 的地铁乘客专属软登记。
/// </summary>
public class PlayerInteraction : MonoBehaviour
{
    [Header("引用")]
    [InspectorName("输入资产")]
    [Tooltip("PlayerControls.inputactions，里面有 Interact（键盘 F / 手柄 A）。")]
    [SerializeField] private InputActionAsset inputActions;

    [InspectorName("视线相机")]
    [Tooltip("从它沿屏幕中心发射线。留空会自动找 Main Camera。")]
    [SerializeField] private Transform viewTransform;

    [Header("交互参数")]
    [InspectorName("最大交互距离")]
    [Tooltip("从相机沿视线向前最多探多远（场景单位）。按角色胶囊高 50 的比例，80 大概相当于现实里 2.7 米。")]
    [Min(0.1f)]
    [SerializeField] private float maxInteractionDistance = 80f;

    [InspectorName("可交互物层")]
    [Tooltip("射线只检测这些层。默认 Everything。")]
    [SerializeField] private LayerMask interactableLayers = ~0;

    /// <summary>剧情演出时置 true：不检测、不响应交互，提示也会消失。</summary>
    public static bool InteractionLocked;

    private InputAction interactAction;
    private IInteractable currentInteractable;

    /// <summary>当前正对着的可交互物，没有就是 null。提示 UI 读它。</summary>
    public IInteractable CurrentInteractable => currentInteractable;

    public float MaxInteractionDistance => maxInteractionDistance;

    private static readonly List<MonoBehaviour> candidateBuffer = new List<MonoBehaviour>();

    private void Awake()
    {
        if (viewTransform == null)
        {
            var cam = Camera.main;
            if (cam != null) viewTransform = cam.transform;
        }

        if (viewTransform == null)
        {
            Debug.LogError("PlayerInteraction：找不到主相机。", this);
            enabled = false;
            return;
        }

        if (inputActions == null)
        {
            Debug.LogError("PlayerInteraction：没有指定 Input Actions（Assets/Input/PlayerControls.inputactions）", this);
            enabled = false;
            return;
        }

        interactAction = inputActions.FindActionMap("Gameplay", true).FindAction("Interact", true);
    }

    private void OnEnable()
    {
        if (interactAction != null) interactAction.Enable();
    }

    private void OnDisable()
    {
        if (interactAction != null) interactAction.Disable();
        currentInteractable = null;
    }

    private void Update()
    {
        if (interactAction == null) return;

        if (InteractionLocked)
        {
            currentInteractable = null;
            return;
        }

        currentInteractable = DetectInteractable();

        bool interacted = interactAction.WasPerformedThisFrame();
        if (interacted) InputDeviceTracker.Notify(interactAction);

        if (currentInteractable != null && interacted)
            currentInteractable.OnInteract();
    }

    private IInteractable DetectInteractable()
    {
        Vector3 origin = viewTransform.position;
        Vector3 direction = viewTransform.forward;

        if (!Physics.Raycast(origin, direction, out RaycastHit hit,
                maxInteractionDistance, interactableLayers, QueryTriggerInteraction.Collide))
            return null;

        // 别让玩家自己的碰撞体把射线挡住
        if (hit.collider.transform == transform || hit.collider.transform.IsChildOf(transform))
            return null;

        return SelectInteractable(hit.collider);
    }

    /// <summary>
    /// 同一个碰撞体对应的父链上可能挂着多个可交互组件，
    /// 挑一个启用、可交互、优先级最高的。
    /// </summary>
    private static IInteractable SelectInteractable(Collider hitCollider)
    {
        candidateBuffer.Clear();
        hitCollider.GetComponentsInParent(true, candidateBuffer);

        IInteractable best = null;
        int bestPriority = int.MinValue;

        foreach (var candidate in candidateBuffer)
        {
            if (candidate == null || !candidate.isActiveAndEnabled) continue;
            if (!(candidate is IInteractable interactable)) continue;
            if (!interactable.IsInteractable) continue;

            if (interactable.InteractPriority > bestPriority)
            {
                bestPriority = interactable.InteractPriority;
                best = interactable;
            }
        }

        return best;
    }
}
