using UnityEngine;

/// <summary>
/// 玩家视角扇形检测接口（敌人只读结果）。
/// 玩家那边以后如果有专门的扇形/视野检测组件，实现这个接口挂在 Player（或 Player 的子物体）上，
/// Enemy_Move 会优先用它的结果判断「玩家是否正看着敌人」；
/// 没有实现时，Enemy_Move 用自己的备用检测（玩家相机视锥张角 + 距离 + 视线遮挡）。
/// </summary>
public interface IPlayerViewDetector
{
    /// <summary>worldPosition 是否在玩家当前的视野扇形内。</summary>
    bool IsInView(Vector3 worldPosition);
}
