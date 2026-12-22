using UnityEngine;

/// <summary>
/// 一条任务的静态定义：在 Inspector / .asset 里配，运行时只读。
/// 什么时候开始、什么时候加进度由别的脚本调 QuestManager，这里不碰玩法。
/// </summary>
[CreateAssetMenu(menuName = "CFL/Quest/任务", fileName = "Quest")]
public class QuestSO : ScriptableObject
{
    [Header("基本信息")]
    [InspectorName("任务 ID")]
    [Tooltip("运行时认任务的唯一标识；留空就用资产名。")]
    [SerializeField] private string questId = string.Empty;

    [InspectorName("任务名称")]
    [SerializeField] private string title = string.Empty;

    [InspectorName("任务描述")]
    [TextArea(2, 5)]
    [SerializeField] private string description = string.Empty;

    [Header("进度")]
    [InspectorName("完成所需进度")]
    [Tooltip("要加满多少次才算完成；1 = 成功调用一次就完成。")]
    [Min(1)]
    [SerializeField] private int totalProgress = 1;

    [Header("下一步")]
    [InspectorName("完成后接哪条任务")]
    [Tooltip("留空表示这条就是最后一步。")]
    [SerializeField] private QuestSO nextQuest;

    [InspectorName("完成后自动开始下一条")]
    [SerializeField] private bool autoStartNextQuest = true;

    public string QuestId => string.IsNullOrEmpty(questId) ? name : questId;
    public string Title => title;
    public string Description => description;
    public int TotalProgress => Mathf.Max(1, totalProgress);
    public QuestSO NextQuest => nextQuest;
    public bool AutoStartNextQuest => autoStartNextQuest;
}
