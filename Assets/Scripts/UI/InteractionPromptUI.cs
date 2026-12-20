using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

/// <summary>
/// 屏幕下方（中心偏下）的交互提示：正对着可交互物时显示一个按键。
/// 最近用的是键鼠就显示 F，最近用的是手柄就显示 A。
/// 运行时自己搭 Canvas，挂到 Player 上就行（需要同一个物体上有 PlayerInteraction）。
/// </summary>
[RequireComponent(typeof(PlayerInteraction))]
public class InteractionPromptUI : MonoBehaviour
{
    [Header("提示样式")]
    [FormerlySerializedAs("keyLabel")]
    [InspectorName("键盘提示键")]
    [Tooltip("最近一次输入是键鼠时显示这个，默认 F。")]
    [SerializeField] private string keyboardKeyLabel = "F";

    [InspectorName("手柄提示键")]
    [Tooltip("最近一次输入是手柄时显示这个，默认 A（手柄南键）。")]
    [SerializeField] private string gamepadKeyLabel = "A";

    [InspectorName("字号")]
    [Min(8f)]
    [SerializeField] private float fontSize = 26f;

    [InspectorName("文字颜色")]
    [SerializeField] private Color textColor = Color.white;

    [InspectorName("背景颜色")]
    [Tooltip("颜色框里的 A 是背景透明度。")]
    [SerializeField] private Color backgroundColor = new Color(0f, 0f, 0f, 0.55f);

    [InspectorName("位置偏移")]
    [Tooltip("相对屏幕中心的像素偏移（按 1920×1080 参考分辨率）。默认为中心下方。")]
    [SerializeField] private Vector2 anchoredOffset = new Vector2(0f, -120f);

    [InspectorName("左右内边距")]
    [SerializeField] private float horizontalPadding = 30f;

    [InspectorName("上下内边距")]
    [SerializeField] private float verticalPadding = 12f;

    private PlayerInteraction playerInteraction;
    private GameObject canvasGo;
    private Image background;
    private Text label;

    private void Awake()
    {
        playerInteraction = GetComponent<PlayerInteraction>();

        if (playerInteraction == null)
        {
            Debug.LogError("InteractionPromptUI：同一个物体上找不到 PlayerInteraction。", this);
            enabled = false;
            return;
        }

        BuildUI();
    }

    private void BuildUI()
    {
        canvasGo = new GameObject(name + " Interaction Prompt Canvas");

        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 101;

        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var bgGo = new GameObject("Prompt Background", typeof(RectTransform));
        bgGo.transform.SetParent(canvasGo.transform, false);

        background = bgGo.AddComponent<Image>();
        background.raycastTarget = false;

        var bgRect = background.rectTransform;
        bgRect.anchorMin = new Vector2(0.5f, 0.5f);
        bgRect.anchorMax = new Vector2(0.5f, 0.5f);
        bgRect.pivot = new Vector2(0.5f, 0.5f);
        bgRect.anchoredPosition = anchoredOffset;
        bgRect.sizeDelta = new Vector2(200f, 56f);

        var textGo = new GameObject("Prompt Text", typeof(RectTransform));
        textGo.transform.SetParent(bgGo.transform, false);

        label = textGo.AddComponent<Text>();
        label.font = CreateFont();
        label.alignment = TextAnchor.MiddleCenter;
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        label.raycastTarget = false;
        label.supportRichText = false;

        var textRect = label.rectTransform;
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;

        ApplyStyle();
        canvasGo.SetActive(false);
    }

    private Font CreateFont()
    {
        // 用系统自带的中文字体，不然「按 F 交互」里的中文会显示成方块
        Font font = Font.CreateDynamicFontFromOSFont(
            new[] { "Microsoft YaHei", "SimHei", "PingFang SC", "Noto Sans CJK SC", "Arial" },
            Mathf.RoundToInt(fontSize));

        if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        return font;
    }

    private void ApplyStyle()
    {
        if (label != null)
        {
            label.fontSize = Mathf.RoundToInt(fontSize);
            label.color = textColor;
        }

        if (background != null)
        {
            background.color = backgroundColor;
            background.rectTransform.anchoredPosition = anchoredOffset;
        }
    }

    private void OnValidate()
    {
        // Play 模式下拖颜色/字号能马上看到
        if (Application.isPlaying && canvasGo != null) ApplyStyle();
    }

    private void Update()
    {
        if (canvasGo == null || playerInteraction == null) return;

        bool canPrompt = playerInteraction.isActiveAndEnabled && !PlayerInteraction.InteractionLocked;
        IInteractable target = canPrompt ? playerInteraction.CurrentInteractable : null;

        if (target == null || target is CandleFlame.Interactions.FocusObject { UsesTraversalKey: true })
        {
            if (canvasGo.activeSelf) canvasGo.SetActive(false);
            return;
        }

        // 只显示一个按键：最近一次是手柄输入就显示手柄键，否则显示键盘键
        label.text = InputDeviceTracker.LastWasGamepad ? gamepadKeyLabel : keyboardKeyLabel;

        float width = Mathf.Max(44f, label.preferredWidth + horizontalPadding * 2f);
        float height = Mathf.Max(fontSize + verticalPadding * 2f, label.preferredHeight + verticalPadding * 2f);
        background.rectTransform.sizeDelta = new Vector2(width, height);

        if (!canvasGo.activeSelf) canvasGo.SetActive(true);
    }
}
