using System.Reflection;
using UnityEngine;

/// <summary>
/// 敌人系统测试 HUD（只读 + 传送辅助）。
/// 不修改任何 Enemy 脚本，只通过公开属性 / 反射读取内部状态并显示在屏幕左上角。
/// 快捷键 1~9、0 用于把敌人传送到不同距离/角度，8 用于切换 IPlayerViewDetector 测试组件。
/// </summary>
public class EnemyTestHUD : MonoBehaviour
{
    [Header("显示")]
    [Tooltip("HUD 字号（像素），按 1080p 参考。")]
    public int fontSize = 18;

    private Enemy_ enemy;
    private Enemy_Move enemyMove;
    private Enemy_Animation enemyAnim;
    private GameObject player;
    private Camera playerCam;
    private AudioSource enemyAudio;
    private Transform occlusionWall;

    // 反射拿到的私有字段
    private FieldInfo headField;
    private FieldInfo neutralField;
    private FieldInfo detectorField;
    private FieldInfo neutralRotField;

    private int detectorMode; // 0 = 不使用（默认相机视锥检测）, 1 = 强制看得见, 2 = 强制看不见
    private TestPlayerViewDetector detector;

    private Vector3 enemySpawnPos;
    private Quaternion enemySpawnRot;
    private float groundY = 0.1f;
    private CharacterController enemyCC;

    /// <summary>CharacterController 需要先禁用再改位置，否则下一次 Move 会按旧位置把物体拉回去。</summary>
    private void PlaceEnemy(Vector3 pos)
    {
        if (enemyCC == null) enemyCC = enemy.GetComponent<CharacterController>();
        if (enemyCC != null) enemyCC.enabled = false;
        enemy.transform.position = pos;
        Physics.SyncTransforms();
        if (enemyCC != null) enemyCC.enabled = true;
    }

    private void Awake()
    {
        enemy = FindObjectOfType<Enemy_>();
        enemyMove = FindObjectOfType<Enemy_Move>();
        enemyAnim = FindObjectOfType<Enemy_Animation>();
        enemyAudio = FindObjectOfType<AudioSource>(true);
        player = GameObject.FindGameObjectWithTag("Player");

        if (enemy == null || enemyMove == null)
        {
            Debug.LogError("[EnemyTestHUD] 场景里找不到 Enemy_ / Enemy_Move。", this);
            enabled = false;
            return;
        }

        enemySpawnPos = enemy.transform.position;
        enemySpawnRot = enemy.transform.rotation;
        // 传送时保持当前 y（CharacterController 会把敌人放在地面高度），只在水平面移动
        groundY = enemySpawnPos.y;

        if (player != null)
            playerCam = player.GetComponentInChildren<Camera>(true);

        var wall = GameObject.Find("OcclusionWall");
        if (wall != null) occlusionWall = wall.transform;

        headField = typeof(Enemy_Animation).GetField("headTransform", BindingFlags.Instance | BindingFlags.NonPublic);
        neutralField = typeof(Enemy_Animation).GetField("neutralLocalRotation", BindingFlags.Instance | BindingFlags.NonPublic);
        neutralRotField = neutralField;
        detectorField = typeof(Enemy_Move).GetField("playerViewDetector", BindingFlags.Instance | BindingFlags.NonPublic);
    }

    private void Update()
    {
        if (enemy == null || enemyMove == null || player == null || playerCam == null) return;

        if (Input.GetKeyDown(KeyCode.Alpha0)) TeleportSpawn();
        if (Input.GetKeyDown(KeyCode.Alpha1)) TeleportRelative(600f, 70f);   // 远、视野外右侧 -> Move fast
        if (Input.GetKeyDown(KeyCode.Alpha2)) TeleportRelative(150f, 70f);   // 近、视野外右侧 -> Move low
        if (Input.GetKeyDown(KeyCode.Alpha3)) TeleportRelative(600f, 0f);    // 正前方远处 -> Stay
        if (Input.GetKeyDown(KeyCode.Alpha4)) TeleportRelative(100f, 0f);    // 正前方近处 -> Stay
        if (Input.GetKeyDown(KeyCode.Alpha5)) TeleportRelative(45f, 0f);     // 正前方、接近停止距离 -> Stay
        if (Input.GetKeyDown(KeyCode.Alpha6)) TeleportRelative(150f, 180f);  // 身后 -> Move low
        if (Input.GetKeyDown(KeyCode.Alpha7)) TeleportBehindOcclusionWall(); // 遮挡墙后 -> 视线被挡
        if (Input.GetKeyDown(KeyCode.Alpha8)) CycleDetectorMode();
        if (Input.GetKeyDown(KeyCode.Alpha9)) TeleportRelative(1600f, 0f);   // 正前方但超过 viewMaxDistance -> Move
    }

    private void TeleportSpawn()
    {
        PlaceEnemy(enemySpawnPos);
        enemy.transform.rotation = enemySpawnRot;
    }

    /// <summary>以玩家当前位置为基准，按「当前视线水平朝向 + yaw 偏移」放置敌人。</summary>
    private void TeleportRelative(float distance, float yawOffsetDeg)
    {
        Vector3 forward = playerCam.transform.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.0001f) forward = Vector3.forward;
        forward.Normalize();
        Vector3 dir = Quaternion.Euler(0f, yawOffsetDeg, 0f) * forward;

