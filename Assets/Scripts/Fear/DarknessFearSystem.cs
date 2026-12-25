using System.Collections;
using System.Collections.Generic;
using CandleFlame.Interactions;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 黑暗机制（按《烛火》策划案「核心机制：照明」）。
///
/// 光分三档：
///   安全光 = 手里（主手/副手）有燃着的蜡烛，或者站在亮着的烛台照明范围内；
///   微光   = 只有一根燃着的火柴（恐惧值仍会涨，20 秒涨满）；
///   黑暗   = 两样都没有（恐惧值 10 秒涨满）。
/// 恐惧值涨满时快速闪两下红底黑影画面，开始心跳与喘息并出现恐惧边框；恐惧状态下 10 秒没有安全光，
/// 就会快速闪两下「有人刺过来」的幻觉，随后镜头倒地黑屏进入 GameOver。
/// 蜡烛、烛台这类安全光会把恐惧值压回 0；回到 0 才退出恐惧状态。
///
/// 这个组件不需要手拖引用：CflAutoSystems 会在带 Player 的场景加载后自动挂上。
/// </summary>
[AddComponentMenu("CFL/Fear/黑暗机制")]
[DisallowMultipleComponent]
public sealed class DarknessFearSystem : MonoBehaviour
{
    [Header("时间（秒）")]
    [InspectorName("纯黑暗多久进入恐惧")]
    [SerializeField, Min(0.1f)] private float darknessToFearSeconds = 10f;
    [InspectorName("只有火柴时多久进入恐惧")]
    [SerializeField, Min(0.1f)] private float matchToFearSeconds = 20f;
    [InspectorName("恐惧后多久倒下")]
    [SerializeField, Min(0.1f)] private float fearToCollapseSeconds = 10f;
    [InspectorName("手持蜡烛把恐惧压回 0 的用时")]
    [SerializeField, Min(0.05f)] private float candleRecoverSeconds = 3f;
    [InspectorName("烛台把恐惧压回 0 的用时")]
    [SerializeField, Min(0.05f)] private float standRecoverSeconds = 0.5f;

    [Header("烛台安全半径（场景单位）")]
    [InspectorName("亮着的烛台照明半径")]
    [Tooltip("与 Flame.prefab 上 CflMatchLight 的 candleRange 对齐（200 场景单位）。")]
    [SerializeField, Min(1f)] private float standSafeRadius = 200f;

    [Header("开始时机")]
    [InspectorName("这条任务完成后开始计算")]
    [Tooltip("留空 = 开局就生效。默认进入豪宅（进入屋内）后才开始。")]
    [SerializeField] private string armAfterQuestId = "enter_mansion";

    [Header("画面")]
    [InspectorName("暗角最大不透明度")]
    [SerializeField, Range(0f, 1f)] private float vignetteMaxAlpha = 0.72f;

    [Header("闪帧 · 恐惧值刚满（默认快速闪两下）")]
    [InspectorName("透明度")]
    [SerializeField, Range(0f, 1f)] private float jumpFlashOpacity = 0.95f;
    [InspectorName("闪几次")]
    [SerializeField, Min(1)] private int jumpFlashCount = 2;
    [InspectorName("每次停留（秒）")]
    [SerializeField, Min(0.01f)] private float jumpFlashOnSeconds = 0.055f;
    [InspectorName("两次之间（秒）")]
    [SerializeField, Min(0.01f)] private float jumpFlashGapSeconds = 0.045f;

    [Header("闪帧 · 倒下前的幻觉（默认快速闪两下）")]
    [InspectorName("透明度")]
    [SerializeField, Range(0f, 1f)] private float collapseFlashOpacity = 0.95f;
    [InspectorName("闪几次")]
    [SerializeField, Min(1)] private int collapseFlashCount = 2;
    [InspectorName("每次停留（秒）")]
    [SerializeField, Min(0.01f)] private float collapseFlashOnSeconds = 0.06f;
    [InspectorName("两次之间（秒）")]
    [SerializeField, Min(0.01f)] private float collapseFlashGapSeconds = 0.045f;

    [InspectorName("镜头被砸倒的时长（秒）")]
    [SerializeField, Min(0.05f)] private float collapseFallSeconds = 1.1f;
    [InspectorName("倒地后多久开始黑屏（秒）")]
    [Tooltip("从镜头开始倒地算起；到时长末尾刚好黑完。")]
    [SerializeField, Min(0f)] private float collapseBlackoutDelaySeconds = 0.65f;
    [InspectorName("黑屏渐变时长（秒）")]
    [SerializeField, Min(0.05f)] private float collapseBlackSeconds = 0.45f;

    [Header("死亡镜头 · 照「人偶之握」的受击倒地")]
    [InspectorName("砸向画面右侧")]
    [Tooltip("不勾选时像人偶之握默认那样砸向画面左侧。")]
    [SerializeField] private bool collapseKnockToScreenRight;
    [InspectorName("横向飞出距离（相机高度倍数）")]
    [SerializeField, Range(0f, 2f)] private float collapseFallSideFactor = 0.9f;
    [InspectorName("向后飞出距离（相机高度倍数）")]
    [SerializeField, Range(0f, 1f)] private float collapseFallBackFactor = 0.35f;
    [InspectorName("倒地俯角（度）")]
    [SerializeField, Range(0f, 180f)] private float collapseFallPitch = 62f;
    [InspectorName("倒地侧滚角（度）")]
    [SerializeField, Range(0f, 240f)] private float collapseFallRoll = 120f;

