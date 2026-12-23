using System.Collections;
using System.Collections.Generic;
using CandleFlame.Interactions;
using UnityEngine;

/// <summary>
/// 点亮 CandleHolder_01 后的演出：
///   1. 锁定玩家输入；
///   2. 钟声响起；
///   3. 玩家视角平滑转向 Enemy 1；
///   4. LightPlace 上的灯忽明忽暗地闪烁；
///   5. 在其中一次闪灭（灯彻底熄灭）的瞬间关掉 Enemy 1；
///   6. 演出结束、木偶从玩家视角消失后，把它随机传送到 MonsterSpawnPosition 下面 1 / 2 / 3 之一，
///      唤醒它（进入 Stay / Move 切换，并把模型换成 doll）；
///   7. 灯恢复正常，解除输入锁定。
/// 约束：只触发一次；没有钟声 Clip 时会现场合成一段钟声兜底。
/// </summary>
[AddComponentMenu("CFL/Story/Candle Bell Sequence")]
[DisallowMultipleComponent]
public class CandleBellSequence : MonoBehaviour
{
    [Header("引用")]
    [InspectorName("闪烁的灯（LightPlace 上的 Light）")]
    [Tooltip("演出期间会改它的 intensity，结束后恢复成进入演出前的数值。")]
    [SerializeField] private Light flickerLight;

    [InspectorName("要消失的敌人（Enemy 1 根物体）")]
    [Tooltip("闪灭的瞬间会把它的 GameObject 关掉。")]
    [SerializeField] private Transform enemyRoot;

    [InspectorName("玩家根物体")]
    [Tooltip("转向敌人时转它的水平朝向（Yaw）。留空会自动找 Tag 为 Player 的物体。")]
    [SerializeField] private Transform playerRoot;

    [InspectorName("玩家眼睛相机")]
    [Tooltip("抬头低头转这个相机。留空会自动找玩家下面的相机。")]
    [SerializeField] private Transform viewCamera;

    [InspectorName("钟声音频")]
    [Tooltip("留空会用脚本内置合成的钟声兜底；也可以在 Inspector 里换成自己的音频。")]
    [SerializeField] private AudioClip bellClip;

    [InspectorName("音频源")]
    [Tooltip("留空会在本物体上自动挂一个 2D AudioSource。")]
    [SerializeField] private AudioSource audioSource;

    [Header("触发")]
    [InspectorName("烛台 Key")]
    [Tooltip("和 CandleHolder_01 上 FocusObject 的 key 一致；留空 = 任意烛台第一次被点亮都触发。")]
    [SerializeField] private string candleHolderKey = "Stand0";

    [Header("钟声")]
    [InspectorName("延迟（秒）")]
    [SerializeField, Min(0f)] private float bellDelay = 0.15f;

    [InspectorName("音量")]
    [SerializeField, Range(0f, 1f)] private float bellVolume = 1f;

    [InspectorName("音高")]
    [Tooltip("小于 1 会更低沉。")]
    [SerializeField, Range(0.3f, 2f)] private float bellPitch = 0.85f;

    [Header("视角转向 Enemy 1")]
    [InspectorName("转向时长（秒）")]
    [SerializeField, Min(0.05f)] private float lookDuration = 1.1f;

    [InspectorName("无碰撞体时的瞄准高度")]
    [Tooltip("敌人身上没有 Collider 时，看向「根位置 + 上方向 × 高度 × 缩放」；有 Collider 时直接用碰撞体中心。")]
    [SerializeField] private float enemyLookHeight = 25f;

    [Header("灯光闪烁")]
    [InspectorName("开始前延迟（秒）")]
    [SerializeField, Min(0f)] private float flickerStartDelay = 0.15f;

    [InspectorName("闪烁总时长（秒）")]
    [SerializeField, Min(0.1f)] private float flickerDuration = 3.2f;

    [InspectorName("闪灭时机（闪烁进度 0~1）")]
    [Tooltip("0.55 表示闪烁到 55% 时灯彻底熄灭，敌人就在这一刻消失。")]
    [SerializeField, Range(0.05f, 0.95f)] private float blackoutAt = 0.55f;

    [InspectorName("闪灭持续时间（秒）")]
    [SerializeField, Min(0.02f)] private float blackoutDuration = 0.18f;

    [InspectorName("最暗亮度倍率")]
    [SerializeField, Range(0f, 1f)] private float flickerMin = 0.1f;

    [InspectorName("最亮亮度倍率")]
    [SerializeField, Range(1f, 2f)] private float flickerMax = 1.15f;

