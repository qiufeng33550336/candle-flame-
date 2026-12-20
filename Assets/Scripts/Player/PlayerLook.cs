using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 第一人称视角：鼠标 / 右摇杆控制。
/// 挂在 Player 根上：水平转 Player，抬头低头转 Main Camera。
/// </summary>
public class PlayerLook : MonoBehaviour
{
    [Header("引用")]
    [InspectorName("输入资产")]
    [Tooltip("留空会从同一个物体上的 PlayerMotor 拿，一般不用手动拖。")]
    [SerializeField] private InputActionAsset inputActions;

    [InspectorName("相机")]
    [Tooltip("抬头低头转的就是这个 Transform。留空会自动找场景里带 MainCamera 标签的相机。")]
    [SerializeField] private Transform cameraTransform;

    [Header("视角参数")]
    [InspectorName("鼠标灵敏度")]
    [Tooltip("鼠标每移动 1 像素转多少度。0.1 就是拖 1000 像素转 100°；觉得甩得快就调小。")]
    [SerializeField] private float mouseSensitivity = 0.1f;

    [InspectorName("手柄视角灵敏度")]
    [Tooltip("右摇杆推满时每秒转多少度（160 就是 1 秒转 160°）。")]
    [SerializeField] private float stickSensitivity = 160f;

    [InspectorName("抬头极限（°）")]
    [Tooltip("俯仰角的下限（负值 = 向上）。-80 即最多能抬头看 80°。")]
    [SerializeField] private float minPitch = -80f;

    [InspectorName("低头极限（°）")]
    [Tooltip("俯仰角的上限（正值 = 向下）。80 即最多能低头看 80°。")]
    [SerializeField] private float maxPitch = 80f;

    private InputAction lookAction;
    private float yaw;
    private float pitch;

    private void Awake()
    {
        if (inputActions == null)
        {
            var motor = GetComponent<PlayerMotor>();
            if (motor != null) inputActions = motor.InputActions;
        }

        if (cameraTransform == null)
        {
            var cam = Camera.main;
            if (cam != null) cameraTransform = cam.transform;
        }

        if (inputActions == null || cameraTransform == null)
        {
            Debug.LogError("PlayerLook：缺 Input Actions 或相机（Camera Transform 可留空，会自动找 Main Camera）", this);
            enabled = false;
            return;
        }

        lookAction = inputActions.FindActionMap("Gameplay", true).FindAction("Look", true);

        SyncViewAngles();
    }

    // Call after a scripted camera move, before look input takes over.
    public void SyncViewAngles()
    {
        if (!cameraTransform) return;
        yaw = transform.eulerAngles.y;
        pitch = cameraTransform.localEulerAngles.x;
        if (pitch > 180f) pitch -= 360f;  // 0..360 换成 -180..180
    }

    private void OnEnable()
    {
        if (lookAction != null) lookAction.Enable();
    }

    private void OnDisable()
    {
        if (lookAction != null) lookAction.Disable();

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void Start()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void Update()
    {
        Vector2 look = lookAction.ReadValue<Vector2>();
        if (look == Vector2.zero) return;

        InputDeviceTracker.Notify(lookAction);

        // 鼠标 delta 是“这一帧移动了多少像素”；摇杆是 0~1 的持续输入，要乘 dt
        bool isGamepad = lookAction.activeControl != null &&
                         lookAction.activeControl.device is Gamepad;
        float sensitivity = isGamepad ? stickSensitivity * Time.deltaTime : mouseSensitivity;

        yaw += look.x * sensitivity;
        pitch -= look.y * sensitivity;
        pitch = Mathf.Clamp(pitch, minPitch, maxPitch);

        transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        cameraTransform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }
}
