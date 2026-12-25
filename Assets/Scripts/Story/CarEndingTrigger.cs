using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// 结局触发条件：
///   1. 任务系统里的「最后一条任务」完成（默认取 QuestManager 任务列表里 NextQuest 为空的那条，
///      也可以手动指定，例如 Quest04_LeaveThroughFrontDoor「从大门处离开」）；
///   2. 之后玩家回到车头前方区域（根据 Car 根物体下所有渲染器的包围盒自动算出车前 Trigger 区域）。
/// 两个条件都满足后自动调用 CarEndingSequence.PlayNow() 播放车内结局动画，只触发一次。
/// </summary>
[AddComponentMenu("CFL/Story/Car Ending Trigger")]
[DisallowMultipleComponent]
public class CarEndingTrigger : MonoBehaviour
{
    [Header("引用")]
    [InspectorName("车内结局演出")]
    [SerializeField] private CarEndingSequence sequence;

    [InspectorName("最后一条任务")]
    [Tooltip("留空会自动取 QuestManager 里 NextQuest 为空的那条任务（最后一步）。")]
    [SerializeField] private QuestSO finalQuest;

    [InspectorName("开场期间也要显示车的任务")]
    [Tooltip("这条任务还在进行时（刚下车的开场）也显示车、司机、录音机、车灯；完成后照旧隐藏，等最后一条任务再露面。")]
    [SerializeField] private string openingQuestId = "enter_mansion";

    [InspectorName("车（Car 根物体）")]
    [Tooltip("留空会自动按名字查找 Car。")]
    [SerializeField] private Transform carRoot;

    [InspectorName("随车显示的司机、收音机和车灯")]
    [SerializeField] private GameObject[] carProps = new GameObject[0];

    [InspectorName("玩家")]
    [Tooltip("留空会自动找 Tag 为 Player 的物体。")]
    [SerializeField] private Transform playerRoot;

    [Header("车前触发区域（按车体包围盒自动计算）")]
    [InspectorName("触发区深度（车头向前延伸）")]
    [Min(20f)] [SerializeField] private float frontDepth = 150f;

    [InspectorName("左侧扩展宽度")]
    [Min(0f)] [SerializeField] private float sidePadding = 60f;

    [InspectorName("向车头内侧重叠（保证贴车也能触发）")]
    [Min(0f)] [SerializeField] private float frontInset = 15f;

    [InspectorName("高度余量")]
    [Min(0f)] [SerializeField] private float heightPadding = 260f;

    [Header("条件")]
    [InspectorName("必须等最后一条任务完成")]
    [SerializeField] private bool requireFinalQuestCompleted = true;

    [InspectorName("触发后只播一次")]
    [SerializeField] private bool triggerOnce = true;

    [Header("事件")]
    [InspectorName("触发时")]
    [SerializeField] private UnityEvent onTriggered;

    private bool triggered;
    private bool questCompleted;
    private Bounds frontZone;
    private bool zoneValid;


    public bool HasTriggered => triggered;
    public bool FinalQuestCompleted => questCompleted;
    public Bounds FrontZone => frontZone;

    private void Awake()
    {
        ResolveReferences();
    }

    private void Start()
    {
        ResolveReferences();
        RefreshCarVisibility();
    }

    private void RefreshCarVisibility()
    {
        // 离开任务在屋内开始，跨过门槛才完成。推门时就要能看到车。
        QuestManager manager = QuestManager.Instance;
        QuestSO quest = FindFinalQuest();
        QuestData state = manager != null && quest != null ? manager.GetQuest(quest.QuestId) : null;
        questCompleted = state?.Status == QuestStatus.Completed;
        bool opening = manager != null && !string.IsNullOrEmpty(openingQuestId) &&
                       manager.IsInProgress(openingQuestId);
        bool visible = !requireFinalQuestCompleted || questCompleted || opening ||
                       state?.Status == QuestStatus.InProgress || (sequence != null && sequence.IsRunning);

        if (carRoot != null && carRoot.gameObject.activeSelf != visible)
            carRoot.gameObject.SetActive(visible);
        foreach (GameObject prop in carProps)
            if (prop != null && prop.activeSelf != visible) prop.SetActive(visible);

        if (!visible)
        {
            zoneValid = false;
            triggered = false;
        }
    }