    [Header("恐惧边框（心跳开始时出现）")]
    [InspectorName("边框不透明度")]
    [SerializeField, Range(0f, 1f)] private float fearBorderOpacity = 0.85f;
    [InspectorName("淡出淡入一轮的秒数")]
    [Tooltip("出现后由亮变淡再变亮，一轮（淡出 + 淡入）的时长。")]
    [SerializeField, Min(0.1f)] private float fearBorderCycleSeconds = 3f;
    [InspectorName("边框染色")]
    [Tooltip("血图自带红色，默认白色不额外染色。")]
    [SerializeField] private Color fearBorderTint = Color.white;

    [Header("声音")]
    [InspectorName("心跳音量")]
    [SerializeField, Range(0f, 1f)] private float heartbeatVolume = 0.5f;
    [InspectorName("喘息音量")]
    [SerializeField, Range(0f, 1f)] private float breathingVolume = 0.5f;

    [Header("底部恐惧小字")]
    [InspectorName("字号")]
    [SerializeField, Min(8)] private int fearHintFontSize = 24;
    [InspectorName("离屏幕底部的高度")]
    [SerializeField] private float fearHintBottomOffset = 150f;
    [InspectorName("普通颜色")]
    [SerializeField] private Color fearHintColor = new Color(1f, 0.93f, 0.84f, 0.95f);
    [InspectorName("满恐惧时颜色")]
    [SerializeField] private Color fearHintFullColor = new Color(1f, 0.22f, 0.16f, 1f);
    [InspectorName("过半提示停留（秒）")]
    [SerializeField, Min(0f)] private float halfFearHintHoldSeconds = 1f;
    [InspectorName("过半提示淡出（秒）")]
    [SerializeField, Min(0f)] private float halfFearHintFadeSeconds = 0.4f;
    [InspectorName("过半 · 没火柴")]
    [SerializeField] private string hintHalfNoMatch = "我需要。。光源。。";
    [InspectorName("过半 · 有火柴")]
    [SerializeField] private string hintHalfWithMatch = "还是太暗了，要换个亮一点的";
    [InspectorName("累积 · 没火柴")]
    [SerializeField] private string hintRisingNoMatch = "你逐渐感到恐惧";
    [InspectorName("累积 · 有火柴")]
    [SerializeField] private string hintRisingWithMatch = "这点光源仍不足以驱散你的恐惧";
    [InspectorName("恐惧满")]
    [SerializeField] private string hintFearFull = "快去有光的地方！";

    private enum Stage { Calm, Frightened, Dying, Dead }

    private Stage stage = Stage.Calm;
    private InteractionController controller;
    private InteractionHud hud;
    private Transform playerRoot;
    private QuestManager questManager;
    private readonly List<FocusObject> stands = new List<FocusObject>();

    private bool armed;
    private float fear;              // 0..1
    private float frightenedElapsed; // 恐惧状态里没有安全光的连续时间
    private float standScanTimer = 1f;
#if UNITY_EDITOR
    private float debugSafeSeconds;
#endif

    private Canvas vignetteCanvas;
    private Canvas fxCanvas;
    private Image vignetteImage;
    private Image fearBorderImage;
    private Image flashImage;
    private Image blackImage;
    private Sprite jumpSprite;
    private Sprite lungeSprite;
    private Sprite fearBorderSprite;
    private Texture2D jumpTexture;
    private Texture2D lungeTexture;
    private Texture2D fearBorderTexture;
    private Texture2D vignetteTexture;
    private bool jumpTextureFromResources;
    private bool lungeTextureFromResources;
    private bool fearBorderTextureFromResources;
    private float borderShown;
    private float borderCycleElapsed;
    private Coroutine flashRoutine;

    private AudioSource heartbeatSource;
    private AudioClip heartbeatClip;
    private AudioSource breathingSource;
    private AudioClip breathingClip;
    private Canvas fearHintCanvas;
    private Text fearHintLabel;
    private Font fearHintFont;
    private float halfFearHintRemaining;
    private string halfFearHintText = string.Empty;

    /// <summary>恐惧值是否已经涨满（含正在倒下的阶段）。</summary>
    public bool IsFrightened => stage == Stage.Frightened || stage == Stage.Dying;
    /// <summary>当前恐惧值 0..1。</summary>
    public float Fear01 => fear;

    private void Awake()
    {
        ResolveReferences();
        BuildOverlay();
        BuildAudio();
    }

    private void ResolveReferences()
    {
        questManager = QuestManager.Instance != null ? QuestManager.Instance : FindObjectOfType<QuestManager>(true);
        GameObject playerGo = GameObject.FindGameObjectWithTag("Player");
        if (playerGo != null)
        {
            playerRoot = playerGo.transform;
            controller = playerGo.GetComponentInChildren<InteractionController>(true);
            if (controller != null) hud = controller.GetComponent<InteractionHud>();
        }

        RefreshStands();
    }

    // 烛台可能在开局是隐藏/未激活的，隔一秒重扫一次，避免「后来才摆出来的烛台不算安全光」。
    private void RefreshStands()
    {
        stands.Clear();
        FocusObject[] all = FindObjectsByType<FocusObject>(FindObjectsSortMode.None);
        for (int i = 0; i < all.Length; i++)
        {
            FocusObject f = all[i];
            if (f != null && f.kind == Kind.Stand) stands.Add(f);
        }
    }

