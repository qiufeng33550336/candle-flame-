using CandleFlame.Interactions;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>GameOver 的类型：被怪物抓到的非正常死亡 / 在黑暗里被恐惧吞掉的死亡 / 到达正常结局。</summary>
public enum GameOverKind
{
    AbnormalDeath,
    NormalEnding,
    FearDeath
}

/// <summary>
/// 结局 / 死亡界面：Canvas 和按钮全部在运行时自建，不往场景里塞 UI。
/// 风格沿用主菜单 CflMainMenu（系统中文动态字体 + 暖色文字 + 同样的按钮配色）。
///
///   • 非正常死亡（被怪物抓到）：黑底 + 红色「你被抓住了 / GAME OVER」，
///     主按钮「重新开始游戏」（重新加载当前场景），次按钮「返回主界面」。
///   • 正常结局（车内结局演出结束）：半透明黑底，保留黑屏字幕最后一句，
///     显示「结局 / THE END」和「返回主界面」按钮。
///
/// 调用方式：
///   GameOverUI.Show(GameOverKind.AbnormalDeath);
///   GameOverUI.Show(GameOverKind.NormalEnding);
///   GameOverUI.ShowAbnormalDeath(); / GameOverUI.ShowNormalEnding();
/// </summary>
[AddComponentMenu("CFL/UI/Game Over UI")]
[DisallowMultipleComponent]
public class GameOverUI : MonoBehaviour
{
    public static GameOverUI Instance { get; private set; }

    [SerializeField] private string mainMenuSceneName = "MainMenu";

    [InspectorName("重新开始加载的场景（留空 = 重新加载当前场景）")]
    [SerializeField] private string restartSceneName = string.Empty;

    private GameObject rootCanvas;
    private CanvasGroup group;
    private GameOverKind currentKind;
    private bool loading;

    // ---------------- 静态入口 ----------------

    public static GameOverUI Show(GameOverKind kind)
    {
        if (Instance == null)
        {
            GameOverUI existing = FindObjectOfType<GameOverUI>(true);
            if (existing != null) Instance = existing;
        }
        if (Instance == null)
        {
            var go = new GameObject("GameOverUI");
            Instance = go.AddComponent<GameOverUI>();
        }
        Instance.Build(kind);
        return Instance;
    }

    /// <summary>被怪物抓到的非正常死亡界面（带「重新开始游戏」）。</summary>
    public static void ShowAbnormalDeath() => Show(GameOverKind.AbnormalDeath);

    /// <summary>恐惧机制触发的死亡界面（黑暗 10 秒恐惧 + 恐惧 10 秒倒下）。</summary>
    public static void ShowFearDeath() => Show(GameOverKind.FearDeath);

    /// <summary>正常结局界面（带「返回主界面」）。</summary>
    public static void ShowNormalEnding() => Show(GameOverKind.NormalEnding);

    public GameOverKind Kind => currentKind;

    // ---------------- 生命周期 ----------------

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // ---------------- 构建 UI ----------------

    private void Build(GameOverKind kind)
    {
        currentKind = kind;
        loading = false;

        EnsureEventSystem();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        // 演奏期间不让玩家继续交互；换场景前会复位
        PlayerInteraction.InteractionLocked = true;

        if (rootCanvas != null) Destroy(rootCanvas);

        bool death = kind != GameOverKind.NormalEnding;

        var canvasGo = new GameObject("GameOver Canvas");
        canvasGo.transform.SetParent(transform, false);
        rootCanvas = canvasGo;

        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32767; // 比死亡黑屏(32760)/演出字幕(32760) 更高

        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();

        group = canvasGo.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = true;
        group.interactable = false;

        // 背景
        var bg = new GameObject("Background", typeof(RectTransform), typeof(Image));
        bg.transform.SetParent(canvasGo.transform, false);
        Stretch(bg.GetComponent<RectTransform>());
        var bgImage = bg.GetComponent<Image>();
        bgImage.color = death
            ? new Color(0.015f, 0.01f, 0.012f, 0.96f)
            : new Color(0f, 0f, 0f, 0.35f);
        bgImage.raycastTarget = true; // 挡住下面的点击

        if (death)
        {
            BuildDeath(canvasGo.transform, kind);
        }
        else
        {
            BuildNormalEnding(canvasGo.transform);
        }

        HideGameplayHud();
        StartCoroutine(FadeIn());
    }

