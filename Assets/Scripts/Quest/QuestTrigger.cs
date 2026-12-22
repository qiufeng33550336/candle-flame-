using UnityEngine;

/// <summary>
/// 挂在会推进任务的地方（交互物、动画事件、UnityEvent）。别的脚本也可以直接调 UpdateProgress()。
/// 现在玩法还没接，这里只留调用入口。
/// </summary>
public class QuestTrigger : MonoBehaviour
{
    [InspectorName("目标任务")]
    [SerializeField] private QuestSO quest;

    [InspectorName("一次加多少进度")]
    [SerializeField, Min(1)] private int amount = 1;

    /// <summary>给 Inspector 的 UnityEvent / 动画事件调用。</summary>
    public void UpdateProgress()
    {
        if (quest == null) return;

        if (QuestManager.Instance == null)
        {
            Debug.LogWarning("QuestTrigger：" + name + " 找不到 QuestManager。", this);
            return;
        }

        QuestManager.Instance.AddProgress(quest.QuestId, amount);
    }
}
