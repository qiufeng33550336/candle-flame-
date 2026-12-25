using System.Collections;
using System.Collections.Generic;
using CandleFlame.Interactions;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// 对话 1（开场：刚下车，车旁，录音机里老板的声音）：
///   老板（录音机）：晚上好，圣诞夜的闲人……把糖放进袜子，四只都要放……
///   莉莉丝：……就这 / 真是麻烦啊，这种时候…… / 要不是报酬多，一栋房子……
///
/// 触发：场景加载后自动播一次（开场对话）。
/// 表现：运行时自建一个底部对白框（沿用 CarEndingSequence 的暖色描边风格）+ 录音机杂音，
/// 字号/文案/停留时间都能在 Inspector 改。播放期间暂停时间并锁住玩家操作。
/// 空格 / 回车 / 鼠标左键 / 手柄南键 可以提前进入下一句。
/// </summary>
[AddComponentMenu("CFL/Story/开场对话 1（录音机老板）")]
[DisallowMultipleComponent]
public sealed class OpeningDialogue1 : MonoBehaviour
{
    [System.Serializable]
    public class Line
    {
        [InspectorName("说话人")]
        public string speaker = "";
        [InspectorName("台词")]
        [TextArea(1, 4)]
        public string text = "";
        [InspectorName("固定停留时间（0=按字数自动）")]
        [Min(0f)] public float holdSeconds;
        [InspectorName("这句看向的物体（可空）")]
        [Tooltip("填了就在这句开始时把视角转过去；留空 = 保持当前视角。")]
        public Transform lookTarget;
        [InspectorName("English speaker (optional)")]
        public string speakerEn = "";
        [InspectorName("English line (optional)")]
        [TextArea(1, 4)]
        public string textEn = "";
    }

    [Header("触发")]
    [InspectorName("这条任务完成后播放")]
    [Tooltip("留空 = 场景加载就播（对话 1 是开场对话，默认留空）。")]
    [SerializeField] private string triggerQuestId = "";
    [InspectorName("开场停顿（秒）")]
    [Min(0f)] [SerializeField] private float startDelay = 0.45f;

    [Header("台词（留空用策划案默认的对话1）")]
    [SerializeField] private List<Line> lines = new List<Line>();
    [InspectorName("每句最短停留（秒）")]
    [Min(0f)] [SerializeField] private float minLineHold = 2.4f;
    [InspectorName("每字额外停留（秒）")]
    [Min(0f)] [SerializeField] private float secondsPerChar = 0.085f;
    [InspectorName("淡入淡出（秒）")]
    [Min(0.01f)] [SerializeField] private float fadeSeconds = 0.25f;

    [Header("打字机")]
    [InspectorName("每字间隔（秒，0=瞬间显示）")]
    [SerializeField, Min(0f)] private float typingCharSeconds = 0.035f;
    [InspectorName("打字音效概率")]
    [SerializeField, Range(0f, 1f)] private float typingSoundChance = 0.6f;
    [InspectorName("打字音效音量")]
    [SerializeField, Range(0f, 1f)] private float typingSoundVolume = 0.2f;
    [InspectorName("打字音效 Resources 路径（自动找 1~5）")]
    [SerializeField] private string typingClipResourcePath = "Story/typing";

    [Header("转视角")]
    [InspectorName("转到目标用时（秒）")]
    [SerializeField, Min(0.01f)] private float lookDuration = 0.55f;

    [Header("样式（1920×1080 参考分辨率）")]
    [InspectorName("对话框宽度")]
    [SerializeField] private float boxWidth = 1440f;
    [InspectorName("正文字号")]
    [SerializeField] private int bodyFontSize = 32;
    [InspectorName("说话人字号")]
    [SerializeField] private int speakerFontSize = 30;
    [InspectorName("录音机杂音音量")]
    [Range(0f, 1f)] [SerializeField] private float tvVolume = 0.35f;

    private bool running;
    private bool played;

    private Canvas canvas;
    private CanvasGroup canvasGroup;
    private Text speakerLabel;
    private Text bodyLabel;
    private GameObject dialogueRootGo;

    private AudioSource staticSource;
    private AudioClip staticClip;
    private AudioClip[] typingClips;

