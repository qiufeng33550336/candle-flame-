using System.Collections.Generic;
using System.Text;
using CandleFlame.Interactions;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 右上角任务栏：只列进行中的任务，进度 &gt; 1 的带上“当前/总数”。
/// 跟 HotbarUI 一样运行时自建 uGUI Canvas，不往场景里塞 Canvas。
/// </summary>
[DefaultExecutionOrder(120)]
[RequireComponent(typeof(QuestManager))]
public class QuestUI : MonoBehaviour
{
    [Header("位置（按 1920×1080 参考分辨率）")]
    [InspectorName("离屏幕右边")]
    [SerializeField, Min(0f)] private float rightMargin = 44f;

    [InspectorName("离屏幕上边")]
    [SerializeField, Min(0f)] private float topMargin = 36f;

    [InspectorName("文字区宽度")]
    [SerializeField, Min(120f)] private float width = 560f;

    [Header("文字样式")]
    [InspectorName("标题")]
    [SerializeField] private string header = "任务";

    [InspectorName("标题字号")]
    [SerializeField, Range(8, 80)] private int headerFontSize = 20;

    [InspectorName("正文字号")]
    [SerializeField, Range(8, 80)] private int fontSize = 24;

    [InspectorName("文字颜色")]
    [SerializeField] private Color textColor = new Color(1f, 0.94f, 0.84f, 0.95f);

    [InspectorName("标题颜色")]
    [SerializeField] private Color headerColor = new Color(1f, 0.78f, 0.42f, 0.95f);

    [InspectorName("行间距")]
    [SerializeField] private float lineSpacing = 8f;

    [InspectorName("描边粗细")]
    [SerializeField, Range(0f, 4f)] private float outlineThickness = 1.6f;

    [Header("烛台 / 袜子数量")]
    [InspectorName("显示数量")]
    [SerializeField] private bool showCounts = true;
    [InspectorName("烛台标签")]
    [SerializeField] private string standLabel = "烛台";
    [InspectorName("袜子标签")]
    [SerializeField] private string stockingLabel = "袜子";

    private QuestManager manager;
    private InteractionController player;
    private GameObject canvasGo;
    private Text headerLabel;
    private Text listLabel;
    private readonly List<QuestData> active = new List<QuestData>();
    private readonly StringBuilder builder = new StringBuilder();

    private void Awake()
    {
        manager = GetComponent<QuestManager>();
        if (manager == null)
        {
            enabled = false;
            return;
        }

        BuildUI();
    }

    private void OnEnable()
    {
        if (manager != null) manager.QuestUpdated += OnQuestUpdated;
        if (player == null) player = FindObjectOfType<InteractionController>(true);
        if (player != null) player.Report += OnPlayerReport;
    }

    private void Start()
    {
        if (player == null)
        {
            player = FindObjectOfType<InteractionController>(true);
            if (player != null) player.Report += OnPlayerReport;
        }
        Refresh();
    }

    private void OnDisable()
    {
        if (manager != null) manager.QuestUpdated -= OnQuestUpdated;
        if (player != null) player.Report -= OnPlayerReport;
    }

    // 烛台点亮 / 袜子放糖不会让 QuestUpdated 响，只有任务完成才响；计数要每次交互都刷新。
    private void OnPlayerReport(string action, string key)
    {
        if (action == "FirstLight" || action == "Filled") Refresh();
    }

    private void OnDestroy()
    {
        if (canvasGo != null) Destroy(canvasGo);
    }

    private void OnQuestUpdated(QuestData data)
    {
        Refresh();
    }

    private void Refresh()
    {
        if (manager == null || listLabel == null) return;

        active.Clear();
        builder.Clear();

        for (int i = 0; i < manager.States.Count; i++)
        {
            QuestData data = manager.States[i];
            if (data.Status != QuestStatus.InProgress) continue;

            QuestSO definition = manager.GetQuestSO(data.QuestId);
            if (definition == null) continue;

            if (builder.Length > 0) builder.Append('\n');
            builder.Append(LocalizedTitle(data.QuestId, definition.Title));
            if (definition.TotalProgress > 1)
                builder.Append("  ").Append(data.CurrentProgress).Append('/').Append(definition.TotalProgress);

            active.Add(data);
        }

        if (showCounts && (manager.IsInProgress("center_candlestick") ||
                           manager.IsInProgress("remaining_candlesticks_and_stockings")))
        {
            CountProgress(out int standsLit, out int standsTotal,
                out int stockingsFilled, out int stockingsTotal);
            if (builder.Length > 0) builder.Append("\n\n");
            builder.Append(CflLang.Pick(standLabel, "Candlesticks")).Append(" (").Append(standsLit).Append('/').Append(standsTotal).Append(')');
            builder.Append("    ").Append(CflLang.Pick(stockingLabel, "Stockings")).Append(" (").Append(stockingsFilled).Append('/').Append(stockingsTotal).Append(')');
        }

        listLabel.text = builder.ToString();

        bool hasHeader = !string.IsNullOrEmpty(header);
        if (headerLabel.gameObject.activeSelf != hasHeader) headerLabel.gameObject.SetActive(hasHeader);
        string shownHeader = CflLang.Pick(header, "QUESTS");
        if (headerLabel.text != shownHeader) headerLabel.text = shownHeader;
        float headerHeight = hasHeader ? headerFontSize + 10f : 0f;
        listLabel.rectTransform.anchoredPosition = new Vector2(0f, -headerHeight);

        bool visible = active.Count > 0;
        if (canvasGo.activeSelf != visible) canvasGo.SetActive(visible);
    }

