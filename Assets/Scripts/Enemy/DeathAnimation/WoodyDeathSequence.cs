using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// 死亡动画 3「人偶之握」——可调用的动画资产。
///
/// 演出流程：
///   1. Woody（Woody (1).fbx）冲到镜头前；
///   2. 双手抓住玩家肩膀（玩家用相机代替，不需要 Player 模型）；
///   3. 一只手保持抓握，另一只手把镜头砸向一边；
///   4. 镜头翻滚倒地，随后黑屏。
///
/// 用法（任选其一）：
///   • 场景里放一个 Resources/WoodyDeathSequence.prefab 的实例，然后
///     GetComponent&lt;WoodyDeathSequence&gt;().Play(相机);
///   • 直接 WoodyDeathSequence.Spawn(相机);（没有实例时会自动从 Resources 生成）
///   • 如果场上已经有敌人，可以 Spawn(相机, 敌人根节点)，用它来演这只人偶。
///   • 怪物抓到玩家时：Spawn(相机, 敌人根节点, true)，从敌人当前站位直接开演，不先瞬移回远处。
///
/// 动画是运行时程序化的（不依赖 Animator 和预先烘焙的 Clip），
/// 所以手能真正对准「当前相机」的肩膀位置，镜头也可以被实时砸飞。
/// </summary>
[AddComponentMenu("CFL/Enemy/Woody Death Sequence")]
[DisallowMultipleComponent]
public class WoodyDeathSequence : MonoBehaviour
{
    /// <summary>Resources 下的预制体名（不要带扩展名）。</summary>
    public const string PrefabResourcePath = "WoodyDeathSequence";

    // ---------------- 引用 ----------------

    [Header("引用")]
    [InspectorName("人偶模型根节点")]
    [Tooltip("Woody (1) 模型的根 Transform。留空会自动在本物体子物体里找第一个 SkinnedMeshRenderer 所属的顶层模型。")]
    [SerializeField] private Transform woodyRoot;

    [InspectorName("目标相机")]
    [Tooltip("要被抓住、砸飞的相机。留空时优先用 Inspector 里拖的，再退到 Camera.main。")]
    [SerializeField] private Camera targetCamera;

    // ---------------- 站位 ----------------

    [Header("站位（按模型高度 / 相机高度自动换算）")]
    [InspectorName("冲刺起点距离（模型高度倍数）")]
    [Tooltip("人偶开局在镜头前方多远开始冲过来。1.7 约等于 1.7 个模型身高。")]
    [Range(0.8f, 3f)]
    [SerializeField] private float approachDistanceFactor = 1.7f;

    [InspectorName("抓肩站位距离（模型高度倍数）")]
    [Tooltip("抓住肩膀时人偶根节点离镜头多远。0.58 约半个身高多一点，脸会凑得很近，但手臂还能伸开。")]
    [Range(0.3f, 0.9f)]
    [SerializeField] private float grabDistanceFactor = 0.58f;

    [InspectorName("前倾角度（度）")]
    [Tooltip("抓肩时整个身体朝镜头前倾的角度。太大手臂会蜷成一团，14 左右脸够近、手臂也伸得开。")]
    [Range(0f, 45f)]
    [SerializeField] private float leanAngle = 14f;

    [InspectorName("镜头转向人偶时间（秒）")]
    [Tooltip("开局玩家如果没看着人偶，镜头会在这么长时间内平滑转向它。")]
    [Range(0f, 0.8f)]
    [SerializeField] private float cameraTurnDuration = 0.35f;

    [InspectorName("抓肩拉近距离（相机高度倍数）")]
    [Tooltip("抓住肩膀后人偶把玩家往自己方向拽的距离。0.12 约 4 个单位。")]
    [Range(0f, 0.3f)]
    [SerializeField] private float cameraPullFactor = 0.12f;

    [InspectorName("肩膀横向偏移（相机高度倍数）")]
    [Tooltip("两只手抓在镜头左右多远处。太大手会跑到画面外，0.18 大约在画面下缘两侧。")]
    [Range(0.05f, 0.5f)]
    [SerializeField] private float shoulderSideFactor = 0.18f;

    [InspectorName("肩膀向下偏移（相机高度倍数）")]
    [Tooltip("手抓在镜头下方多远处。0.10 大约落在画面下三分之一，再高手会跑到画面外。")]
    [Range(0.02f, 0.3f)]
    [SerializeField] private float shoulderDownFactor = 0.10f;

    [InspectorName("肩膀向前偏移（相机高度倍数）")]
    [Tooltip("抓握点放在镜头前方多远，保证手在画面里看得见。")]
    [Range(0.1f, 0.6f)]
    [SerializeField] private float shoulderForwardFactor = 0.3f;

    // ---------------- 时间轴 ----------------

    [Header("时间轴（秒）")]
    [InspectorName("冲过来")]
    [Min(0.05f)]
    [SerializeField] private float approachDuration = 0.55f;

    [InspectorName("伸手抓肩")]
    [Min(0.05f)]
    [SerializeField] private float reachDuration = 0.45f;

    [InspectorName("抓住（含头部贴近）")]
    [Min(0f)]
    [SerializeField] private float holdDuration = 0.8f;

    [InspectorName("抬臂蓄力")]
    [Min(0.05f)]
    [SerializeField] private float windupDuration = 0.3f;

    [InspectorName("挥臂命中")]
    [Tooltip("从蓄力点到镜头另一侧的横扫时间；命中发生在挥到一半时。")]
    [Min(0.05f)]
    [SerializeField] private float swingDuration = 0.2f;

    [InspectorName("镜头翻滚倒地")]
    [Min(0.1f)]
    [SerializeField] private float fallDuration = 1.1f;

    [InspectorName("命中后多久开始黑屏")]
    [Tooltip("从命中算起。0.65 秒时镜头已经快落地，黑屏刚好盖住落地瞬间。")]
    [Min(0f)]
    [SerializeField] private float blackoutDelay = 0.65f;

    [InspectorName("黑屏渐变时间")]
    [Min(0.01f)]
    [SerializeField] private float blackoutFade = 0.45f;

    // ---------------- 挥击 ----------------

    [Header("挥击")]
    [InspectorName("用左手挥击")]
    [Tooltip("人偶面朝玩家时，它的左手在画面右侧。默认从画面右挥到画面左。")]
    [SerializeField] private bool swingWithLeftArm = true;

    [InspectorName("蓄力点横向（相机高度倍数）")]
    [Tooltip("画面右侧为正。0.55 在手的长度范围内；调太大手会够不到，只会被手臂长度限制。")]
    [Range(0.3f, 1.6f)]
    [SerializeField] private float windupSideFactor = 0.55f;

