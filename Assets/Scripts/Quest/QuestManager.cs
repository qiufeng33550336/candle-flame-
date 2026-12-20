using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 任务总管：持有 QuestSO 列表和每一条的运行时进度。
/// 玩法脚本只通过这里开始任务 / 上报进度；谁在什么时候调用，先留空不写死。
/// 场景里放一个就行（菜单 CFL/Setup Quest System 会顺手配好）。
/// </summary>
[DefaultExecutionOrder(-100)]
public class QuestManager : MonoBehaviour
{
    public static QuestManager Instance { get; private set; }

    [Header("任务列表（把 QuestSO 资产拖进来）")]
    [SerializeField] private List<QuestSO> quests = new List<QuestSO>();

    [Header("开局自动开始")]
    [Tooltip("留空 = 不自动开始，等别的脚本调用 StartQuest。")]
    [SerializeField] private QuestSO startingQuest;

    private readonly List<QuestData> states = new List<QuestData>();
    private readonly Dictionary<string, QuestSO> definitions = new Dictionary<string, QuestSO>();
    private readonly Dictionary<string, QuestData> statesById = new Dictionary<string, QuestData>();

    /// <summary>任意任务开始 / 进度变化 / 完成时触发；参数是变化后的那条任务。</summary>
    public event Action<QuestData> QuestUpdated;

    public IReadOnlyList<QuestSO> Quests => quests;
    public IReadOnlyList<QuestData> States => states;
    public QuestSO StartingQuest => startingQuest;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("QuestManager：场景里有多个任务管理器，已移掉多出来的那个。", this);
            Destroy(this);
            return;
        }

        Instance = this;
        BuildRuntimeData();
    }

    private void Start()
    {
        if (startingQuest != null) StartQuest(startingQuest);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void BuildRuntimeData()
    {
        states.Clear();
        definitions.Clear();
        statesById.Clear();

        for (int i = 0; i < quests.Count; i++)
        {
            QuestSO definition = quests[i];
            if (definition == null) continue;

            string id = definition.QuestId;
            if (definitions.ContainsKey(id))
            {
                Debug.LogWarning("QuestManager：任务 ID 重复了，后面这条被跳过：" + id, definition);
                continue;
            }

            definitions.Add(id, definition);
            var data = new QuestData(definition);
            states.Add(data);
            statesById.Add(id, data);
        }
    }

    /// <summary>按任务 ID 取运行时状态；找不到返回 null。</summary>
    public QuestData GetQuest(string questId)
    {
        if (string.IsNullOrEmpty(questId)) return null;
        statesById.TryGetValue(questId, out QuestData data);
        return data;
    }

    public QuestSO GetQuestSO(string questId)
    {
        if (string.IsNullOrEmpty(questId)) return null;
        definitions.TryGetValue(questId, out QuestSO definition);
        return definition;
    }

    public bool IsInProgress(string questId)
    {
        QuestData data = GetQuest(questId);
        return data != null && data.Status == QuestStatus.InProgress;
    }

    public bool IsCompleted(string questId)
    {
        QuestData data = GetQuest(questId);
        return data != null && data.Status == QuestStatus.Completed;
    }

    /// <summary>开始一条任务。已经在进行中就不动它（不清零）；已完成的可以重新开始。</summary>
    public bool StartQuest(QuestSO quest)
    {
        return quest != null && StartQuest(quest.QuestId);
    }

    public bool StartQuest(string questId)
    {
        QuestData data = GetQuest(questId);
        if (data == null)
        {
            Debug.LogWarning("QuestManager：找不到要开始的任务 " + questId, this);
            return false;
        }

        if (data.Status == QuestStatus.InProgress) return false;

        data.Begin();
        QuestUpdated?.Invoke(data);
        return true;
    }

    /// <summary>
    /// 给进行中的任务加进度，满了自动完成并触发事件。返回这次调用有没有生效。
    /// 没开始的任务不会因为调用就自己开始。
    /// </summary>
    public bool AddProgress(string questId, int amount = 1)
    {
        if (amount <= 0) return false;

        QuestData data = GetQuest(questId);
        if (data == null || data.Status != QuestStatus.InProgress) return false;

        QuestSO definition = definitions[data.QuestId];
        int total = definition.TotalProgress;
        int next = Mathf.Min(total, data.CurrentProgress + amount);
        data.SetProgress(next);

        if (next >= total) return CompleteInternal(data, definition);

        QuestUpdated?.Invoke(data);
        return true;
    }

    /// <summary>直接把一条任务标成完成（剧情跳过之类用）；没开始也会补到完成。</summary>
    public bool CompleteQuest(string questId)
    {
        QuestData data = GetQuest(questId);
        if (data == null)
        {
            Debug.LogWarning("QuestManager：找不到要完成的任务 " + questId, this);
            return false;
        }

        if (data.Status == QuestStatus.Completed) return false;

        return CompleteInternal(data, definitions[data.QuestId]);
    }

    private bool CompleteInternal(QuestData data, QuestSO definition)
    {
        data.SetProgress(definition.TotalProgress);
        data.SetCompleted();
        QuestUpdated?.Invoke(data);

        QuestSO next = definition.NextQuest;
        if (definition.AutoStartNextQuest && next != null && next.QuestId != data.QuestId)
        {
            QuestData nextData = GetQuest(next.QuestId);
            if (nextData == null)
                Debug.LogWarning("QuestManager：" + data.QuestId + " 的下一步 " + next.QuestId + " 不在任务列表里。", definition);
            else if (nextData.Status == QuestStatus.NotStarted)
                StartQuest(nextData.QuestId);
        }

        return true;
    }

    /// <summary>新开一局时把所有任务清回未开始。</summary>
    public void ResetAll()
    {
        for (int i = 0; i < states.Count; i++) states[i].Reset();
        QuestUpdated?.Invoke(null);
    }
}
