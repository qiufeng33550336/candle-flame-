using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 《烛火》主菜单：Canvas 和按钮都在运行时自建，场景里只挂这一个组件。
/// 轻量版，不依赖 TextMesh Pro、本地化或 PAW 工程里的其它脚本。
/// </summary>
[DisallowMultipleComponent]
public class CflMainMenu : MonoBehaviour
{
    [SerializeField] private string startSceneName = "SampleScene";

    private bool loading;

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
        bgImage.color = new Color(0.022f, 0.025f, 0.035f, 1f);
        bgImage.raycastTarget = false;

        var title = CreateText(canvasGo.transform, "Title", "烛火", 170, new Vector2(0f, 210f),
            new Vector2(1200f, 240f), new Color(0.96f, 0.86f, 0.68f, 1f));
        AddShadow(title, new Color(0f, 0f, 0f, 0.85f), new Vector2(4f, -4f));

        var subtitle = CreateText(canvasGo.transform, "Subtitle", "CANDLE FLAME", 28, new Vector2(0f, 52f),
            new Vector2(900f, 50f), new Color(0.62f, 0.55f, 0.45f, 1f));
        AddShadow(subtitle, new Color(0f, 0f, 0f, 0.6f), new Vector2(1.5f, -1.5f));

        CreateText(canvasGo.transform, "Tagline", "圣诞夜 · 把糖放进袜子", 24, new Vector2(0f, -18f),
            new Vector2(900f, 40f), new Color(0.55f, 0.57f, 0.62f, 1f));

        var line = CreateImage(canvasGo.transform, "Divider", new Vector2(0f, -80f), new Vector2(260f, 2f),
            new Color(0.55f, 0.43f, 0.27f, 0.75f));

        var playButton = CreateButton(canvasGo.transform, "Play Button", "开始游戏", new Vector2(0f, -160f),
            new Vector2(420f, 88f), 36);
        playButton.onClick.AddListener(OnStartGame);

        var quitButton = CreateButton(canvasGo.transform, "Quit Button", "退出游戏", new Vector2(0f, -270f),
            new Vector2(420f, 74f), 28);
        quitButton.onClick.AddListener(OnQuitGame);

        CreateText(canvasGo.transform, "Hint", "鼠标点击或按 Enter", 20, new Vector2(0f, -470f),
            new Vector2(600f, 30f), new Color(0.4f, 0.42f, 0.47f, 1f));

        var eventSystem = EventSystem.current;
        if (eventSystem == null) eventSystem = FindObjectOfType<EventSystem>();
        if (eventSystem != null) eventSystem.firstSelectedGameObject = playButton.gameObject;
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

        var button = go.GetComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.ColorTint;
        var colors = button.colors;
        colors.normalColor = new Color(0.14f, 0.15f, 0.19f, 1f);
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