    [InspectorName("闪烁速度")]
    [SerializeField, Min(1f)] private float flickerSpeed = 9f;

    [Header("结束")]
    [InspectorName("结束前停顿（秒）")]
    [SerializeField, Min(0f)] private float endDelay = 0.6f;

    [InspectorName("结束后把视角恢复原样")]
    [Tooltip("不勾选：演出结束后玩家保持看着敌人消失的位置。")]
    [SerializeField] private bool restoreViewAfter = false;

    [Header("木偶重生（演出结束后）")]
    [InspectorName("重生点父物体（MonsterSpawnPosition）")]
    [Tooltip("留空会在场景里按名字查找 MonsterSpawnPosition；然后随机挑它下面名为 1 / 2 / 3 的子物体作为传送点。")]
    [SerializeField] private Transform monsterSpawnRoot;

    [InspectorName("重生点父物体名字")]
    [Tooltip("monsterSpawnRoot 留空时按这个名字在场景里查找。")]
    [SerializeField] private string monsterSpawnRootName = "MonsterSpawnPosition";

    private InteractionController controller;
    private bool running;
    private bool completed;
    private bool previousInteractionLocked;
    private float savedIntensity;
    private bool savedIntensityValid;
    private Quaternion startPlayerRotation;
    private Quaternion startCameraLocalRotation;
    private static AudioClip fallbackBellClip;

