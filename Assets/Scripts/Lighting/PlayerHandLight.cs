using UnityEngine;

/// <summary>
/// 玩家身上的点光源。听 PlayerItemController 的 ActiveLightSourceChanged：
/// 只要手上还有生效的光源就开灯（点燃的火柴切物品后仍算换手拿着），到期或熄灭就关。
/// 火柴和蜡烛用不同的灯光档；只在状态翻转时切一个灯光，不做每帧扫描。
/// </summary>
public class PlayerHandLight : MonoBehaviour
{
    [Header("引用")]
    [InspectorName("光源")]
    [Tooltip("留空会在 Player 身上找 Light，再找不到才自动创建名为 Hand Light 的子物体。")]
    [SerializeField] private Light handLight;

    [InspectorName("物品状态组件（留空会自动找）")]
    [SerializeField] private PlayerItemController itemController;

    [Header("蜡烛光参数（较亮、照射较远的一档）")]
    [InspectorName("烛光光色")]
    [SerializeField] private Color lightColor = new Color(1f, 0.78f, 0.52f, 1f);

    [InspectorName("烛光强度")]
    [Min(0f)]
    [SerializeField] private float intensity = 4f;

    [InspectorName("烛光照亮半径")]
    [Tooltip("3 米按现在放大的场景换算约 90 个场景单位。")]
    [Min(0.1f)]
    [SerializeField] private float range = 90f;

    [Header("火柴光参数（小火，只照亮身边一小圈）")]
    [InspectorName("火柴光色")]
    [SerializeField] private Color matchLightColor = new Color(1f, 0.62f, 0.28f, 1f);

    [InspectorName("火柴强度")]
    [Min(0f)]
    [SerializeField] private float matchIntensity = 0.9f;

    [InspectorName("火柴照亮半径")]
    [Tooltip("大约 1.8 米，明显小于蜡烛的半径；可在 Inspector 调。")]
    [Min(0.1f)]
    [SerializeField] private float matchRange = 55f;

    [InspectorName("火柴可见度倍率")]
    [Tooltip("场景里存的火柴基础值偏暗，先乘这个倍率让开局能看清；想用原始数值就设成 1。")]
    [Range(1f, 3f)]
    [SerializeField] private float matchVisibilityBoost = 2f;

    [InspectorName("手上偏移（本地坐标）")]
    [Tooltip("只对 Hand Light 子物体生效；如果 Light 直接挂在 Player 根上，不会去动 Player 的位置。")]
    [SerializeField] private Vector3 localOffset = new Vector3(10f, -8f, 12f);

    [Header("由手中道具控制")]
    [InspectorName("只在手持已启用光源道具时亮")]
    [Tooltip("关掉就是原来那盏常亮测试灯；开着时由 PlayerItemController 的状态事件控制。")]
    [SerializeField] private bool followHeldLightItem = true;

    [InspectorName("手动开关（仅关闭上面的自动控制时有效）")]
    [SerializeField] private bool lit = true;

    [InspectorName("投射阴影")]
    [Tooltip("先关着省性能；烛光阴影有需要再开。")]
    [SerializeField] private bool castShadows = false;

    private void Awake()
    {
        if (handLight == null)
        {
            var existing = transform.Find("Hand Light");
            if (existing != null) handLight = existing.GetComponent<Light>();
        }

        // 也接受直接挂在 Player 身上的 Light；不会去改 Player 自己的位置。
        if (handLight == null) handLight = GetComponent<Light>();

        if (handLight == null)
        {
            var go = new GameObject("Hand Light");
            go.transform.SetParent(transform, false);
            handLight = go.AddComponent<Light>();
            handLight.type = LightType.Point;
        }

        if (itemController == null) itemController = GetComponent<PlayerItemController>();

        // 自动模式下先关着；等所有 Awake 结束、Start 时再按道具状态决定要不要点亮。
        if (followHeldLightItem) lit = false;
        Apply();
    }

    private void Start()
    {
        if (itemController == null) itemController = GetComponent<PlayerItemController>();
        if (itemController != null) itemController.ActiveLightSourceChanged += OnActiveLightSourceChanged;

        if (followHeldLightItem)
        {
            lit = itemController != null && itemController.HasActiveLightSource;
            Apply();
        }
    }

    private void OnDestroy()
    {
        if (itemController != null) itemController.ActiveLightSourceChanged -= OnActiveLightSourceChanged;
    }

    private void OnActiveLightSourceChanged()
    {
        if (!followHeldLightItem || handLight == null) return;

        lit = itemController != null && itemController.HasActiveLightSource;
        Apply();
    }

    private void OnValidate()
    {
        if (!Application.isPlaying || handLight == null) return;

        if (followHeldLightItem && itemController != null)
            lit = itemController.HasActiveLightSource;
        Apply();
    }

    /// <summary>手动开关，留给测试或剧本强制灯光；自动模式下的状态变化会覆盖它。</summary>
    public void SetLit(bool value)
    {
        lit = value;
        if (handLight != null) handLight.enabled = lit;
    }

    private void Apply()
    {
        if (handLight == null) return;

        // 同一盏点光源按当前生效的光源种类切参数：蜡烛大而暖，火柴小而暗。
        bool usingMatch = itemController != null && itemController.ActiveLightKind == CflLightKind.Match;

        handLight.type = LightType.Point;
        handLight.color = usingMatch ? matchLightColor : lightColor;
        handLight.intensity = usingMatch ? matchIntensity * matchVisibilityBoost : intensity;
        handLight.range = usingMatch ? matchRange * matchVisibilityBoost : range;
        handLight.shadows = castShadows ? LightShadows.Soft : LightShadows.None;
        handLight.renderMode = LightRenderMode.ForcePixel;
        handLight.enabled = lit;

        // Light 直接挂在 Player 根上时不能改 localPosition，否则会把玩家自己挪走。
        if (handLight.transform.parent == transform)
            handLight.transform.localPosition = localOffset;
    }
}