    [InspectorName("蓄力点高度（相机高度倍数）")]
    [Range(-0.5f, 0.6f)]
    [SerializeField] private float windupHeightFactor = 0.18f;

    [InspectorName("蓄力点向前（相机高度倍数）")]
    [Range(0.1f, 1f)]
    [SerializeField] private float windupDepthFactor = 0.35f;

    [InspectorName("挥击终点横向（相机高度倍数）")]
    [Range(0.5f, 1.8f)]
    [SerializeField] private float swingEndSideFactor = 1f;

    [InspectorName("挥击终点高度（相机高度倍数）")]
    [Range(-0.5f, 0.5f)]
    [SerializeField] private float swingEndHeightFactor = -0.1f;

    [InspectorName("挥击终点向前（相机高度倍数）")]
    [Tooltip("比蓄力点更近，保证手从人偶脸前扫过、打在镜头这边。")]
    [Range(0.1f, 1f)]
    [SerializeField] private float swingEndDepthFactor = 0.25f;

    // ---------------- 镜头受击 ----------------

    [Header("镜头受击 / 倒地")]
    [InspectorName("砸向画面右侧")]
    [Tooltip("不勾选时，镜头被砸向画面左侧（和默认从右往左的挥击一致）。")]
    [SerializeField] private bool knockCameraToScreenRight;

    [InspectorName("横向飞出距离（相机高度倍数）")]
    [Range(0.2f, 2f)]
    [SerializeField] private float fallSideFactor = 0.9f;

    [InspectorName("向后飞出距离（相机高度倍数）")]
    [Tooltip("沿镜头反方向（远离人偶）飞出的距离。")]
    [Range(0f, 1f)]
    [SerializeField] private float fallBackFactor = 0.35f;

    [InspectorName("倒地俯角（度）")]
    [Range(0f, 180f)]
    [SerializeField] private float fallPitch = 62f;

    [InspectorName("倒地侧滚角（度）")]
    [Range(0f, 240f)]
    [SerializeField] private float fallRoll = 120f;

    [InspectorName("命中瞬间抖动幅度")]
    [Range(0f, 10f)]
    [SerializeField] private float hitShakeAmplitude = 3f;

    [InspectorName("抓握时抖动幅度")]
    [Range(0f, 5f)]
    [SerializeField] private float gripShakeAmplitude = 1.2f;

    // ---------------- 黑屏 ----------------

    [Header("黑屏")]
    [InspectorName("黑屏颜色")]
    [SerializeField] private Color screenColor = Color.black;

    [InspectorName("UI 排序层")]
    [Tooltip("要比场上其他 UI 高，保证黑屏盖住一切。默认接近最高值。")]
    [Range(0, 32767)]
    [SerializeField] private int screenSortingOrder = 32760;

    // ---------------- 事件 ----------------

    [Header("事件")]
    [InspectorName("命中时")]
    [Tooltip("手打到镜头的瞬间触发，可以在这里播打击音效、震屏等。")]
    [SerializeField] private UnityEvent onImpact;

    [InspectorName("黑屏完成时")]
    [Tooltip("黑屏完全盖住画面后触发，可以在这里接重开/读档等流程。")]
    [SerializeField] private UnityEvent onFinished;

    // ---------------- 运行时状态 ----------------

    private Transform woody;                 // 本次演出使用的人偶根节点
    private Transform builtInWoody;          // 预制体自带的模型（使用外部敌人时会被隐藏）
    private bool usingOverride;              // 是否在用外部传入的人偶
    private bool startFromCurrentPlace;      // 外部敌人已经被抓住：从它当前位置开始演，不瞬移回远处
    private bool hasStarted;
    private bool playing;
    private bool finished;
    private bool impactDone;

    private float elapsed;
    private float noiseSeed;

    // 相机
    private Vector3 camStartPos;
    private Quaternion camStartRot;
    private Vector3 camStartLocalPos;
    private Quaternion camStartLocalRot;
    private CursorLockMode startCursorLock;
    private bool startCursorVisible;

    // 场景尺寸
    private float groundY;
    private float eyeHeight = 34f;
    private float modelHeight = 51f;
    private float stageDistance;
    private float grabDistance;
    private float armReach = 28f;
    private Vector3 cameraFlatForward = Vector3.forward;

    // 动画坐标系（受击前跟随相机，受击后冻结）
    private Vector3 animRight = Vector3.right;
    private Vector3 animUp = Vector3.up;
    private Vector3 animForward = Vector3.forward;

    // 受击 / 倒地
    private Vector3 impactCamPos;
    private Quaternion impactCamRot;
    private Vector3 fallEndPos;
    private Quaternion fallEndRot;

    // 骨骼
    private Transform hips;
    private Transform head;
    private Transform headTop;
    private Transform leftArm;
    private Transform leftForeArm;
    private Transform leftHand;
    private Transform leftHandIndex;
    private Transform rightArm;
    private Transform rightForeArm;
    private Transform rightHand;
    private Transform rightHandIndex;
    private bool hasArms;
    private bool restCached;
    private Transform cachedWoody;
    private readonly Dictionary<Transform, Quaternion> restLocalRotations = new Dictionary<Transform, Quaternion>();
    private readonly List<Transform> boneList = new List<Transform>();

    // 原始姿态 / 被临时禁用的组件
    private Vector3 overrideStartPos;
    private Quaternion overrideStartRot;
    private readonly List<Behaviour> disabledPlayerBehaviours = new List<Behaviour>();
    private readonly List<Behaviour> disabledWoodyBehaviours = new List<Behaviour>();
    private readonly List<CharacterController> disabledWoodyControllers = new List<CharacterController>();

    // 黑屏
    private CanvasGroup blackOverlay;

    // ---------------- 对外属性 ----------------

    /// <summary>是否正在播放。</summary>
    public bool IsPlaying => playing;

    /// <summary>是否已经播到黑屏结束。</summary>
    public bool HasFinished => finished;

    /// <summary>本次演出使用的人偶根节点。</summary>
    public Transform Woody => woody;

    /// <summary>本次演出的目标相机。</summary>
    public Camera TargetCamera => targetCamera;

    /// <summary>黑屏完成事件（也可以在 Inspector 里直接挂）。</summary>
    public UnityEvent OnFinished => onFinished;

    // ---------------- 时间点 ----------------

    private float ReachStart => approachDuration;
    private float HoldStart => approachDuration + reachDuration;
    private float WindupStart => HoldStart + holdDuration;
    private float SwingStart => WindupStart + windupDuration;
    private float ImpactTime => SwingStart + swingDuration * 0.5f;
    private float FallEndTime => ImpactTime + fallDuration;
    private float FinishTime => Mathf.Max(ImpactTime + blackoutDelay + blackoutFade, FallEndTime) + 0.05f;

