using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 第一人称移动：读 PlayerControls 的 Move / Sprint，用 CharacterController 推着走。
/// </summary>
[RequireComponent(typeof(CharacterController))]
[RequireComponent(typeof(PlayerStamina))]
public class PlayerMotor : MonoBehaviour
{
    [Header("引用")]
    [InspectorName("输入资产")]
    [Tooltip("PlayerControls.inputactions，里面有 Move / Look / Sprint 的键盘和手柄绑定。")]
    [SerializeField] private InputActionAsset inputActions;

    [Header("移动参数（单位/秒，按放大后的场景调）")]
    [InspectorName("走路速度")]
    [Tooltip("不按奔跑时的水平速度（单位/秒）。当前角色胶囊高约 50，45 大概相当于正常人走路；嫌慢就往上调。")]
    [SerializeField] private float walkSpeed = 45f;

    [InspectorName("奔跑速度")]
    [Tooltip("按住 Shift（手柄是 RT）时的水平速度（单位/秒），要比走路速度快。")]
    [SerializeField] private float sprintSpeed = 120f;

    [InspectorName("重力")]
    [Tooltip("垂直方向的加速度（单位/秒²）。场景尺寸是放大的，-290 是按角色高 50 换算的；绝对值越大下落越快。")]
    [SerializeField] private float gravity = -290f;

    private CharacterController controller;
    private PlayerStamina stamina;
    private InputAction moveAction;
    private InputAction sprintAction;
    private float verticalVelocity;

    public InputActionAsset InputActions => inputActions;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        stamina = GetComponent<PlayerStamina>();

        if (stamina == null)
            Debug.LogWarning("PlayerMotor：没有 PlayerStamina，奔跑将不会消耗体力。", this);

        if (inputActions == null)
        {
            Debug.LogError("PlayerMotor：没有指定 Input Actions（Assets/Input/PlayerControls.inputactions）", this);
            enabled = false;
            return;
        }

        var gameplay = inputActions.FindActionMap("Gameplay", true);
        moveAction = gameplay.FindAction("Move", true);
        sprintAction = gameplay.FindAction("Sprint", true);
    }

    private void OnEnable()
    {
        if (moveAction == null) return;
        moveAction.Enable();
        sprintAction.Enable();
    }

    private void OnDisable()
    {
        if (moveAction == null) return;
        moveAction.Disable();
        sprintAction.Disable();
    }

    private void Update()
    {
        Vector2 input = moveAction.ReadValue<Vector2>();
        if (input.sqrMagnitude > 0.0001f) InputDeviceTracker.Notify(moveAction);
        if (sprintAction.IsPressed()) InputDeviceTracker.Notify(sprintAction);

        // 手柄摇杆是模拟量，斜着推也是 1；键盘斜着按要避免 √2 倍速
        if (input.sqrMagnitude > 1f) input.Normalize();

        Vector3 direction = transform.right * input.x + transform.forward * input.y;

        bool wantsSprint = sprintAction.IsPressed() && input.sqrMagnitude > 0.01f;
        bool sprinting = false;

        if (wantsSprint)
            sprinting = stamina == null || stamina.TrySprint(Time.deltaTime);

        // 松开奔跑键才回体力：不然体力见底时按住不放会在 0 附近一顿一顿地切跑/走
        if (stamina != null && !wantsSprint)
            stamina.Recover(Time.deltaTime);

        float speed = sprinting ? sprintSpeed : walkSpeed;

        // 贴地时给一点向下速度，不然下坡会一蹦一蹦的
        if (controller.isGrounded && verticalVelocity < 0f)
            verticalVelocity = -2f;

        verticalVelocity += gravity * Time.deltaTime;

        Vector3 velocity = direction * speed + Vector3.up * verticalVelocity;
        controller.Move(velocity * Time.deltaTime);
    }
}
