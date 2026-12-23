using UnityEngine;

/// <summary>
/// 敌人头部动画：Stay 状态时头缓慢转向玩家（只转头部，身体不动）；
/// 切回 Move 状态后头平滑回正。程序化转动，不依赖 Animator。
/// </summary>
public class Enemy_Animation : MonoBehaviour
{
    [Header("引用")]
    [InspectorName("头部")]
    [Tooltip("会朝玩家转的头部 Transform（只转它，身体不动）。留空会自动在子物体里找名字带 Head 的。")]
    [SerializeField] private Transform headTransform;

    [InspectorName("目标（玩家）")]
    [Tooltip("留空会自动找 Tag 为 Player 的物体。")]
    [SerializeField] private Transform target;

    [Header("转头参数")]
    [InspectorName("转头速度（度/秒）")]
    [Tooltip("看向玩家时头转得多快；越小转得越慢。60 就是 1 秒转 60°。")]
    [Min(0f)]
    [SerializeField] private float headTurnSpeed = 45f;

    [InspectorName("回正速度（度/秒）")]
    [Tooltip("玩家移开视角后，头回到中立朝向的速度。")]
    [Min(0f)]
    [SerializeField] private float headResetSpeed = 120f;

    [InspectorName("左右最大转角（度）")]
    [Tooltip("头相对身体最多能左右转多少度，超出的部分不再转（像人偶脖子扭不到背后）。")]
    [Range(0f, 180f)]
    [SerializeField] private float maxHeadYaw = 75f;

    [InspectorName("上下最大转角（度）")]
    [Tooltip("头最多抬/低多少度。")]
    [Range(0f, 90f)]
    [SerializeField] private float maxHeadPitch = 25f;

    [InspectorName("玩家瞄准点偏移")]
    [Tooltip("玩家根物体不一定是眼睛位置时，用它微调看向的位置（世界坐标偏移）。")]
    [SerializeField] private Vector3 targetOffset;

    private Quaternion neutralLocalRotation;
    private bool warnedMissingHead;

    private void Awake()
    {
        if (headTransform == null) headTransform = FindHead(transform);

        if (target == null)
        {
            var player = GameObject.FindGameObjectWithTag("Player");
            if (player != null) target = player.transform;
        }

        if (headTransform != null)
            neutralLocalRotation = headTransform.localRotation;
        else if (!warnedMissingHead)
        {
            warnedMissingHead = true;
            Debug.LogWarning("Enemy_Animation：没有找到头部 Transform（可以手动拖到 Head Transform，或让子物体名字里带 Head），头部转向不会生效。", this);
        }
    }

    /// <summary>核心函数：头缓慢转向玩家（Stay 状态每帧调用）。</summary>
    public void EnemyRotateHead()
    {
        //调用敌人头部转向玩家的动画。
        if (headTransform == null || target == null) return;

        Vector3 aimPoint = target.position + targetOffset;

        // 在敌人身体（根物体）坐标系里算朝向：人偶骨骼的父级（脖子）本身是带倾角的，
        // 直接按父级坐标系转，头会歪着转、俯仰也不准。用旋转而不是 InverseTransformDirection，
        // 避免根物体非等比缩放时方向被拉歪。
        Vector3 localDirection = Quaternion.Inverse(transform.rotation) * (aimPoint - headTransform.position);
        if (localDirection.sqrMagnitude <= 0.0001f) return;

        // 水平转角（yaw）：绕身体上方轴
        Vector3 flat = new Vector3(localDirection.x, 0f, localDirection.z);
        float yaw = flat.sqrMagnitude > 0.0001f
            ? Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg
            : 0f;

        // 垂直转角（pitch）：抬头为负的 X 旋转
        float pitch = -Mathf.Asin(Mathf.Clamp(localDirection.normalized.y, -1f, 1f)) * Mathf.Rad2Deg;

        yaw = Mathf.Clamp(yaw, -maxHeadYaw, maxHeadYaw);
        pitch = Mathf.Clamp(pitch, -maxHeadPitch, maxHeadPitch);

        // 在敌人身体坐标系里叠加转头，再换算回骨骼父级（脖子）的局部空间
        Quaternion bodyDelta = transform.rotation * Quaternion.Euler(pitch, yaw, 0f) * Quaternion.Inverse(transform.rotation);
        Quaternion parentRotation = headTransform.parent != null ? headTransform.parent.rotation : transform.rotation;
        Quaternion parentLocalDelta = Quaternion.Inverse(parentRotation) * bodyDelta * parentRotation;
        Quaternion targetLocal = parentLocalDelta * neutralLocalRotation;

        headTransform.localRotation = Quaternion.RotateTowards(headTransform.localRotation, targetLocal, headTurnSpeed * Time.deltaTime);
    }

    /// <summary>头平滑回到中立朝向（Move 状态每帧调用）。</summary>
    public void ResetHead()
    {
        if (headTransform == null) return;
        headTransform.localRotation = Quaternion.RotateTowards(headTransform.localRotation, neutralLocalRotation, headResetSpeed * Time.deltaTime);
    }

    /// <summary>
    /// 切换模型后重新绑定头部骨骼：只在 modelRoot 这一个模型下找骨头，
    /// 避免找到另一个已隐藏模型的骨骼，同时记录新模型的中立头部朝向。
    /// </summary>
    public void RefreshHead(Transform modelRoot)
    {
        Transform searchRoot = modelRoot != null ? modelRoot : transform;
        headTransform = FindHead(searchRoot);
        if (headTransform != null)
        {
            neutralLocalRotation = headTransform.localRotation;
            warnedMissingHead = false;
        }
        else if (!warnedMissingHead)
        {
            warnedMissingHead = true;
            Debug.LogWarning("Enemy_Animation：换模型后没有找到头部 Transform（模型需要包含名字带 Head 的骨骼），头部转向不会生效。", this);
        }
    }

    private static Transform FindHead(Transform root)
    {
        // 优先在 SkinnedMeshRenderer 的骨骼里找：人偶模型自带 Mixamo 骨骼，
        // 同时还有一批 Ctrl_* 控制骨骼（在 Unity 里不驱动网格），
        // 所以要优先选真正带蒙皮权重的 mixamorig:Head，而不是 Ctrl_Head_111。
        foreach (var renderer in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (renderer.bones == null) continue;
            Transform fallback = null;
            foreach (var bone in renderer.bones)
            {
                if (bone == null) continue;
                string boneName = bone.name;
                if (boneName.IndexOf("head", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (boneName.IndexOf("end", System.StringComparison.OrdinalIgnoreCase) >= 0) continue; // 跳过 HeadTop_End 这类末端骨骼
                if (boneName.IndexOf("mixamorig", System.StringComparison.OrdinalIgnoreCase) >= 0) return bone;
                if (fallback == null) fallback = bone;
            }
            if (fallback != null) return fallback;
        }

        // 没有蒙皮骨骼时（比如换成没绑骨的模型），退回按名字找
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t == root) continue;
            if (t.name.IndexOf("head", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return t;
        }
        return null;
    }
}
