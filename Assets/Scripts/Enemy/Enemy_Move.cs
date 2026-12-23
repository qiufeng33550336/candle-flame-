using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// 敌人移动与「玩家是否看向敌人」的检测。
/// 由 MoveState / StayState 每帧调用 Move()：按距离在 fastSpeed / lowSpeed 之间选目标速度，
/// curSpeed 平滑加减速（加速 2 秒内、减速 1 秒内）。
/// 追玩家时通过 Enemy_Navigation 的运行时 NavMesh 求路径，沿路点绕过墙等障碍物；
/// 寻路不可用或没路时自动退回原来的直线追击。
/// 移动时由 PlayMoveSound() 播放木头关节声，3D 音源远小近大做距离提示。
/// </summary>
public class Enemy_Move : MonoBehaviour
{
    ///引用
    [Header("引用")]
    [InspectorName("目标（玩家）")]
    [Tooltip("留空会自动找 Tag 为 Player 的物体；Enemy_ 找到后也会同步过来。")]
    [SerializeField] private Transform target;

    [InspectorName("角色控制器")]
    [Tooltip("留空会自动找同一个物体上的 CharacterController。没有的话只改 Transform 位置（不处理碰撞和重力）。")]
    [SerializeField] private CharacterController controller;

    [InspectorName("移动音源")]
    [Tooltip("留空会自动找同一个物体上的 AudioSource，没有就自动加一个（3D 音源）。")]
    [SerializeField] private AudioSource moveAudioSource;

    ///变量
    ///
    //速度相关
    [Header("速度（场景单位/秒）")]
    [InspectorName("当前速度")]
    [Tooltip("运行时平滑变化后的实际速度，Inspector 里只读参考。")]
    [SerializeField] private float curSpeed;

    [InspectorName("目标速度")]
    [Tooltip("运行时想要达到的速度，Inspector 里只读参考。")]
    [SerializeField] private float tarSpeed;

    [InspectorName("快速速度（远离玩家）")]
    [Tooltip("远离玩家时的速度：要比玩家走路快，比玩家奔跑慢。场景里 PlayerMotor 的 walkSpeed 是 60，sprintSpeed 是 120。")]
    [SerializeField] private float fastSpeed = 90f;

    [InspectorName("慢速速度（离玩家较近）")]
    [Tooltip("离玩家较近时的速度：和玩家走路速度相同。场景里 PlayerMotor 的 walkSpeed 是 60。")]
    [SerializeField] private float lowSpeed = 60f;

    [Header("加减速")]
    [InspectorName("加速时间（秒）")]
    [Tooltip("从 0 加到最高速要多少秒。策划要求 2 秒内完成。")]
    [Min(0.01f)]
    [SerializeField] private float accelerateTime = 2f;

    [InspectorName("减速时间（秒）")]
    [Tooltip("从最高速减到 0 要多少秒。策划要求 1 秒内完成。")]
    [Min(0.01f)]
    [SerializeField] private float decelerateTime = 1f;

    [Header("移动")]
    [InspectorName("贴近玩家的停止距离")]
    [Tooltip("离玩家小于等于这个距离就不再往前走，避免和玩家重叠。0 表示一直走到和玩家重合。")]
    [Min(0f)]
    [SerializeField] private float stopDistance = 30f;

    [InspectorName("重力")]
    [Tooltip("有 CharacterController 时垂直方向的加速度（场景尺寸放大了，和玩家一样 -290）。")]
    [SerializeField] private float gravity = -290f;

    [InspectorName("身体转向速度（度/秒）")]
    [Tooltip("移动时身体平滑转向玩家的速度。停下后身体不再转，只由 Enemy_Animation 转头部。")]
    [SerializeField] private float bodyTurnSpeed = 180f;

    [Header("寻路（绕过障碍物）")]
    [InspectorName("启用寻路")]
    [Tooltip("勾选后运行时自动烘焙一块 NavMesh，按路径绕开墙等障碍物追玩家；取消勾选就退回直线追击。")]
    [SerializeField] private bool usePathfinding = true;

    [InspectorName("重新寻路间隔（秒）")]
    [Tooltip("每隔多少秒重新算一次到玩家的路径，玩家移动时也能及时跟上。")]
    [Min(0.02f)]
    [SerializeField] private float repathInterval = 0.2f;

    [InspectorName("路点到达距离")]
    [Tooltip("离当前路点多近就算到达、切到下一个路点。太小容易贴着墙走，太大可能抄近道撞墙。")]
    [Min(0.5f)]
    [SerializeField] private float waypointReachDistance = 14f;