    private Transform playerRoot;
    private readonly List<Behaviour> disabledBehaviours = new List<Behaviour>();
    private bool previousInteractionLocked;
    private CursorLockMode previousCursorLock;
    private bool previousCursorVisible;
    private float previousTimeScale;

    public bool IsRunning => running;

    private void Update()
    {
        if (running) return;
        if (played) return;

        QuestManager manager = QuestManager.Instance;
        if (manager == null) return;
        if (!string.IsNullOrEmpty(triggerQuestId) && !manager.IsCompleted(triggerQuestId)) return;
        PlayNow();
    }

    /// <summary>直接播放（自动触发或别的脚本调用）。每局只播一次。</summary>
    public void PlayNow()
    {
        if (!Application.isPlaying || running) return;
        played = true;
        StartCoroutine(Run());
    }

    /// <summary>Play 模式下在组件右键就能重播（调试用）。</summary>
    [ContextMenu("测试：播放对话 1")]
    public void PlayFromContextMenu()
    {
        if (!Application.isPlaying || running) return;
        played = false;
        PlayNow();
    }

    private static List<Line> BuildDefaultLines()
    {
        return new List<Line>
        {
            new Line { speaker = "老板（录音机）", text = "晚上好，圣诞夜的闲人。给它们带去礼物，就像给恶意带去救赎一般。" },
            new Line { speaker = "老板（录音机）", text = "把糖放进袜子，四只都要放。做完就出来，车在这里等你。" },
            new Line { speaker = "莉莉丝", text = "……就这" },
            new Line { speaker = "莉莉丝", text = "真是麻烦啊，这种时候把我带到这么远的地方来就干这种事……" },
            new Line { speaker = "莉莉丝", text = "要不是报酬多，一栋房子……算了。反正欠的钱也快到还到时候了。" },
        };
    }

    private static readonly string[] DefaultEnglishTexts =
    {
        "Good evening, idler of Christmas Eve. Bring them gifts, as though bringing redemption to malice.",
        "Put candy in the stockings — all four of them. When you're done, come out. The car will be waiting here for you.",
        "...That's it?",
        "What a drag... dragging me all the way out here just to do this...",
        "If the pay weren't so good... a whole house... Forget it. I'm nearly due on my debts anyway.",
    };

    private List<Line> GetLines()
    {
        if (lines != null && lines.Count > 0) return lines;
        return BuildDefaultLines();
    }

    // 在 Editor 里手动 Add Component 时，把 5 句默认台词填进 Inspector，方便逐句拖 lookTarget。
    private void Reset()
    {
        if (lines == null || lines.Count == 0) lines = BuildDefaultLines();
    }

    [ContextMenu("填入默认台词（对话 1）")]
    private void FillDefaultLines()
    {
        lines = BuildDefaultLines();
    }

    private IEnumerator Run()
    {
        running = true;
        BuildUI();
        LoadTypingClips();

        if (playerRoot == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) playerRoot = p.transform;
        }
        DisablePlayerControls();

        canvas.gameObject.SetActive(true);
        canvasGroup.alpha = 0f;
        PlayStatic();

        float t = 0f;
        while (t < fadeSeconds)
        {
            t += Time.unscaledDeltaTime;
            canvasGroup.alpha = Mathf.Clamp01(t / fadeSeconds);
            yield return null;
        }
        canvasGroup.alpha = 1f;

        if (startDelay > 0f) yield return new WaitForSecondsRealtime(startDelay);

