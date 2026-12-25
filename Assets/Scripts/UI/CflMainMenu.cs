using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// 《烛火》主菜单：Canvas 和按钮都在运行时自建，场景里只挂这一个组件。
/// 轻量版，不依赖 TextMesh Pro、本地化或 PAW 工程里的其它脚本。
/// </summary>
[DisallowMultipleComponent]
public class CflMainMenu : MonoBehaviour
{
    [SerializeField] private string startSceneName = "SampleScene";

    [Header("试玩说明（屏幕下边缘）")]
    [SerializeField, TextArea(1, 3)] private string playtestNotice = "试玩版：游戏仍在制作中，可能存在 Bug 或未完成内容，敬请谅解。";
    [SerializeField] private int noticeFontSize = 20;
    [SerializeField] private float noticeBottomOffset = 34f;

    private bool loading;
    private Image glowImage;
    private GameObject menuCanvasGo;
    private Button startButton;

    private void Awake()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        Time.timeScale = 1f;

        EnsureCamera();
        EnsureEventSystem();
        BuildUi();
    }

    private void EnsureCamera()
    {
        if (Camera.main != null) return;

        var camGo = new GameObject("Menu Camera");
        camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.022f, 0.025f, 0.035f, 1f);
        cam.orthographic = true;
        cam.depth = -1f;
        camGo.AddComponent<AudioListener>();
    }

    private void EnsureEventSystem()
    {
        var eventSystem = FindObjectOfType<EventSystem>();
        if (eventSystem == null)
        {
            var go = new GameObject("EventSystem");
            eventSystem = go.AddComponent<EventSystem>();
            go.AddComponent<StandaloneInputModule>();
        }
        eventSystem.sendNavigationEvents = true;
    }

    private void BuildUi()
    {
        var canvasGo = new GameObject("Main Menu Canvas");
        canvasGo.transform.SetParent(transform, false);
        menuCanvasGo = canvasGo;
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;

        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();

        var background = new GameObject("Background", typeof(RectTransform), typeof(Image));
        background.transform.SetParent(canvasGo.transform, false);
        Stretch(background.GetComponent<RectTransform>());
        var bgImage = background.GetComponent<Image>();
        bgImage.color = new Color(0.016f, 0.018f, 0.026f, 1f);
        bgImage.raycastTarget = false;

        // 烛火暖光：从中间往外淡的暖色，带一点明暗呼吸。
        var glowGo = new GameObject("Candle Glow", typeof(RectTransform), typeof(Image));
        glowGo.transform.SetParent(canvasGo.transform, false);
        var glowRect = glowGo.GetComponent<RectTransform>();
        glowRect.anchorMin = glowRect.anchorMax = new Vector2(0.5f, 0.5f);
        glowRect.pivot = new Vector2(0.5f, 0.5f);
        glowRect.anchoredPosition = new Vector2(0f, 70f);
        glowRect.sizeDelta = new Vector2(1500f, 900f);
        glowImage = glowGo.GetComponent<Image>();
        glowImage.sprite = CreateGlowSprite();
        glowImage.color = new Color(1f, 0.60f, 0.30f, 0.28f);
        glowImage.raycastTarget = false;

        int titleSize = CflLang.IsEnglish ? 132 : 180;
        var title = CreateText(canvasGo.transform, "Title", CflLang.Pick("烛火", "Candle Flame"), titleSize,
            new Vector2(0f, 190f), new Vector2(1200f, 250f), new Color(0.97f, 0.87f, 0.69f, 1f));
        AddShadow(title, new Color(0f, 0f, 0f, 0.85f), new Vector2(4f, -4f));
        var titleOutline = title.gameObject.AddComponent<Outline>();
        titleOutline.effectColor = new Color(0.23f, 0.11f, 0.04f, 0.9f);
        titleOutline.effectDistance = new Vector2(2.5f, -2.5f);
        titleOutline.useGraphicAlpha = true;

        var subtitle = CreateText(canvasGo.transform, "Subtitle",
            CflLang.Pick("C A N D L E   F L A M E", "A CHRISTMAS EVE TALE"), 26, new Vector2(0f, 36f),
            new Vector2(900f, 50f), new Color(0.66f, 0.56f, 0.43f, 1f));
        AddShadow(subtitle, new Color(0f, 0f, 0f, 0.6f), new Vector2(1.5f, -1.5f));

        CreateImage(canvasGo.transform, "Divider", new Vector2(0f, -32f), new Vector2(360f, 2f),
            new Color(0.58f, 0.44f, 0.27f, 0.65f));

        var playButton = CreateButton(canvasGo.transform, "Play Button", CflLang.Pick("开始游戏", "Start Game"), new Vector2(0f, -130f),
            new Vector2(420f, 86f), 34);
        startButton = playButton;
        playButton.onClick.AddListener(OnStartGame);

        var quitButton = CreateButton(canvasGo.transform, "Quit Button", CflLang.Pick("退出游戏", "Quit Game"), new Vector2(0f, -238f),
            new Vector2(420f, 68f), 26);
        quitButton.onClick.AddListener(OnQuitGame);

        var languageButton = CreateButton(canvasGo.transform, "Language Button",
            CflLang.Pick("语言：中文", "Language: English"), Vector2.zero, new Vector2(300f, 54f), 22);
        var languageRect = languageButton.GetComponent<RectTransform>();
        languageRect.anchorMin = languageRect.anchorMax = new Vector2(1f, 1f);
        languageRect.pivot = new Vector2(1f, 1f);
        languageRect.anchoredPosition = new Vector2(-40f, -30f);
        languageButton.onClick.AddListener(OnToggleLanguage);

        CreateText(canvasGo.transform, "Hint", CflLang.Pick("点击，或按 Enter", "Click or press Enter"), 19, new Vector2(0f, -368f),
            new Vector2(600f, 30f), new Color(0.43f, 0.42f, 0.45f, 1f));

        // 试玩说明：屏幕最下边，不抢标题和按钮。
        var notice = CreateText(canvasGo.transform, "Playtest Notice",
            CflLang.Pick(playtestNotice, "Playtest build: the game is still in development. Bugs and unfinished content may appear. Thank you for your understanding."), noticeFontSize,
            Vector2.zero, new Vector2(1600f, noticeFontSize + 16f), new Color(0.55f, 0.52f, 0.47f, 0.78f));
        var noticeRect = notice.rectTransform;
        noticeRect.anchorMin = noticeRect.anchorMax = new Vector2(0.5f, 0f);
        noticeRect.pivot = new Vector2(0.5f, 0f);
        noticeRect.anchoredPosition = new Vector2(0f, noticeBottomOffset);

        var eventSystem = EventSystem.current;
        if (eventSystem == null) eventSystem = FindObjectOfType<EventSystem>();
        if (eventSystem != null)
        {
            eventSystem.firstSelectedGameObject = playButton.gameObject;
            eventSystem.SetSelectedGameObject(playButton.gameObject);
        }
    }

    private void Update()
    {
        if (glowImage != null)
        {
            Color c = glowImage.color;
            float noise = Mathf.PerlinNoise(Time.unscaledTime * 1.2f, 0.37f);
            c.a = 0.22f + 0.10f * noise;
            glowImage.color = c;
        }

        if (loading) return;

        bool enter;
#if ENABLE_INPUT_SYSTEM
        var kb = Keyboard.current;
        enter = kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame);
