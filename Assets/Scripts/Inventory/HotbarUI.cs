using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 右下角快捷栏：五个可选中格，左边隔开一个不参与选中的糖果格（∞）。
/// 格子是运行时用 uGUI 画的占位样式；图标先用单字，等美术素材来了再换 Sprite。
/// </summary>
[DefaultExecutionOrder(110)]
[RequireComponent(typeof(Inventory))]
public class HotbarUI : MonoBehaviour
{
    [Header("引用")]
    [InspectorName("物品栏")]
    [SerializeField] private Inventory inventory;

    [InspectorName("火柴状态（留空会自动找）")]
    [SerializeField] private PlayerItemController itemController;

    [Header("布局（按 1920×1080 参考分辨率）")]
    [InspectorName("格子边长")]
    [Min(20f)]
    [SerializeField] private float slotSize = 76f;

    [InspectorName("五格间距")]
    [Min(0f)]
    [SerializeField] private float slotSpacing = 8f;

    [InspectorName("糖果格与五格的间距")]
    [Min(0f)]
    [SerializeField] private float candyGap = 24f;

    [InspectorName("离屏幕右边")]
    [Min(0f)]
    [SerializeField] private float rightMargin = 40f;

    [InspectorName("离屏幕下边")]
    [Min(0f)]
    [SerializeField] private float bottomMargin = 34f;

    [Header("颜色")]
    [InspectorName("格子底色")]
    [SerializeField] private Color slotBackground = new Color(0.04f, 0.04f, 0.05f, 0.62f);

    [InspectorName("普通边框")]
    [SerializeField] private Color slotBorder = new Color(1f, 1f, 1f, 0.28f);

    [InspectorName("选中边框")]
    [SerializeField] private Color selectedBorder = new Color(1f, 0.9f, 0.68f, 1f);

    [InspectorName("未选中图标色")]
    [SerializeField] private Color glyphColor = new Color(1f, 0.94f, 0.84f, 0.78f);

    [InspectorName("选中图标色")]
    [SerializeField] private Color selectedGlyphColor = new Color(1f, 0.96f, 0.86f, 1f);

    [InspectorName("序号颜色")]
    [SerializeField] private Color indexColor = new Color(1f, 1f, 1f, 0.55f);

    [Header("字号与边框")]
    [SerializeField, Min(8)] private int glyphFontSize = 34;
    [SerializeField, Min(8)] private int countFontSize = 20;
    [SerializeField, Min(8)] private int indexFontSize = 16;
    [SerializeField, Min(8)] private int litMatchFontSize = 18;
    [SerializeField, Min(0.5f)] private float normalBorderWidth = 1.5f;
    [SerializeField, Min(0.5f)] private float selectedBorderWidth = 3f;
    [SerializeField] private Color litMatchColor = new Color(1f, 0.78f, 0.42f, 0.95f);
    [SerializeField] private Color cooldownFillColor = new Color(1f, 0.68f, 0.28f, 0.36f);

    [Header("可读性加粗（运行时把上面的基础字号、边框和透明度放大）")]
    [InspectorName("字号放大倍率")]
    [SerializeField, Range(1f, 2f)] private float fontScale = 1.2f;
    [InspectorName("边框加粗倍率")]
    [SerializeField, Range(1f, 3f)] private float borderScale = 1.6f;
    [InspectorName("透明度提升倍率")]
    [SerializeField, Range(1f, 2f)] private float alphaScale = 1.3f;
    [InspectorName("文字黑描边粗细")]
    [SerializeField, Range(0f, 4f)] private float outlineThickness = 1.6f;

    private class SlotView
    {
        public Image border;
        public Image background;
        public Image cooldownFill;
        public Text glyph;
        public Text count;
        public Text index;
    }

    private GameObject canvasGo;
    private Font font;
    private readonly SlotView[] slotViews = new SlotView[Inventory.SlotCount];
    private SlotView candyView;
    private Text litMatchLabel;
    private int shownLitSeconds = int.MinValue;

    private void Awake()
    {
        if (inventory == null) inventory = GetComponent<Inventory>();
        if (itemController == null) itemController = GetComponent<PlayerItemController>();

        if (inventory == null)
        {
            Debug.LogError("HotbarUI：同一个物体上找不到 Inventory。", this);
            enabled = false;
            return;
        }

        ApplyReadabilityBoost();
        font = CreateFont(Mathf.RoundToInt(glyphFontSize));
        BuildUI();
    }