    [InspectorName("寻路代理半径余量")]
    [Tooltip("烘焙 NavMesh 用的代理半径 = 角色控制器半径 + 这个余量，让路径离墙远一点，避免擦墙卡住。")]
    [Min(0f)]
    [SerializeField] private float pathAgentRadiusMargin = 3f;

    [InspectorName("寻路体素大小")]
    [Tooltip("NavMesh 体素大小：越小路径越精细但烘焙越慢。场景放大了，默认 5 足够。")]
    [Min(0.5f)]
    [SerializeField] private float pathVoxelSize = 5f;

    [Header("视野检测（玩家看向敌人）")]
    [InspectorName("最远视距")]
    [Tooltip("玩家在多少距离以内看到敌人才算「看向它」（场景单位）。小于等于 0 表示不限距离。")]
    [SerializeField] private float viewMaxDistance = 1500f;

    [InspectorName("视线遮挡检测")]
    [Tooltip("勾选后，玩家相机和敌人中间被墙等挡住就不算看到。")]
    [SerializeField] private bool checkOcclusion = true;

    [InspectorName("遮挡检测层")]
    [Tooltip("做视线遮挡检测的层。默认 Everything。")]
    [SerializeField] private LayerMask viewOccluderLayers = ~0;

    [InspectorName("检测点高度偏移")]
    [Tooltip("敌人没有碰撞体时，以 敌人位置 + 这个高度 作为被看的点（场景放大了，25 大概到身体中间）。")]
    [SerializeField] private float viewPointHeight = 25f;

    [Header("移动音效")]
    [InspectorName("快速移动关节声")]
    [Tooltip("远离玩家快速走时的木头关节咔哒声。")]
    [SerializeField] private AudioClip fastStepClip;

    [InspectorName("慢速移动关节声")]
    [Tooltip("离玩家较近缓慢走时的木头关节声。两个 Clip 都没填就不会出声。")]
    [SerializeField] private AudioClip lowStepClip;

    [InspectorName("慢速时间隔（秒）")]
    [Tooltip("慢速移动时每两声之间的间隔；速度快时按比例缩短。")]
    [Min(0.01f)]
    [SerializeField] private float stepInterval = 0.5f;

    [InspectorName("音高范围")]
    [Tooltip("x = 最慢时的音高，y = 最快时的音高；每一声在范围里随机取，听起来不机械重复。")]
    [SerializeField] private Vector2 stepPitchRange = new Vector2(0.92f, 1.08f);

    [InspectorName("声音最近距离")]
    [Tooltip("小于这个距离音量最大（AudioSource.minDistance，场景单位）。")]
    [Min(0f)]
    [SerializeField] private float soundMinDistance = 60f;

    [InspectorName("声音最远距离")]
    [Tooltip("超过这个距离就听不到（AudioSource.maxDistance），用来做距离提示。")]
    [Min(0.01f)]
    [SerializeField] private float soundMaxDistance = 1400f;

    private const float MoveSoundMinSpeed = 1f;
    private const int MaxPathCorners = 64;
    private const float PathOriginTeleportDistance = 60f;
    private const float PathTargetMovedDistance = 40f;

    private Enemy_ enemy;
    private Camera playerCamera;
    private Transform viewTransform;
    private IPlayerViewDetector playerViewDetector;
    private float verticalVelocity;
    private float stepTimer;

    // 寻路
    private NavMeshPath navPath;
    private Vector3[] pathCorners;
    private int pathCornerCount;
    private int pathCornerIndex;
    private float repathTimer;
    private Vector3 lastPathOrigin;
    private Vector3 lastPathTarget;
    private int lastPathVersion;
    private bool hasPath;

    /// <summary>当前实际移动速度。</summary>
    public float CurrentSpeed => curSpeed;

    /// <summary>当前目标速度。</summary>
    public float TargetSpeed => tarSpeed;

    private void Awake()
    {
        enemy = GetComponent<Enemy_>();
        if (controller == null) controller = GetComponent<CharacterController>();

        if (target == null)
        {
            var player = GameObject.FindGameObjectWithTag("Player");
            if (player != null) target = player.transform;
        }

        ResolvePlayerView();
        SetupAudio();

        // 每次进入 Play 都从静止开始加速
        curSpeed = 0f;
        tarSpeed = 0f;
        verticalVelocity = 0f;
        stepTimer = 0f;

        navPath = new NavMeshPath();
        pathCorners = new Vector3[MaxPathCorners];
        pathCornerCount = 0;
        pathCornerIndex = 0;
        repathTimer = 0f;
        hasPath = false;
    }

