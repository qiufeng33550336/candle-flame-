using System;
using UnityEngine;

/// <summary>任务状态。PAW 同名枚举，数值别改，以后存档要认。</summary>
public enum QuestStatus
{
    NotStarted = 0,
    InProgress = 1,
    Completed = 2,
}

/// <summary>
/// 一条任务的运行时状态。只活在 QuestManager 里，重开游戏会从头来。
/// </summary>
[Serializable]
public class QuestData
{
    [SerializeField] private string questId;
    [SerializeField] private int currentProgress;
    [SerializeField] private QuestStatus status = QuestStatus.NotStarted;

    public string QuestId => questId;
    public int CurrentProgress => currentProgress;
    public QuestStatus Status => status;

    internal QuestData(QuestSO definition)
    {
        questId = definition.QuestId;
    }

    internal void Begin()
    {
        currentProgress = 0;
        status = QuestStatus.InProgress;
    }

    internal void SetProgress(int progress)
    {
        currentProgress = progress;
    }

    internal void SetCompleted()
    {
        status = QuestStatus.Completed;
    }

    internal void Reset()
    {
        currentProgress = 0;
        status = QuestStatus.NotStarted;
    }
}