    /// <summary>
    /// 场景里存的是旧的基础样式值；这里在绘制前按倍率加粗，不改场景文件。
    /// 嫌不够粗就调 Inspector 里的四个倍率。
    /// </summary>
    private void ApplyReadabilityBoost()
    {
        glyphFontSize = Mathf.Max(8, Mathf.RoundToInt(glyphFontSize * fontScale));
        countFontSize = Mathf.Max(8, Mathf.RoundToInt(countFontSize * fontScale));
        indexFontSize = Mathf.Max(8, Mathf.RoundToInt(indexFontSize * fontScale));
        litMatchFontSize = Mathf.Max(8, Mathf.RoundToInt(litMatchFontSize * fontScale));

        normalBorderWidth = Mathf.Max(0.5f, normalBorderWidth * borderScale);
        selectedBorderWidth = Mathf.Max(normalBorderWidth, selectedBorderWidth * borderScale);

        slotBackground.a = Mathf.Clamp01(slotBackground.a * alphaScale);
        slotBorder.a = Mathf.Clamp01(slotBorder.a * alphaScale);
        selectedBorder.a = Mathf.Clamp01(selectedBorder.a * alphaScale);
        glyphColor.a = Mathf.Clamp01(glyphColor.a * alphaScale);
        selectedGlyphColor.a = Mathf.Clamp01(selectedGlyphColor.a * alphaScale);
        indexColor.a = Mathf.Clamp01(indexColor.a * alphaScale);
        litMatchColor.a = Mathf.Clamp01(litMatchColor.a * alphaScale);
        cooldownFillColor.a = Mathf.Clamp01(cooldownFillColor.a * alphaScale);
    }

    private void OnEnable()
    {
        if (inventory == null) return;
        inventory.Changed += Refresh;
        inventory.SelectionChanged += OnSelectionChanged;
    }

    private void Start()
    {
        Refresh();
    }

    private void OnDisable()
    {
        if (inventory == null) return;
        inventory.Changed -= Refresh;
        inventory.SelectionChanged -= OnSelectionChanged;
    }

    private void OnDestroy()
    {
        if (canvasGo != null) Destroy(canvasGo);
    }

    private void OnSelectionChanged(int index)
    {
        Refresh();
    }

    private void BuildUI()
    {
        canvasGo = new GameObject(name + " Hotbar Canvas");

        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 102;

        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var rootGo = new GameObject("Hotbar Root", typeof(RectTransform));
        rootGo.transform.SetParent(canvasGo.transform, false);

        var rootRect = rootGo.GetComponent<RectTransform>();
        rootRect.anchorMin = new Vector2(1f, 0f);
        rootRect.anchorMax = new Vector2(1f, 0f);
        rootRect.pivot = new Vector2(1f, 0f);
        rootRect.anchoredPosition = new Vector2(-rightMargin, bottomMargin);

        float hotbarWidth = Inventory.SlotCount * slotSize + (Inventory.SlotCount - 1) * slotSpacing;
        float totalWidth = slotSize + candyGap + hotbarWidth;
        rootRect.sizeDelta = new Vector2(totalWidth, slotSize);

        candyView = CreateSlotView(rootRect, "Candy Slot", 0f, "糖", "∞", string.Empty);

        for (int i = 0; i < Inventory.SlotCount; i++)
        {
            float x = slotSize + candyGap + i * (slotSize + slotSpacing);
            slotViews[i] = CreateSlotView(rootRect, "Slot " + (i + 1), x, string.Empty, string.Empty, (i + 1).ToString());
        }

        litMatchLabel = CreateText(rootRect, "Lit Match Status", string.Empty, litMatchFontSize, litMatchColor, TextAnchor.LowerCenter);
        var litRect = litMatchLabel.rectTransform;
        litRect.anchorMin = new Vector2(0f, 1f);
        litRect.anchorMax = new Vector2(0f, 1f);
        litRect.pivot = new Vector2(0.5f, 0f);
        litRect.anchoredPosition = new Vector2(GetSlotCenterX(0), 6f);
        litRect.sizeDelta = new Vector2(slotSize, litMatchFontSize + 10f);
        litMatchLabel.gameObject.SetActive(false);

        Refresh();
    }