    private void Start()
    {
        // 场景里的物体都加载完后再烘焙 NavMesh（寻路不可用时 Move 会自动退回直线追击）
        EnsureNavigationReady();
    }

    /// <summary>由 Enemy_ 调用，把玩家引用同步进来。</summary>
    public void SetTarget(Transform newTarget)
    {
        target = newTarget;
        ResolvePlayerView();
    }

    /// <summary>设置目标速度（StayState.Enter 用来把 tarSpeed 设为 0）。</summary>
    public void SetTargetSpeed(float speed)
    {
        tarSpeed = Mathf.Max(0f, speed);
    }

    /// <summary>核心函数</summary>
    public void Move()
    {
        //让敌人以 target 为目标进行移动，移动速度使用curSpeed
        ChangeEnemySpeed();

        if (curSpeed <= 0.001f || target == null)
        {
            ApplyGravityOnly();
            return;
        }

        Vector3 toTarget = target.position - transform.position;
        toTarget.y = 0f;
        float distance = toTarget.magnitude;

        if (distance <= stopDistance)
        {
            ApplyGravityOnly();
            return;
        }

        // 有路径就朝下一个路点走（绕过障碍物），没有就朝玩家直线走
        Vector3 direction = GetMoveDirection(toTarget / distance);

        // 移动时身体平滑朝向实际前进方向；停下后不转身体，交给头部转向
        Quaternion lookRotation = Quaternion.LookRotation(direction, Vector3.up);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, lookRotation, bodyTurnSpeed * Time.deltaTime);

        Vector3 horizontalMove = direction * curSpeed * Time.deltaTime;