    private void Update()
    {
        if (sequence == null || playerRoot == null || carRoot == null)
            ResolveReferences();
        RefreshCarVisibility();
        if (triggered && triggerOnce) return;
        if (requireFinalQuestCompleted && !questCompleted) return;
        if (!zoneValid) RebuildFrontZone();

        // 2) 玩家回到车前触发
        if (sequence == null || playerRoot == null || sequence.IsRunning) return;
        if (!IsPlayerInFrontZone()) return;

        triggered = true;
        Debug.Log("[CarEndingTrigger] 玩家回到车前，开始播放车内结局动画。", this);
        onTriggered?.Invoke();
        sequence.PlayNow();
    }

    private void ResolveReferences()
    {
        if (sequence == null) sequence = FindObjectOfType<CarEndingSequence>(true);
        if (playerRoot == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) playerRoot = p.transform;
        }
        if (carRoot == null)
        {
            foreach (var t in FindObjectsOfType<Transform>(true))
                if (t.name == "Car") { carRoot = t; break; }
        }
        zoneValid = false;
    }

    private QuestSO FindFinalQuest()
    {
        if (finalQuest != null) return finalQuest;
        QuestManager manager = QuestManager.Instance;
        if (manager == null || manager.Quests == null) return null;

        QuestSO last = null;
        for (int i = 0; i < manager.Quests.Count; i++)
        {
            QuestSO q = manager.Quests[i];
            if (q == null) continue;
            if (q.NextQuest == null) last = q; // 取列表里最后一个没有下一步的任务
        }
        if (last != null) finalQuest = last;
        return last;
    }

    /// <summary>根据 Car 下所有渲染器的包围盒，算出车头前方的 Trigger 区域。</summary>
    private void RebuildFrontZone()
    {
        if (carRoot == null) return;

        Renderer[] renderers = carRoot.GetComponentsInChildren<Renderer>(true);
        if (renderers == null || renderers.Length == 0) return;

        bool hasBounds = false;
        Bounds carBounds = new Bounds();
        foreach (Renderer r in renderers)
        {
            if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
            if (!hasBounds) { carBounds = r.bounds; hasBounds = true; }
            else carBounds.Encapsulate(r.bounds);
        }
        if (!hasBounds) return;

        // 这辆车的车头朝世界 +Z（引擎盖/前保险杠在 z 更大的一侧）
        float frontZ = carBounds.max.z;
        float zoneCenterZ = frontZ + frontDepth * 0.5f - frontInset;
        Vector3 center = new Vector3(carBounds.center.x, carBounds.center.y, zoneCenterZ);
        Vector3 size = new Vector3(carBounds.size.x + sidePadding * 2f, carBounds.size.y + heightPadding, frontDepth);
        frontZone = new Bounds(center, size);
        zoneValid = true;
    }

    private bool IsPlayerInFrontZone()
    {
        if (!zoneValid || playerRoot == null) return false;
        Vector3 p = playerRoot.position;
        // 只比较水平范围，避免玩家身高 / 地面高度差导致漏触发
        return p.x >= frontZone.min.x && p.x <= frontZone.max.x &&
               p.z >= frontZone.min.z && p.z <= frontZone.max.z;
    }

    /// <summary>重新允许触发（例如玩家重开一局后）。</summary>
    public void ResetTrigger()
    {
        triggered = false;
        zoneValid = false;
        RefreshCarVisibility();
    }

    private void OnDrawGizmosSelected()
    {
        if (!zoneValid) RebuildFrontZone();
        if (!zoneValid) return;
        Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.35f);
        Gizmos.DrawCube(frontZone.center, frontZone.size);
        Gizmos.color = new Color(1f, 0.85f, 0.2f, 1f);
        Gizmos.DrawWireCube(frontZone.center, frontZone.size);
    }
}