    private void Update()
    {
        UpdateCooldownVisuals();

        if (litMatchLabel == null || itemController == null) return;

        int litSlot = itemController.LitMatchSlotIndex;
        bool lit = litSlot >= 0;
        if (litMatchLabel.gameObject.activeSelf != lit) litMatchLabel.gameObject.SetActive(lit);
        if (!lit)
        {
            shownLitSeconds = int.MinValue;
            return;
        }

        // 提示跟着火柴所在的格子走，而且只显示“数字s”。
        litMatchLabel.rectTransform.anchoredPosition = new Vector2(GetSlotCenterX(litSlot), 6f);

        int seconds = Mathf.Max(1, Mathf.CeilToInt(itemController.LitMatchRemaining));
        if (seconds == shownLitSeconds) return;

        shownLitSeconds = seconds;
        litMatchLabel.text = seconds + "s";
    }

    private void UpdateCooldownVisuals()
    {
        int litSlot = itemController != null ? itemController.LitMatchSlotIndex : -1;
        float fraction = 0f;
        if (litSlot >= 0)
        {
            float duration = Mathf.Max(0.01f, itemController.LitMatchDuration);
            fraction = Mathf.Clamp01(itemController.LitMatchRemaining / duration);
        }

        for (int i = 0; i < Inventory.SlotCount; i++)
        {
            SlotView view = slotViews[i];
            if (view == null || view.cooldownFill == null) continue;

            bool show = i == litSlot && fraction > 0f;
            if (view.cooldownFill.enabled != show) view.cooldownFill.enabled = show;
            if (!show) continue;

            // 全宽不变，高度贴底从满格往下缩：剩余时间越少，上边界越往下落。
            float inset = i == inventory.SelectedIndex ? selectedBorderWidth : normalBorderWidth;
            float innerHeight = Mathf.Max(0f, slotSize - inset * 2f);
            view.cooldownFill.rectTransform.sizeDelta = new Vector2(0f, innerHeight * fraction);
        }
    }

    private float GetSlotCenterX(int index)
    {
        return slotSize + candyGap + index * (slotSize + slotSpacing) + slotSize * 0.5f;
    }

    private SlotView CreateSlotView(RectTransform parent, string slotName, float x, string glyph, string count, string index)
    {
        var rootGo = new GameObject(slotName, typeof(RectTransform), typeof(Image));
        var rootRect = rootGo.GetComponent<RectTransform>();
        rootRect.SetParent(parent, false);
        rootRect.anchorMin = new Vector2(0f, 0f);
        rootRect.anchorMax = new Vector2(0f, 0f);
        rootRect.pivot = new Vector2(0f, 0f);
        rootRect.anchoredPosition = new Vector2(x, 0f);
        rootRect.sizeDelta = new Vector2(slotSize, slotSize);

        var view = new SlotView();
        view.border = rootGo.GetComponent<Image>();
        view.border.color = slotBorder;
        view.border.raycastTarget = false;

        var bgGo = new GameObject("Background", typeof(RectTransform), typeof(Image));
        var bgRect = bgGo.GetComponent<RectTransform>();
        bgRect.SetParent(rootRect, false);
        bgRect.anchorMin = Vector2.zero;
        bgRect.anchorMax = Vector2.one;
        bgRect.offsetMin = new Vector2(normalBorderWidth, normalBorderWidth);
        bgRect.offsetMax = new Vector2(-normalBorderWidth, -normalBorderWidth);

        view.background = bgGo.GetComponent<Image>();
        view.background.color = slotBackground;
        view.background.raycastTarget = false;

        // 冷却填充放在背景里面，这样会自动被边框包住，也不会盖住上面的字和数量。
        var fillGo = new GameObject("Cooldown Fill", typeof(RectTransform), typeof(Image));
        var fillRect = fillGo.GetComponent<RectTransform>();
        fillRect.SetParent(bgRect, false);
        fillRect.anchorMin = new Vector2(0f, 0f);
        fillRect.anchorMax = new Vector2(1f, 0f);
        fillRect.pivot = new Vector2(0.5f, 0f);
        fillRect.anchoredPosition = Vector2.zero;
        fillRect.sizeDelta = new Vector2(0f, 0f);

        view.cooldownFill = fillGo.GetComponent<Image>();
        view.cooldownFill.color = cooldownFillColor;
        view.cooldownFill.raycastTarget = false;
        view.cooldownFill.enabled = false;

        view.glyph = CreateText(rootRect, "Icon", glyph, glyphFontSize, glyphColor, TextAnchor.MiddleCenter);
        var glyphRect = view.glyph.rectTransform;
        glyphRect.anchorMin = Vector2.zero;
        glyphRect.anchorMax = Vector2.one;
        glyphRect.offsetMin = Vector2.zero;
        glyphRect.offsetMax = Vector2.zero;

        view.index = CreateText(rootRect, "Slot Number", index, indexFontSize, indexColor, TextAnchor.UpperLeft);
        var indexRect = view.index.rectTransform;
        indexRect.anchorMin = new Vector2(0f, 1f);
        indexRect.anchorMax = new Vector2(0f, 1f);
        indexRect.pivot = new Vector2(0f, 1f);
        indexRect.anchoredPosition = new Vector2(6f, -3f);
        indexRect.sizeDelta = new Vector2(slotSize - 12f, indexFontSize + 8f);

        view.count = CreateText(rootRect, "Count", count, countFontSize, glyphColor, TextAnchor.LowerRight);
        var countRect = view.count.rectTransform;
        countRect.anchorMin = new Vector2(1f, 0f);
        countRect.anchorMax = new Vector2(1f, 0f);
        countRect.pivot = new Vector2(1f, 0f);
        countRect.anchoredPosition = new Vector2(-5f, 3f);
        countRect.sizeDelta = new Vector2(slotSize - 10f, countFontSize + 8f);

        return view;
    }