        List<Line> script = GetLines();
        for (int i = 0; i < script.Count; i++)
        {
            Line line = script[i];
            if (line == null) continue;

            bool boss = !string.IsNullOrEmpty(line.speaker) && line.speaker.Contains("老板");
            string text = line.text ?? "";
            string speaker = line.speaker ?? "";
            if (CflLang.IsEnglish)
            {
                speaker = string.IsNullOrEmpty(line.speakerEn) ? (boss ? "Boss (Recorder)" : "Lilith") : line.speakerEn;
                if (!string.IsNullOrEmpty(line.textEn)) text = line.textEn;
                else if (i >= 0 && i < DefaultEnglishTexts.Length) text = DefaultEnglishTexts[i];
            }
            speakerLabel.text = speaker;
            bodyLabel.text = "";
            speakerLabel.color = boss
                ? new Color(1f, 0.78f, 0.42f, 0.98f)
                : new Color(1f, 0.86f, 0.72f, 0.98f);

            if (line.lookTarget != null) yield return TurnView(line.lookTarget);

            float hold = line.holdSeconds > 0f
                ? line.holdSeconds
                : Mathf.Max(minLineHold, 0.9f + text.Length * secondsPerChar);

            float elapsed = 0f;

            // 打字机：每 typingCharSeconds 露一个字，按概率响一声；这段时间也算进整句停留。
            if (typingCharSeconds > 0f && text.Length > 0)
            {
                int shown = 0;
                float charClock = 0f;
                while (shown < text.Length)
                {
                    float frame = Time.unscaledDeltaTime;
                    elapsed += frame;
                    charClock += frame;
                    while (charClock >= typingCharSeconds && shown < text.Length)
                    {
                        charClock -= typingCharSeconds;
                        char c = text[shown++];
                        PlayTypingSound(c);
                    }
                    bodyLabel.text = text.Substring(0, shown);
                    if (elapsed > 0.2f && AdvancePressed())
                    {
                        bodyLabel.text = text; // 按一下先把这句补全
                        break;
                    }
                    yield return null;
                }
                yield return null; // 这一下按键不要带进下面的停留计时
            }
            else
            {
                bodyLabel.text = text;
            }

            while (elapsed < hold)
            {
                if (elapsed > 0.35f && AdvancePressed()) break;
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }
            yield return null; // 让按下的那一下不要连跳到下一句
        }

        t = 0f;
        while (t < fadeSeconds)
        {
            t += Time.unscaledDeltaTime;
            canvasGroup.alpha = 1f - Mathf.Clamp01(t / fadeSeconds);
            yield return null;
        }
        canvasGroup.alpha = 0f;
        canvas.gameObject.SetActive(false);

        StopStatic();
        RestorePlayerControls();
        running = false;
        Debug.Log("[对话1] 播放结束。", this);
    }

    private void LoadTypingClips()
    {
        if (typingClips != null) return;
        var found = new List<AudioClip>();
        if (!string.IsNullOrEmpty(typingClipResourcePath))
        {
            for (int i = 1; i <= 5; i++)
            {
                AudioClip clip = Resources.Load<AudioClip>(typingClipResourcePath + i);
                if (clip != null) found.Add(clip);
            }
        }
        typingClips = found.ToArray();
    }

    private void PlayTypingSound(char c)
    {
        if (typingClips == null) LoadTypingClips();
        if (typingClips.Length == 0 || staticSource == null) return;
        if (char.IsWhiteSpace(c)) return;
        if (Random.value > typingSoundChance) return;
        AudioClip clip = typingClips[Random.Range(0, typingClips.Length)];
        if (clip != null) staticSource.PlayOneShot(clip, typingSoundVolume);
    }

    /// <summary>把玩家身体转 yaw、相机转 pitch，平滑看向 target。对话期间 timeScale=0，所以全用 unscaled。</summary>
    private IEnumerator TurnView(Transform target)
    {
        if (target == null || playerRoot == null) yield break;
        Camera cam = playerRoot.GetComponentInChildren<Camera>(true);
        if (cam == null) yield break;
        Transform camT = cam.transform;
        Vector3 to = target.position - camT.position;
        if (to.sqrMagnitude < 0.0001f) yield break;

        float targetYaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
        float targetPitch = -Mathf.Asin(Mathf.Clamp(to.normalized.y, -1f, 1f)) * Mathf.Rad2Deg;
        float startYaw = playerRoot.eulerAngles.y;
        float startPitch = camT.localEulerAngles.x;
        if (startPitch > 180f) startPitch -= 360f;

        float t = 0f;
        while (t < lookDuration)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / lookDuration);
            k = k * k * (3f - 2f * k);
            playerRoot.rotation = Quaternion.Euler(0f, Mathf.LerpAngle(startYaw, targetYaw, k), 0f);
            camT.localRotation = Quaternion.Euler(Mathf.LerpAngle(startPitch, targetPitch, k), 0f, 0f);
            yield return null;
        }
        playerRoot.rotation = Quaternion.Euler(0f, targetYaw, 0f);
        camT.localRotation = Quaternion.Euler(targetPitch, 0f, 0f);
    }

    private static bool AdvancePressed()
    {
#if ENABLE_INPUT_SYSTEM
        var kb = Keyboard.current;
        if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
            return true;
        var mouse = Mouse.current;
        if (mouse != null && mouse.leftButton.wasPressedThisFrame) return true;
        var pad = Gamepad.current;
        if (pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame)) return true;
        return false;
