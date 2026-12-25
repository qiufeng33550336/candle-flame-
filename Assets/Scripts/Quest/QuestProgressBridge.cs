using System.Collections.Generic;
using CandleFlame.Interactions;
using UnityEngine;

/// <summary>
/// 把场景里的实际玩法事件接到任务系统（QuestManager）上：
///   1. 进入豪宅（enter_mansion）：玩家走进大门内侧后完成；
///   2. 点亮中心的烛台并放入糖果（center_candlestick）：烛台已点亮 + 至少往袜子里放了一颗糖；
///   3. 点亮剩余的烛台，将所有袜子放入糖果（remaining_candlesticks_and_stockings）：
///      场景里所有烛台都点亮过 + 所有袜子都已放糖（InteractionController.Filled 满）；
///   4. 从大门处离开（leave_through_front_door）：玩家进过屋子后再回到门外 / 街道一侧时完成。
///
/// 这样 Quest04 完成后，CarEndingTrigger 就能在玩家回到车前时触发车内结局动画。
/// </summary>
[AddComponentMenu("CFL/Quest/Quest Progress Bridge")]
[DisallowMultipleComponent]
public class QuestProgressBridge : MonoBehaviour
{
    [Header("任务 ID")]
    [SerializeField] private string enterMansionId = "enter_mansion";
    [SerializeField] private string centerCandlestickId = "center_candlestick";
    [SerializeField] private string remainingCandlesticksId = "remaining_candlesticks_and_stockings";
    [SerializeField] private string leaveHouseId = "leave_through_front_door";

    [Header("进出屋检测（按大门位置计算）")]
    [InspectorName("进屋判定：越过门内侧多远")]
    [SerializeField] private float enterHouseDepth = 40f;

    [InspectorName("离屋判定：越过门外侧多远（朝车方向）")]
    [SerializeField] private float leaveHouseOutsideMargin = 140f;

    private QuestManager questManager;
    private Transform player;
    private InteractionController controller;
    private readonly List<FocusObject> stands = new List<FocusObject>();
    private readonly List<FocusObject> stockings = new List<FocusObject>();
    private float doorZ = -986f;
    private bool sceneResolved;
    private bool seenInsideHouse;
    private bool leftHouse;

    private void Start()
    {
        ResolveReferences();
    }

    private void ResolveReferences()
    {
        questManager = QuestManager.Instance != null ? QuestManager.Instance : FindObjectOfType<QuestManager>(true);

        GameObject playerGo = GameObject.FindGameObjectWithTag("Player");
        if (playerGo != null)
        {
            player = playerGo.transform;
            controller = playerGo.GetComponentInChildren<InteractionController>(true);
        }

        RefreshInteractables();
        ResolveEntranceDoor();
        sceneResolved = true;
    }

    private void RefreshInteractables()
    {
        stands.Clear();
        stockings.Clear();
        foreach (var focus in FindObjectsOfType<FocusObject>(true))
        {
            if (focus == null) continue;
            if (focus.kind == Kind.Stand) stands.Add(focus);
            else if (focus.kind == Kind.Sock) stockings.Add(focus);
        }
    }

    private void ResolveEntranceDoor()
    {
        bool found = false;
        float sumZ = 0f;
        foreach (var focus in FindObjectsOfType<FocusObject>(true))
        {
            if (focus == null) continue;
            if (focus.kind != Kind.Door) continue;
            if (string.IsNullOrEmpty(focus.key) || !focus.key.StartsWith("EntranceDoor")) continue;
            sumZ += focus.transform.position.z;
            found = true;
        }
        if (found)
        {
            // 两个门扇取平均 z 就是大门的 z 位置（≈ -986）
            int count = 0;
            foreach (var focus in FindObjectsOfType<FocusObject>(true))
                if (focus != null && focus.kind == Kind.Door && !string.IsNullOrEmpty(focus.key) && focus.key.StartsWith("EntranceDoor")) count++;
            if (count > 0) doorZ = sumZ / count;
        }
    }

    private void Update()
    {
        if (!sceneResolved) ResolveReferences();
        if (questManager == null) questManager = QuestManager.Instance;
        if (player == null)
        {
            GameObject playerGo = GameObject.FindGameObjectWithTag("Player");
            if (playerGo != null)
            {
                player = playerGo.transform;
                controller = playerGo.GetComponentInChildren<InteractionController>(true);
            }
        }
        if (questManager == null || player == null) return;

        TrackHouseEntryAndExit();
        CheckQuests();
    }

    private void TrackHouseEntryAndExit()
    {
        float z = player.position.z;
        // 从街道/车前方向往屋里走，z 会增大并越过大门（门 z ≈ -986）
        if (z >= doorZ + enterHouseDepth)
            seenInsideHouse = true;

        // 进过屋后，再越过门外侧（朝车 / 街道方向）就算离开屋子
        if (seenInsideHouse && z <= doorZ - leaveHouseOutsideMargin)
            leftHouse = true;
    }

    private void CheckQuests()
    {
        if (questManager.IsInProgress(enterMansionId) && seenInsideHouse)
        {
            questManager.CompleteQuest(enterMansionId);
            Debug.Log("[QuestProgressBridge] 进入豪宅：完成");
        }

        if (questManager.IsInProgress(centerCandlestickId) && AnyStandLit() && FilledStockings() >= 1)
        {
            questManager.CompleteQuest(centerCandlestickId);
            Debug.Log("[QuestProgressBridge] 点亮中心烛台并放入糖果：完成");
        }

        if (questManager.IsInProgress(remainingCandlesticksId) && AllStandsLit() && AllStockingsFilled())
        {
            questManager.CompleteQuest(remainingCandlesticksId);
            Debug.Log("[QuestProgressBridge] 点亮剩余烛台并填满所有袜子：完成");
        }

        if (questManager.IsInProgress(leaveHouseId) && leftHouse)
        {
            questManager.CompleteQuest(leaveHouseId);
            Debug.Log("[QuestProgressBridge] 从大门处离开：完成");
        }
    }

    private bool AnyStandLit()
    {
        foreach (var stand in stands)
            if (IsStandLit(stand)) return true;
        return false;
    }

    private bool AllStandsLit()
    {
        if (stands.Count == 0) return true;
        foreach (var stand in stands)
            if (!IsStandLit(stand)) return false;
        return true;
    }

    private static bool IsStandLit(FocusObject stand)
    {
        if (stand == null) return false;
        if (stand.everLit) return true;
        return stand.goods != null && stand.goods.lit;
    }

    private int FilledStockings()
    {
        if (controller == null && player != null)
            controller = player.GetComponentInChildren<InteractionController>(true);
        return controller != null ? controller.Filled : 0;
    }

    private bool AllStockingsFilled()
    {
        if (stockings.Count == 0) return FilledStockings() >= 4;
        return FilledStockings() >= stockings.Count;
    }

    /// <summary>调试用：重置进出屋检测（重新开始一局时不需要手动调用，场景重载会重建）。</summary>
    public void ResetTracking()
    {
        seenInsideHouse = false;
        leftHouse = false;
    }
}