    private Text CreateText(Transform parent, string objectName, string content, int size, Color color, TextAnchor alignment)
    {
        var go = new GameObject(objectName, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);

        var text = go.GetComponent<Text>();
        text.font = font;
        text.fontSize = size;
        text.color = color;
        text.fontStyle = FontStyle.Bold;
        text.alignment = alignment;
        text.text = content;
        text.raycastTarget = false;
        text.supportRichText = false;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;

        // 深色房间和亮背景都可能出现，加粗黑描边让数字和占位字都看得清。
        var outline = go.AddComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.9f);
        outline.effectDistance = new Vector2(outlineThickness, -outlineThickness);
        outline.useGraphicAlpha = true;

        return text;
    }

    private Font CreateFont(int size)
    {
        Font created = Font.CreateDynamicFontFromOSFont(
            new[] { "Microsoft YaHei", "SimHei", "PingFang SC", "Noto Sans CJK SC", "Arial" },
            Mathf.Max(8, size));

        if (created == null) created = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (created == null) created = Resources.GetBuiltinResource<Font>("Arial.ttf");
        return created;
    }

    private void Refresh()
    {
        if (inventory == null || slotViews == null) return;

        for (int i = 0; i < Inventory.SlotCount; i++)
        {
            var view = slotViews[i];
            if (view == null) continue;

            InventorySlot slot = inventory.Slots[i];
            bool selected = i == inventory.SelectedIndex;
            ApplyFrame(view, selected);

            view.glyph.text = slot.IsEmpty ? string.Empty : CflItems.GetGlyph(slot.type);
            view.glyph.color = selected ? selectedGlyphColor : glyphColor;
            view.count.text = GetCountText(slot);
            view.count.color = selected ? selectedGlyphColor : glyphColor;
            view.index.color = selected ? selectedBorder : indexColor;
        }

        if (candyView != null)
        {
            ApplyFrame(candyView, false);
            candyView.glyph.color = glyphColor;
            candyView.count.color = glyphColor;
        }

        UpdateCooldownVisuals();
    }

    private void ApplyFrame(SlotView view, bool selected)
    {
        view.border.color = selected ? selectedBorder : slotBorder;
        float inset = selected ? selectedBorderWidth : normalBorderWidth;
        view.background.rectTransform.offsetMin = new Vector2(inset, inset);
        view.background.rectTransform.offsetMax = new Vector2(-inset, -inset);
    }

    private static string GetCountText(InventorySlot slot)
    {
        if (slot.IsEmpty) return string.Empty;
        if (CflItems.AlwaysShowsCount(slot.type)) return slot.count.ToString();
        return slot.count > 1 ? slot.count.ToString() : string.Empty;
    }
}