        if (controller != null && controller.enabled)
        {
            if (controller.isGrounded && verticalVelocity < 0f)
                verticalVelocity = -2f;
            verticalVelocity += gravity * Time.deltaTime;

            controller.Move(horizontalMove + Vector3.up * (verticalVelocity * Time.deltaTime));
        }
        else
        {
            transform.position += horizontalMove;
        }
    }

    /// <summary>功能函数</summary>
    private float Dis_Enemy_Player()
    {
        if (target == null) return 0f;
        //返回玩家和敌人之间的距离平方。
        return (target.position - transform.position).sqrMagnitude;
    }

    public void ChangeEnenyTargetSpeed()
    {
        //判断当前玩家和敌人的距离平方是否大于disThrehold_squ，如果大于就用 fastSpeed，如果小于就用 lowSpeed。
        if (target == null)
        {
            tarSpeed = 0f;
            return;
        }

        float thresholdSqu = enemy != null ? enemy.DisThresholdSqu : 0f;
        tarSpeed = Dis_Enemy_Player() > thresholdSqu ? fastSpeed : lowSpeed;
    }

    public void ChangeEnemySpeed()
    {
        //检测当前的 target speed 和 current speed 是否相同。如果不相同，则平滑转换。注意速度要平滑转变.加速是在 2 秒内完成。减速要在 1 秒内完成。
        if (Mathf.Approximately(curSpeed, tarSpeed))
        {
            curSpeed = tarSpeed;
            return;
        }

        if (curSpeed < tarSpeed)
        {
            // 加速：用「0 加满到最高速所需的总时间」换算每秒能加多少，保证 acceleratorTime 内加满
            float topSpeed = Mathf.Max(fastSpeed, lowSpeed, tarSpeed);
            float accelRate = topSpeed / Mathf.Max(0.01f, accelerateTime);
            curSpeed = Mathf.MoveTowards(curSpeed, tarSpeed, accelRate * Time.deltaTime);
        }
        else
        {
            // 减速：无论当前多快，保证 decelerateTime 内能减到 0
            float topSpeed = Mathf.Max(fastSpeed, lowSpeed, curSpeed);
            float decelRate = topSpeed / Mathf.Max(0.01f, decelerateTime);
            curSpeed = Mathf.MoveTowards(curSpeed, tarSpeed, decelRate * Time.deltaTime);
        }
    }

    /// <summary>
    /// 拿到这一帧的移动方向：优先沿 NavMesh 路径的下一个路点走，绕开障碍物；
    /// 寻路不可用、没找到路或已经走完所有路点时退回 directDirection（朝玩家直线）。
    /// </summary>
    private Vector3 GetMoveDirection(Vector3 directDirection)
    {
        if (!usePathfinding || target == null)
            return directDirection;

        if (!EnsureNavigationReady())
            return directDirection;

        UpdatePathIfNeeded();
        if (!hasPath || pathCornerCount <= 1)
            return directDirection;

        Vector3 position = transform.position;
        while (pathCornerIndex < pathCornerCount)
        {
            Vector3 toCorner = pathCorners[pathCornerIndex] - position;
            toCorner.y = 0f;

            if (toCorner.sqrMagnitude <= waypointReachDistance * waypointReachDistance)
            {
                pathCornerIndex++;
                continue;
            }

            return toCorner.normalized;
        }

        return directDirection;
    }

    private bool EnsureNavigationReady()
    {
        if (!usePathfinding || target == null) return false;

        float radius = controller != null ? controller.radius : 12.5f;
        float height = controller != null ? controller.height : 50f;
        float climb = controller != null ? controller.stepOffset : 5f;
        float slope = controller != null ? controller.slopeLimit : 45f;

        Enemy_Navigation.AgentParams p = new Enemy_Navigation.AgentParams
        {
            radius = radius + pathAgentRadiusMargin,
            height = height + 2f,
            climb = climb,
            slope = slope,
            voxelSize = pathVoxelSize
        };
        return Enemy_Navigation.EnsureReady(transform.position, target.position, p);
    }

    private void UpdatePathIfNeeded()
    {
        Vector3 position = transform.position;
        Vector3 targetPosition = target.position;

        repathTimer -= Time.deltaTime;
        bool needRepath = !hasPath
            || repathTimer <= 0f
            || lastPathVersion != Enemy_Navigation.Version
            || (position - lastPathOrigin).sqrMagnitude > PathOriginTeleportDistance * PathOriginTeleportDistance
            || (targetPosition - lastPathTarget).sqrMagnitude > PathTargetMovedDistance * PathTargetMovedDistance;

        if (needRepath)
            RecalculatePath();
    }

    private void RecalculatePath()
    {
        repathTimer = repathInterval;
        lastPathOrigin = transform.position;
        lastPathTarget = target.position;
        lastPathVersion = Enemy_Navigation.Version;

        hasPath = false;
        pathCornerCount = 0;
        pathCornerIndex = 0;

        if (navPath == null) navPath = new NavMeshPath();
        if (pathCorners == null) pathCorners = new Vector3[MaxPathCorners];

        float sampleDistance = controller != null ? Mathf.Max(40f, controller.radius * 4f) : 50f;
        int count;
        if (!Enemy_Navigation.TryCalculatePath(transform.position, target.position, navPath, pathCorners, out count, sampleDistance))
            return;

        pathCornerCount = Mathf.Min(count, pathCorners.Length);
        pathCornerIndex = 1; // corner[0] 是寻路起点本身，直接从第一个拐点开始走
        if (pathCornerIndex >= pathCornerCount)
        {
            pathCornerCount = 0;
            pathCornerIndex = 0;
            return;
        }

        hasPath = true;
    }

    /// <summary>
    /// 敌人当前位置是否在玩家视野（扇形）内。
    /// 玩家侧如果以后有实现 IPlayerViewDetector 的扇形检测组件，优先用它的结果；
    /// 没有就用自己的备用检测：玩家相机视锥角度 + 距离 + 视线遮挡。
    /// </summary>
    public bool Is_In_PlayerView()
    {
        if (target == null) return false;

        Vector3 enemyPoint = GetViewPoint();

        if (playerViewDetector != null)
            return playerViewDetector.IsInView(enemyPoint);

        if (viewTransform == null) return false;

        Vector3 origin = viewTransform.position;
        Vector3 toEnemy = enemyPoint - origin;
        float sqrDistance = toEnemy.sqrMagnitude;
        if (sqrDistance <= 0.0001f) return true;
        if (viewMaxDistance > 0f && sqrDistance > viewMaxDistance * viewMaxDistance) return false;

        // 扇形判断：把方向转到相机本地坐标（z 为相机正前方），看水平/垂直偏角是否在视锥张角内
        Vector3 localDir = viewTransform.InverseTransformDirection(toEnemy / Mathf.Sqrt(sqrDistance));
        if (localDir.z <= 0f) return false;   // 在身后

        float yaw = Mathf.Atan2(localDir.x, localDir.z) * Mathf.Rad2Deg;
        float pitch = Mathf.Asin(Mathf.Clamp(localDir.y, -1f, 1f)) * Mathf.Rad2Deg;

        float halfVertical;
        if (playerCamera != null)
            halfVertical = playerCamera.fieldOfView * 0.5f;
        else
            halfVertical = 30f;   // 没有 Camera 组件时的默认垂直半角（约 60° FOV）

        float aspect = playerCamera != null ? playerCamera.aspect : (16f / 9f);
        float halfHorizontal = Mathf.Atan(Mathf.Tan(halfVertical * Mathf.Deg2Rad) * aspect) * Mathf.Rad2Deg;

        if (Mathf.Abs(yaw) > halfHorizontal) return false;
        if (Mathf.Abs(pitch) > halfVertical) return false;

        // 视线遮挡：中间被别的碰撞体挡住就不算看到
        if (checkOcclusion)
        {
            if (Physics.Linecast(origin, enemyPoint, out RaycastHit hit, viewOccluderLayers, QueryTriggerInteraction.Ignore))
            {
                bool hitSelf = hit.transform == transform || hit.transform.IsChildOf(transform);
                bool hitPlayer = hit.transform == target || hit.transform.IsChildOf(target);
                if (!hitSelf && !hitPlayer)
                    return false;
            }
        }

        return true;
    }

    public void PlayMoveSound()
    {
        //根据敌人的移动状态，播放不同的移动音效。
        if (moveAudioSource == null) return;

        // 完全停下就把节拍归零，下次起步立刻响
        if (curSpeed < MoveSoundMinSpeed)
        {
            stepTimer = 0f;
            return;
        }

        stepTimer -= Time.deltaTime;
        if (stepTimer > 0f) return;

        bool fastMove = curSpeed > (lowSpeed + fastSpeed) * 0.5f;
        AudioClip clip = fastMove ? fastStepClip : lowStepClip;
        if (clip == null) clip = fastMove ? lowStepClip : fastStepClip;
        if (clip == null) return;

        float topSpeed = Mathf.Max(fastSpeed, lowSpeed, 0.01f);
        float speedT = Mathf.Clamp01(curSpeed / topSpeed);

        // 速度快 -> 咔哒更密、音高更高；速度慢 -> 间隔长、音低沉
        float interval = stepInterval * Mathf.Clamp(lowSpeed / Mathf.Max(curSpeed, 0.01f), 0.3f, 1.5f);
        moveAudioSource.pitch = Mathf.Lerp(stepPitchRange.x, stepPitchRange.y, speedT);
        moveAudioSource.PlayOneShot(clip);

        stepTimer = interval;
    }

    private void ResolvePlayerView()
    {
        playerCamera = null;
        viewTransform = null;
        playerViewDetector = null;

        if (target == null) return;

        playerCamera = target.GetComponentInChildren<Camera>(true);
        if (playerCamera != null) viewTransform = playerCamera.transform;

        // 玩家侧如果实现了扇形检测接口，优先用它的结果
        foreach (var behaviour in target.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (behaviour is IPlayerViewDetector detector)
            {
                playerViewDetector = detector;
                break;
            }
        }

        if (viewTransform == null)
        {
            var cam = Camera.main;
            if (cam != null)
            {
                playerCamera = cam;
                viewTransform = cam.transform;
            }
        }
    }

    private void SetupAudio()
    {
        if (moveAudioSource == null) moveAudioSource = GetComponent<AudioSource>();
        if (moveAudioSource == null) moveAudioSource = gameObject.AddComponent<AudioSource>();

        moveAudioSource.playOnAwake = false;
        moveAudioSource.loop = false;
        moveAudioSource.spatialBlend = 1f;   // 3D 音源：音量随距离衰减，做距离提示
        moveAudioSource.rolloffMode = AudioRolloffMode.Linear;
        moveAudioSource.minDistance = soundMinDistance;
        moveAudioSource.maxDistance = Mathf.Max(soundMinDistance, soundMaxDistance);
    }

    /// <summary>被看的检测点：优先用碰撞体中心（身体中间），没有碰撞体就用自身位置向上偏移。</summary>
    private Vector3 GetViewPoint()
    {
        if (controller != null && controller.enabled)
            return controller.bounds.center;

        var col = GetComponentInChildren<Collider>();
        if (col != null)
            return col.bounds.center;

        return transform.position + Vector3.up * viewPointHeight;
    }

    private void ApplyGravityOnly()
    {
        if (controller == null || !controller.enabled) return;

        if (controller.isGrounded && verticalVelocity < 0f)
            verticalVelocity = -2f;
        verticalVelocity += gravity * Time.deltaTime;
        controller.Move(Vector3.up * (verticalVelocity * Time.deltaTime));
    }
}