#else
        return Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetMouseButtonDown(0);
#endif
    }

    // ---------------- 玩家控制锁 ----------------

    private void DisableBehaviour(Behaviour b)
    {
        if (b == null || !b.enabled || b == this) return;
        disabledBehaviours.Add(b);
        b.enabled = false;
    }

    private void DisablePlayerControls()
    {
        disabledBehaviours.Clear();
        previousInteractionLocked = PlayerInteraction.InteractionLocked;
        previousCursorLock = Cursor.lockState;
        previousCursorVisible = Cursor.visible;
        previousTimeScale = Time.timeScale;

        if (playerRoot != null)
        {
            foreach (var b in playerRoot.GetComponentsInChildren<PlayerLook>(true)) DisableBehaviour(b);
            foreach (var b in playerRoot.GetComponentsInChildren<PlayerMotor>(true)) DisableBehaviour(b);
            foreach (var b in playerRoot.GetComponentsInChildren<PlayerInteraction>(true)) DisableBehaviour(b);
            foreach (var b in playerRoot.GetComponentsInChildren<InteractionController>(true)) DisableBehaviour(b);
        }

        PlayerInteraction.InteractionLocked = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        Time.timeScale = 0f; // 对话时把世界也停住（敌人、计时器、粒子都别动）
    }

    private void RestorePlayerControls()
    {
        for (int i = disabledBehaviours.Count - 1; i >= 0; i--)
            if (disabledBehaviours[i] != null) disabledBehaviours[i].enabled = true;
        disabledBehaviours.Clear();

        if (playerRoot != null)
        {
            var look = playerRoot.GetComponentInChildren<PlayerLook>(true);
            if (look != null) look.SyncViewAngles();
        }

        PlayerInteraction.InteractionLocked = previousInteractionLocked;
        Cursor.lockState = previousCursorLock;
        Cursor.visible = previousCursorVisible;
        Time.timeScale = previousTimeScale;
    }

    // ---------------- 录音机杂音 ----------------

    private void PlayStatic()
    {
        if (staticSource == null)
        {
            staticSource = gameObject.AddComponent<AudioSource>();
            staticSource.playOnAwake = false;
            staticSource.loop = true;
            staticSource.spatialBlend = 0f;
            staticClip = CreateStaticClip();
            staticSource.clip = staticClip;
        }
        staticSource.volume = Mathf.Clamp01(tvVolume);
        staticSource.Play();
    }

    private void StopStatic()
    {
        if (staticSource != null && staticSource.isPlaying) staticSource.Stop();
    }

    private static AudioClip CreateStaticClip()
    {
        const int sampleRate = 22050;
        const float length = 4f;
        int samples = Mathf.CeilToInt(sampleRate * length);
        var data = new float[samples];
        var rng = new System.Random(12345);
        float lp = 0f;
        for (int i = 0; i < samples; i++)
        {
            float t = i / (float)sampleRate;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += (white - lp) * 0.18f;
            float envelope = 0.4f + 0.1f * Mathf.Sin(t * 2.1f) + 0.08f * Mathf.Sin(t * 5.3f + 1f);
            float fade = Mathf.Clamp01(t / 0.05f) * Mathf.Clamp01((length - t) / 0.25f);
            data[i] = Mathf.Clamp(lp * envelope * fade * 0.45f, -1f, 1f);
        }
        AudioClip clip = AudioClip.Create("CFLDialogue1 TVStatic", samples, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    // ---------------- 运行时 UI ----------------

    private void BuildUI()
    {
        if (canvas != null) return;

        var canvasGo = new GameObject("Opening Dialogue 1 Canvas");
        canvasGo.transform.SetParent(transform, false);
        canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32745;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGroup = canvasGo.AddComponent<CanvasGroup>();
        canvasGroup.alpha = 0f;
        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = false;

        // ---- 底部对白框（沿用 CarEndingSequence 的样式） ----
        dialogueRootGo = new GameObject("Dialogue", typeof(RectTransform), typeof(CanvasGroup));
        dialogueRootGo.transform.SetParent(canvasGo.transform, false);
        var dRect = dialogueRootGo.GetComponent<RectTransform>();
        dRect.anchorMin = new Vector2(0.5f, 0f);
        dRect.anchorMax = new Vector2(0.5f, 0f);
        dRect.pivot = new Vector2(0.5f, 0f);
        dRect.anchoredPosition = new Vector2(0f, 56f);
        dRect.sizeDelta = new Vector2(boxWidth, 228f);

        var bgGo = new GameObject("Background", typeof(RectTransform), typeof(Image));
        bgGo.transform.SetParent(dialogueRootGo.transform, false);
        Stretch(bgGo.GetComponent<RectTransform>());
        var bg = bgGo.GetComponent<Image>();
        bg.color = new Color(0.02f, 0.018f, 0.016f, 0.74f);
        bg.raycastTarget = false;

        AddLine(dialogueRootGo.transform, new Vector2(0f, 1f), new Vector2(boxWidth, 2f));
        AddLine(dialogueRootGo.transform, new Vector2(0f, 0f), new Vector2(boxWidth, 2f));

        speakerLabel = CreateText(dialogueRootGo.transform, "Speaker", "", speakerFontSize,
            new Color(1f, 0.78f, 0.42f, 0.98f), TextAnchor.UpperLeft);
        var sRect = speakerLabel.rectTransform;
        sRect.anchorMin = new Vector2(0f, 1f);
        sRect.anchorMax = new Vector2(1f, 1f);
        sRect.pivot = new Vector2(0.5f, 1f);
        sRect.anchoredPosition = new Vector2(0f, -16f);
        sRect.sizeDelta = new Vector2(-120f, 42f);

        bodyLabel = CreateText(dialogueRootGo.transform, "Body", "", bodyFontSize,
            new Color(1f, 0.94f, 0.84f, 0.98f), TextAnchor.UpperLeft);
        var bRect = bodyLabel.rectTransform;
        bRect.anchorMin = Vector2.zero;
        bRect.anchorMax = Vector2.one;
        bRect.offsetMin = new Vector2(56f, 24f);
        bRect.offsetMax = new Vector2(-56f, -70f);
        bodyLabel.horizontalOverflow = HorizontalWrapMode.Wrap;
        bodyLabel.verticalOverflow = VerticalWrapMode.Overflow;
        bodyLabel.lineSpacing = 1.2f;

        var hint = CreateText(dialogueRootGo.transform, "Advance Hint", CflLang.Pick("空格 / 回车 / 左键  继续", "Space / Enter / Click  next"), 18,
            new Color(0.66f, 0.60f, 0.50f, 0.85f), TextAnchor.LowerRight);
        Stretch(hint.rectTransform);
        hint.rectTransform.offsetMin = new Vector2(0f, 10f);
        hint.rectTransform.offsetMax = new Vector2(-30f, 0f);
        hint.horizontalOverflow = HorizontalWrapMode.Overflow;

        canvasGo.SetActive(false);
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void AddLine(Transform parent, Vector2 anchor, Vector2 size)
    {
        var go = new GameObject("Line", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var rect = go.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, anchor.y);
        rect.anchorMax = new Vector2(0.5f, anchor.y);
        rect.pivot = new Vector2(0.5f, anchor.y);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = size;
        var img = go.GetComponent<Image>();
        img.color = new Color(0.86f, 0.68f, 0.40f, 0.55f);
        img.raycastTarget = false;
    }

    private static Text CreateText(Transform parent, string objectName, string content, int size, Color color, TextAnchor alignment)
    {
        var go = new GameObject(objectName, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        var text = go.GetComponent<Text>();
        text.font = CreateFont(size);
        text.fontSize = size;
        text.fontStyle = FontStyle.Bold;
        text.alignment = alignment;
        text.color = color;
        text.text = content;
        text.raycastTarget = false;
        text.supportRichText = false;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;

        var shadow = go.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
        shadow.effectDistance = new Vector2(2f, -2f);
        shadow.useGraphicAlpha = true;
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

    private void OnDisable()
    {
        if (!running) return;
        StopAllCoroutines();
        running = false;
        StopStatic();
        if (canvas != null) canvas.gameObject.SetActive(false);
        RestorePlayerControls();
    }

    private void OnDestroy()
    {
        if (staticClip != null) Destroy(staticClip);
    }
}