    /// <summary>把游戏里的 HUD（任务栏、快捷栏、体力、交互提示等）藏起来，避免盖在 GameOver 界面上。</summary>
    private void HideGameplayHud()
    {
        foreach (var hud in FindObjectsOfType<InteractionHud>(true))
            if (hud != null) hud.enabled = false;
        foreach (var prompt in FindObjectsOfType<InteractionPromptUI>(true))
            if (prompt != null) prompt.enabled = false;
        foreach (var quest in FindObjectsOfType<QuestUI>(true))
            if (quest != null) quest.enabled = false;
        foreach (var stamina in FindObjectsOfType<StaminaHUD>(true))
            if (stamina != null) stamina.enabled = false;
        foreach (var hotbar in FindObjectsOfType<HotbarUI>(true))
            if (hotbar != null) hotbar.enabled = false;
        // 同时停掉交互/移动/视角脚本，避免 GameOver 界面出现后还能在后头打开档案或移动
        foreach (var controller in FindObjectsOfType<InteractionController>(true))
            if (controller != null) controller.enabled = false;
        foreach (var look in FindObjectsOfType<PlayerLook>(true))
            if (look != null) look.enabled = false;
        foreach (var motor in FindObjectsOfType<PlayerMotor>(true))
            if (motor != null) motor.enabled = false;
        foreach (var interaction in FindObjectsOfType<PlayerInteraction>(true))
            if (interaction != null) interaction.enabled = false;

        Canvas[] canvases = FindObjectsOfType<Canvas>(true);
        foreach (var c in canvases)
        {
            if (c == null) continue;
            if (c.gameObject == rootCanvas || c.transform.IsChildOf(transform)) continue;
            if (c.gameObject.activeSelf) c.gameObject.SetActive(false);
        }
    }

    private void BuildDeath(Transform parent, GameOverKind kind)
    {
        bool fear = kind == GameOverKind.FearDeath;
        var title = CreateText(parent, "Title", fear ? "CONSUMED BY FEAR" : "YOU WERE CAUGHT", fear ? 78 : 88,
            new Vector2(0f, 170f), new Vector2(1400f, 140f), new Color(0.86f, 0.22f, 0.18f, 1f));
        AddShadow(title, new Color(0f, 0f, 0f, 0.9f), new Vector2(4f, -4f));

        var subtitle = CreateText(parent, "Subtitle", "GAME OVER", 34, new Vector2(0f, 55f),
            new Vector2(900f, 50f), new Color(0.58f, 0.30f, 0.26f, 1f));
        AddShadow(subtitle, new Color(0f, 0f, 0f, 0.7f), new Vector2(1.5f, -1.5f));

        CreateImage(parent, "Divider", new Vector2(0f, 0f), new Vector2(360f, 2f),
            new Color(0.48f, 0.20f, 0.17f, 0.85f));

        var restartButton = CreateButton(parent, "Restart Button", "RESTART GAME", new Vector2(0f, -125f),
            new Vector2(460f, 88f), 36, new[]
            {
                new Color(0.22f, 0.08f, 0.08f, 1f),
                new Color(0.45f, 0.16f, 0.14f, 1f),
                new Color(0.62f, 0.22f, 0.18f, 1f),
            }, new Color(0.96f, 0.90f, 0.86f, 1f));
        restartButton.onClick.AddListener(OnRestartClicked);

        var menuButton = CreateButton(parent, "Menu Button", "MAIN MENU", new Vector2(0f, -235f),
            new Vector2(460f, 72f), 28, new[]
            {
                new Color(0.12f, 0.11f, 0.12f, 1f),
                new Color(0.28f, 0.24f, 0.22f, 1f),
                new Color(0.40f, 0.32f, 0.26f, 1f),
            }, new Color(0.90f, 0.86f, 0.80f, 1f));
        menuButton.onClick.AddListener(OnReturnToMenuClicked);

        var eventSystem = EventSystem.current;
        if (eventSystem == null) eventSystem = FindObjectOfType<EventSystem>();
        if (eventSystem != null) eventSystem.firstSelectedGameObject = restartButton.gameObject;
    }

    private void BuildNormalEnding(Transform parent)
    {
        // 标题放在屏幕上方，中间留给黑屏字幕最后一句（红字），按钮放下方
        var title = CreateText(parent, "Title", "THE END", 100, new Vector2(0f, 290f),
            new Vector2(1200f, 150f), new Color(0.96f, 0.86f, 0.68f, 1f));
        AddShadow(title, new Color(0f, 0f, 0f, 0.85f), new Vector2(4f, -4f));

        var subtitle = CreateText(parent, "Subtitle", "CANDLE FLAME", 30, new Vector2(0f, 160f),
            new Vector2(900f, 50f), new Color(0.62f, 0.55f, 0.45f, 1f));
        AddShadow(subtitle, new Color(0f, 0f, 0f, 0.6f), new Vector2(1.5f, -1.5f));

        CreateImage(parent, "Divider", new Vector2(0f, 100f), new Vector2(300f, 2f),
            new Color(0.55f, 0.43f, 0.27f, 0.8f));

        var menuButton = CreateButton(parent, "Menu Button", "MAIN MENU", new Vector2(0f, -300f),
            new Vector2(460f, 88f), 34, new[]
            {
                new Color(0.14f, 0.15f, 0.19f, 1f),
                new Color(0.34f, 0.26f, 0.17f, 1f),
                new Color(0.50f, 0.37f, 0.22f, 1f),
            }, new Color(0.94f, 0.90f, 0.82f, 1f));
        menuButton.onClick.AddListener(OnReturnToMenuClicked);

        var eventSystem = EventSystem.current;
        if (eventSystem == null) eventSystem = FindObjectOfType<EventSystem>();
        if (eventSystem != null) eventSystem.firstSelectedGameObject = menuButton.gameObject;
    }