    // ============================================================
    //  生命周期
    // ============================================================

    private void Awake()
    {
        // 预制体自带的模型在未播放时先藏起来，避免场景里凭空站着一个人偶。
        // 外部传入/外部拖进来的敌人不在这里处理。
        builtInWoody = FindBuiltInWoody();
        if (builtInWoody != null && builtInWoody != transform)
            builtInWoody.gameObject.SetActive(false);
    }

    // ============================================================
    //  静态入口：没有实例时自动从 Resources 生成
    // ============================================================

    /// <summary>
    /// 播放死亡动画。场上已经有 WoodyDeathSequence 实例时直接复用，否则从 Resources 生成一个。
    /// </summary>
    /// <param name="camera">被砸的相机；为空时用 Camera.main。</param>
    /// <param name="woodyOverride">可选：用场上现有的敌人根节点来演（为空则用预制体自带的 Woody 模型）。</param>
    /// <param name="startFromCurrentPosition">
    /// 可选：用外部敌人时，从它当前站位直接开始（抓肩 → 砸镜头），而不是先瞬移回远处再冲过来。
    /// 怪物抓到玩家时传 true。
    /// </param>
    public static WoodyDeathSequence Spawn(Camera camera = null, Transform woodyOverride = null,
        bool startFromCurrentPosition = false)
    {
        var existing = FindObjectOfType<WoodyDeathSequence>(true);
        if (existing != null)
        {
            // 场上已有实例：确保它是激活状态，否则 Update 不会跑
            existing.enabled = true;
            if (!existing.gameObject.activeInHierarchy)
                existing.gameObject.SetActive(true);

            if (!existing.IsPlaying)
                existing.Play(camera, woodyOverride, startFromCurrentPosition);
            return existing;
        }

        var prefab = Resources.Load<WoodyDeathSequence>(PrefabResourcePath);
        if (prefab == null)
        {
            Debug.LogError(
                "[WoodyDeathSequence] 找不到 Resources/" + PrefabResourcePath + ".prefab。\n" +
                "可以先执行菜单 Tools/CFL/Death Animation/Rebuild Woody Death Sequence Prefab 重新生成。");
            return null;
        }

        var instance = Instantiate(prefab);
        instance.name = prefab.name;
        instance.Play(camera, woodyOverride, startFromCurrentPosition);
        return instance;
    }

    // ============================================================
    //  播放 / 重置
    // ============================================================

    /// <summary>开始播放。重复调用会忽略（正在播时）。</summary>
    /// <param name="camera">被砸的相机；为空时用 Inspector 里的目标相机或 Camera.main。</param>
    /// <param name="woodyOverride">可选：用场上现有的敌人根节点来演。</param>
    /// <param name="startFromCurrentPosition">
    /// 可选：用外部敌人时，从它当前站位直接开始，不瞬移回远处。
    /// </param>
    public void Play(Camera camera = null, Transform woodyOverride = null, bool startFromCurrentPosition = false)
    {
        if (playing) return;
        if (hasStarted) ResetSequence();

        targetCamera = camera != null
            ? camera
            : (targetCamera != null ? targetCamera : Camera.main);

        if (targetCamera == null)
        {
            Debug.LogError("[WoodyDeathSequence] 没有可用的相机（目标相机为空，Camera.main 也找不到）。", this);
            return;
        }

        // 人偶：优先用外面传进来的敌人；没有就用在 Inspector 里拖的外部敌人；再没有就用预制体自带的模型
        builtInWoody = FindBuiltInWoody();
        if (woodyOverride == null)
            woodyOverride = FindAssignedExternalWoody();

        usingOverride = woodyOverride != null && woodyOverride != builtInWoody;
        woody = usingOverride ? woodyOverride : builtInWoody;

        // 只有「用场上现有人偶」时从当前位置开始才有意义；
        // 预制体自带的模型在场景原点，还是要走完整的冲过来。
        startFromCurrentPlace = startFromCurrentPosition && usingOverride;

        if (woody == null)
        {
            Debug.LogError("[WoodyDeathSequence] 找不到人偶模型，请把 Woody (1).fbx 作为子物体，或调用 Play(相机, 敌人根节点)。", this);
            return;
        }

        if (usingOverride && builtInWoody != null && builtInWoody != woody)
            builtInWoody.gameObject.SetActive(false);

        woody.gameObject.SetActive(true);

        // 先关掉敌人自身的 AI / Animator / 碰撞，避免和我们写的骨骼动画打架
        DisableWoodyBehaviours();

        // 记录被移动前的状态（外部敌人演出结束后要放回去）
        if (usingOverride)
        {
            overrideStartPos = woody.position;
            overrideStartRot = woody.rotation;
        }

        ResolveBonesAndCacheRest();

        // 相机 / 场景尺寸
        startCursorLock = Cursor.lockState;
        startCursorVisible = Cursor.visible;
        ComputeSceneMetrics();

        // 玩家控制交给演出
        DisablePlayerBehaviours();

        EnsureBlackOverlay();
        SetBlackAlpha(0f);

        // 初始摆位
        PlaceWoodyAtStage();
        UpdateCameraBeforeImpact(0f);
        UpdateAnimationAxesFromCamera();
        UpdateWoodyPose(0f);
        UpdateArms(0f);
        UpdateHead(0f);

        elapsed = 0f;
        impactDone = false;
        finished = false;
        playing = true;
        hasStarted = true;
        noiseSeed = UnityEngine.Random.value * 100f;
    }

    /// <summary>中止演出并恢复相机、玩家控制和所有人偶骨骼。</summary>
    public void ResetSequence()
    {
        if (!hasStarted) return;

        playing = false;
        finished = false;
        impactDone = false;
        elapsed = 0f;

        // 骨骼回正
        foreach (var pair in restLocalRotations)
        {
            if (pair.Key != null)
                pair.Key.localRotation = pair.Value;
        }

        // 相机回位
        if (targetCamera != null)
        {
            targetCamera.transform.localPosition = camStartLocalPos;
            targetCamera.transform.localRotation = camStartLocalRot;
        }

        // 人偶回位 / 隐藏
        if (woody != null)
        {
            if (usingOverride)
            {
                woody.SetPositionAndRotation(overrideStartPos, overrideStartRot);
            }
            else if (woody != transform)
            {
                woody.gameObject.SetActive(false);
            }
        }

        EnableWoodyBehaviours();
        EnablePlayerBehaviours();

        SetBlackAlpha(0f);

        hasStarted = false;
    }

    /// <summary>ResetSequence 的别名，方便外部读起来更清楚。</summary>
    public void CancelAndRestore() => ResetSequence();

    private void OnDestroy()
    {
        // 防止演出途中预制体被销毁后，玩家控制/相机一直停在死亡状态
        if (hasStarted)
            ResetSequence();
    }