    private void Update()
    {
        if (stage == Stage.Dying || stage == Stage.Dead) return;
        if (Time.timeScale <= 0f) return; // 对话 / 阅读这种暂停期间不涨恐惧

#if UNITY_EDITOR
        // 只给编辑器 Play 用的预览键：
        //   F7 立刻进入恐惧状态；F8 给 5 秒安全光；F9 看恐惧闪帧；F10 看幻觉闪帧。
        //   F9/F10 故意把每下停久一点（0.22s）方便肉眼看；正常触发用 Inspector 上的快闪时长。
        if (Input.GetKeyDown(KeyCode.F7) && stage == Stage.Calm) { fear = 1f; EnterFrightened(); }
        if (Input.GetKeyDown(KeyCode.F8)) debugSafeSeconds = 5f;
        if (Input.GetKeyDown(KeyCode.F9)) Flash(jumpSprite, jumpFlashOpacity, 2, 0.22f, 0.10f);
        if (Input.GetKeyDown(KeyCode.F10)) Flash(lungeSprite, collapseFlashOpacity, 2, 0.22f, 0.10f);
#endif

        if (controller == null || hud == null)
        {
            ResolveReferences();
            if (controller == null) return;
        }
        if (!controller.isActiveAndEnabled) return; // 演出把玩家脚本关掉时也停表
        if (hud != null && hud.Inspecting) return;

        standScanTimer -= Time.deltaTime;
        if (standScanTimer <= 0f)
        {
            standScanTimer = 1f;
            RefreshStands();
        }

        if (!armed)
        {
            if (questManager == null) questManager = QuestManager.Instance;
            if (string.IsNullOrEmpty(armAfterQuestId) || questManager == null ||
                questManager.GetQuest(armAfterQuestId) == null || questManager.IsCompleted(armAfterQuestId))
                armed = true;
            else
                return;
        }

        float dt = Time.deltaTime;
        float fearBefore = fear;
        bool safe = HasSafeLight(out bool nearStand);
        bool dim = controller.MatchTime > 0f;
#if UNITY_EDITOR
        if (debugSafeSeconds > 0f)
        {
            debugSafeSeconds -= dt;
            safe = true;
            nearStand = true; // 用烛台的快速恢复速度，方便验证「安全光清恐惧」
        }
#endif

        if (safe)
        {
            float seconds = Mathf.Max(0.05f, nearStand ? standRecoverSeconds : candleRecoverSeconds);
            fear = Mathf.Max(0f, fear - dt / seconds);
            frightenedElapsed = 0f;
            if (stage == Stage.Frightened && fear <= 0f) ReturnToCalm();
        }
        else if (stage == Stage.Calm)
        {
            float seconds = Mathf.Max(0.1f, dim ? matchToFearSeconds : darknessToFearSeconds);
            fear = Mathf.Min(1f, fear + dt / seconds);
            if (fear >= 1f) EnterFrightened();
        }
        else if (stage == Stage.Frightened)
        {
            // 火柴和纯黑都算「没有安全光」：策划写的是只有火柴也照样进入恐惧，只是慢一点（20 秒涨满）。
            frightenedElapsed += dt;
            if (frightenedElapsed >= fearToCollapseSeconds) StartCoroutine(CollapseRoutine());
        }

        // 恐惧值第一次越过一半：按手上有没有燃着的火柴给一句提示。
        if (stage == Stage.Calm && !safe && fearBefore <= 0.5f && fear > 0.5f)
        {
            halfFearHintText = dim
                ? CflLang.Pick(hintHalfWithMatch, "Still too dark. I need something brighter.")
                : CflLang.Pick(hintHalfNoMatch, "I need... a light source...");
            halfFearHintRemaining = Mathf.Max(0f, halfFearHintHoldSeconds) + Mathf.Max(0f, halfFearHintFadeSeconds);
        }

        UpdateVignette();
        UpdateFearHint(safe, dim);
    }

    private bool HasSafeLight(out bool nearStand)
    {
        nearStand = false;

        InventoryPort bag = controller != null ? controller.bag : null;
        if (bag != null)
        {
            IReadOnlyList<Goods> slots = bag.Slots;
            for (int i = 0; i < slots.Count; i++)
            {
                Goods g = slots[i];
                if (g != null && g.item == Item.Candle && g.lit) return true;
            }
        }

        if (stands.Count == 0) return false;
        Transform eye = controller.view != null ? controller.view.transform : playerRoot;
        if (eye == null) return false;

        float radiusSq = standSafeRadius * standSafeRadius;
        Vector3 eyePos = eye.position;
        for (int i = 0; i < stands.Count; i++)
        {
            FocusObject stand = stands[i];
            if (stand == null || !stand.isActiveAndEnabled) continue;
            Goods g = stand.goods;
            if (g == null || !g.lit) continue; // everLit 是「点亮过」，取回蜡烛后不算亮着
            Transform anchor = stand.anchor != null ? stand.anchor : stand.transform;
            if ((anchor.position - eyePos).sqrMagnitude <= radiusSq)
            {
                nearStand = true;
                return true;
            }
        }

        return false;
    }

    private void EnterFrightened()
    {
        stage = Stage.Frightened;
        fear = 1f;
        frightenedElapsed = 0f;
        borderCycleElapsed = 0f;
        halfFearHintRemaining = 0f;
        Flash(jumpSprite, jumpFlashOpacity, jumpFlashCount, jumpFlashOnSeconds, jumpFlashGapSeconds);
        StartFearAudio();
        Debug.Log("[黑暗机制] 恐惧值涨满，进入恐惧状态。", this);
    }

