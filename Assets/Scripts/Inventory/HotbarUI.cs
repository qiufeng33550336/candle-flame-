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
    [SerializeField] private CflInventoryAdapter matchState;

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

    [Header("糖果图标（横向可单独拉宽，不保持原比例）")]
    [InspectorName("糖果图标宽度（×格子边长）")]
    [SerializeField, Range(0.2f, 1f)] private float candyIconWidth = 0.84f;

    [InspectorName("糖果图标高度（×格子边长）")]
    [SerializeField, Range(0.2f, 1f)] private float candyIconHeight = 0.74f;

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

    [Header("切换物品名称提示")]
    [InspectorName("名称字号")]
    [SerializeField, Min(8)] private int itemNameFontSize = 26;
    [InspectorName("名称颜色")]
    [SerializeField] private Color itemNameColor = new Color(1f, 0.94f, 0.82f, 1f);
    [InspectorName("保持显示秒数")]
    [SerializeField, Min(0f)] private float itemNameHoldSeconds = 1f;
    [InspectorName("淡出秒数")]
    [SerializeField, Min(0f)] private float itemNameFadeSeconds = 0.35f;
    [InspectorName("离屏幕底边距离")]
    [SerializeField, Min(0f)] private float itemNameBottomOffset = 250f;

    [Header("火柴熄灭提示")]
    [InspectorName("提示字号")]
    [SerializeField, Min(8)] private int lightOutFontSize = 24;
    [InspectorName("提示颜色（与火柴光同色）")]
    [SerializeField] private Color lightOutColor = new Color(1f, 0.62f, 0.28f, 1f);
    [InspectorName("保持秒数")]
    [SerializeField, Min(0f)] private float lightOutHoldSeconds = 1.5f;
    [InspectorName("淡出秒数")]
    [SerializeField, Min(0f)] private float lightOutFadeSeconds = 0.45f;

    private class SlotView
    {
        public Image border;
        public Image background;
        public Image cooldownFill;
        public Image icon;
        public Text glyph;
        public Text count;
        public Text index;
    }

    private GameObject canvasGo;
    private Font font;
    private readonly SlotView[] slotViews = new SlotView[Inventory.SlotCount];
    private SlotView candyView;
    private Text litMatchLabel;
    private Text itemNameLabel;
    private float itemNameRemaining;
    private Text lightOutNotice;
    private float lightOutRemaining;
    private int shownLitSeconds = int.MinValue;

    private void Awake()
    {
        if (inventory == null) inventory = GetComponent<Inventory>();
        if (matchState == null) matchState = GetComponent<CflInventoryAdapter>();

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
        if (matchState != null) matchState.MatchExpired += OnMatchExpired;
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
        if (matchState != null) matchState.MatchExpired -= OnMatchExpired;
    }

    private void OnDestroy()
    {
        if (canvasGo != null) Destroy(canvasGo);
    }

    private void OnSelectionChanged(int index)
    {
        Refresh();
        ShowItemName(index);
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
        Sprite candySprite = CflItemIconSprites.GetCandy();
        if (candySprite != null)
        {
            candyView.icon.sprite = candySprite;
            candyView.icon.color = Color.white;
            candyView.icon.enabled = true;
            candyView.icon.preserveAspect = false;
            candyView.icon.rectTransform.sizeDelta = new Vector2(slotSize * candyIconWidth, slotSize * candyIconHeight);
            candyView.glyph.text = string.Empty;
        }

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

        // 切换物品时在屏幕中下部显示物品名；由 OnSelectionChanged 触发。
        itemNameLabel = CreateText(canvasGo.transform, "Item Name", string.Empty, itemNameFontSize, itemNameColor, TextAnchor.MiddleCenter);
        var nameRect = itemNameLabel.rectTransform;
        nameRect.anchorMin = new Vector2(0.5f, 0f);
        nameRect.anchorMax = new Vector2(0.5f, 0f);
        nameRect.pivot = new Vector2(0.5f, 0.5f);
        nameRect.anchoredPosition = new Vector2(0f, itemNameBottomOffset);
        nameRect.sizeDelta = new Vector2(900f, itemNameFontSize + 20f);
        itemNameLabel.gameObject.SetActive(false);

        // 火柴自然烧完时，在物品栏正上方弹一行提示；颜色跟火柴光一样。
        lightOutNotice = CreateText(rootRect, "Light Out Notice", CflLang.Pick("光源熄灭了！", "The light went out!"), lightOutFontSize, lightOutColor, TextAnchor.LowerCenter);
        var noticeRect = lightOutNotice.rectTransform;
        noticeRect.anchorMin = new Vector2(0f, 1f);
        noticeRect.anchorMax = new Vector2(0f, 1f);
        noticeRect.pivot = new Vector2(0.5f, 0f);
        noticeRect.anchoredPosition = new Vector2(slotSize + candyGap + hotbarWidth * 0.5f, 36f);
        noticeRect.sizeDelta = new Vector2(500f, lightOutFontSize + 12f);
        lightOutNotice.gameObject.SetActive(false);

        Refresh();
    }

    private void Update()
    {
        UpdateItemName();
        UpdateLightOutNotice();
        UpdateCooldownVisuals();

        if (litMatchLabel == null || matchState == null) return;

        int litSlot = matchState.LitMatchSlotIndex;
        bool lit = litSlot >= 0;
        if (litMatchLabel.gameObject.activeSelf != lit) litMatchLabel.gameObject.SetActive(lit);
        if (!lit)
        {
            shownLitSeconds = int.MinValue;
            return;
        }

        // 提示跟着火柴所在的格子走，而且只显示“数字s”。
        litMatchLabel.rectTransform.anchoredPosition = new Vector2(GetSlotCenterX(litSlot), 6f);

        int seconds = Mathf.Max(1, Mathf.CeilToInt(matchState.LitMatchRemaining));
        if (seconds == shownLitSeconds) return;

        shownLitSeconds = seconds;
        litMatchLabel.text = seconds + "s";
    }

    private void OnMatchExpired()
    {
        if (lightOutNotice == null) return;
        lightOutNotice.color = lightOutColor;
        lightOutNotice.gameObject.SetActive(true);
        lightOutRemaining = lightOutHoldSeconds + lightOutFadeSeconds;
    }

    private void UpdateLightOutNotice()
    {
        if (lightOutNotice == null || !lightOutNotice.gameObject.activeSelf) return;

        lightOutRemaining -= Time.unscaledDeltaTime;
        float fade = Mathf.Max(0.0001f, lightOutFadeSeconds);
        float alpha;
        if (lightOutHoldSeconds > 0f && lightOutRemaining > fade)
            alpha = 1f;
        else if (lightOutRemaining > 0f)
            alpha = Mathf.Clamp01(lightOutRemaining / fade);
        else
        {
            lightOutRemaining = 0f;
            lightOutNotice.gameObject.SetActive(false);
            return;
        }

        Color color = lightOutColor;
        color.a *= alpha;
        lightOutNotice.color = color;
    }

    private void ShowItemName(int index)
    {
        if (itemNameLabel == null || inventory == null) return;
        InventorySlot slot = inventory.Slots[index];
        if (slot.IsEmpty)
        {
            // 切到空格 = 空手，旧名字立刻收掉。
            itemNameRemaining = 0f;
            itemNameLabel.gameObject.SetActive(false);
            return;
        }

        // 还没淡完就切了别的：直接换成新名字，重新从满透明度、完整时长开始。
        itemNameLabel.text = CflItems.GetDisplayName(slot.type);
        itemNameLabel.color = itemNameColor;
        itemNameLabel.gameObject.SetActive(true);
        itemNameRemaining = itemNameHoldSeconds + itemNameFadeSeconds;
    }

    private void UpdateItemName()
    {
        if (itemNameLabel == null || !itemNameLabel.gameObject.activeSelf) return;

        itemNameRemaining -= Time.unscaledDeltaTime;
        float fade = Mathf.Max(0.0001f, itemNameFadeSeconds);
        float alpha;
        if (itemNameHoldSeconds > 0f && itemNameRemaining > fade)
            alpha = 1f;
        else if (itemNameRemaining > 0f)
            alpha = Mathf.Clamp01(itemNameRemaining / fade);
        else
        {
            itemNameRemaining = 0f;
            itemNameLabel.gameObject.SetActive(false);
            return;
        }

        Color color = itemNameColor;
        color.a *= alpha;
        itemNameLabel.color = color;
    }

    private void UpdateCooldownVisuals()
    {
        int litSlot = matchState != null ? matchState.LitMatchSlotIndex : -1;
        float fraction = 0f;
        if (litSlot >= 0)
        {
            float duration = Mathf.Max(0.01f, matchState.LitMatchDuration);
            fraction = Mathf.Clamp01(matchState.LitMatchRemaining / duration);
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

        // 模型快照图标；没有图的物品（刀）仍显示上面的单字占位。
        var iconGo = new GameObject("Icon Image", typeof(RectTransform), typeof(Image));
        var iconRect = iconGo.GetComponent<RectTransform>();
        iconRect.SetParent(rootRect, false);
        iconRect.anchorMin = new Vector2(0.5f, 0.5f);
        iconRect.anchorMax = new Vector2(0.5f, 0.5f);
        iconRect.pivot = new Vector2(0.5f, 0.5f);
        iconRect.anchoredPosition = new Vector2(0f, 1.5f);
        iconRect.sizeDelta = new Vector2(slotSize * 0.66f, slotSize * 0.66f);
        view.icon = iconGo.GetComponent<Image>();
        view.icon.raycastTarget = false;
        view.icon.preserveAspect = true;
        view.icon.enabled = false;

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

            Sprite iconSprite = slot.IsEmpty ? null : CflItemIconSprites.Get(slot.type);
            if (view.icon != null)
            {
                bool showIcon = iconSprite != null;
                if (view.icon.enabled != showIcon) view.icon.enabled = showIcon;
                if (showIcon)
                {
                    view.icon.sprite = iconSprite;
                    view.icon.color = Color.white;
                }
            }

            view.glyph.text = slot.IsEmpty || iconSprite != null ? string.Empty : CflItems.GetGlyph(slot.type);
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
        // 有物品就显示数量（只有一个也显示 1）；空格子才不显示。
        return slot.count.ToString();
    }
}
