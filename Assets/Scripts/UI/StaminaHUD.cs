using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 屏幕中心的体力圆：运行时自己搭一个小 Canvas，挂到 Player 上就能用。
/// 颜色、透明度、圆大小都在这里调；真正的圆由 StaminaCircleGraphic 画。
/// </summary>
[RequireComponent(typeof(PlayerStamina))]
public class StaminaHUD : MonoBehaviour
{
    [Header("引用")]
    [InspectorName("体力组件")]
    [Tooltip("留空会自动找同一个物体上的 PlayerStamina。")]
    [SerializeField] private PlayerStamina stamina;

    [Header("圆的样式（像素按 1920×1080 参考分辨率缩放）")]
    [InspectorName("圆的大小（像素）")]
    [Min(8f)]
    [SerializeField] private float diameter = 72f;

    [InspectorName("圆环颜色")]
    [SerializeField] private Color ringColor = Color.white;

    [InspectorName("圆环粗细")]
    [Min(0.1f)]
    [SerializeField] private float ringThickness = 3f;

    [InspectorName("填充颜色")]
    [Tooltip("颜色框里的 A 就是透明度，越小越透明。")]
    [SerializeField] private Color fillColor = new Color(1f, 0.95f, 0.85f, 0.35f);

    [InspectorName("低体力圆环色")]
    [Tooltip("体力低于阈值后，圆环颜色会渐变到这个颜色；内部填充色不变。")]
    [SerializeField] private Color lowRingColor = new Color(1f, 0.16f, 0.12f, 1f);

    [InspectorName("变红阈值")]
    [Tooltip("体力比例低于这个值后，圆环颜色渐变到低体力圆环色。0.5 就是一半。")]
    [Range(0f, 1f)]
    [SerializeField] private float lowThreshold = 0.5f;

    [InspectorName("填充与圆环的间隙")]
    [Min(0f)]
    [SerializeField] private float fillGap = 5f;

    private Canvas canvas;
    private RectTransform circleRect;
    private StaminaCircleGraphic graphic;

    private void Awake()
    {
        if (stamina == null) stamina = GetComponent<PlayerStamina>();

        if (stamina == null)
        {
            Debug.LogError("StaminaHUD：找不到 PlayerStamina。", this);
            enabled = false;
            return;
        }

        BuildUI();
    }

    private void BuildUI()
    {
        var canvasGo = new GameObject(name + " Stamina Canvas");
        canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var circleGo = new GameObject("Stamina Circle", typeof(RectTransform));
        circleGo.transform.SetParent(canvasGo.transform, false);
        circleRect = circleGo.GetComponent<RectTransform>();
        circleRect.anchorMin = new Vector2(0.5f, 0.5f);
        circleRect.anchorMax = new Vector2(0.5f, 0.5f);
        circleRect.pivot = new Vector2(0.5f, 0.5f);
        circleRect.anchoredPosition = Vector2.zero;
        circleRect.sizeDelta = new Vector2(diameter, diameter);

        graphic = circleGo.AddComponent<StaminaCircleGraphic>();
        graphic.raycastTarget = false;

        ApplySettings();
    }

    private void ApplySettings()
    {
        if (circleRect != null)
            circleRect.sizeDelta = new Vector2(diameter, diameter);

        if (graphic != null)
            graphic.ApplyStyle(ringColor, ringThickness, fillColor, lowRingColor, lowThreshold, fillGap);
    }

    private void OnValidate()
    {
        // Play 模式下拖颜色也能马上看到效果
        if (Application.isPlaying && graphic != null)
            ApplySettings();
    }

    private void Update()
    {
        if (graphic == null || stamina == null) return;
        graphic.Fill = stamina.Normalized;
    }

    private void OnDestroy()
    {
        if (canvas != null)
            Destroy(canvas.gameObject);
    }
}