#else
        enter = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
#endif
        if (!enter) return;
        var eventSystem = EventSystem.current;
        if (eventSystem == null || eventSystem.currentSelectedGameObject == null ||
            (startButton != null && eventSystem.currentSelectedGameObject == startButton.gameObject))
            OnStartGame();
    }

    private static Sprite CreateGlowSprite()
    {
        const int size = 256;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.name = "CFLMenuGlow";
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f;
                float v = (y + 0.5f) / size * 2f - 1f;
                float a = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Sqrt(u * u + v * v)), 2.4f);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply(false);
        return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    private void OnDestroy()
    {
        if (glowImage != null && glowImage.sprite != null)
        {
            Destroy(glowImage.sprite.texture);
            Destroy(glowImage.sprite);
        }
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
        Vector2 size, int fontSize)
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
        var border = go.AddComponent<Outline>();
        border.effectColor = new Color(0.56f, 0.42f, 0.26f, 0.5f);
        border.effectDistance = new Vector2(1.5f, -1.5f);
        border.useGraphicAlpha = true;

        var button = go.GetComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.ColorTint;
        var colors = button.colors;
        colors.normalColor = new Color(0.13f, 0.12f, 0.11f, 0.96f);
        colors.highlightedColor = new Color(0.34f, 0.26f, 0.17f, 1f);
        colors.pressedColor = new Color(0.5f, 0.37f, 0.22f, 1f);
        colors.selectedColor = new Color(0.34f, 0.26f, 0.17f, 1f);
        colors.disabledColor = new Color(0.1f, 0.1f, 0.1f, 0.5f);
        colors.fadeDuration = 0.08f;
        colors.colorMultiplier = 1f;
        button.colors = colors;

        var text = CreateText(go.transform, "Label", label, fontSize, Vector2.zero, size,
            new Color(0.94f, 0.9f, 0.82f, 1f));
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

    public void OnToggleLanguage()
    {
        CflLang.Toggle();
        if (glowImage != null && glowImage.sprite != null)
        {
            Destroy(glowImage.sprite.texture);
            Destroy(glowImage.sprite);
        }
        if (menuCanvasGo != null) Destroy(menuCanvasGo);
        BuildUi();
    }

    public void OnStartGame()
    {
        if (loading) return;
        loading = true;

        string sceneName = string.IsNullOrWhiteSpace(startSceneName) ? "SampleScene" : startSceneName;
        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError("CflMainMenu：场景 \"" + sceneName + "\" 不在 Build Settings 的场景列表里。", this);
            loading = false;
            return;
        }

        Time.timeScale = 1f;
        SceneManager.LoadScene(sceneName);
    }

    public void OnQuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
