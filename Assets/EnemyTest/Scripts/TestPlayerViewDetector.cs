using UnityEngine;

/// <summary>
/// 测试用：手动实现 IPlayerViewDetector 的假检测器。
/// 挂在 Player 上（或 Player 子物体）时，Enemy_Move 会优先使用它的结果，
/// 而不是自带的相机视锥检测。用来验证「IPlayerViewDetector 优先」这条分支。
/// 正式项目不要挂它，测试完删掉即可。
/// </summary>
public class TestPlayerViewDetector : MonoBehaviour, IPlayerViewDetector
{
    [Tooltip("true = 永远认为玩家看得见敌人；false = 永远看不见。")]
    public bool forceResult = true;

    public bool IsInView(Vector3 worldPosition)
    {
        return forceResult;
    }

    private void OnEnable()
    {
        Debug.Log($"[TestPlayerViewDetector] 已启用，forceResult = {forceResult}（Enemy_Move 将优先使用这个结果）。", this);
    }
}
