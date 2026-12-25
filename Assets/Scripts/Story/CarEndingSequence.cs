using System;
using System.Collections;
using System.Collections.Generic;
using CandleFlame.Interactions;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// 车内结局演出（按策划案《人物对话内容》实现）：
///   1. 锁定玩家操作、隐藏 HUD / 第一人称手模；
///   2. 主角坐在副驾驶，司机坐在驾驶座（DriverSeatPose），两人都在车内；
///   3. 依次播放对话：
///        （录音机）老板 / 司机 / 莉莉丝 / 司机（？） / 莉莉丝
///      对话框沿用项目已有的风格：运行时自建 uGUI Canvas + 系统中文动态字体 + 暖色描边/阴影文字；
///   4. 视角倒地（沿用 WoodyDeathSequence 死亡动画的镜头倒地参数与黑屏渐变）；
///   5. 黑屏后逐条播放结尾字幕。
///
/// 预览方式：
///   • 编辑器菜单：Tools/CFL/Story/播放车内结局预览 (Enter Play Mode)
///   • Play 模式下在挂了这个组件的物体右键 →「测试：立即播放演出」
///   • 代码调用 CarEndingSequence.PlayNow() / PlayForPreview()
/// </summary>
[AddComponentMenu("CFL/Story/Car Ending Sequence")]
[DisallowMultipleComponent]
public class CarEndingSequence : MonoBehaviour
{
    [Serializable]
    public class DialogueLine
    {
        public enum Focus { Radio, Driver, Front }

        [InspectorName("说话人")] public string speaker = "司机";
        [InspectorName("台词")] [TextArea(1, 3)] public string text = "";
        [InspectorName("镜头看向")] public Focus focus = Focus.Front;
        [InspectorName("固定停留时间（秒，0=按字数自动）")]
        [Min(0f)] public float holdSeconds;
    }

    [Header("引用")]
    [InspectorName("玩家根物体")]
    [SerializeField] private Transform playerRoot;
    [InspectorName("玩家相机")]
    [SerializeField] private Camera playerCamera;
    [InspectorName("司机")]
    [SerializeField] private Transform driverRoot;
    [InspectorName("司机坐姿组件")]
    [SerializeField] private DriverSeatPose driverPose;
    [InspectorName("收音机（老板的声音）")]
    [SerializeField] private Transform radioRoot;

    [Header("座位摆放（演出开始时自动把玩家摆到副驾驶）")]
    [InspectorName("启用座位摆放")]
    [SerializeField] private bool useSeatPlacement = true;
    [InspectorName("玩家落座位置")]
    [SerializeField] private Vector3 seatPlayerPosition;
    [InspectorName("玩家落座朝向（欧拉角）")]
    [SerializeField] private Vector3 seatPlayerRotation;
    [InspectorName("相机本地位置")]
    [SerializeField] private Vector3 seatCameraLocalPosition = new Vector3(0f, -7.3f, 12.5f);
    [InspectorName("相机本地朝向（欧拉角）")]
    [SerializeField] private Vector3 seatCameraLocalRotation = new Vector3(7f, 0f, 0f);

    [Header("固定座位（车缩放后：演出期间把 Player 钉在这里，不吃重力）")]
    [InspectorName("启用固定座位")]
    [Tooltip("勾上 = 用下面的固定坐标与朝向，忽略上面场景里序列化保存的旧落座位置。")]
    [SerializeField] private bool useFixedSeatPose = true;
    [InspectorName("固定座位坐标（世界坐标）")]
    [SerializeField] private Vector3 fixedSeatPosition = new Vector3(-514.8f, 1918.2f, -1522.5f);
    [InspectorName("固定座位朝向（欧拉角）")]
    [SerializeField] private Vector3 fixedSeatRotation = new Vector3(0f, -60f, 0f);

    [Header("节奏")]
    [InspectorName("开始前停顿（秒）")]
    [Min(0f)] [SerializeField] private float startDelay = 0.5f;
    [InspectorName("每句最短停留（秒）")]
    [Min(0f)] [SerializeField] private float minLineHold = 1.6f;
    [InspectorName("每字额外停留（秒）")]
    [Min(0f)] [SerializeField] private float secondsPerChar = 0.04f;

    [Header("镜头")]
    [InspectorName("看向收音机时的镜头偏航（度）")]
    [Tooltip("相对场景里摆好的基准镜头；正值向右（收音机在副驾驶右前方）。")]
    [SerializeField] private float radioLookYaw = 14f;
    [InspectorName("看向司机时的镜头偏航（度）")]
    [Tooltip("负值向左（司机在副驾驶左侧）。")]
    [SerializeField] private float driverLookYaw = -18f;
    [InspectorName("镜头转向时间（秒）")]
    [Min(0.05f)] [SerializeField] private float panDuration = 0.55f;

    [Header("对话")]
    [InspectorName("对话内容")]
    [Tooltip("留空则使用策划案里的默认台词。")]
    [SerializeField] private List<DialogueLine> dialogue = new List<DialogueLine>();

