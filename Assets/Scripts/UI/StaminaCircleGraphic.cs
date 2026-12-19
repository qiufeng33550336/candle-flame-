using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 体力圆：外圈常驻细圆环 + 内圈按体力等比缩小的半透明填充。
/// 不用图片，直接生成 UGUI 网格，所以没有精灵素材也能画圆。
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public class StaminaCircleGraphic : MaskableGraphic
{
    [Header("圆环")]
    [InspectorName("圆环颜色")]
    [SerializeField] private Color ringColor = Color.white;

    [InspectorName("圆环粗细")]
    [Min(0.1f)]
    [SerializeField] private float ringThickness = 3f;

    [Header("内部填充")]
    [InspectorName("填充颜色")]
    [Tooltip("颜色框里的 A 就是透明度，越小越透明。")]
    [SerializeField] private Color fillColor = new Color(1f, 0.95f, 0.85f, 0.35f);

    [InspectorName("低体力圆环色")]
    [Tooltip("体力低于阈值后，圆环从圆环颜色渐变到这个颜色（填充色不变）。")]
    [SerializeField] private Color lowRingColor = new Color(1f, 0.16f, 0.12f, 1f);

    [InspectorName("变红阈值")]
    [Tooltip("体力比例低于这个值后，圆环颜色渐变到低体力圆环色。0.5 就是一半。")]
    [Range(0f, 1f)]
    [SerializeField] private float lowThreshold = 0.5f;

    [InspectorName("填充与圆环的间隙")]
    [Min(0f)]
    [SerializeField] private float fillGap = 5f;

    private const int Segments = 64;

    private float _fill = 1f;

    /// <summary>0~1，体力比例。填充半径按这个值等比缩小。</summary>
    public float Fill
    {
        get => _fill;
        set
        {
            value = Mathf.Clamp01(value);
            if (Mathf.Approximately(_fill, value)) return;
            _fill = value;
            SetVerticesDirty();
        }
    }

    /// <summary>StaminaHUD 把这几个外观参数同步过来。</summary>
    public void ApplyStyle(Color ring, float thickness, Color fill, Color lowRing, float threshold, float gap)
    {
        ringColor = ring;
        ringThickness = Mathf.Max(0.1f, thickness);
        fillColor = fill;
        lowRingColor = lowRing;
        lowThreshold = Mathf.Clamp01(threshold);
        fillGap = Mathf.Max(0f, gap);
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();

        Rect rect = GetPixelAdjustedRect();
        float outerRadius = Mathf.Min(rect.width, rect.height) * 0.5f;
        if (outerRadius <= 0f) return;

        Vector2 center = rect.center;

        float ringInnerRadius = Mathf.Max(0f, outerRadius - ringThickness);
        AddRing(vh, center, outerRadius, ringInnerRadius, RingColorFor(_fill));

        float fillRadiusMax = Mathf.Max(0f, ringInnerRadius - fillGap);
        float fillRadius = fillRadiusMax * Mathf.Clamp01(_fill);
        if (fillRadius > 0.01f)
            AddDisc(vh, center, fillRadius, fillColor);
    }

    private Color RingColorFor(float value)
    {
        if (lowThreshold <= 0f || value >= lowThreshold)
            return ringColor;

        // 刚到阈值还是原色，越接近 0 越红
        float t = 1f - Mathf.InverseLerp(0f, lowThreshold, value);
        return Color.Lerp(ringColor, lowRingColor, t);
    }

    private static void AddDisc(VertexHelper vh, Vector2 center, float radius, Color color)
    {
        int centerIndex = vh.currentVertCount;
        var vertex = UIVertex.simpleVert;
        vertex.color = color;

        vertex.position = new Vector3(center.x, center.y, 0f);
        vh.AddVert(vertex);

        for (int i = 0; i <= Segments; i++)
        {
            float angle = (i / (float)Segments) * Mathf.PI * 2f;
            vertex.position = new Vector3(
                center.x + Mathf.Cos(angle) * radius,
                center.y + Mathf.Sin(angle) * radius,
                0f);
            vh.AddVert(vertex);
        }

        for (int i = 0; i < Segments; i++)
            vh.AddTriangle(centerIndex, centerIndex + 1 + i, centerIndex + 2 + i);
    }

    private static void AddRing(VertexHelper vh, Vector2 center, float outerRadius, float innerRadius, Color color)
    {
        int start = vh.currentVertCount;
        var vertex = UIVertex.simpleVert;
        vertex.color = color;

        for (int i = 0; i <= Segments; i++)
        {
            float angle = (i / (float)Segments) * Mathf.PI * 2f;
            float cos = Mathf.Cos(angle);
            float sin = Mathf.Sin(angle);

            vertex.position = new Vector3(center.x + cos * innerRadius, center.y + sin * innerRadius, 0f);
            vh.AddVert(vertex);

            vertex.position = new Vector3(center.x + cos * outerRadius, center.y + sin * outerRadius, 0f);
            vh.AddVert(vertex);
        }

        for (int i = 0; i < Segments; i++)
        {
            int inner0 = start + i * 2;
            int outer0 = inner0 + 1;
            int inner1 = inner0 + 2;
            int outer1 = inner0 + 3;

            vh.AddTriangle(inner0, outer0, outer1);
            vh.AddTriangle(inner0, outer1, inner1);
        }
    }
}