        Vector3 p = player.transform.position + dir * distance;
        p.y = enemy.transform.position.y;
        PlaceEnemy(p);
        enemy.transform.rotation = Quaternion.LookRotation(-dir, Vector3.up);
    }

    private void TeleportBehindOcclusionWall()
    {
        if (occlusionWall == null) return;

        Vector3 camPos = playerCam.transform.position;
        Vector3 wallCenter = occlusionWall.position;
        Vector3 dir = wallCenter - camPos;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) dir = playerCam.transform.forward;
        dir.Normalize();

        Vector3 p = wallCenter + dir * 160f; // 墙后面 160
        p.y = enemy.transform.position.y;
        PlaceEnemy(p);
        enemy.transform.rotation = Quaternion.LookRotation(-dir, Vector3.up);
    }

    private void CycleDetectorMode()
    {
        detectorMode = (detectorMode + 1) % 3;
        if (detector != null)
        {
            DestroyImmediate(detector);
            detector = null;
        }

        if (detectorMode != 0 && player != null)
        {
            detector = player.AddComponent<TestPlayerViewDetector>();
            detector.forceResult = detectorMode == 1;
        }

        // Enemy_Move 只在 Awake / SetTarget 时解析检测器，这里反射调用它重新解析一次
        var resolve = typeof(Enemy_Move).GetMethod("ResolvePlayerView", BindingFlags.Instance | BindingFlags.NonPublic);
        if (resolve != null) resolve.Invoke(enemyMove, null);
    }

    private void OnGUI()
    {
        if (enemy == null || enemyMove == null) return;

        GUIStyle style = new GUIStyle(GUI.skin.label);
        style.fontSize = fontSize;
        style.richText = true;
        style.wordWrap = false;

        float dist = Vector3.Distance(player.transform.position, enemy.transform.position);
        float flatDist = Vector3.Distance(
            new Vector3(player.transform.position.x, 0f, player.transform.position.z),
            new Vector3(enemy.transform.position.x, 0f, enemy.transform.position.z));
        float threshold = Mathf.Sqrt(Mathf.Max(0f, enemy.DisThresholdSqu));
        bool inView = enemyMove.Is_In_PlayerView();

        string stateStr = enemy.CurState == EnemyState.Stay ? "Stay（静止，转头看玩家）" : "Move（移动，追击玩家）";
        string stateColor = enemy.CurState == EnemyState.Stay ? "#ffd24a" : "#7dff8a";

        string headStr = "头：未找到 Head";
        Transform head = headField != null ? headField.GetValue(enemyAnim) as Transform : null;
        if (head != null)
        {
            Quaternion neutral = neutralField != null ? (Quaternion)neutralField.GetValue(enemyAnim) : Quaternion.identity;
            Quaternion delta = head.localRotation * Quaternion.Inverse(neutral);
            Vector3 e = delta.eulerAngles;
            float yaw = Mathf.DeltaAngle(0f, e.y);
            float pitch = Mathf.DeltaAngle(0f, e.x);
            headStr = $"头：{head.name}   相对中立 yaw={yaw:F1}°  pitch={pitch:F1}°";
        }

        string detectorStr = detectorMode == 0
            ? "默认（相机视锥 + 距离 + 遮挡）"
            : (detectorMode == 1 ? "IPlayerViewDetector：强制 看得见" : "IPlayerViewDetector：强制 看不见");
        object currentDetector = detectorField != null ? detectorField.GetValue(enemyMove) : null;

        string audioStr = "无音源";
        if (enemyAudio != null)
        {
            audioStr = $"pitch={enemyAudio.pitch:F2}  playing={enemyAudio.isPlaying}  spatialBlend={enemyAudio.spatialBlend:F1}  min/max={enemyAudio.minDistance:F0}/{enemyAudio.maxDistance:F0}";
        }

        float panelW = 700f;
        float lineH = fontSize + 8f;
        float panelH = lineH * 13 + 20f;
        GUI.Box(new Rect(12f, 12f, panelW, panelH), GUIContent.none);

        float x = 24f;
        float y = 20f;
        void Line(string s)
        {
            GUI.Label(new Rect(x, y, panelW - 24f, lineH), s, style);
            y += lineH;
        }

        Line("<b>敌人系统测试 HUD</b>");
        Line($"状态：<color={stateColor}><b>{stateStr}</b></color>");
        Line($"距离：{flatDist:F1}（3D {dist:F1}）   远/近阈值：{threshold:F0}（平方 {enemy.DisThresholdSqu:F0}）");
        Line($"速度：当前 {enemyMove.CurrentSpeed:F1}   目标 {enemyMove.TargetSpeed:F1}   （快速 90 / 慢速 60）");
        Line($"玩家看见敌人：<b>{(inView ? "是" : "否")}</b>   检测方式：{detectorStr}（当前：{(currentDetector != null ? "已挂载" : "无")}）");
        Line(headStr);
        Line($"音源：{audioStr}");
        Line("<b>—— 快捷键（传送敌人） ——</b>");
        Line("[1] 600 右侧70°(Move快)   [2] 150 右侧70°(Move慢)   [3] 600 正前(Stay)");
        Line("[4] 100 正前(Stay)   [5] 45 正前(Stay/贴近)   [6] 150 身后(Move)");
        Line("[7] 遮挡墙后   [8] 切换 IPlayerViewDetector   [9] 1600 正前(超视距)   [0] 重置");
    }
}