    [InspectorName("对话框宽度（1920 参考分辨率）")]
    [SerializeField] private float boxWidth = 1440f;
    [InspectorName("正文字号")]
    [SerializeField] private int bodyFontSize = 32;
    [InspectorName("说话人字号")]
    [SerializeField] private int speakerFontSize = 30;
    [InspectorName("打字机：每字间隔（秒，0=瞬间显示）")]
    [Min(0f)] [SerializeField] private float typingCharSeconds = 0.03f;
    [InspectorName("打字音效概率")]
    [Range(0f, 1f)] [SerializeField] private float typingSoundChance = 0.6f;
    [InspectorName("打字音效音量")]
    [Range(0f, 1f)] [SerializeField] private float typingSoundVolume = 0.2f;
    [InspectorName("打字音效 Resources 路径（自动找 1~5）")]
    [SerializeField] private string typingClipResourcePath = "Story/typing";

    [Header("视角倒地（沿用死亡动画参数）")]
    [InspectorName("倒地俯角（度）")]
    [SerializeField] private float fallPitch = 62f;
    [InspectorName("倒地侧滚角（度）")]
    [SerializeField] private float fallRoll = 120f;
    [InspectorName("倒地时间（秒）")]
    [Min(0.1f)] [SerializeField] private float fallDuration = 1.1f;
    [InspectorName("倒地位移（相机本地空间）")]
    [SerializeField] private Vector3 fallLocalOffset = new Vector3(12f, -20f, -6f);
    [InspectorName("开始黑屏时间（倒地进度 0~1）")]
    [Range(0f, 1f)] [SerializeField] private float blackoutAt = 0.35f;
    [InspectorName("黑屏渐变时间（秒）")]
    [Min(0.01f)] [SerializeField] private float blackoutFade = 0.5f;

    [Header("黑屏字幕")]
    [InspectorName("结尾字幕（逐条播放）")]
    [SerializeField] private string[] endingLines =
    {
        "Afterward, I woke up at home. Everything was normal, as if nothing had ever happened.",
        "But that night lingered in my mind, refusing to fade. What was that house trying to tell me...\nAnd because I didn't know the way, I could never learn the truth.",
        "Is this really how you want it to end...?"
    };
    [InspectorName("字幕字号")]
    [SerializeField] private int subtitleFontSize = 34;
    [InspectorName("字幕每条最短停留（秒）")]
    [Min(0f)] [SerializeField] private float subtitleMinHold = 4.0f;
    [InspectorName("字幕每字额外停留（秒）")]
    [Min(0f)] [SerializeField] private float subtitleSecondsPerChar = 0.035f;
    [InspectorName("字幕淡入（秒）")]
    [Min(0.01f)] [SerializeField] private float subtitleFadeIn = 0.9f;
    [InspectorName("字幕淡出（秒）")]
    [Min(0.01f)] [SerializeField] private float subtitleFadeOut = 0.7f;
    [InspectorName("最后一条字幕淡出后是否保留在屏幕上")]
    [SerializeField] private bool keepLastSubtitle = true;

    [Header("收音机")]
    [InspectorName("老板说话的音频（可选）")]
    [Tooltip("留空时会合成一段轻微的电流底噪兜底。")]
    [SerializeField] private AudioClip radioClip;
    [InspectorName("音量")]
    [Range(0f, 1f)] [SerializeField] private float radioVolume = 0.55f;

    [Header("事件")]
    [InspectorName("全部演出结束")]
    [SerializeField] private UnityEvent onFinished;

    // ---------------- 运行时状态 ----------------
    private bool running;
    private bool built;
    private bool previewMode;
    private bool previousInteractionLocked;
    private CursorLockMode previousCursorLock;
    private bool previousCursorVisible;
    private float previousTimeScale;

    private Vector3 baseCameraLocalPos;
    private Vector3 baseCameraLocalRot;
    private Vector3 originalPlayerPosition;
    private Quaternion originalPlayerRotation;
    private Vector3 originalCameraLocalPosition;
    private Vector3 originalCameraLocalRotation;
    private bool hasOriginalPlayer;
    private Transform heldItemPivot;

    private readonly List<Behaviour> disabledBehaviours = new List<Behaviour>();
    private readonly List<Canvas> hiddenCanvases = new List<Canvas>();
    private readonly List<GameObject> hiddenObjects = new List<GameObject>();
    private readonly List<GameObject> disabledPlayerLights = new List<GameObject>();
    private CharacterController playerController;
    private bool seatPinned;
    private Vector3 pinnedSeatPosition;
    private Quaternion pinnedSeatRotation;
    private bool playerControllerWasEnabled;

    private AudioSource radioSource;
    private AudioSource radioBossSource;
    private AudioSource typingAudioSource;
    private AudioClip[] typingClips;
    private static AudioClip fallbackRadioClip;

    private Canvas mainCanvas;
    private CanvasGroup dialogueGroup;
    private Text speakerLabel;
    private Text bodyLabel;
    private Image dialogueBackground;
    private Canvas blackCanvasObjCanvas;
    private CanvasGroup blackGroup;
    private CanvasGroup subtitleGroup;
    private Text subtitleLabel;
    private Text previewHint;
    private CanvasGroup previewHintGroup;
    private float currentYawOffset;

    private bool advanceRequested;

    public bool IsRunning => running;