    private void Start()
    {
        if (playerRoot == null)
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null) playerRoot = player.transform;
        }
        if (viewCamera == null && playerRoot != null)
        {
            Camera cam = playerRoot.GetComponentInChildren<Camera>(true);
            if (cam != null) viewCamera = cam.transform;
        }

        controller = FindObjectOfType<InteractionController>(true);
        if (controller != null)
            controller.Report += OnReport;
        else
            Debug.LogWarning("[CandleBellSequence] 场景里找不到 InteractionController，无法监听烛台点亮事件。", this);

        if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
        }
        audioSource.playOnAwake = false;
        audioSource.loop = false;
        audioSource.spatialBlend = 0f;
    }

    private void OnDestroy()
    {
        if (controller != null) controller.Report -= OnReport;
    }

    private void OnReport(string name, string key)
    {
        if (name != "FirstLight") return;
        if (!string.IsNullOrEmpty(candleHolderKey) && key != candleHolderKey) return;
        if (running || completed) return;
        StartCoroutine(PlaySequence());
    }

    /// <summary>
    /// 直接触发整段演出（不要求先点亮烛台）。
    /// 在 Play 模式下右键组件选「测试：立即播放演出」即可预览；
    /// 注意演出会把 Enemy 1 关掉，想再看一遍需要退出并重新进入 Play 模式。
    /// </summary>
    [ContextMenu("测试：立即播放演出")]
    public void PlayNow()
    {
        if (!Application.isPlaying || running) return;
        completed = false;
        StartCoroutine(PlaySequence());
    }

    private IEnumerator PlaySequence()
    {
        running = true;

        // 点亮烛台的 Animate 协程此刻还在收尾（它结束时会自己 Suspend(false)），等它完全结束再接管。
        if (controller != null)
            while (controller.Busy) yield return null;
        yield return null;

        previousInteractionLocked = PlayerInteraction.InteractionLocked;
        PlayerInteraction.InteractionLocked = true;
        if (controller != null) controller.Suspend(true);

        if (flickerLight != null)
        {
            savedIntensity = flickerLight.intensity;
            savedIntensityValid = true;
        }
        if (playerRoot != null) startPlayerRotation = playerRoot.rotation;
        if (viewCamera != null) startCameraLocalRotation = viewCamera.localRotation;

        float startYaw = playerRoot != null ? playerRoot.eulerAngles.y : 0f;
        float startPitch = viewCamera != null ? NormalizeAngle(viewCamera.localEulerAngles.x) : 0f;

        if (bellDelay > 0f) yield return new WaitForSeconds(bellDelay);
        PlayBell();

        // 视角平滑转向 Enemy 1
        if (playerRoot != null && viewCamera != null && enemyRoot != null)
        {
            float elapsed = 0f;
            while (elapsed < lookDuration)
            {
                elapsed += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / lookDuration));
                AimAtEnemy(startYaw, startPitch, k);
                yield return null;
            }
            AimAtEnemy(startYaw, startPitch, 1f);
        }

        if (flickerStartDelay > 0f) yield return new WaitForSeconds(flickerStartDelay);

        // 灯光忽明忽暗；在指定进度处彻底闪灭 blackoutDuration 秒，同时关掉 Enemy 1
        float baseIntensity = flickerLight != null ? flickerLight.intensity : 0f;
        float blackoutStart = Mathf.Clamp(blackoutAt * flickerDuration, 0f,
            Mathf.Max(0f, flickerDuration - blackoutDuration));
        float blackoutEnd = blackoutStart + blackoutDuration;
        bool enemyHidden = false;
        float seed = Random.value * 100f;
        float t = 0f;

        while (t < flickerDuration)
        {
            t += Time.deltaTime;
            bool blackout = t >= blackoutStart && t < blackoutEnd;
            if (blackout)
            {
                if (flickerLight != null) flickerLight.intensity = 0f;
                if (!enemyHidden)
                {
                    enemyHidden = true;
                    if (enemyRoot != null) enemyRoot.gameObject.SetActive(false);
                }
            }
            else if (flickerLight != null)
            {
                float noise = Mathf.PerlinNoise(seed, t * flickerSpeed);
                float dip = Mathf.Pow(Mathf.PerlinNoise(seed + 37.13f, t * flickerSpeed * 2.1f), 4f);
                float factor = Mathf.Lerp(flickerMin, flickerMax, noise) * Mathf.Lerp(1f, 0.35f, dip);
                flickerLight.intensity = baseIntensity * factor;
            }
            yield return null;
        }

        if (flickerLight != null) flickerLight.intensity = baseIntensity;
        savedIntensityValid = false;
        if (!enemyHidden && enemyRoot != null) enemyRoot.gameObject.SetActive(false);

        if (endDelay > 0f) yield return new WaitForSeconds(endDelay);

        // 动画播完、木偶已从玩家视角消失：随机传送到重生点并唤醒（进入 Stay / Move，换成 doll 模型）
        RespawnAndActivateEnemy();

        if (restoreViewAfter)
        {
            if (playerRoot != null) playerRoot.rotation = startPlayerRotation;
            if (viewCamera != null) viewCamera.localRotation = startCameraLocalRotation;
        }
        if (playerRoot != null)
        {
            PlayerLook look = playerRoot.GetComponent<PlayerLook>();
            if (look != null) look.SyncViewAngles();
        }

        PlayerInteraction.InteractionLocked = previousInteractionLocked;
        if (controller != null) controller.Suspend(false);
        running = false;
        completed = true;
    }

    /// <summary>
    /// 把消失的木偶随机传送到 MonsterSpawnPosition 下名为 1 / 2 / 3 的子物体之一，
    /// 重新激活并调用 Enemy_.Activate()（切换到 Stay / Move，同时换 doll 模型）。
    /// </summary>
    private void RespawnAndActivateEnemy()
    {
        if (enemyRoot == null) return;

        Transform spawn = PickMonsterSpawnPoint();
        if (spawn != null)
            enemyRoot.SetPositionAndRotation(spawn.position, spawn.rotation);

        enemyRoot.gameObject.SetActive(true);

        Enemy_ enemy = enemyRoot.GetComponent<Enemy_>();
        if (enemy != null)
            enemy.Activate();
        else
            Debug.LogWarning("[CandleBellSequence] Enemy 1 上没有 Enemy_ 组件，无法切换到 Move / Stay 状态。", enemyRoot);
    }

    private Transform PickMonsterSpawnPoint()
    {
        Transform root = monsterSpawnRoot;
        if (root == null)
        {
            string rootName = string.IsNullOrEmpty(monsterSpawnRootName)
                ? "MonsterSpawnPosition"
                : monsterSpawnRootName;
            GameObject found = GameObject.Find(rootName);
            if (found != null)
                root = found.transform;
            else
            {
                foreach (Transform t in FindObjectsOfType<Transform>(true))
                {
                    if (string.Equals(t.name, rootName, System.StringComparison.OrdinalIgnoreCase))
                    {
                        root = t;
                        break;
                    }
                }
            }
        }

        if (root == null)
        {
            Debug.LogWarning("[CandleBellSequence] 场景里找不到 MonsterSpawnPosition，木偶会留在原位被唤醒。", this);
            return null;
        }

        var named = new List<Transform>();
        var all = new List<Transform>();
        foreach (Transform child in root)
        {
            all.Add(child);
            if (child.name == "1" || child.name == "2" || child.name == "3")
                named.Add(child);
        }

        if (named.Count > 0) return named[Random.Range(0, named.Count)];
        if (all.Count > 0) return all[Random.Range(0, all.Count)];

        Debug.LogWarning("[CandleBellSequence] MonsterSpawnPosition 下面没有子物体，木偶会留在原位被唤醒。", root);
        return null;
    }

    private void AimAtEnemy(float startYaw, float startPitch, float k)
    {
        Vector3 dir = GetEnemyLookPoint() - viewCamera.position;
        if (dir.sqrMagnitude < 0.0001f) return;
        float targetYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
        float targetPitch = -Mathf.Asin(Mathf.Clamp(dir.normalized.y, -1f, 1f)) * Mathf.Rad2Deg;
        float yaw = Mathf.LerpAngle(startYaw, targetYaw, k);
        float pitch = Mathf.LerpAngle(startPitch, targetPitch, k);
        playerRoot.rotation = Quaternion.Euler(0f, yaw, 0f);
        viewCamera.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }

    private Vector3 GetEnemyLookPoint()
    {
        if (enemyRoot == null) return Vector3.zero;
        Collider col = enemyRoot.GetComponentInChildren<Collider>();
        if (col != null) return col.bounds.center;
        float scaleY = Mathf.Abs(enemyRoot.lossyScale.y);
        return enemyRoot.position + Vector3.up * (enemyLookHeight * scaleY);
    }

    private static float NormalizeAngle(float angle)
    {
        angle %= 360f;
        if (angle > 180f) angle -= 360f;
        return angle;
    }

    private void PlayBell()
    {
        if (audioSource == null) return;
        AudioClip clip = bellClip;
        if (clip == null)
        {
            if (fallbackBellClip == null) fallbackBellClip = CreateFallbackBell();
            clip = fallbackBellClip;
        }
        if (clip == null) return;
        audioSource.pitch = Mathf.Max(0.1f, bellPitch);
        audioSource.PlayOneShot(clip, Mathf.Clamp01(bellVolume));
    }

    // 没有指定钟声 Clip 时的兜底：几个非谐和分音叠加 + 指数衰减，听感像远处的钟。
    private static AudioClip CreateFallbackBell()
    {
        const int sampleRate = 44100;
        const float length = 5.5f;
        int samples = Mathf.CeilToInt(sampleRate * length);
        float[] data = new float[samples];
        float[] ratios = { 0.5f, 1f, 1.2f, 1.5f, 2f, 2.6f, 3f, 4f };
        float[] amps = { 0.55f, 0.8f, 0.5f, 0.35f, 0.4f, 0.2f, 0.15f, 0.1f };
        float[] decays = { 4.6f, 3.6f, 2.8f, 2.2f, 1.8f, 1.3f, 1f, 0.7f };
        float baseFreq = 146.83f;
        double twoPi = System.Math.PI * 2.0;
        float peak = 0.0001f;

        for (int i = 0; i < samples; i++)
        {
            float t = i / (float)sampleRate;
            float attack = Mathf.Clamp01(t / 0.012f);
            float v = 0f;
            for (int p = 0; p < ratios.Length; p++)
                v += amps[p] * Mathf.Sin((float)(twoPi * baseFreq * ratios[p] * t)) *
                     Mathf.Exp(-t / decays[p]);
            v *= attack;
            // 轻微回声，拉开「远处」的空间感
            if (i > sampleRate * 0.32f)
            {
                int echo = i - (int)(sampleRate * 0.32f);
                float et = echo / (float)sampleRate;
                v += 0.22f * Mathf.Exp(-et / 2.8f) * attack *
                     Mathf.Sin((float)(twoPi * baseFreq * et));
            }
            data[i] = v;
            float abs = Mathf.Abs(v);
            if (abs > peak) peak = abs;
        }

        float gain = 0.85f / peak;
        int fade = sampleRate / 2;
        for (int i = 0; i < samples; i++)
        {
            float v = data[i] * gain;
            if (i > samples - fade) v *= (samples - i) / (float)fade;
            data[i] = Mathf.Clamp(v, -1f, 1f);
        }

        AudioClip clip = AudioClip.Create("FallbackBell", samples, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private void OnDisable()
    {
        if (!running) return;
        StopAllCoroutines();
        if (savedIntensityValid && flickerLight != null)
        {
            flickerLight.intensity = savedIntensity;
            savedIntensityValid = false;
        }
        if (playerRoot != null)
        {
            PlayerLook look = playerRoot.GetComponent<PlayerLook>();
            if (look != null) look.SyncViewAngles();
        }
        PlayerInteraction.InteractionLocked = previousInteractionLocked;
        if (controller != null) controller.Suspend(false);
        running = false;
    }
}
