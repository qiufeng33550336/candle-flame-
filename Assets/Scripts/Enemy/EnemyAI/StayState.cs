using UnityEngine;

/// <summary>
/// Stay 状态：玩家正看着敌人时，人偶停止移动，头缓慢转向玩家。
/// 进入时把目标速度设为 0，移动组件会在 1 秒内平滑减速滑停。
/// </summary>
public class StayState : MonoBehaviour, IEnemyState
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
        //把当前敌人的tarSpeed设为 0。
        if (enemyMove != null) enemyMove.SetTargetSpeed(0f);
    }

    public void Update_()
    {
        // 还在减速滑停时继续走减速位移（curSpeed 到 0 后 Move 不会再移动）
        if (enemyMove != null) enemyMove.Move();

        // 头缓慢转向玩家
        if (enemyAnimation != null) enemyAnimation.EnemyRotateHead();
    }

    public void Exit()
    {
    }
}