    private void ReturnToCalm()
    {
        stage = Stage.Calm;
        fear = 0f;
        frightenedElapsed = 0f;
        halfFearHintRemaining = 0f;
        StopFearAudio();
        Debug.Log("[黑暗机制] 安全光把恐惧值压回 0，退出恐惧状态。", this);
    }

    private IEnumerator CollapseRoutine()
    {
        if (stage != Stage.Frightened) yield break;
        stage = Stage.Dying;
        StopFearAudio();

        if (flashRoutine != null)
        {
            StopCoroutine(flashRoutine);
            flashRoutine = null;
        }

        LockPlayerForDeath();

        // 「幻觉有人刺向自己」快速闪两下再消失（次数/停留/间隔/透明度都在 Inspector 上）
        Flash(lungeSprite, collapseFlashOpacity, collapseFlashCount, collapseFlashOnSeconds, collapseFlashGapSeconds);
        int flashes = Mathf.Max(1, collapseFlashCount);
        yield return new WaitForSecondsRealtime(
            flashes * collapseFlashOnSeconds + Mathf.Max(0, flashes - 1) * collapseFlashGapSeconds + 0.02f);
        if (flashImage != null) flashImage.enabled = false;

        // 镜头照「人偶之握」的受击倒地：先被砸得一歪，再横向飞出去翻滚倒地。
        Transform cam = controller != null && controller.view != null ? controller.view.transform : null;
        if (cam != null)
        {
            Vector3 startPos = cam.position;
            Quaternion startRot = cam.rotation;

            float groundY = playerRoot != null ? playerRoot.position.y : startPos.y - 1f;
            if (Physics.Raycast(startPos + Vector3.up, Vector3.down, out RaycastHit hit, 10000f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (playerRoot == null || (hit.transform != playerRoot && !hit.transform.IsChildOf(playerRoot)))
                    groundY = hit.point.y;
            }
            float eyeHeight = Mathf.Max(1f, startPos.y - groundY);
            int side = collapseKnockToScreenRight ? 1 : -1;

            Quaternion impactRot = startRot * Quaternion.Euler(-14f, 18f * side, 32f * side);
            Vector3 flatForward = Vector3.ProjectOnPlane(impactRot * Vector3.forward, Vector3.up);
            if (flatForward.sqrMagnitude < 0.0001f)
                flatForward = Vector3.ProjectOnPlane(startRot * Vector3.forward, Vector3.up);
            if (flatForward.sqrMagnitude < 0.0001f) flatForward = Vector3.forward;
            flatForward.Normalize();

            Vector3 endPos = startPos
                             + startRot * Vector3.right * (side * eyeHeight * collapseFallSideFactor)
                             - flatForward * (eyeHeight * collapseFallBackFactor);
            endPos.y = groundY + Mathf.Max(0.5f, controller.view.nearClipPlane + 1f);
            Quaternion endRot = Quaternion.LookRotation(flatForward, Vector3.up)
                                * Quaternion.Euler(collapseFallPitch, 0f, -collapseFallRoll * side);

            float fall = 0f;
            while (fall < collapseFallSeconds)
            {
                fall += Time.unscaledDeltaTime;
                float f = Mathf.Clamp01(fall / collapseFallSeconds);
                float ease = f * f * (3f - 2f * f);

                Vector3 pos = Vector3.Lerp(startPos, endPos, ease);
                float drop = Mathf.Lerp(startPos.y, endPos.y, f * f);
                if (f > 0.82f)
                    drop += Mathf.Sin((f - 0.82f) / 0.18f * Mathf.PI) * eyeHeight * 0.05f;
                pos.y = drop;

                Quaternion rot = Quaternion.Slerp(impactRot, endRot, ease);
                float wobble = Mathf.Sin(Mathf.Clamp01(f * 1.35f) * Mathf.PI) * 20f * -side;
                rot = Quaternion.AngleAxis(wobble, rot * Vector3.forward) * rot;
                cam.SetPositionAndRotation(pos, rot);

                if (fall >= collapseBlackoutDelaySeconds)
                {
                    float a = Mathf.InverseLerp(collapseBlackoutDelaySeconds,
                        collapseBlackoutDelaySeconds + Mathf.Max(0.01f, collapseBlackSeconds), fall);
                    SetBlackoutAlpha(a * a * (3f - 2f * a));
                }
                yield return null;
            }
            cam.SetPositionAndRotation(endPos, endRot);
        }
        else
        {
            // 没相机也要把黑屏走完，别把演出卡住。
            float t = 0f;
            while (t < collapseBlackSeconds)
            {
                t += Time.unscaledDeltaTime;
                SetBlackoutAlpha(t / collapseBlackSeconds);
                yield return null;
            }
        }
        SetBlackoutAlpha(1f);

        yield return new WaitForSecondsRealtime(0.2f);

        // 怪物抓人已经先弹了 GameOver 就别盖掉它
        if (GameOverUI.Instance == null) GameOverUI.ShowFearDeath();
        stage = Stage.Dead;
        Debug.Log("[黑暗机制] 恐惧状态下 10 秒没有安全光，精神崩溃 GameOver。", this);
    }

    private void LockPlayerForDeath()
    {
        PlayerInteraction.InteractionLocked = true;
        if (playerRoot == null) return;
        foreach (var look in playerRoot.GetComponentsInChildren<PlayerLook>(true)) if (look != null) look.enabled = false;
        foreach (var motor in playerRoot.GetComponentsInChildren<PlayerMotor>(true)) if (motor != null) motor.enabled = false;
        foreach (var interaction in playerRoot.GetComponentsInChildren<PlayerInteraction>(true)) if (interaction != null) interaction.enabled = false;
        foreach (var c in playerRoot.GetComponentsInChildren<InteractionController>(true)) if (c != null) c.enabled = false;
    }

    private void SetBlackoutAlpha(float alpha)
    {
        if (blackImage == null) return;
        alpha = Mathf.Clamp01(alpha);
        if (alpha > 0f && !blackImage.enabled) blackImage.enabled = true;
        Color c = blackImage.color;
        c.a = alpha;
        blackImage.color = c;
    }

    private void Flash(Sprite sprite, float opacity, int count, float onSeconds, float gapSeconds)
    {
        if (flashImage == null || sprite == null) return;
        if (flashRoutine != null)
        {
            StopCoroutine(flashRoutine);
            flashRoutine = null;
        }
        flashImage.enabled = false;
        flashRoutine = StartCoroutine(FlashRoutine(sprite, opacity, Mathf.Max(1, count),
            Mathf.Max(0.01f, onSeconds), Mathf.Max(0.01f, gapSeconds)));
    }

    private IEnumerator FlashRoutine(Sprite sprite, float opacity, int count, float onSeconds, float gapSeconds)
    {
        flashImage.sprite = sprite;
        flashImage.color = new Color(1f, 1f, 1f, Mathf.Clamp01(opacity));
        for (int i = 0; i < count; i++)
        {
            flashImage.enabled = true;
            yield return new WaitForSecondsRealtime(onSeconds);
            flashImage.enabled = false;
            if (i < count - 1) yield return new WaitForSecondsRealtime(gapSeconds);
        }
        flashRoutine = null;
    }

    private void UpdateVignette()
    {
        if (vignetteImage == null) return;
        float alpha = Mathf.Clamp01(fear) * vignetteMaxAlpha;
        Color c = vignetteImage.color;
        c.a = alpha;
        vignetteImage.color = c;
        bool on = alpha > 0.002f;
        if (vignetteImage.enabled != on) vignetteImage.enabled = on;

        // 恐惧边框：跟心跳一起出现，按 Inspector 的周期淡出淡入；安全光把恐惧压回 0 后淡出。
        if (fearBorderImage != null)
        {
            float target = stage == Stage.Frightened ? 1f : 0f;
            borderShown = Mathf.MoveTowards(borderShown, target, Time.unscaledDeltaTime * 6f);
            bool borderOn = borderShown > 0.002f;
            if (fearBorderImage.enabled != borderOn) fearBorderImage.enabled = borderOn;
            if (borderOn)
            {
                if (stage == Stage.Frightened) borderCycleElapsed += Time.unscaledDeltaTime;
                float cycleSeconds = Mathf.Max(0.1f, fearBorderCycleSeconds);
                float phase = Mathf.Repeat(borderCycleElapsed, cycleSeconds) / cycleSeconds;
                float fade = 0.5f + 0.5f * Mathf.Cos(phase * Mathf.PI * 2f); // 1 → 0 → 1：先淡出再淡入
                Color bc = fearBorderTint;
                bc.a = borderShown * fearBorderOpacity * fade;
                fearBorderImage.color = bc;
            }
        }
    }

    private void UpdateFearHint(bool safe, bool dim)
    {
        if (fearHintLabel == null) return;

        if (halfFearHintRemaining > 0f) halfFearHintRemaining -= Time.deltaTime;

        string text = null;
        Color color = fearHintColor;
        float alpha = 1f;

        if (stage == Stage.Frightened && fear >= 1f)
        {
            text = CflLang.Pick(hintFearFull, "Get somewhere with light!");
            color = fearHintFullColor;
        }
        else if (halfFearHintRemaining > 0f)
        {
            text = halfFearHintText;
            float fade = Mathf.Max(0.01f, halfFearHintFadeSeconds);
            if (halfFearHintRemaining < fade) alpha = Mathf.Clamp01(halfFearHintRemaining / fade);
        }
        else if (stage == Stage.Calm && !safe && fear > 0f)
        {
            // 恐惧值正在上涨时的常驻提示；过半那一秒会被上面的临时提示盖掉，淡完再露出来。
            text = dim
                ? CflLang.Pick(hintRisingWithMatch, "This light still isn't enough to dispel your fear.")
                : CflLang.Pick(hintRisingNoMatch, "You're beginning to feel afraid.");
        }

        bool visible = !string.IsNullOrEmpty(text) && alpha > 0.001f;
        if (fearHintLabel.gameObject.activeSelf != visible) fearHintLabel.gameObject.SetActive(visible);
        if (!visible) return;

        fearHintLabel.text = text;
        color.a *= alpha;
        fearHintLabel.color = color;
    }

    // ---------------- 画面 ----------------

    private void BuildOverlay()
    {
        // 暗角放在 HUD 下面（sortingOrder 50），免得压住任务栏 / 物品栏的字。
        var vgo = new GameObject("Darkness Vignette Canvas");
        vgo.transform.SetParent(transform, false);
        vignetteCanvas = vgo.AddComponent<Canvas>();
        vignetteCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        vignetteCanvas.sortingOrder = 50;

        var vi = new GameObject("Vignette", typeof(RectTransform), typeof(Image));
        vi.transform.SetParent(vgo.transform, false);
        Stretch(vi.GetComponent<RectTransform>());
        vignetteImage = vi.GetComponent<Image>();
        vignetteTexture = CreateVignetteTexture(128);
        vignetteImage.sprite = Sprite.Create(vignetteTexture, new Rect(0f, 0f, 128f, 128f), new Vector2(0.5f, 0.5f), 100f);
        vignetteImage.type = Image.Type.Simple;
        vignetteImage.color = new Color(0f, 0f, 0f, 0f);
        vignetteImage.raycastTarget = false;
        vignetteImage.enabled = false;

        // 恐惧边框：跟心跳一起出现（Resources/Fear/fear_border；没有就先用暗角同款做底）。
        var bi = new GameObject("Fear Border", typeof(RectTransform), typeof(Image));
        bi.transform.SetParent(vgo.transform, false);
        Stretch(bi.GetComponent<RectTransform>());
        fearBorderImage = bi.GetComponent<Image>();
        Texture2D borderArt = Resources.Load<Texture2D>("Fear/fear_border");
        if (borderArt != null)
        {
            fearBorderTexture = borderArt;
            fearBorderTextureFromResources = true;
            fearBorderSprite = Sprite.Create(borderArt, new Rect(0f, 0f, borderArt.width, borderArt.height), new Vector2(0.5f, 0.5f), 100f);
            fearBorderImage.sprite = fearBorderSprite;
        }
        else
        {
            fearBorderImage.sprite = vignetteImage.sprite;
        }
        fearBorderImage.type = Image.Type.Simple;
        fearBorderImage.color = new Color(1f, 1f, 1f, 0f);
        fearBorderImage.raycastTarget = false;
        fearBorderImage.enabled = false;

        // 闪帧 / 黑屏盖住 HUD，但要比 GameOver（32767）低。
        var fgo = new GameObject("Darkness FX Canvas");
        fgo.transform.SetParent(transform, false);
        fxCanvas = fgo.AddComponent<Canvas>();
        fxCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        fxCanvas.sortingOrder = 32756;

        var flashGo = new GameObject("Flash", typeof(RectTransform), typeof(Image));
        flashGo.transform.SetParent(fgo.transform, false);
        Stretch(flashGo.GetComponent<RectTransform>());
        flashImage = flashGo.GetComponent<Image>();
        flashImage.color = Color.white;
        flashImage.raycastTarget = false;
        flashImage.enabled = false;

        var blackGo = new GameObject("Blackout", typeof(RectTransform), typeof(Image));
        blackGo.transform.SetParent(fgo.transform, false);
        Stretch(blackGo.GetComponent<RectTransform>());
        blackImage = blackGo.GetComponent<Image>();
        blackImage.color = new Color(0f, 0f, 0f, 0f);
        blackImage.raycastTarget = false;
        blackImage.enabled = false;

        // 手绘剪影（Openclipart 的 CC0 公共领域图，合成见 CREDITS.txt）；资源缺失时退回程序化占位。
        Texture2D jumpArt = Resources.Load<Texture2D>("Fear/jump_scare");
        if (jumpArt != null)
        {
            jumpTexture = jumpArt;
            jumpTextureFromResources = true;
        }
        else jumpTexture = CreateJumpScareTexture();
        jumpSprite = Sprite.Create(jumpTexture, new Rect(0f, 0f, jumpTexture.width, jumpTexture.height), new Vector2(0.5f, 0.5f), 100f);

        Texture2D lungeArt = Resources.Load<Texture2D>("Fear/hallucination_lunge");
        if (lungeArt != null)
        {
            lungeTexture = lungeArt;
            lungeTextureFromResources = true;
        }
        else lungeTexture = CreateLungeTexture();
        lungeSprite = Sprite.Create(lungeTexture, new Rect(0f, 0f, lungeTexture.width, lungeTexture.height), new Vector2(0.5f, 0.5f), 100f);

        BuildFearHint();
    }

    private void BuildFearHint()
    {
        var hgo = new GameObject("Fear Hint Canvas");
        hgo.transform.SetParent(transform, false);
        fearHintCanvas = hgo.AddComponent<Canvas>();
        fearHintCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        fearHintCanvas.sortingOrder = 110;
        var scaler = hgo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var go = new GameObject("Fear Hint", typeof(RectTransform), typeof(Text));
        go.transform.SetParent(hgo.transform, false);
        fearHintLabel = go.GetComponent<Text>();
        fearHintFont = Font.CreateDynamicFontFromOSFont(
            new[] { "Microsoft YaHei", "SimHei", "PingFang SC", "Noto Sans CJK SC", "Arial" },
            Mathf.Max(8, fearHintFontSize));
        if (fearHintFont == null) fearHintFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (fearHintFont == null) fearHintFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
        fearHintLabel.font = fearHintFont;
        fearHintLabel.fontSize = fearHintFontSize;
        fearHintLabel.color = fearHintColor;
        fearHintLabel.fontStyle = FontStyle.Bold;
        fearHintLabel.alignment = TextAnchor.MiddleCenter;
        fearHintLabel.raycastTarget = false;
        fearHintLabel.supportRichText = false;
        fearHintLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
        fearHintLabel.verticalOverflow = VerticalWrapMode.Overflow;

        var outline = go.AddComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.9f);
        outline.effectDistance = new Vector2(1.4f, -1.4f);
        outline.useGraphicAlpha = true;

        var rt = fearHintLabel.rectTransform;
        rt.anchorMin = new Vector2(0.5f, 0f);
        rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(0f, fearHintBottomOffset);
        rt.sizeDelta = new Vector2(1400f, fearHintFontSize + 30f);
        go.SetActive(false);
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static Texture2D NewTexture(int width, int height, string textureName)
    {
        var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        tex.name = textureName;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        return tex;
    }

    private static Texture2D CreateVignetteTexture(int size)
    {
        Texture2D tex = NewTexture(size, size, "CFLDarknessVignette");
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            float v = (y + 0.5f) / size * 2f - 1f;
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f;
                float d = Mathf.Sqrt(u * u + v * v);
                float t = Mathf.Clamp01((d - 0.25f) / 0.8f);
                float a = t * t * (3f - 2f * t); // 中心透明、四周渐黑
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply(false);
        return tex;
    }

    /// <summary>红底 + 黑色女人举刀刺向别人的剪影（恐惧值刚满时闪一下）。</summary>
    private static Texture2D CreateJumpScareTexture()
    {
        const int w = 512, h = 288;
        Texture2D tex = NewTexture(w, h, "CFLFearJumpScare");
        var pixels = new Color32[w * h];

        for (int y = 0; y < h; y++)
        {
            float v = (y + 0.5f) / h;
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w;
                float halo = Mathf.Clamp01(1f - Vector2.Distance(new Vector2(u, v), new Vector2(0.47f, 0.55f)) / 0.75f);
                float r = 0.34f + 0.42f * halo;
                float g = 0.015f + 0.06f * halo;
                float b = 0.015f + 0.04f * halo;

                bool silhouette = false;

                // 左边：举刀的女人
                silhouette |= Ellipse(u, v, 0.31f, 0.69f, 0.054f, 0.068f);             // 头
                silhouette |= Ellipse(u, v, 0.33f, 0.745f, 0.045f, 0.035f);            // 发髻
                silhouette |= Ellipse(u, v, 0.31f, 0.50f, 0.072f, 0.155f);             // 上身
                silhouette |= Ellipse(u, v, 0.31f, 0.345f, 0.105f, 0.115f);            // 裙摆
                silhouette |= Segment(u, v, 0.34f, 0.575f, 0.445f, 0.69f, 0.026f);     // 抬起的上臂
                silhouette |= Segment(u, v, 0.445f, 0.69f, 0.50f, 0.815f, 0.020f);     // 前臂
                silhouette |= Segment(u, v, 0.50f, 0.815f, 0.615f, 0.93f, 0.013f);     // 刀身
                silhouette |= Triangle(u, v, new Vector2(0.49f, 0.80f), new Vector2(0.52f, 0.84f), new Vector2(0.63f, 0.945f)); // 刀尖
                silhouette |= Segment(u, v, 0.28f, 0.57f, 0.195f, 0.46f, 0.024f);      // 另一只手
                silhouette |= Segment(u, v, 0.28f, 0.31f, 0.265f, 0.06f, 0.030f);      // 左腿
                silhouette |= Segment(u, v, 0.34f, 0.31f, 0.36f, 0.06f, 0.030f);       // 右腿

                // 右边：被刺中的人
                silhouette |= Ellipse(u, v, 0.685f, 0.535f, 0.043f, 0.053f);           // 头
                silhouette |= Ellipse(u, v, 0.685f, 0.405f, 0.06f, 0.125f);            // 身
                silhouette |= Segment(u, v, 0.66f, 0.30f, 0.645f, 0.06f, 0.027f);      // 腿
                silhouette |= Segment(u, v, 0.71f, 0.30f, 0.725f, 0.06f, 0.027f);
                silhouette |= Segment(u, v, 0.64f, 0.47f, 0.575f, 0.40f, 0.021f);      // 手
                silhouette |= Segment(u, v, 0.73f, 0.47f, 0.79f, 0.42f, 0.021f);

                if (silhouette)
                {
                    r = 0.012f; g = 0.008f; b = 0.008f;
                }

                pixels[y * w + x] = new Color32(
                    (byte)(Mathf.Clamp01(r) * 255f),
                    (byte)(Mathf.Clamp01(g) * 255f),
                    (byte)(Mathf.Clamp01(b) * 255f),
                    255);
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false);
        return tex;
    }

    /// <summary>「幻觉有人刺向自己」：一把大匕首从右上角捅向镜头。</summary>
    private static Texture2D CreateLungeTexture()
    {
        const int w = 512, h = 288;
        Texture2D tex = NewTexture(w, h, "CFLFearLunge");
        var pixels = new Color32[w * h];

        for (int y = 0; y < h; y++)
        {
            float v = (y + 0.5f) / h;
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w;
                float halo = Mathf.Clamp01(1f - Vector2.Distance(new Vector2(u, v), new Vector2(0.42f, 0.42f)) / 0.8f);
                float r = 0.055f + 0.25f * halo;
                float g = 0.008f + 0.025f * halo;
                float b = 0.008f + 0.02f * halo;

                // 刀身
                if (Segment(u, v, 0.78f, 0.85f, 0.33f, 0.30f, 0.047f))
                {
                    r = 0.78f; g = 0.82f; b = 0.84f;
                    if (Segment(u, v, 0.76f, 0.83f, 0.355f, 0.325f, 0.018f))
                    {
                        r = 0.97f; g = 0.98f; b = 0.98f;
                    }
                }

                // 刀柄和握着它的手（黑色）
                if (Segment(u, v, 0.86f, 0.93f, 0.765f, 0.835f, 0.055f) ||
                    Ellipse(u, v, 0.80f, 0.865f, 0.105f, 0.092f) ||
                    Segment(u, v, 0.86f, 0.90f, 1.10f, 0.98f, 0.084f))
                {
                    r = 0.012f; g = 0.008f; b = 0.008f;
                }

                // 刀尖附近溅出来的红点
                if (Ellipse(u, v, 0.335f, 0.29f, 0.016f, 0.022f) ||
                    Ellipse(u, v, 0.285f, 0.32f, 0.011f, 0.014f) ||
                    Ellipse(u, v, 0.37f, 0.25f, 0.009f, 0.012f))
                {
                    r = 0.72f; g = 0.035f; b = 0.025f;
                }

                pixels[y * w + x] = new Color32(
                    (byte)(Mathf.Clamp01(r) * 255f),
                    (byte)(Mathf.Clamp01(g) * 255f),
                    (byte)(Mathf.Clamp01(b) * 255f),
                    255);
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false);
        return tex;
    }

    private static bool Ellipse(float x, float y, float cx, float cy, float rx, float ry)
    {
        float dx = (x - cx) / rx;
        float dy = (y - cy) / ry;
        return dx * dx + dy * dy <= 1f;
    }

    private static bool Segment(float x, float y, float ax, float ay, float bx, float by, float radius)
    {
        float px = x - ax, py = y - ay;
        float dx = bx - ax, dy = by - ay;
        float len2 = dx * dx + dy * dy;
        float t = len2 > 0f ? Mathf.Clamp01((px * dx + py * dy) / len2) : 0f;
        float qx = px - dx * t, qy = py - dy * t;
        return qx * qx + qy * qy <= radius * radius;
    }

    private static bool Triangle(float x, float y, Vector2 a, Vector2 b, Vector2 c)
    {
        float d1 = (x - b.x) * (a.y - b.y) - (a.x - b.x) * (y - b.y);
        float d2 = (x - c.x) * (b.y - c.y) - (b.x - c.x) * (y - c.y);
        float d3 = (x - a.x) * (c.y - a.y) - (c.x - a.x) * (y - a.y);
        bool hasNeg = d1 < 0f || d2 < 0f || d3 < 0f;
        bool hasPos = d1 > 0f || d2 > 0f || d3 > 0f;
        return !(hasNeg && hasPos);
    }

    // ---------------- 声音 ----------------

    private void BuildAudio()
    {
        heartbeatClip = CreateHeartbeatClip();

        heartbeatSource = gameObject.AddComponent<AudioSource>();
        heartbeatSource.playOnAwake = false;
        heartbeatSource.loop = true;
        heartbeatSource.spatialBlend = 0f;
        heartbeatSource.volume = Mathf.Clamp01(heartbeatVolume);
        heartbeatSource.clip = heartbeatClip;

        breathingClip = Resources.Load<AudioClip>("Fear/fear_breathing");
        if (breathingClip != null)
        {
            breathingSource = gameObject.AddComponent<AudioSource>();
            breathingSource.playOnAwake = false;
            breathingSource.loop = true;
            breathingSource.spatialBlend = 0f;
            breathingSource.volume = Mathf.Clamp01(breathingVolume);
            breathingSource.clip = breathingClip;
        }
    }

    private void StartFearAudio()
    {
        if (heartbeatSource != null && heartbeatClip != null)
        {
            heartbeatSource.volume = Mathf.Clamp01(heartbeatVolume);
            if (!heartbeatSource.isPlaying) heartbeatSource.Play();
        }
        if (breathingSource != null && breathingClip != null)
        {
            breathingSource.volume = Mathf.Clamp01(breathingVolume);
            if (!breathingSource.isPlaying) breathingSource.Play();
        }
    }

    private void StopFearAudio()
    {
        if (heartbeatSource != null && heartbeatSource.isPlaying) heartbeatSource.Stop();
        if (breathingSource != null && breathingSource.isPlaying) breathingSource.Stop();
    }

    private static AudioClip CreateHeartbeatClip()
    {
        const int sampleRate = 22050;
        const float length = 0.86f;
        int samples = Mathf.CeilToInt(sampleRate * length);
        var data = new float[samples];
        for (int i = 0; i < samples; i++)
        {
            float t = i / (float)sampleRate;
            // 两下：lub-dub
            data[i] = Mathf.Clamp(
                Thump(t - 0.04f, 70f, 30f, 0.95f) + Thump(t - 0.27f, 55f, 36f, 0.62f),
                -1f, 1f);
        }

        AudioClip clip = AudioClip.Create("CFLFearHeartbeat", samples, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static float Thump(float t, float frequency, float decay, float amplitude)
    {
        if (t < 0f) return 0f;
        float attack = Mathf.Clamp01(t * 120f);
        return Mathf.Sin(2f * Mathf.PI * frequency * t) * Mathf.Exp(-decay * t) * amplitude * attack;
    }

    private void OnDestroy()
    {
        if (vignetteImage != null && vignetteImage.sprite != null) Destroy(vignetteImage.sprite);
        if (jumpSprite != null) Destroy(jumpSprite);
        if (lungeSprite != null) Destroy(lungeSprite);
        if (vignetteTexture != null) Destroy(vignetteTexture);
        if (jumpTexture != null && !jumpTextureFromResources) Destroy(jumpTexture);
        if (lungeTexture != null && !lungeTextureFromResources) Destroy(lungeTexture);
        if (fearBorderSprite != null) Destroy(fearBorderSprite);
        if (fearBorderTexture != null && !fearBorderTextureFromResources) Destroy(fearBorderTexture);
        if (heartbeatClip != null) Destroy(heartbeatClip);
        if (vignetteCanvas != null) Destroy(vignetteCanvas.gameObject);
        if (fxCanvas != null) Destroy(fxCanvas.gameObject);
        if (fearHintCanvas != null) Destroy(fearHintCanvas.gameObject);
        if (fearHintFont != null) Destroy(fearHintFont);
    }
}
