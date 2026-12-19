using UnityEngine;

/// <summary>
/// 临时的手持测试光源：挂在 Player 上，进入 Play 自动在“手上”生成一盏 Point Light。
/// 以后做真正的蜡烛时，再把它换成有燃烧时间、能点亮/熄灭的烛光。
/// </summary>
public class PlayerHandLight : MonoBehaviour
{
    [Header("引用")]
    [InspectorName("光源")]
    [Tooltip("留空会在 Play 时自动创建一个名为 Hand Light 的子物体。也可以把场景里现成的 Light 拖进来。")]
    [SerializeField] private Light handLight;

    [Header("烛光参数")]
    [InspectorName("光色")]
    [SerializeField] private Color lightColor = new Color(1f, 0.78f, 0.52f, 1f);

    [InspectorName("强度")]
    [Min(0f)]
    [SerializeField] private float intensity = 4f;

    [InspectorName("照亮半径")]
    [Tooltip("3 米按现在放大的场景换算约 90 个场景单位。")]
    [Min(0.1f)]
    [SerializeField] private float range = 90f;

    [InspectorName("手上偏移（本地坐标）")]
    [Tooltip("相对 Player 的位置。场景放大了，所以数值看着大：默认在右下前方。")]
    [SerializeField] private Vector3 localOffset = new Vector3(10f, -8f, 12f);

    [InspectorName("打开")]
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

        if (handLight == null)
        {
            var go = new GameObject("Hand Light");
            go.transform.SetParent(transform, false);
            handLight = go.AddComponent<Light>();
            handLight.type = LightType.Point;
        }

        Apply();
    }

    private void OnValidate()
    {
        if (Application.isPlaying && handLight != null) Apply();
    }

    public void SetLit(bool value)
    {
        lit = value;
        if (handLight != null) handLight.enabled = lit;
    }

    private void Apply()
    {
        if (handLight == null) return;

        handLight.type = LightType.Point;
        handLight.color = lightColor;
        handLight.intensity = intensity;
        handLight.range = range;
        handLight.shadows = castShadows ? LightShadows.Soft : LightShadows.None;
        handLight.renderMode = LightRenderMode.ForcePixel;
        handLight.enabled = lit;
        handLight.transform.localPosition = localOffset;
    }
}