    // ============================================================
    //  主循环
    // ============================================================

    private void Update()
    {
        if (!playing) return;

        elapsed += Time.unscaledDeltaTime;

        if (!impactDone && elapsed >= ImpactTime)
        {
            impactDone = true;
            BeginCameraFall();
            if (onImpact != null) onImpact.Invoke();
        }

        if (!impactDone)
        {
            UpdateCameraBeforeImpact(elapsed);
            // 抓握点跟着相机朝向走（受击后冻结，避免手跟着翻滚的镜头乱飞）
            UpdateAnimationAxesFromCamera();
        }

        UpdateWoodyPose(elapsed);
        UpdateArms(elapsed);
        UpdateHead(elapsed);

        if (impactDone)
            UpdateCameraFall(elapsed);

        UpdateBlackout(elapsed);

        if (!finished && elapsed >= FinishTime)
            Finish();
    }

    private void Finish()
    {
        finished = true;
        playing = false;
        SetBlackAlpha(1f);
        if (onFinished != null) onFinished.Invoke();
    }

    // ============================================================
    //  相机：抓握阶段
    // ============================================================

    private void UpdateCameraBeforeImpact(float t)
    {
        Transform cam = targetCamera.transform;

        // 1) 开局把镜头转向人偶（玩家可能正在看别处）
        Vector3 lookPoint = GetWoodyLookPoint();
        Vector3 lookDir = lookPoint - camStartPos;
        if (Vector3.ProjectOnPlane(lookDir, Vector3.up).sqrMagnitude < 0.0001f)
            lookDir = camStartRot * Vector3.forward; // 目标在正上方/下方时防止 LookRotation 抖动
        Quaternion lookRot = Quaternion.LookRotation(lookDir, Vector3.up);
        float turnWeight = EaseSmooth01(t / Mathf.Max(0.01f, cameraTurnDuration));
        Quaternion rot = Quaternion.Slerp(camStartRot, lookRot, turnWeight);

        // 2) 被抓住后往人偶方向拽一点
        float pullWeight = EaseSmooth01(Mathf.InverseLerp(ReachStart, ReachStart + reachDuration * 0.8f, t));
        Vector3 pos = camStartPos + rot * (Vector3.forward * (eyeHeight * cameraPullFactor * pullWeight));

        // 3) 抓握抖动 / 蓄力前的颤抖
        float gripW = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(ReachStart + reachDuration * 0.5f, HoldStart, t));
        float windupW = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(WindupStart - windupDuration * 0.2f, SwingStart, t));
        float shakeAmp = (gripShakeAmplitude * gripW + hitShakeAmplitude * 0.25f * windupW) * (eyeHeight / 34f);

        Vector3 shakeOffset = GetShakeOffset(t, shakeAmp * 0.12f);
        pos += rot * shakeOffset;
        rot *= Quaternion.Euler(shakeOffset.y * 2.2f, shakeOffset.x * 2.2f, shakeOffset.x * 3.2f);

        cam.SetPositionAndRotation(pos, rot);
    }

    // ============================================================
    //  相机：受击 / 倒地
    // ============================================================

    private void BeginCameraFall()
    {
        Transform cam = targetCamera.transform;
        impactCamPos = cam.position;
        impactCamRot = cam.rotation;

        // 命中瞬间先来一记额外的旋转冲击
        int side = knockCameraToScreenRight ? 1 : -1;
        impactCamRot *= Quaternion.Euler(-14f, 18f * side, 32f * side);

        Vector3 flatForward = Vector3.ProjectOnPlane(impactCamRot * Vector3.forward, Vector3.up);
        if (flatForward.sqrMagnitude < 0.0001f)
            flatForward = -cameraFlatForward;
        flatForward.Normalize();

        // 落点：向一侧飞出去，同时远离人偶，最后贴地
        fallEndPos = impactCamPos
                   + cam.right * (side * eyeHeight * fallSideFactor)
                   - flatForward * (eyeHeight * fallBackFactor);
        fallEndPos.y = groundY + Mathf.Max(0.5f, targetCamera.nearClipPlane + 1f);

        // 最终躺在地上的朝向：大幅俯仰 + 侧滚，画面是翻的，随后被黑屏盖掉
        Quaternion level = Quaternion.LookRotation(flatForward, Vector3.up);
        fallEndRot = level * Quaternion.Euler(fallPitch, 0f, -fallRoll * side);
    }

    private void UpdateCameraFall(float t)
    {
        Transform cam = targetCamera.transform;
        float f = Mathf.Clamp01((t - ImpactTime) / Mathf.Max(0.01f, fallDuration));

        // 水平：先快后慢地飞出去
        Vector3 pos = Vector3.Lerp(impactCamPos, fallEndPos, EaseSmooth01(f));

        // 垂直：加速下坠，接近地面时加一点回弹
        float drop = Mathf.Lerp(impactCamPos.y, fallEndPos.y, f * f);
        if (f > 0.82f)
        {
            float bounce = Mathf.Sin((f - 0.82f) / 0.18f * Mathf.PI);
            drop += bounce * eyeHeight * 0.05f;
        }
        pos.y = drop;

        // 翻转：主旋转 + 空中晃一下
        float ease = EaseSmooth01(f);
        Quaternion rot = Quaternion.Slerp(impactCamRot, fallEndRot, ease);
        int side = knockCameraToScreenRight ? 1 : -1;
        float wobble = Mathf.Sin(Mathf.Clamp01(f * 1.35f) * Mathf.PI) * 20f * -side;
        rot = Quaternion.AngleAxis(wobble, rot * Vector3.forward) * rot;

        // 命中抖动快速衰减
        float shake = hitShakeAmplitude * Mathf.Exp(-5.5f * f) * (eyeHeight / 34f);
        Vector3 jitter = GetShakeOffset(t * 1.7f, shake * 0.18f);
        pos += rot * jitter;
        rot *= Quaternion.Euler(jitter.y * 3f, jitter.x * 3f, jitter.x * 5f);

        cam.SetPositionAndRotation(pos, rot);
    }

    // ============================================================
    //  人偶：身体
    // ============================================================

    private void UpdateWoodyPose(float t)
    {
        if (woody == null) return;

        // 冲刺：从远处冲进抓肩距离
        float approachT = Mathf.Clamp01(t / Mathf.Max(0.01f, approachDuration));
        float dist = Mathf.Lerp(stageDistance, grabDistance, EaseOutCubic(approachT));

        // 脚步起伏（只有冲过来时才有）
        float bob = 0f;
        if (t < approachDuration)
            bob = Mathf.Abs(Mathf.Sin(approachT * Mathf.PI * 3f)) * modelHeight * 0.012f;

        // 抓肩后继续往前压
        float leanT = EaseSmooth01(Mathf.InverseLerp(ReachStart, ReachStart + reachDuration, t));
        dist -= modelHeight * 0.025f * leanT;

        // 受击后轻微后坐
        if (t >= ImpactTime)
        {
            float recoil = EaseOutCubic(Mathf.Clamp01((t - ImpactTime) / Mathf.Max(0.01f, fallDuration * 0.5f)));
            dist += modelHeight * 0.03f * recoil;
        }

        Vector3 pos = new Vector3(camStartPos.x, groundY, camStartPos.z) + cameraFlatForward * dist;
        pos.y = groundY + bob;

        // 身体朝向：模型自身 +Z 朝镜头
        Quaternion faceCam = Quaternion.LookRotation(-cameraFlatForward, Vector3.up);

        // 前倾：越抓越往前压
        float lean = leanAngle * leanT;

        // 挥臂时躯干先反拧再甩出去
        float twist = 0f;
        if (t >= WindupStart && t < SwingStart)
        {
            float w = EaseInOut01(Mathf.Clamp01((t - WindupStart) / Mathf.Max(0.01f, windupDuration)));
            twist = Mathf.Lerp(0f, WindupTwist, w);
        }
        else if (t >= SwingStart)
        {
            float w = EaseOutCubic(Mathf.Clamp01((t - SwingStart) / Mathf.Max(0.01f, swingDuration * 2.2f)));
            twist = Mathf.Lerp(WindupTwist, FollowThroughTwist, w);
        }

        // 轻微的呼吸 / 晃动，避免整个人像根木头
        float sway = Mathf.Sin(t * 2.3f) * 1.1f * leanT;

        woody.SetPositionAndRotation(pos, faceCam * Quaternion.Euler(lean, twist, sway));
    }

    private float WindupTwist => swingWithLeftArm ? -14f : 14f;
    private float FollowThroughTwist => swingWithLeftArm ? 20f : -20f;

    /// <summary>开局站位（相机前方远处）。</summary>
    private void PlaceWoodyAtStage()
    {
        if (woody == null) return;
        Vector3 pos = new Vector3(camStartPos.x, groundY, camStartPos.z) + cameraFlatForward * stageDistance;
        woody.SetPositionAndRotation(pos, Quaternion.LookRotation(-cameraFlatForward, Vector3.up));
    }

    // ============================================================
    //  人偶：手臂 IK
    // ============================================================

    private void UpdateArms(float t)
    {
        if (!hasArms || woody == null) return;

        float reachT = EaseSmooth01(Mathf.InverseLerp(ReachStart, ReachStart + reachDuration, t));
        float handGripWeight = reachT;

        // 目标点
        Vector3 grabScreenRight = ShoulderPoint(+1);   // 画面右 = 人偶左手
        Vector3 grabScreenLeft = ShoulderPoint(-1);    // 画面左 = 人偶右手

        Vector3 downLeft = DownHandTarget(leftArm, +1);
        Vector3 downRight = DownHandTarget(rightArm, -1);

        Vector3 leftTarget = Vector3.Lerp(downLeft, grabScreenRight, reachT);
        Vector3 rightTarget = Vector3.Lerp(downRight, grabScreenLeft, reachT);

        // 挥击手臂的蓄力 / 横扫轨迹
        Vector3 windup = CameraLocalPoint(windupSideFactor, windupHeightFactor, windupDepthFactor);
        Vector3 swingEnd = CameraLocalPoint(-swingEndSideFactor, swingEndHeightFactor, swingEndDepthFactor);

        float windT = Mathf.Clamp01((t - WindupStart) / Mathf.Max(0.01f, windupDuration));
        float swingT = Mathf.Clamp01((t - SwingStart) / Mathf.Max(0.01f, swingDuration));

        Vector3 grabTarget = swingWithLeftArm ? grabScreenRight : grabScreenLeft;
        Vector3 downTarget = swingWithLeftArm ? downLeft : downRight;

        // 挥击手臂：只有在蓄力开始之后才覆盖目标。
        // 在此之前两只手都要走「下垂 → 伸到肩膀」的正常轨迹，否则冲过来时一只手会提前伸向镜头。
        if (t >= WindupStart)
        {
            Vector3 swingTarget;
            if (t >= SwingStart + swingDuration)
            {
                // 挥空后收回来
                float retract = EaseSmooth01(Mathf.Clamp01((t - (SwingStart + swingDuration)) / Mathf.Max(0.01f, fallDuration * 0.5f)));
                swingTarget = Vector3.Lerp(swingEnd, downTarget, retract);
            }
            else if (t >= SwingStart)
            {
                // 横向直线扫过镜头（命中在 50% 处，正好经过画面中央）
                swingTarget = Vector3.Lerp(windup, swingEnd, swingT);
            }
            else
            {
                swingTarget = Vector3.Lerp(grabTarget, windup, EaseInOut01(windT));
            }

            if (swingWithLeftArm)
                leftTarget = swingTarget;
            else
                rightTarget = swingTarget;
        }

        // 命中后，另一只手松开
        if (t >= ImpactTime)
        {
            float release = EaseSmooth01(Mathf.Clamp01((t - ImpactTime) / Mathf.Max(0.01f, fallDuration * 0.45f)));
            if (swingWithLeftArm)
                rightTarget = Vector3.Lerp(grabScreenLeft, downRight, release);
            else
                leftTarget = Vector3.Lerp(grabScreenRight, downLeft, release);
        }

        SolveArm(leftArm, leftForeArm, leftHand, leftTarget, +1, handGripWeight);
        SolveArm(rightArm, rightForeArm, rightHand, rightTarget, -1, handGripWeight);
    }

    /// <summary>两只手在画面里的抓握点。</summary>
    private Vector3 ShoulderPoint(int screenSide)
    {
        return targetCamera.transform.position
             + animRight * (screenSide * shoulderSideFactor * eyeHeight)
             + animUp * (-shoulderDownFactor * eyeHeight)
             + animForward * (shoulderForwardFactor * eyeHeight);
    }

    /// <summary>手自然下垂时的目标点（用身体坐标系，跟着人偶动）。</summary>
    private Vector3 DownHandTarget(Transform upperArm, int screenSide)
    {
        if (upperArm == null) return targetCamera.transform.position;

        Vector3 p = upperArm.position;
        p += Vector3.down * (armReach * 0.62f);
        p += animRight * (screenSide * armReach * 0.18f);
        p -= animForward * (armReach * 0.08f); // 稍微放在身体前侧
        return p;
    }

    /// <summary>以「当前相机位置 + 冻结的相机坐标系」换算画面坐标。</summary>
    private Vector3 CameraLocalPoint(float side, float up, float forward)
    {
        return targetCamera.transform.position
             + animRight * (side * eyeHeight)
             + animUp * (up * eyeHeight)
             + animForward * (forward * eyeHeight);
    }

    /// <summary>两骨 IK：把 upper → fore → hand 拉到 target，肘部朝外下方；再把手掌转向玩家。</summary>
    private void SolveArm(Transform upper, Transform fore, Transform hand, Vector3 target, int screenSide, float handGripWeight)
    {
        if (upper == null || fore == null || hand == null) return;

        // 每帧从 rest pose 重新求解，避免上一帧的旋转累积
        RestoreRestRotation(upper);
        RestoreRestRotation(fore);
        RestoreRestRotation(hand);

        Vector3 shoulder = upper.position;
        float l1 = Vector3.Distance(shoulder, fore.position);
        float l2 = Vector3.Distance(fore.position, hand.position);
        if (l1 < 0.0001f || l2 < 0.0001f) return;

        Vector3 toTarget = target - shoulder;
        if (toTarget.sqrMagnitude < 0.000001f)
            toTarget = -animForward;

        float maxReach = Mathf.Max(0.001f, l1 + l2 - 0.01f);
        float d = Mathf.Clamp(toTarget.magnitude, 0.01f, maxReach);
        Vector3 dir = toTarget.normalized;

        // 肘部朝身体外侧 + 下方
        Vector3 pole = animRight * (screenSide * 0.9f) + Vector3.down * 0.7f - animForward * 0.1f;
        Vector3 poleDir = pole - dir * Vector3.Dot(pole, dir);
        if (poleDir.sqrMagnitude < 0.000001f) poleDir = Vector3.down;
        poleDir.Normalize();

        float a = (l1 * l1 - l2 * l2 + d * d) / (2f * d);
        float h = Mathf.Sqrt(Mathf.Max(0f, l1 * l1 - a * a));
        Vector3 elbow = shoulder + dir * a + poleDir * h;

        AimBone(upper, fore, elbow);
        AimBone(fore, hand, target);

        // 手掌：让食指朝镜头内侧扣过去，读起来像「抓住肩膀」，而不是举手
        if (handGripWeight > 0.001f)
        {
            Transform index = screenSide > 0 ? leftHandIndex : rightHandIndex;
            if (index != null)
            {
                Vector3 gripTarget = targetCamera.transform.position
                                   + animRight * (-screenSide * eyeHeight * 0.18f)
                                   + animUp * (-eyeHeight * 0.08f)
                                   + animForward * (eyeHeight * 0.15f);
                AimBone(hand, index, gripTarget, handGripWeight);
            }
        }
    }

    /// <summary>让 bone 指向 target（旋转 bone，使 child 的位置朝 target 移动）。
    /// weight 小于 1 时做部分旋转，避免手掌突然扭过去。</summary>
    private static void AimBone(Transform bone, Transform child, Vector3 target, float weight = 1f)
    {
        if (bone == null || child == null) return;
        Vector3 current = child.position - bone.position;
        Vector3 desired = target - bone.position;
        if (current.sqrMagnitude < 0.000001f || desired.sqrMagnitude < 0.000001f) return;

        Quaternion delta = Quaternion.FromToRotation(current.normalized, desired.normalized);
        if (weight < 1f)
            delta = Quaternion.Slerp(Quaternion.identity, delta, Mathf.Clamp01(weight));
        bone.rotation = delta * bone.rotation;
    }

    // ============================================================
    //  人偶：头
    // ============================================================

    private void UpdateHead(float t)
    {
        if (head == null) return;

        RestoreRestRotation(head);

        // 抓肩开始后，头慢慢转过来盯住镜头；镜头倒地后，头跟着往下看
        float aimWeight = EaseSmooth01(Mathf.InverseLerp(ReachStart, ReachStart + reachDuration * 0.9f, t));
        if (aimWeight <= 0.0001f) return;

        // 挥臂时头猛地一甩，增加木偶的僵硬感
        if (t >= WindupStart && t < SwingStart)
        {
            float w = Mathf.Sin(Mathf.Clamp01((t - WindupStart) / Mathf.Max(0.01f, windupDuration)) * Mathf.PI);
            aimWeight = Mathf.Min(1f, aimWeight + w * 0.35f);
        }

        Vector3 target = targetCamera.transform.position;
        AimHeadAt(target, aimWeight);

        // 歪头
        float tilt = Mathf.Sin(t * 1.7f) * 5f + (t > ImpactTime ? 8f : 0f);
        if (Mathf.Abs(tilt) > 0.01f)
            head.rotation = Quaternion.AngleAxis(tilt, (target - head.position).normalized) * head.rotation;
    }

    private void AimHeadAt(Vector3 target, float weight)
    {
        if (head == null) return;

        // 用「两条手臂的肩关节连线」当头部的右方向，
        // 用头顶末端骨当上方向，估出脸部朝向，再把脸转向镜头。
        Vector3 up = head.up;
        if (headTop != null)
        {
            Vector3 headUp = headTop.position - head.position;
            if (headUp.sqrMagnitude > 0.000001f) up = headUp.normalized;
        }

        Vector3 right = Vector3.zero;
        if (leftArm != null && rightArm != null)
        {
            // 从左手肩关节指向右手肩关节 = 人物的「右」方向
            Vector3 shoulderLine = rightArm.position - leftArm.position;
            if (shoulderLine.sqrMagnitude > 0.000001f) right = shoulderLine.normalized;
        }
        if (right.sqrMagnitude < 0.000001f) right = head.right;

        Vector3 forward = Vector3.Cross(right, up);
        if (forward.sqrMagnitude < 0.000001f) forward = head.forward;
        forward.Normalize();

        Vector3 desired = target - head.position;
        if (desired.sqrMagnitude < 0.000001f) return;
        desired.Normalize();

        Quaternion look = Quaternion.FromToRotation(forward, desired);
        Quaternion partial = Quaternion.Slerp(Quaternion.identity, look, Mathf.Clamp01(weight));
        head.rotation = partial * head.rotation;
    }

    // ============================================================
    //  摆位 / 尺寸计算
    // ============================================================

    private void ComputeSceneMetrics()
    {
        Transform cam = targetCamera.transform;
        camStartPos = cam.position;
        camStartRot = cam.rotation;
        camStartLocalPos = cam.localPosition;
        camStartLocalRot = cam.localRotation;

        // 地面：玩家根节点通常在脚底；再向下打一条射线兜底
        groundY = cam.root.position.y;
        Vector3 rayOrigin = camStartPos + Vector3.up * 1f;
        if (Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit hit, 10000f, ~0, QueryTriggerInteraction.Ignore))
        {
            bool hitPlayer = hit.transform == cam.root || hit.transform.IsChildOf(cam.root);
            if (!hitPlayer)
                groundY = hit.point.y;
        }

        eyeHeight = Mathf.Max(1f, camStartPos.y - groundY);
        modelHeight = Mathf.Max(1f, ComputeModelHeight());
        armReach = ComputeArmReach();

        stageDistance = Mathf.Max(modelHeight * 0.6f, modelHeight * approachDistanceFactor);
        grabDistance = Mathf.Clamp(modelHeight * grabDistanceFactor, modelHeight * 0.25f, stageDistance - modelHeight * 0.1f);

        // 相机水平朝向（人偶站在这个方向上）
        cameraFlatForward = Vector3.ProjectOnPlane(camStartRot * Vector3.forward, Vector3.up);
        if (cameraFlatForward.sqrMagnitude < 0.0001f)
        {
            cameraFlatForward = Vector3.ProjectOnPlane(cam.root.forward, Vector3.up);
            if (cameraFlatForward.sqrMagnitude < 0.0001f)
                cameraFlatForward = Vector3.forward;
        }
        cameraFlatForward.Normalize();

        // 抓到玩家时：人偶已经站在玩家旁边了，直接用它当前所在的方向/距离起手，
        // 不要先瞬移回 approachDistance 再冲一次。
        if (startFromCurrentPlace && woody != null)
        {
            Vector3 flatToWoody = Vector3.ProjectOnPlane(woody.position - camStartPos, Vector3.up);
            if (flatToWoody.sqrMagnitude > 0.0001f)
            {
                cameraFlatForward = flatToWoody.normalized;
                float currentDistance = flatToWoody.magnitude;
                float minStage = grabDistance + modelHeight * 0.02f;
                stageDistance = Mathf.Clamp(currentDistance, minStage, modelHeight * approachDistanceFactor);
            }
        }
    }

    private void UpdateAnimationAxesFromCamera()
    {
        if (targetCamera == null) return;
        animRight = targetCamera.transform.right;
        animUp = targetCamera.transform.up;
        animForward = targetCamera.transform.forward;
    }

    private float ComputeModelHeight()
    {
        // 最稳的估算：头顶末端骨在模型本地空间里的高度（再乘世界缩放）。
        // 这样既不受模型当前摆放位置影响，也不受根节点旋转/前倾影响。
        // 不能直接用 SkinnedMeshRenderer.localBounds * lossyScale：这个 FBX 的
        // localBounds 带着导入时的内部缩放，会算出 6 倍高的错误结果。
        Transform top = headTop != null ? headTop : head;
        if (top != null && woody != null)
        {
            Vector3 topLocal = woody.InverseTransformPoint(top.position);
            float height = Mathf.Abs(topLocal.y) * Mathf.Abs(woody.lossyScale.y);
            if (height > 0.01f && height < 100000f)
                return height;
        }

        // 没有骨骼信息时退回渲染器的世界包围盒
        float rendererHeight = 0f;
        foreach (var r in woody.GetComponentsInChildren<Renderer>(true))
            rendererHeight = Mathf.Max(rendererHeight, r.bounds.size.y);

        if (rendererHeight > 0.01f && rendererHeight < 100000f)
            return rendererHeight;

        return 51f; // 项目里 Woody 按 28 倍缩放后的近似身高
    }

    private float ComputeArmReach()
    {
        float reach = 0f;
        reach = Mathf.Max(reach, ArmLength(leftArm, leftForeArm, leftHand));
        reach = Mathf.Max(reach, ArmLength(rightArm, rightForeArm, rightHand));
        if (reach < 0.01f) reach = modelHeight * 0.55f;
        return reach;
    }

    private static float ArmLength(Transform upper, Transform fore, Transform hand)
    {
        if (upper == null || fore == null || hand == null) return 0f;
        return Vector3.Distance(upper.position, fore.position) + Vector3.Distance(fore.position, hand.position);
    }

    // ============================================================
    //  骨骼查找 / 缓存
    // ============================================================

    private Transform FindBuiltInWoody()
    {
        // 1) 预制体里已经拖好的引用（必须是本预制体/场景物体自己的子级）
        if (woodyRoot != null && (woodyRoot == transform || woodyRoot.IsChildOf(transform)))
            return woodyRoot;

        // 2) 找 SkinnedMeshRenderer，往上找到本物体的直接子级
        var smr = GetComponentInChildren<SkinnedMeshRenderer>(true);
        if (smr == null) return null;

        Transform t = smr.transform;
        while (t.parent != null && t.parent != transform)
            t = t.parent;

        return t;
    }

    /// <summary>Inspector 里拖进来的外部敌人（不是预制体子物体）。</summary>
    private Transform FindAssignedExternalWoody()
    {
        if (woodyRoot != null && woodyRoot != transform && !woodyRoot.IsChildOf(transform))
            return woodyRoot;
        return null;
    }

    private void ResolveBonesAndCacheRest()
    {
        boneList.Clear();
        foreach (var t in woody.GetComponentsInChildren<Transform>(true))
        {
            if (t != null && !boneList.Contains(t))
                boneList.Add(t);
        }
        foreach (var smr in woody.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (smr.bones == null) continue;
            foreach (var b in smr.bones)
            {
                if (b != null && !boneList.Contains(b))
                    boneList.Add(b);
            }
        }

        hips = FindBone("Hips");
        head = FindBone("Head");
        headTop = FindBone("HeadTop_End");
        leftArm = FindBone("LeftArm");
        leftForeArm = FindBone("LeftForeArm");
        leftHand = FindBone("LeftHand");
        leftHandIndex = FindBone("LeftHandIndex1");
        rightArm = FindBone("RightArm");
        rightForeArm = FindBone("RightForeArm");
        rightHand = FindBone("RightHand");
        rightHandIndex = FindBone("RightHandIndex1");

        hasArms = leftArm != null && leftForeArm != null && leftHand != null
               && rightArm != null && rightForeArm != null && rightHand != null;

        if (!hasArms)
        {
            Debug.LogWarning("[WoodyDeathSequence] 没有找齐 Mixamo 手臂骨骼（LeftArm/ForeArm/Hand 等），手臂动画不会生效。", this);
        }

        // 绑定姿势只缓存一次（切换人偶时会重新缓存）
        if (!restCached || cachedWoody != woody)
        {
            restLocalRotations.Clear();
            RememberRest(leftArm);
            RememberRest(leftForeArm);
            RememberRest(leftHand);
            RememberRest(rightArm);
            RememberRest(rightForeArm);
            RememberRest(rightHand);
            RememberRest(head);
            if (hips != null) RememberRest(hips);
            cachedWoody = woody;
            restCached = true;
        }
    }

    private Transform FindBone(string shortName)
    {
        string fullName = "mixamorig:" + shortName;

        // 精确匹配 mixamorig: 前缀
        foreach (var b in boneList)
        {
            if (b != null && string.Equals(b.name, fullName, StringComparison.OrdinalIgnoreCase))
                return b;
        }

        // 兼容去前缀 / 其他命名
        foreach (var b in boneList)
        {
            if (b != null && b.name.EndsWith(shortName, StringComparison.OrdinalIgnoreCase))
                return b;
        }

        return null;
    }

    private void RememberRest(Transform t)
    {
        if (t != null && !restLocalRotations.ContainsKey(t))
            restLocalRotations[t] = t.localRotation;
    }

    private void RestoreRestRotation(Transform t)
    {
        if (t != null && restLocalRotations.TryGetValue(t, out Quaternion q))
            t.localRotation = q;
    }

    // ============================================================
    //  玩家 / 人偶组件临时开关
    // ============================================================

    private void DisablePlayerBehaviours()
    {
        disabledPlayerBehaviours.Clear();
        if (targetCamera == null) return;

        Transform root = targetCamera.transform.root;
        foreach (var mb in root.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (mb == this || mb == null) continue;

            string typeName = mb.GetType().Name;
            if (typeName == "PlayerLook" || typeName == "PlayerMotor" || typeName == "PlayerInteraction")
            {
                if (mb.enabled)
                {
                    disabledPlayerBehaviours.Add(mb);
                    mb.enabled = false;
                }
            }
        }

        // PlayerLook.OnDisable 会把鼠标解锁；把玩家原本的鼠标状态顶回来
        Cursor.lockState = startCursorLock;
        Cursor.visible = startCursorVisible;
    }

    private void EnablePlayerBehaviours()
    {
        foreach (var mb in disabledPlayerBehaviours)
        {
            if (mb != null) mb.enabled = true;
        }
        disabledPlayerBehaviours.Clear();

        Cursor.lockState = startCursorLock;
        Cursor.visible = startCursorVisible;
    }

    private void DisableWoodyBehaviours()
    {
        disabledWoodyBehaviours.Clear();
        disabledWoodyControllers.Clear();
        if (woody == null) return;

        foreach (var mb in woody.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (mb == null || mb == this) continue;

            string typeName = mb.GetType().Name;
            bool isEnemyLogic = typeName == "Enemy_"
                             || typeName == "Enemy_Move"
                             || typeName == "Enemy_Animation"
                             || typeName == "MoveState"
                             || typeName == "StayState";

            if (isEnemyLogic)
            {
                if (mb.enabled)
                {
                    disabledWoodyBehaviours.Add(mb);
                    mb.enabled = false;
                }
            }
        }

        // Animator 不是 MonoBehaviour，单独关掉（它会覆盖我们写的骨骼旋转）
        foreach (var animator in woody.GetComponentsInChildren<Animator>(true))
        {
            if (animator != null && animator.enabled)
            {
                disabledWoodyBehaviours.Add(animator);
                animator.enabled = false;
            }
        }

        foreach (var cc in woody.GetComponentsInChildren<CharacterController>(true))
        {
            if (cc != null && cc.enabled)
            {
                disabledWoodyControllers.Add(cc);
                cc.enabled = false;
            }
        }
    }

    private void EnableWoodyBehaviours()
    {
        foreach (var mb in disabledWoodyBehaviours)
        {
            if (mb != null) mb.enabled = true;
        }
        disabledWoodyBehaviours.Clear();

        foreach (var cc in disabledWoodyControllers)
        {
            if (cc != null) cc.enabled = true;
        }
        disabledWoodyControllers.Clear();
    }

    // ============================================================
    //  黑屏
    // ============================================================

    private void EnsureBlackOverlay()
    {
        if (blackOverlay != null) return;

        // 运行时生成一个 ScreenSpaceOverlay 黑幕，不依赖场景里预摆 UI。
        var canvasGo = new GameObject("WoodyDeath_BlackScreen");
        canvasGo.transform.SetParent(transform, false);

        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = screenSortingOrder;

        blackOverlay = canvasGo.AddComponent<CanvasGroup>();
        blackOverlay.alpha = 0f;
        blackOverlay.interactable = false;
        blackOverlay.blocksRaycasts = false;

        var imageGo = new GameObject("Black");
        imageGo.transform.SetParent(canvasGo.transform, false);

        var image = imageGo.AddComponent<Image>();
        image.color = screenColor;
        image.raycastTarget = false;

        var rt = image.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = Vector2.zero;
    }

    private void SetBlackAlpha(float alpha)
    {
        if (blackOverlay != null)
            blackOverlay.alpha = Mathf.Clamp01(alpha);
    }

    private void UpdateBlackout(float t)
    {
        float start = ImpactTime + blackoutDelay;
        if (t < start) return;

        float a = Mathf.InverseLerp(start, start + Mathf.Max(0.01f, blackoutFade), t);
        SetBlackAlpha(EaseSmooth01(a));
    }

    // ============================================================
    //  工具
    // ============================================================

    private Vector3 GetWoodyLookPoint()
    {
        // 瞄准脸部中间略上一点：head 骨骼在颅底，直接看它会让人偶的头被切在画面顶部
        if (head != null)
            return head.position + Vector3.up * (modelHeight * 0.06f);
        if (woody != null) return woody.position + Vector3.up * (modelHeight * 0.85f);
        return camStartPos + cameraFlatForward * 50f;
    }

    private Vector3 GetShakeOffset(float time, float amplitude)
    {
        float t = time + noiseSeed;
        float x = Mathf.PerlinNoise(t * 17f, 0.13f) - 0.5f;
        float y = Mathf.PerlinNoise(0.37f, t * 19f) - 0.5f;
        return new Vector3(x, y, 0f) * (amplitude * 2f);
    }

    private static float EaseSmooth01(float t)
    {
        t = Mathf.Clamp01(t);
        return t * t * (3f - 2f * t);
    }

    private static float EaseOutCubic(float t)
    {
        t = Mathf.Clamp01(t);
        float inv = 1f - t;
        return 1f - inv * inv * inv;
    }

    private static float EaseInOut01(float t)
    {
        t = Mathf.Clamp01(t);
        return t < 0.5f
            ? 4f * t * t * t
            : 1f - Mathf.Pow(-2f * t + 2f, 3f) * 0.5f;
    }

    // ============================================================
    //  Inspector 右键预览（Play 模式）
    // ============================================================

    [ContextMenu("预览死亡动画（Play 模式）")]
    private void PreviewInPlayMode()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[WoodyDeathSequence] 请先进入 Play 模式，再右键这个组件选择预览。", this);
            return;
        }

        Play(Camera.main);
    }
}