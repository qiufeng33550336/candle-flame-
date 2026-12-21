using UnityEngine;

/// <summary>
/// 火焰的光（火柴 / 蜡烛共用同一个 Flame 预制体）。挂在 Flame 根上：火焰出现时亮，销毁时灭，
/// 不用挂在玩家身上。
/// 灯的世界位置由「光源位置点」决定；不拖点就保持 Flame/Light 自己的本地位置。
/// 火柴和蜡烛各有一档参数；点燃蜡烛时由 InteractionController 调 UseCandlePreset() 切到更亮的蜡烛档。
/// </summary>
[DisallowMultipleComponent]
public class CflMatchLight : MonoBehaviour
{
    [Header("引用")]
    [InspectorName("光源（留空会自动找子物体里的 Light）")]
    [SerializeField] private Light matchLight;

    [InspectorName("光源位置点")]
    [Tooltip("拖 Flame 下面任意一个点；灯会放到这个点的世界位置。留空就保持灯自己的本地位置。")]
    [SerializeField] private Transform lightPoint;

    [Header("火柴光参数（原 PlayerHandLight 火柴档）")]
    [InspectorName("光色")]
    [SerializeField] private Color lightColor = new Color(1f, 0.62f, 0.28f, 1f);

    [InspectorName("基础强度")]
    [Min(0f)]
    [SerializeField] private float intensity = 0.9f;

    [InspectorName("基础照亮半径")]
    [Tooltip("约 1.8 米，按现在放大的场景换算约 55 个场景单位。")]
    [Min(0.1f)]
    [SerializeField] private float range = 55f;

    [InspectorName("可见度倍率")]
    [Tooltip("原来为了让火柴能看清加亮的倍率；想用原始数值就设成 1。")]
    [Range(1f, 3f)]
    [SerializeField] private float visibilityBoost = 2f;

    [InspectorName("投射阴影")]
    [SerializeField] private bool castShadows;

    [Header("蜡烛光参数（比火柴更亮、更暖、照得更远）")]
    [InspectorName("蜡烛光色")]
    [SerializeField] private Color candleColor = new Color(1f, 0.78f, 0.52f, 1f);

    [InspectorName("蜡烛强度")]
    [Min(0f)]
    [SerializeField] private float candleIntensity = 2.4f;

    [InspectorName("蜡烛照亮半径")]
    [Min(0.1f)]
    [SerializeField] private float candleRange = 250f;

    private bool candleMode;

    /// <summary>把这份火焰的光切到蜡烛档（更亮、更暖、照得更远）。</summary>
    public void UseCandlePreset()
    {
        candleMode = true;
        Apply();
    }

    /// <summary>切回火柴档（默认）。</summary>
    public void UseMatchPreset()
    {
        candleMode = false;
        Apply();
    }

    private void Awake()
    {
        if (matchLight == null) matchLight = GetComponentInChildren<Light>(true);
        Apply();
    }

    private void OnEnable()
    {
        Apply();
        FollowPoint();
    }

    private void LateUpdate()
    {
        FollowPoint();
    }

    private void OnValidate()
    {
        if (Application.isPlaying) Apply();
    }

    private void FollowPoint()
    {
        if (matchLight == null || lightPoint == null) return;
        if (matchLight.transform == lightPoint) return;
        matchLight.transform.position = lightPoint.position;
    }

    private void Apply()
    {
        if (matchLight == null) return;
        matchLight.type = LightType.Point;
        if (candleMode)
        {
            matchLight.color = candleColor;
            matchLight.intensity = candleIntensity;
            matchLight.range = candleRange;
        }
        else
        {
            matchLight.color = lightColor;
            matchLight.intensity = intensity * visibilityBoost;
            matchLight.range = range * visibilityBoost;
        }
        matchLight.shadows = castShadows ? LightShadows.Soft : LightShadows.None;
        matchLight.renderMode = LightRenderMode.ForcePixel;
        matchLight.enabled = true;
    }
}