    /// <summary>布置场景时由编辑器脚本调用，写入 Inspector 引用。</summary>
    public void ConfigureReferences(Transform player, Camera cam, Transform driver, DriverSeatPose pose, Transform radio, Transform car)
    {
        playerRoot = player;
        playerCamera = cam;
        driverRoot = driver;
        driverPose = pose;
        radioRoot = radio;
        // carRoot 目前不单独使用，保留引用以便以后做车内动画
    }

    private void Awake()
    {
        ResolveReferences();
    }

    private void ResolveReferences()
    {
        if (playerRoot == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) playerRoot = p.transform;
        }
        if (playerCamera == null)
            playerCamera = Camera.main != null ? Camera.main : (playerRoot != null ? playerRoot.GetComponentInChildren<Camera>(true) : null);
        if (playerCamera == null) playerCamera = FindObjectOfType<Camera>(true);
        if (driverPose == null) driverPose = FindObjectOfType<DriverSeatPose>(true);
        if (driverRoot == null && driverPose != null) driverRoot = driverPose.transform;
        if (driverRoot == null) driverRoot = FindTransformByName("Driver");
        if (radioRoot == null) radioRoot = FindTransformByName("Radio");
        if (radioRoot == null) radioRoot = FindTransformByName("收音机");
    }

    private static Transform FindTransformByName(string target)
    {
        foreach (var t in FindObjectsOfType<Transform>(true))
            if (t.name == target) return t;
        return null;
    }

    /// <summary>直接播放整段演出（游戏中调用）。</summary>
    public void PlayNow()
    {
        if (!Application.isPlaying || running) return;
        StartCoroutine(RunSequence(false));
    }

    /// <summary>预览播放：结束后在角落显示预览提示。</summary>
    public void PlayForPreview()
    {
        if (!Application.isPlaying || running) return;
        StartCoroutine(RunSequence(true));
    }

    /// <summary>Play 模式下右键组件即可预览。</summary>
    [ContextMenu("测试：立即播放演出")]
    public void PlayNowFromMenu()
    {
        if (!Application.isPlaying || running) return;
        PlayForPreview();
    }

    private static readonly string[] ChineseEndingLines =
    {
        "之后，我从家中起来。一切正常，好像什么都没有发生过。",
        "但那一晚的经历，在脑袋中挥之不去，那个屋子到底想告诉我什么......",
        "你真的只想这样子就结束吗......",
    };

    private List<DialogueLine> GetDialogue()
    {
        if (CflLang.IsEnglish)
        {
            if (dialogue != null && dialogue.Count > 0) return dialogue;
            return new List<DialogueLine>
        {
            new DialogueLine { speaker = "Boss (Recorder)", text = "Well done, child. Your task is complete. They will be grateful for your gifts.\nYou have brought light back to their darkness. May God bless you.", focus = DialogueLine.Focus.Radio, holdSeconds = 5.2f },
            new DialogueLine { speaker = "Driver", text = "...", focus = DialogueLine.Focus.Driver, holdSeconds = 2.0f },
            new DialogueLine { speaker = "Lilith", text = "I", focus = DialogueLine.Focus.Front, holdSeconds = 1.4f },
            new DialogueLine { speaker = "Driver (?)", text = "...That guy, really...", focus = DialogueLine.Focus.Driver, holdSeconds = 2.4f },
                new DialogueLine { speaker = "Lilith", text = "What?", focus = DialogueLine.Focus.Driver, holdSeconds = 1.5f },
            };
        }

        // 中文（策划原文）。英文走上面的默认英文台词 / Inspector 里配的 dialogue。
        return new List<DialogueLine>
        {
            new DialogueLine { speaker = "老板（录音机）", text = "做得好，孩子。你的任务完成了。他们会感谢你的礼物的。\n你重新帮他们照亮了黑暗，愿上帝感谢你", focus = DialogueLine.Focus.Radio, holdSeconds = 5.2f },
            new DialogueLine { speaker = "司机", text = "……", focus = DialogueLine.Focus.Driver, holdSeconds = 2.0f },
            new DialogueLine { speaker = "莉莉丝", text = "我", focus = DialogueLine.Focus.Front, holdSeconds = 1.4f },
            new DialogueLine { speaker = "司机（？）", text = "……那家伙，可真是......", focus = DialogueLine.Focus.Driver, holdSeconds = 2.4f },
            new DialogueLine { speaker = "莉莉丝", text = "啥？", focus = DialogueLine.Focus.Driver, holdSeconds = 1.5f },
        };
    }

    private IEnumerator RunSequence(bool preview)
    {
        running = true;
        previewMode = preview;
        ResolveReferences();
        BuildUI();
        CaptureAndEnterCutsceneState();
        ApplySeatPlacement();

        // 基准镜头：落座后的 Main Camera 本地位置 / 旋转
        baseCameraLocalPos = playerCamera.transform.localPosition;
        baseCameraLocalRot = playerCamera.transform.localEulerAngles;
        currentYawOffset = 0f;
        previewHint.gameObject.SetActive(false);
        SetCanvasGroup(dialogueGroup, 0f);
        SetCanvasGroup(blackGroup, 0f);
        SetCanvasGroup(subtitleGroup, 0f);

        if (driverPose != null)
        {
            driverPose.SetLookTarget(playerCamera.transform);
            driverPose.SetTalking(false);
            driverPose.ApplyPose();
        }

        if (startDelay > 0f) yield return new WaitForSeconds(startDelay);

        var lines = GetDialogue();
        LoadTypingClips();
        float boxAlpha = 0f;

        for (int i = 0; i < lines.Count; i++)
        {
            DialogueLine line = lines[i];

            // 镜头 / 司机表演
            float yawOffset = 0f;
            bool bossLine = line.focus == DialogueLine.Focus.Radio;
            bool driverLine = line.focus == DialogueLine.Focus.Driver;
            if (bossLine) yawOffset = radioLookYaw;
            else if (driverLine) yawOffset = driverLookYaw;
            if (driverPose != null) driverPose.SetTalking(driverLine, 1f);
            if (bossLine) PlayBossRadio(true);

            // 对话框淡入
            speakerLabel.text = line.speaker;
            bodyLabel.text = "";
            bodyLabel.fontSize = bodyFontSize;
            speakerLabel.fontSize = speakerFontSize;
            advanceRequested = false;

            float panTime = Mathf.Max(0.05f, panDuration);
            float fromYaw = currentYawOffset;
            float t = 0f;
            while (t < panTime)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / panTime));
                currentYawOffset = Mathf.LerpAngle(fromYaw, yawOffset, k);
                ApplyCameraLook(currentYawOffset, 0f);
                boxAlpha = Mathf.MoveTowards(boxAlpha, 1f, Time.deltaTime / 0.25f);
                SetCanvasGroup(dialogueGroup, boxAlpha);
                yield return null;
            }
            currentYawOffset = yawOffset;
            ApplyCameraLook(currentYawOffset, 0f);
            SetCanvasGroup(dialogueGroup, 1f);

            // 停留时间：按字数自动，可被跳过
            string lineText = line.text ?? "";
            float hold = line.holdSeconds > 0f
                ? line.holdSeconds
                : Mathf.Max(minLineHold, 0.9f + lineText.Length * secondsPerChar);
            float elapsed = 0f;

            // 打字机：每 typingCharSeconds 露一个字，按概率响一声；这段时间也算进整句停留。
            if (typingCharSeconds > 0f && lineText.Length > 0)
            {
                int shown = 0;
                float charClock = 0f;
                while (shown < lineText.Length)
                {
                    float frame = Time.deltaTime;
                    elapsed += frame;
                    charClock += frame;
                    while (charClock >= typingCharSeconds && shown < lineText.Length)
                    {
                        charClock -= typingCharSeconds;
                        PlayTypingSound(lineText[shown++]);
                    }
                    bodyLabel.text = lineText.Substring(0, shown);
                    if (elapsed > 0.2f && AdvancePressed())
                    {
                        bodyLabel.text = lineText; // 按一下先补全这句
                        break;
                    }
                    yield return null;
                }
                yield return null; // 补全这一下按键不要带进下面的停留计时
            }
            else
                bodyLabel.text = lineText;

            while (elapsed < hold)
            {
                if (elapsed > 0.25f && AdvancePressed())
                {
                    advanceRequested = true;
                    break;
                }
                elapsed += Time.deltaTime;
                yield return null;
            }
            if (advanceRequested) yield return null;

            if (bossLine) PlayBossRadio(false);
        }

        if (driverPose != null) driverPose.SetTalking(false, 0f);
        PlayBossRadio(false);

        // 收起对话框
        float fade = 0f;
        while (fade < 1f)
        {
            fade += Time.deltaTime / 0.25f;
            SetCanvasGroup(dialogueGroup, 1f - Mathf.Clamp01(fade));
            yield return null;
        }
        SetCanvasGroup(dialogueGroup, 0f);
        yield return new WaitForSeconds(0.35f);

        // ---- 视角倒地 + 黑屏 ----
        Transform camT = playerCamera.transform;
        Vector3 startLocalPos = baseCameraLocalPos;
        Quaternion startLocalRot = Quaternion.Euler(baseCameraLocalRot);
        Vector3 endLocalPos = startLocalPos + fallLocalOffset;
        Quaternion endLocalRot = startLocalRot * Quaternion.Euler(fallPitch, 0f, -fallRoll);

        float collapsed = 0f;
        while (collapsed < fallDuration)
        {
            collapsed += Time.deltaTime;
            float f = Mathf.Clamp01(collapsed / fallDuration);
            // 先慢后快的倒地曲线（与死亡动画一致：加速度下落 + 平滑旋转）
            float posK = f * f;
            float rotK = Mathf.SmoothStep(0f, 1f, f);
            camT.localPosition = Vector3.LerpUnclamped(startLocalPos, endLocalPos, posK);
            camT.localRotation = Quaternion.SlerpUnclamped(startLocalRot, endLocalRot, rotK);
            float blackStart = blackoutAt * fallDuration;
            float alpha = Mathf.Clamp01((collapsed - blackStart) / blackoutFade);
            SetCanvasGroup(blackGroup, alpha);
            yield return null;
        }
        camT.localPosition = endLocalPos;
        camT.localRotation = endLocalRot;
        if (blackoutAt * fallDuration + blackoutFade > fallDuration)
            yield return new WaitForSeconds(blackoutAt * fallDuration + blackoutFade - fallDuration);
        SetCanvasGroup(blackGroup, 1f);
        yield return new WaitForSeconds(0.55f);

        // ---- 黑屏字幕 ----
        var subs = CflLang.IsEnglish ? (endingLines ?? Array.Empty<string>()) : ChineseEndingLines;
        for (int i = 0; i < subs.Length; i++)
        {
            string textLine = subs[i];
            if (string.IsNullOrEmpty(textLine)) continue;
            bool last = i == subs.Length - 1;
            // 最后一句「你真的只想这样子就结束吗……」用红色显示
            subtitleLabel.color = last
                ? new Color(0.90f, 0.12f, 0.10f, 0.98f)
                : new Color(0.94f, 0.90f, 0.82f, 0.96f);
            subtitleLabel.text = textLine;

            // 淡入
            float tIn = 0f;
            while (tIn < subtitleFadeIn)
            {
                tIn += Time.deltaTime;
                SetCanvasGroup(subtitleGroup, Mathf.Clamp01(tIn / subtitleFadeIn));
                yield return null;
            }
            SetCanvasGroup(subtitleGroup, 1f);

            float hold = Mathf.Max(subtitleMinHold, 1.2f + textLine.Length * subtitleSecondsPerChar);
            float waited = 0f;
            while (waited < hold)
            {
                if (waited > 0.6f && AdvancePressed())
                {
                    waited = hold;
                    break;
                }
                waited += Time.deltaTime;
                yield return null;
            }

            if (last && keepLastSubtitle)
                break;

            // 淡出
            float tOut = 0f;
            while (tOut < subtitleFadeOut)
            {
                tOut += Time.deltaTime;
                SetCanvasGroup(subtitleGroup, 1f - Mathf.Clamp01(tOut / subtitleFadeOut));
                yield return null;
            }
            SetCanvasGroup(subtitleGroup, 0f);
            yield return new WaitForSeconds(0.25f);
        }

        if (preview)
        {
            if (previewHint != null)
            {
                previewHint.gameObject.SetActive(true);
                previewHint.text = "Preview finished - exit Play Mode to replay";
                previewHintGroup.alpha = 0f;
                StartCoroutine(FadeCanvasGroup(previewHintGroup, 0f, 0.85f, 0.8f));
            }
        }

        onFinished?.Invoke();

        // 正常结局：稍等片刻后弹出 GameOver 界面（返回主界面）
        yield return new WaitForSecondsRealtime(0.8f);
        GameOverUI.ShowNormalEnding();
        // 演出结束后保持黑屏和最后一句字幕（清理状态在 OnDisable 里统一做）
    }

    private static IEnumerator FadeCanvasGroup(CanvasGroup group, float from, float to, float duration)
    {
        if (group == null) yield break;
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            group.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(t / duration));
            yield return null;
        }
        group.alpha = to;
    }

    private void ApplyCameraLook(float yawOffset, float pitchOffset)
    {
        if (playerCamera == null) return;
        playerCamera.transform.localRotation = Quaternion.Euler(
            baseCameraLocalRot.x + pitchOffset,
            baseCameraLocalRot.y + yawOffset,
            baseCameraLocalRot.z);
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
        if (typingClips.Length == 0) return;
        if (char.IsWhiteSpace(c)) return;
        if (UnityEngine.Random.value > typingSoundChance) return;
        if (typingAudioSource == null)
        {
            typingAudioSource = gameObject.AddComponent<AudioSource>();
            typingAudioSource.playOnAwake = false;
            typingAudioSource.loop = false;
            typingAudioSource.spatialBlend = 0f;
        }
        AudioClip clip = typingClips[UnityEngine.Random.Range(0, typingClips.Length)];
        if (clip != null) typingAudioSource.PlayOneShot(clip, typingSoundVolume);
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

    // ---------------- 进入 / 退出演出状态 ----------------

    private void CaptureAndEnterCutsceneState()
    {
        disabledBehaviours.Clear();
        hiddenCanvases.Clear();
        hiddenObjects.Clear();
        disabledPlayerLights.Clear();

        previousInteractionLocked = PlayerInteraction.InteractionLocked;
        previousCursorLock = Cursor.lockState;
        previousCursorVisible = Cursor.visible;
        previousTimeScale = Time.timeScale;
        hasOriginalPlayer = playerRoot != null;
        if (playerRoot != null)
        {
            originalPlayerPosition = playerRoot.position;
            originalPlayerRotation = playerRoot.rotation;
        }
        if (playerCamera != null)
        {
            originalCameraLocalPosition = playerCamera.transform.localPosition;
            originalCameraLocalRotation = playerCamera.transform.localEulerAngles;
        }
        PlayerInteraction.InteractionLocked = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        // 暂停玩法的各个脚本
        DisableIfEnabled(playerRoot != null ? playerRoot.GetComponentsInChildren<PlayerLook>(true) : null);
        DisableIfEnabled(playerRoot != null ? playerRoot.GetComponentsInChildren<PlayerMotor>(true) : null);
        DisableIfEnabled(playerRoot != null ? playerRoot.GetComponentsInChildren<PlayerStamina>(true) : null);
        DisableIfEnabled(playerRoot != null ? playerRoot.GetComponentsInChildren<PlayerInteraction>(true) : null);
        DisableIfEnabled(playerRoot != null ? playerRoot.GetComponentsInChildren<PlayerHandLight>(true) : null);
        DisableIfEnabled(playerRoot != null ? playerRoot.GetComponentsInChildren<InteractionPromptUI>(true) : null);
        DisableIfEnabled(playerRoot != null ? playerRoot.GetComponentsInChildren<InteractionController>(true) : null);
        DisableIfEnabled(playerRoot != null ? playerRoot.GetComponentsInChildren<InteractionHud>(true) : null);
        DisableIfEnabled(FindObjectsOfType<QuestUI>(true));
        DisableIfEnabled(FindObjectsOfType<StaminaHUD>(true));
        DisableIfEnabled(FindObjectsOfType<HotbarUI>(true));
        DisableIfEnabled(FindObjectsOfType<CflInventoryAdapter>(true));

        // 角色碰撞体停用，防止物理把玩家从副驾驶挤走
        if (playerRoot != null)
        {
            playerController = playerRoot.GetComponent<CharacterController>();
            if (playerController != null)
            {
                playerControllerWasEnabled = playerController.enabled;
                playerController.enabled = false;
            }
            // 第一人称手模 / 占位模型：玩家的渲染器全部藏起来（镜头本身不受影响）
            foreach (var r in playerRoot.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || !r.gameObject.activeSelf) continue;
                hiddenObjects.Add(r.gameObject);
                r.gameObject.SetActive(false);
            }
            // 玩家身上的手电/道具灯光
            foreach (var light in playerRoot.GetComponentsInChildren<Light>(true))
            {
                if (light.gameObject.activeSelf)
                {
                    disabledPlayerLights.Add(light.gameObject);
                    light.gameObject.SetActive(false);
                }
            }
        }

        // 隐藏其它 UI Canvas（任务栏、体力、快捷栏、交互提示……）
        Canvas[] allCanvases = FindObjectsOfType<Canvas>(true);
        foreach (var c in allCanvases)
        {
            if (c == null || c == mainCanvas || c == blackCanvasObjCanvas) continue;
            if (!c.gameObject.activeSelf) continue;
            hiddenCanvases.Add(c);
            c.gameObject.SetActive(false);
        }
    }

    private void DisableIfEnabled(Behaviour[] list)
    {
        if (list == null) return;
        foreach (var b in list)
        {
            if (b == null || !b.isActiveAndEnabled) continue;
            if (b == this) continue;
            disabledBehaviours.Add(b);
            b.enabled = false;
        }
    }

    private void DisableIfEnabled(Behaviour b)
    {
        if (b == null || !b.isActiveAndEnabled || b == this) return;
        disabledBehaviours.Add(b);
        b.enabled = false;
    }

    /// <summary>把玩家从任意位置（例如车前触发点）摆到副驾驶座，并设置基准镜头。</summary>
    private void ApplySeatPlacement()
    {
        if (!useSeatPlacement) return;
        Vector3 position = useFixedSeatPose ? fixedSeatPosition : seatPlayerPosition;
        Vector3 rotation = useFixedSeatPose ? fixedSeatRotation : seatPlayerRotation;
        // 演出期间关掉角色控制器：既不移动（重力/碰撞不会把人从座位上拽下来），也不挤开别人。
        if (playerController != null) playerController.enabled = false;
        if (playerRoot != null)
        {
            playerRoot.position = position;
            playerRoot.rotation = Quaternion.Euler(rotation);
        }
        if (playerCamera != null)
        {
            Transform camT = playerCamera.transform;
            camT.localPosition = seatCameraLocalPosition;
            camT.localRotation = Quaternion.Euler(seatCameraLocalRotation);
        }
        pinnedSeatPosition = position;
        pinnedSeatRotation = Quaternion.Euler(rotation);
        seatPinned = true;
        Physics.SyncTransforms();
    }

    private void LateUpdate()
    {
        // 演出全程把 Player 根钉在座位上；坐姿和倒下只动相机本地空间，不受这里影响。
        if (!seatPinned || playerRoot == null) return;
        if (playerRoot.position != pinnedSeatPosition || playerRoot.rotation != pinnedSeatRotation)
            playerRoot.SetPositionAndRotation(pinnedSeatPosition, pinnedSeatRotation);
        if (playerController != null && playerController.enabled) playerController.enabled = false;
    }

    private void RestoreCutsceneState()
    {
        seatPinned = false;
        for (int i = disabledBehaviours.Count - 1; i >= 0; i--)
            if (disabledBehaviours[i] != null) disabledBehaviours[i].enabled = true;
        disabledBehaviours.Clear();

        for (int i = 0; i < hiddenCanvases.Count; i++)
            if (hiddenCanvases[i] != null) hiddenCanvases[i].gameObject.SetActive(true);
        hiddenCanvases.Clear();

        for (int i = 0; i < hiddenObjects.Count; i++)
            if (hiddenObjects[i] != null) hiddenObjects[i].SetActive(true);
        hiddenObjects.Clear();

        for (int i = 0; i < disabledPlayerLights.Count; i++)
            if (disabledPlayerLights[i] != null) disabledPlayerLights[i].SetActive(true);
        disabledPlayerLights.Clear();

        if (playerController != null) playerController.enabled = playerControllerWasEnabled;
        playerController = null;

        if (hasOriginalPlayer && playerRoot != null)
        {
            playerRoot.position = originalPlayerPosition;
            playerRoot.rotation = originalPlayerRotation;
        }
        if (playerCamera != null)
        {
            playerCamera.transform.localPosition = originalCameraLocalPosition;
            playerCamera.transform.localRotation = Quaternion.Euler(originalCameraLocalRotation);
        }
        if (playerRoot != null)
        {
            var lookComp = playerRoot.GetComponentInChildren<PlayerLook>(true);
            if (lookComp != null) lookComp.SyncViewAngles();
        }

        PlayerInteraction.InteractionLocked = previousInteractionLocked;
        Cursor.lockState = previousCursorLock;
        Cursor.visible = previousCursorVisible;
        Time.timeScale = previousTimeScale;

        PlayBossRadio(false);
    }

    // ---------------- 收音机 ----------------

    private void PlayBossRadio(bool play)
    {
        if (radioRoot == null) return;
        if (play)
        {
            if (radioBossSource == null)
            {
                radioBossSource = gameObject.AddComponent<AudioSource>();
                radioBossSource.playOnAwake = false;
                radioBossSource.loop = false;
                radioBossSource.spatialBlend = 0f;
            }
            AudioClip clip = radioClip != null ? radioClip : GetFallbackRadioClip();
            if (clip == null) return;
            radioBossSource.clip = clip;
            radioBossSource.volume = Mathf.Clamp01(radioVolume);
            radioBossSource.Play();
        }
        else if (radioBossSource != null && radioBossSource.isPlaying)
        {
            radioBossSource.Stop();
        }
    }

    private static AudioClip GetFallbackRadioClip()
    {
        if (fallbackRadioClip != null) return fallbackRadioClip;
        const int sampleRate = 22050;
        const float length = 6f;
        int samples = Mathf.CeilToInt(sampleRate * length);
        float[] data = new float[samples];
        var rng = new System.Random(12345);
        float lp = 0f;
        for (int i = 0; i < samples; i++)
        {
            float t = i / (float)sampleRate;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += (white - lp) * 0.18f; // 简单的低通，听起来像老式收音机底噪
            float envelope = 0.35f + 0.15f * Mathf.Sin(t * 2.1f) + 0.1f * Mathf.Sin(t * 5.3f + 1f);
            float wobble = Mathf.Sin(t * 2f * Mathf.PI * 180f + Mathf.Sin(t * 7f) * 2f) * 0.12f;
            float fade = Mathf.Clamp01(t / 0.15f) * Mathf.Clamp01((length - t) / 0.5f);
            data[i] = Mathf.Clamp((lp * 0.9f + wobble) * envelope * fade * 0.45f, -1f, 1f);
        }
        fallbackRadioClip = AudioClip.Create("FallbackRadioStatic", samples, 1, sampleRate, false);
        fallbackRadioClip.SetData(data, 0);
        return fallbackRadioClip;
    }

    // ---------------- UI 构建 ----------------

    private void BuildUI()
    {
        if (built) return;
        built = true;

        // 主画布：对话框
        var canvasGo = new GameObject("CarEnding Canvas");
        canvasGo.transform.SetParent(transform, false);
        mainCanvas = canvasGo.AddComponent<Canvas>();
        mainCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        mainCanvas.sortingOrder = 32750;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var dialogueRoot = new GameObject("Dialogue", typeof(RectTransform), typeof(CanvasGroup));
        dialogueRoot.transform.SetParent(canvasGo.transform, false);
        var dRect = dialogueRoot.GetComponent<RectTransform>();
        dRect.anchorMin = new Vector2(0.5f, 0f);
        dRect.anchorMax = new Vector2(0.5f, 0f);
        dRect.pivot = new Vector2(0.5f, 0f);
        dRect.anchoredPosition = new Vector2(0f, 64f);
        dRect.sizeDelta = new Vector2(boxWidth, 220f);
        dialogueGroup = dialogueRoot.GetComponent<CanvasGroup>();

        var bgGo = new GameObject("Background", typeof(RectTransform), typeof(Image));
        bgGo.transform.SetParent(dialogueRoot.transform, false);
        var bgRect = bgGo.GetComponent<RectTransform>();
        Stretch(bgRect);
        dialogueBackground = bgGo.GetComponent<Image>();
        dialogueBackground.color = new Color(0.02f, 0.018f, 0.016f, 0.68f);
        dialogueBackground.raycastTarget = false;

        // 上下细边线，和项目里菜单/任务栏的暖色点缀一致
        AddLine(dialogueRoot.transform, new Vector2(0f, 1f), new Vector2(boxWidth, 2f));
        AddLine(dialogueRoot.transform, new Vector2(0f, 0f), new Vector2(boxWidth, 2f));

        speakerLabel = CreateText(dialogueRoot.transform, "Speaker", "", speakerFontSize, new Color(1f, 0.78f, 0.42f, 0.98f), TextAnchor.UpperLeft);
        var sRect = speakerLabel.rectTransform;
        sRect.anchorMin = new Vector2(0f, 1f);
        sRect.anchorMax = new Vector2(1f, 1f);
        sRect.pivot = new Vector2(0.5f, 1f);
        sRect.anchoredPosition = new Vector2(0f, -18f);
        sRect.sizeDelta = new Vector2(-120f, 44f);

        bodyLabel = CreateText(dialogueRoot.transform, "Body", "", bodyFontSize, new Color(1f, 0.94f, 0.84f, 0.98f), TextAnchor.UpperLeft);
        var bRect = bodyLabel.rectTransform;
        bRect.anchorMin = Vector2.zero;
        bRect.anchorMax = Vector2.one;
        bRect.offsetMin = new Vector2(56f, 24f);
        bRect.offsetMax = new Vector2(-56f, -74f);
        bodyLabel.horizontalOverflow = HorizontalWrapMode.Wrap;
        bodyLabel.verticalOverflow = VerticalWrapMode.Overflow;
        bodyLabel.lineSpacing = 1.25f;

        // 黑屏 + 字幕画布
        var blackGo = new GameObject("CarEnding Black Screen");
        blackGo.transform.SetParent(transform, false);
        blackCanvasObjCanvas = blackGo.AddComponent<Canvas>();
        blackCanvasObjCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        blackCanvasObjCanvas.sortingOrder = 32760;
        var blackScaler = blackGo.AddComponent<CanvasScaler>();
        blackScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        blackScaler.referenceResolution = new Vector2(1920f, 1080f);
        blackScaler.matchWidthOrHeight = 0.5f;
        blackGroup = blackGo.AddComponent<CanvasGroup>();
        blackGroup.alpha = 0f;
        blackGroup.blocksRaycasts = false;
        blackGroup.interactable = false;

        var blackImgGo = new GameObject("Black", typeof(RectTransform), typeof(Image));
        blackImgGo.transform.SetParent(blackGo.transform, false);
        Stretch(blackImgGo.GetComponent<RectTransform>());
        var blackImg = blackImgGo.GetComponent<Image>();
        blackImg.color = Color.black;
        blackImg.raycastTarget = false;

        var subGo = new GameObject("Subtitle", typeof(RectTransform), typeof(CanvasGroup));
        subGo.transform.SetParent(blackGo.transform, false);
        Stretch(subGo.GetComponent<RectTransform>());
        subtitleGroup = subGo.GetComponent<CanvasGroup>();
        subtitleGroup.alpha = 0f;
        subtitleLabel = CreateText(subGo.transform, "Subtitle Text", "", subtitleFontSize, new Color(0.94f, 0.90f, 0.82f, 0.96f), TextAnchor.MiddleCenter);
        var subRect = subtitleLabel.rectTransform;
        subRect.anchorMin = new Vector2(0f, 0f);
        subRect.anchorMax = new Vector2(1f, 1f);
        subRect.offsetMin = new Vector2(220f, 140f);
        subRect.offsetMax = new Vector2(-220f, -140f);
        subtitleLabel.horizontalOverflow = HorizontalWrapMode.Wrap;
        subtitleLabel.verticalOverflow = VerticalWrapMode.Overflow;
        subtitleLabel.lineSpacing = 1.45f;

        var hintGo = new GameObject("Preview Hint", typeof(RectTransform), typeof(CanvasGroup));
        hintGo.transform.SetParent(blackGo.transform, false);
        var hintRect = hintGo.GetComponent<RectTransform>();
        hintRect.anchorMin = new Vector2(1f, 0f);
        hintRect.anchorMax = new Vector2(1f, 0f);
        hintRect.pivot = new Vector2(1f, 0f);
        hintRect.anchoredPosition = new Vector2(-40f, 28f);
        hintRect.sizeDelta = new Vector2(520f, 36f);
        previewHintGroup = hintGo.GetComponent<CanvasGroup>();
        previewHintGroup.alpha = 0f;
        previewHint = CreateText(hintGo.transform, "Preview Hint Text", "", 20, new Color(0.65f, 0.62f, 0.56f, 1f), TextAnchor.LowerRight);
        Stretch(previewHint.rectTransform);
        previewHint.horizontalOverflow = HorizontalWrapMode.Overflow;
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

    private static void SetCanvasGroup(CanvasGroup group, float alpha)
    {
        if (group != null) group.alpha = Mathf.Clamp01(alpha);
    }

    private void OnDisable()
    {
        if (!running && disabledBehaviours.Count == 0 && hiddenCanvases.Count == 0) return;
        StopAllCoroutines();
        running = false;
        RestoreCutsceneState();
    }

    private void OnDestroy()
    {
        if (mainCanvas != null) Destroy(mainCanvas.gameObject);
        if (blackCanvasObjCanvas != null) Destroy(blackCanvasObjCanvas.gameObject);
    }
}