    private static string LocalizedTitle(string questId, string title)
    {
        if (!CflLang.IsEnglish) return title;
        switch (questId)
        {
            case "enter_mansion": return "Enter the Mansion";
            case "center_candlestick": return "Light the central candlestick and put candy in the stocking";
            case "remaining_candlesticks_and_stockings": return "Light the remaining candlesticks and fill every stocking with candy";
            case "leave_through_front_door": return "Leave through the front door";
            default: return title;
        }
    }

    private static void CountProgress(out int standsLit, out int standsTotal,
        out int stockingsFilled, out int stockingsTotal)
    {
        standsLit = standsTotal = stockingsFilled = stockingsTotal = 0;
        FocusObject[] all = FindObjectsByType<FocusObject>(FindObjectsSortMode.None);
        for (int i = 0; i < all.Length; i++)
        {
            FocusObject f = all[i];
            if (f == null) continue;
            if (f.kind == Kind.Stand)
            {
                standsTotal++;
                if (f.everLit || (f.goods != null && f.goods.lit)) standsLit++;
            }
            else if (f.kind == Kind.Sock)
            {
                stockingsTotal++;
                if (f.completed) stockingsFilled++;
            }
        }
    }

    private void BuildUI()
    {
        canvasGo = new GameObject(name + " Quest Canvas");

        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 99; // 比体力、交互提示、快捷栏低，任务栏不抢它们的视线

        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var rootGo = new GameObject("Quest Root", typeof(RectTransform));
        rootGo.transform.SetParent(canvasGo.transform, false);

        var rootRect = rootGo.GetComponent<RectTransform>();
        rootRect.anchorMin = new Vector2(1f, 1f);
        rootRect.anchorMax = new Vector2(1f, 1f);
        rootRect.pivot = new Vector2(1f, 1f);
        rootRect.anchoredPosition = new Vector2(-rightMargin, -topMargin);
        rootRect.sizeDelta = new Vector2(width, 200f);

        headerLabel = CreateText(rootRect, "Header", header, headerFontSize, headerColor, TextAnchor.UpperRight);
        var headerRect = headerLabel.rectTransform;
        headerRect.anchorMin = new Vector2(0f, 1f);
        headerRect.anchorMax = new Vector2(1f, 1f);
        headerRect.pivot = new Vector2(0.5f, 1f);
        headerRect.anchoredPosition = Vector2.zero;
        headerRect.sizeDelta = new Vector2(0f, headerFontSize + 10f);

        listLabel = CreateText(rootRect, "Task List", string.Empty, fontSize, textColor, TextAnchor.UpperRight);
        var listRect = listLabel.rectTransform;
        listRect.anchorMin = new Vector2(0f, 1f);
        listRect.anchorMax = new Vector2(1f, 1f);
        listRect.pivot = new Vector2(0.5f, 1f);
        listRect.anchoredPosition = new Vector2(0f, -(headerFontSize + 10f));
        listRect.sizeDelta = new Vector2(0f, 0f);
        listLabel.horizontalOverflow = HorizontalWrapMode.Wrap;
        listLabel.verticalOverflow = VerticalWrapMode.Overflow;
        listLabel.lineSpacing = lineSpacing;

        canvasGo.SetActive(false);
    }

    private Text CreateText(Transform parent, string objectName, string content, int size, Color color, TextAnchor alignment)
    {
        var go = new GameObject(objectName, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);

        var text = go.GetComponent<Text>();
        text.font = CreateFont(size);
        text.fontSize = size;
        text.color = color;
        text.fontStyle = FontStyle.Bold;
        text.alignment = alignment;
        text.text = content;
        text.raycastTarget = false;
        text.supportRichText = false;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;

        var outline = go.AddComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.9f);
        outline.effectDistance = new Vector2(outlineThickness, -outlineThickness);
        outline.useGraphicAlpha = true;

        return text;
    }

    private static Font CreateFont(int size)
    {
        Font created = Font.CreateDynamicFontFromOSFont(
            new[] { "Microsoft YaHei", "SimHei", "PingFang SC", "Noto Sans CJK SC", "Arial" },
            Mathf.Max(8, size));

        if (created == null) created = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (created == null) created = Resources.GetBuiltinResource<Font>("Arial.ttf");
        return created;
    }
}