    private System.Collections.IEnumerator FadeIn()
    {
        float t = 0f;
        const float duration = 0.45f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            if (group != null) group.alpha = Mathf.Clamp01(t / duration);
            yield return null;
        }
        if (group != null)
        {
            group.alpha = 1f;
            group.interactable = true;
        }
    }

    // ---------------- 按钮回调 ----------------

    public void OnRestartClicked()
    {
        if (loading) return;
        loading = true;

        string sceneName = string.IsNullOrWhiteSpace(restartSceneName)
            ? SceneManager.GetActiveScene().name
            : restartSceneName;
        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError("GameOverUI：重新开始的场景 \"" + sceneName + "\" 不在 Build Settings 里。", this);
            loading = false;
            return;
        }

        ResetBeforeSceneChange();
        SceneManager.LoadScene(sceneName);
    }

    public void OnReturnToMenuClicked()
    {
        if (loading) return;
        loading = true;

        string sceneName = string.IsNullOrWhiteSpace(mainMenuSceneName) ? "MainMenu" : mainMenuSceneName;
        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError("GameOverUI：主界面场景 \"" + sceneName + "\" 不在 Build Settings 里。", this);
            loading = false;
            return;
        }

        ResetBeforeSceneChange();
        SceneManager.LoadScene(sceneName);
    }

    private static void ResetBeforeSceneChange()
    {
        Time.timeScale = 1f;
        if (PlayerInteraction.InteractionLocked) PlayerInteraction.InteractionLocked = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    // ---------------- 工具 ----------------

    private static void EnsureEventSystem()
    {
        EventSystem eventSystem = EventSystem.current;
        if (eventSystem == null) eventSystem = FindObjectOfType<EventSystem>();
        if (eventSystem == null)
        {
            var go = new GameObject("EventSystem");
            eventSystem = go.AddComponent<EventSystem>();
            go.AddComponent<StandaloneInputModule>();
        }
        eventSystem.sendNavigationEvents = true;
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

    private static Text CreateText(Transform parent, string objectName, string content, int fontSize,
        Vector2 anchoredPosition, Vector2 size, Color color)
    {
        var go = new GameObject(objectName, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        var rect = go.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = size;

        var text = go.GetComponent<Text>();
        text.font = CreateFont(fontSize);
        text.fontSize = fontSize;
        text.fontStyle = FontStyle.Bold;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = color;
        text.text = content;
        text.raycastTarget = false;
        text.supportRichText = false;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        return text;
    }

    private static Image CreateImage(Transform parent, string objectName, Vector2 anchoredPosition,
        Vector2 size, Color color)
    {
        var go = new GameObject(objectName, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var rect = go.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = size;
        var image = go.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static Button CreateButton(Transform parent, string objectName, string label, Vector2 anchoredPosition,
        Vector2 size, int fontSize, Color[] palette, Color textColor)
    {
        var go = new GameObject(objectName, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        var rect = go.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = size;

        var image = go.GetComponent<Image>();
        image.color = Color.white;

        var button = go.GetComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.ColorTint;
        var colors = button.colors;
        colors.normalColor = palette[0];
        colors.highlightedColor = palette[1];
        colors.pressedColor = palette[2];
        colors.selectedColor = palette[1];
        colors.disabledColor = new Color(0.1f, 0.1f, 0.1f, 0.5f);
        colors.fadeDuration = 0.08f;
        colors.colorMultiplier = 1f;
        button.colors = colors;

        var text = CreateText(go.transform, "Label", label, fontSize, Vector2.zero, size, textColor);
        text.rectTransform.anchorMin = Vector2.zero;
        text.rectTransform.anchorMax = Vector2.one;
        text.rectTransform.sizeDelta = Vector2.zero;
        text.rectTransform.anchoredPosition = Vector2.zero;
        return button;
    }

    private static void AddShadow(Text text, Color color, Vector2 distance)
    {
        var shadow = text.gameObject.AddComponent<Shadow>();
        shadow.effectColor = color;
        shadow.effectDistance = distance;
        shadow.useGraphicAlpha = true;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}

