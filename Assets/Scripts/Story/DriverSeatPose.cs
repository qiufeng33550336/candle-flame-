using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 司机（Man in Coat，Mixamo 骨架）的坐姿：
///   • 坐在驾驶座上，躯干微微前倾面向方向盘；
///   • 双臂用两骨 IK 把两只手放到方向盘轮缘上（左手在左上、右手在右上）；
///   • 大腿前伸、膝盖弯曲，双腿自然窝在驾驶位；
///   • 头转向副驾驶（lookTarget，一般是玩家相机）。
///
/// 组件挂载在 Driver 根物体上，运行时 / 编辑模式下都会应用同一套姿势；
/// 骨骼静止姿势在布置场景时由 CFLCarEndingSetup 提前序列化进组件，
/// 这样即使场景保存的是坐姿，再次打开也能准确从 T-pose 还原后重新摆姿势。
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public class DriverSeatPose : MonoBehaviour
{
    private const string BonePrefix = "mixamorig:";

    [Header("引用")]
    [InspectorName("司机模型根节点（Man in Coat）")]
    [SerializeField] private Transform modelRoot;

    [InspectorName("方向盘")]
    [Tooltip("留空会按名字在场景里找 *Steering_Wheel*。")]
    [SerializeField] private Transform steeringWheel;

    [InspectorName("头的朝向目标（副驾驶 / 相机）")]
    [Tooltip("留空会找 Main Camera。")]
    [SerializeField] private Transform lookTarget;

    [Header("躯干")]
    [InspectorName("前倾角度（度）")]
    [Tooltip("分摊到 Spine / Spine1 / Spine2 三节上。")]
    [SerializeField] private float torsoLean = 16f;

    [InspectorName("胯部后仰（度）")]
    [SerializeField] private float hipRecline = 2f;

    [Header("头部")]
    [InspectorName("最大转头角度（度）")]
    [SerializeField] private float maxHeadYaw = 72f;

    [InspectorName("低头补偿（度）")]
    [SerializeField] private float headPitchBias = 0f;

    [InspectorName("脖子分担比例")]
    [Range(0f, 0.8f)]
    [SerializeField] private float neckShare = 0.35f;

    [Header("腿部")]
    [InspectorName("大腿抬起角度（度）")]
    [Tooltip("绕左右轴从自然下垂转向前方。")]
    [SerializeField] private float thighAngle = 82f;

    [InspectorName("膝盖弯曲角度（度）")]
    [SerializeField] private float kneeAngle = 90f;

    [InspectorName("大腿外撇角度（度）")]
    [SerializeField] private float legSplay = 6f;

    [InspectorName("脚掌补偿角度（度）")]
    [Tooltip("让脚掌尽量放平。")]
    [SerializeField] private float footPitch = -18f;

    [Header("双手扶方向盘")]
    [InspectorName("轮缘半径（场景单位）")]
    [SerializeField] private float rimRadius = 11.5f;

    [InspectorName("左手在轮缘上的角度（度）")]
    [Tooltip("0 = 右侧，90 = 正上方，180 = 左侧。")]
    [SerializeField] private float leftHandAngle = 142f;

    [InspectorName("右手在轮缘上的角度（度）")]
    [SerializeField] private float rightHandAngle = 38f;

    [InspectorName("手掌往司机方向缩（场景单位）")]
    [SerializeField] private float handBackOffset = 4f;

    [InspectorName("双手高度偏移（场景单位）")]
    [SerializeField] private float handHeightOffset = 0f;

    [InspectorName("手肘朝向")]
    [Tooltip("手肘大概往哪边拐：向下、略向外。")]
    [SerializeField] private Vector3 elbowHint = new Vector3(0f, -1f, -0.15f);

    [InspectorName("手指弯曲角度（度）")]
    [SerializeField] private float fingerCurl = 32f;

    [Header("运行时微动")]
    [InspectorName("呼吸幅度（度）")]
    [SerializeField] private float breathAmplitude = 0.7f;

    [InspectorName("呼吸频率")]
    [SerializeField] private float breathSpeed = 1.35f;

    [InspectorName("说话时点头幅度（度）")]
    [SerializeField] private float talkNodAmplitude = 1.6f;

    // ---- 预先序列化的静止姿势 ----
    [HideInInspector] [SerializeField] private string[] restBoneNames;
    [HideInInspector] [SerializeField] private Quaternion[] restBoneRotations;
    [HideInInspector] [SerializeField] private Vector3 restHipsLocalPosition;
    [HideInInspector] [SerializeField] private bool restCaptured;

    private readonly Dictionary<string, Transform> bones = new Dictionary<string, Transform>();
    private Transform hips, spine, spine1, spine2, neck, head;
    private Transform leftShoulder, leftArm, leftForeArm, leftHand;
    private Transform rightShoulder, rightArm, rightForeArm, rightHand;
    private Transform leftUpLeg, leftLeg, leftFoot, rightUpLeg, rightLeg, rightFoot;
    private readonly List<Transform> fingerBones = new List<Transform>();

    private bool bonesResolved;
    private Quaternion posedSpine2Rot, posedHeadRot, posedNeckRot;
    private bool hasPosedRotations;
    private float talkAmount;
    private float talkTarget;

    private void OnEnable()
    {
        ResolveBones();
        ApplyPose();
    }

    private void Start()
    {
        ApplyPose();
    }

    private void OnValidate()
    {
        if (!isActiveAndEnabled) return;
        if (!bonesResolved) ResolveBones();
        ApplyPose();
    }

    /// <summary>布置场景时调用：把当前（T-pose）骨骼本地旋转记下来，之后可反复还原再摆姿势。</summary>
    public void CaptureRestPose()
    {
        ResolveBones();
        if (modelRoot == null) return;
        var names = new List<string>();
        var rots = new List<Quaternion>();
        foreach (var t in modelRoot.GetComponentsInChildren<Transform>(true))
        {
            if (!t.name.StartsWith(BonePrefix)) continue;
            names.Add(ShortName(t.name));
            rots.Add(t.localRotation);
        }
        restBoneNames = names.ToArray();
        restBoneRotations = rots.ToArray();
        if (hips != null) restHipsLocalPosition = hips.localPosition;
        restCaptured = true;
    }

    public bool RestCaptured => restCaptured;
    public void SetLookTarget(Transform target) { lookTarget = target; }
    public void SetModelRoot(Transform root) { modelRoot = root; bonesResolved = false; }
    public void SetSteeringWheel(Transform wheel) { steeringWheel = wheel; }

    /// <summary>
    /// 说话时让司机有点头动作（幅度不大）。
    /// </summary>
    public void SetTalking(bool talking, float weight = 1f)
    {
        talkTarget = talking ? Mathf.Clamp01(weight) : 0f;
    }

    [ContextMenu("重新应用坐姿")]
    public void ApplyPose()
    {
        if (modelRoot == null) return;
        if (!bonesResolved) ResolveBones();
        if (hips == null) return;

        if (!restCaptured || restBoneNames == null || restBoneNames.Length == 0)
            CaptureRestPose();

        // 1) 还原到静止姿势（T-pose）
        RestoreRestPose();
        // 2) 根据骨骼和方向盘重新计算姿势
        if (!bonesResolved) ResolveBones();

        Vector3 right = transform.right;
        Vector3 up = transform.up;
        Vector3 forward = transform.forward;

        // ---- 躯干 ----
        RotateWorld(hips, right, -hipRecline);
        float each = torsoLean / 3f;
        RotateWorld(spine, right, each + 4f);
        RotateWorld(spine1, right, each);
        RotateWorld(spine2, right, each);

        // ---- 腿 ----
        PoseLeg(leftUpLeg, leftLeg, leftFoot, true, right, up, forward);
        PoseLeg(rightUpLeg, rightLeg, rightFoot, false, right, up, forward);

        // ---- 头转向副驾驶 ----
        AimHead(right, up, forward);

        // ---- 双手扶方向盘（放在最后，基于上面已摆好的肩膀位置做 IK）----
        if (steeringWheel != null)
        {
            Vector3 wheelCenter = steeringWheel.position;
            // 方向盘中心如果有渲染器就用渲染器包围盒中心，更准一点
            Renderer wr = steeringWheel.GetComponent<Renderer>();
            if (wr == null) wr = steeringWheel.GetComponentInChildren<Renderer>();
            if (wr != null) wheelCenter = wr.bounds.center;

            Vector3 wheelBack = -forward;
            Vector3 leftTarget = wheelCenter + right * (Mathf.Cos(leftHandAngle * Mathf.Deg2Rad) * rimRadius)
                                              + up * (Mathf.Sin(leftHandAngle * Mathf.Deg2Rad) * rimRadius + handHeightOffset)
                                              + wheelBack * handBackOffset;
            Vector3 rightTarget = wheelCenter + right * (Mathf.Cos(rightHandAngle * Mathf.Deg2Rad) * rimRadius)
                                                + up * (Mathf.Sin(rightHandAngle * Mathf.Deg2Rad) * rimRadius + handHeightOffset)
                                                + wheelBack * handBackOffset;

            SolveTwoBoneArm(leftShoulder, leftArm, leftForeArm, leftHand, leftTarget, right, up, forward, -1f);
            SolveTwoBoneArm(rightShoulder, rightArm, rightForeArm, rightHand, rightTarget, right, up, forward, 1f);
            CurlFingers();
        }

        posedSpine2Rot = spine2.rotation;
        posedHeadRot = head.rotation;
        posedNeckRot = neck.rotation;
        hasPosedRotations = true;
    }

    private void LateUpdate()
    {
        if (!Application.isPlaying || !hasPosedRotations || modelRoot == null) return;
        talkAmount = Mathf.MoveTowards(talkAmount, talkTarget, Time.deltaTime * 4f);
        float t = Time.time;
        float breath = Mathf.Sin(t * breathSpeed) * breathAmplitude;
        float nod = Mathf.Sin(t * 5.2f) * talkNodAmplitude * talkAmount;
        Vector3 right = transform.right;
        spine2.rotation = Quaternion.AngleAxis(breath, right) * posedSpine2Rot;
        neck.rotation = Quaternion.AngleAxis(nod * 0.4f, right) * posedNeckRot;
        head.rotation = Quaternion.AngleAxis(breath * 0.5f + nod * 0.6f, right) * posedHeadRot;
    }

    private void ResolveBones()
    {
        bones.Clear();
        fingerBones.Clear();
        if (modelRoot == null)
        {
            // 自己身上找第一个带 mixamorig 骨骼的子物体
            modelRoot = transform;
            Transform found = null;
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith(BonePrefix + "Hips")) { found = t; break; }
            if (found != null) modelRoot = found.root;
        }
        if (modelRoot == null) return;

        foreach (var t in modelRoot.GetComponentsInChildren<Transform>(true))
        {
            if (!t.name.StartsWith(BonePrefix)) continue;
            string key = ShortName(t.name);
            if (!bones.ContainsKey(key)) bones[key] = t;
            if (key.Contains("Hand") && (key.Contains("Thumb") || key.Contains("Index") || key.Contains("Middle") || key.Contains("Ring") || key.Contains("Pinky")) && !key.EndsWith("Hand"))
                fingerBones.Add(t);
        }

        hips = Get("Hips");
        spine = Get("Spine");
        spine1 = Get("Spine1");
        spine2 = Get("Spine2");
        neck = Get("Neck");
        head = Get("Head");
        leftShoulder = Get("LeftShoulder");
        leftArm = Get("LeftArm");
        leftForeArm = Get("LeftForeArm");
        leftHand = Get("LeftHand");
        rightShoulder = Get("RightShoulder");
        rightArm = Get("RightArm");
        rightForeArm = Get("RightForeArm");
        rightHand = Get("RightHand");
        leftUpLeg = Get("LeftUpLeg");
        leftLeg = Get("LeftLeg");
        leftFoot = Get("LeftFoot");
        rightUpLeg = Get("RightUpLeg");
        rightLeg = Get("RightLeg");
        rightFoot = Get("RightFoot");

        if (steeringWheel == null)
        {
            foreach (var r in FindObjectsOfType<Renderer>(true))
                if (r.name.Contains("Steering_Wheel")) { steeringWheel = r.transform; break; }
        }
        if (lookTarget == null && Camera.main != null) lookTarget = Camera.main.transform;

        bonesResolved = hips != null;
    }

    private Transform Get(string shortName)
    {
        return bones.TryGetValue(shortName, out var t) ? t : null;
    }

    private static string ShortName(string name)
    {
        return name.StartsWith(BonePrefix) ? name.Substring(BonePrefix.Length) : name;
    }

    private void RestoreRestPose()
    {
        if (restCaptured && restBoneNames != null && restBoneRotations != null && restBoneNames.Length == restBoneRotations.Length)
        {
            for (int i = 0; i < restBoneNames.Length; i++)
            {
                if (bones.TryGetValue(restBoneNames[i], out var bone) && bone != null)
                    bone.localRotation = restBoneRotations[i];
            }
            if (hips != null) hips.localPosition = restHipsLocalPosition;
        }
    }

    private static void RotateWorld(Transform bone, Vector3 axis, float degrees)
    {
        if (bone == null || Mathf.Abs(degrees) < 0.0001f) return;
        bone.rotation = Quaternion.AngleAxis(degrees, axis) * bone.rotation;
    }

    private void PoseLeg(Transform upLeg, Transform leg, Transform foot, bool isLeft, Vector3 right, Vector3 up, Vector3 forward)
    {
        if (upLeg == null) return;
        float splay = (isLeft ? -1f : 1f) * legSplay;
        // 大腿：向下（-Y）→ 向前（+Z）。绕 +right 正角度让 +Z 转向 -Y，所以这里用负角度。
        RotateWorld(upLeg, right, -thighAngle);
        RotateWorld(upLeg, up, splay);
        // 膝盖弯曲：小腿从大腿方向转向下。
        RotateWorld(leg, right, kneeAngle);
        // 脚掌尽量放平
        RotateWorld(foot, right, footPitch);
    }

    private void AimHead(Vector3 right, Vector3 up, Vector3 forward)
    {
        if (head == null || neck == null) return;
        Vector3 targetPos = lookTarget != null ? lookTarget.position : head.position + forward * 100f;
        Vector3 dir = targetPos - head.position;
        if (dir.sqrMagnitude < 0.0001f) return;
        dir.Normalize();
        float yaw = Mathf.Atan2(Vector3.Dot(dir, right), Vector3.Dot(dir, forward)) * Mathf.Rad2Deg;
        float pitch = -Mathf.Asin(Mathf.Clamp(dir.y, -1f, 1f)) * Mathf.Rad2Deg + headPitchBias;
        yaw = Mathf.Clamp(yaw, -maxHeadYaw, maxHeadYaw);
        RotateWorld(neck, up, yaw * neckShare);
        RotateWorld(neck, right, pitch * neckShare);
        RotateWorld(head, up, yaw * (1f - neckShare));
        RotateWorld(head, right, pitch * (1f - neckShare));
    }

    private void SolveTwoBoneArm(Transform shoulder, Transform upper, Transform fore, Transform hand,
        Vector3 target, Vector3 right, Vector3 up, Vector3 forward, float sideSign)
    {
        if (upper == null || fore == null || hand == null) return;

        Vector3 s = upper.position;
        float l1 = Vector3.Distance(upper.position, fore.position);
        float l2 = Vector3.Distance(fore.position, hand.position);
        if (l1 < 0.001f || l2 < 0.001f) return;

        Vector3 toTarget = target - s;
        float dist = toTarget.magnitude;
        if (dist < 0.001f) return;
        float minReach = Mathf.Abs(l1 - l2) + 0.01f;
        float maxReach = l1 + l2 - 0.01f;
        float clamped = Mathf.Clamp(dist, minReach, maxReach);
        Vector3 dir = toTarget / dist;
        Vector3 clampedTarget = s + dir * clamped;

        float a = (l1 * l1 - l2 * l2 + clamped * clamped) / (2f * clamped);
        float h = Mathf.Sqrt(Mathf.Max(0f, l1 * l1 - a * a));
        Vector3 hint = right * (sideSign * 0.35f) + up * elbowHint.y + forward * elbowHint.z + up * 0.1f;
        Vector3 perp = Vector3.ProjectOnPlane(hint - dir * Vector3.Dot(hint, dir), dir);
        if (perp.sqrMagnitude < 0.0001f) perp = Vector3.ProjectOnPlane(-up, dir);
        perp.Normalize();
        Vector3 elbow = s + dir * a + perp * h;

        // 上臂对准手肘
        Vector3 curUpper = (fore.position - upper.position).normalized;
        Vector3 wantUpper = (elbow - upper.position).normalized;
        if (wantUpper.sqrMagnitude > 0.0001f)
            upper.rotation = Quaternion.FromToRotation(curUpper, wantUpper) * upper.rotation;

        // 前臂对准目标
        Vector3 curFore = (hand.position - fore.position).normalized;
        Vector3 wantFore = (clampedTarget - fore.position).normalized;
        if (wantFore.sqrMagnitude > 0.0001f)
            fore.rotation = Quaternion.FromToRotation(curFore, wantFore) * fore.rotation;
    }

    private void CurlFingers()
    {
        if (fingerCurl <= 0.01f) return;
        // 手指沿本地 +Y 伸出，绕本地 X 弯曲（Mixamo 手指骨的标准朝向）。
        foreach (var f in fingerBones)
        {
            if (f == null) continue;
            f.localRotation = f.localRotation * Quaternion.Euler(fingerCurl * 0.55f, 0f, 0f);
        }
    }
}
