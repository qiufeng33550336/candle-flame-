using UnityEngine;

/// <summary>
/// 待机（Idle）状态：游戏开始时会移动的人偶保持待机。
/// 不追玩家、不转头，原地不动；直到玩家进入有圣诞树的房间后由 Enemy_.Activate() 唤醒，
/// 之后才进入 Stay / Move 的切换。
/// </summary>
public class IdleState : MonoBehaviour, IEnemyState
{
    private Enemy_Move enemyMove;
    private Enemy_Animation enemyAnimation;

    private void Awake()
    {
        enemyMove = GetComponent<Enemy_Move>();
        enemyAnimation = GetComponent<Enemy_Animation>();
    }

    public void Enter()
    {
        // 保持静止：目标速度清零
        if (enemyMove != null) enemyMove.SetTargetSpeed(0f);
    }

    public void Update_()
    {
        // 待机时头保持中立，不转向玩家
        if (enemyAnimation != null) enemyAnimation.ResetHead();
    }

    public void Exit()
    {
    }
}
