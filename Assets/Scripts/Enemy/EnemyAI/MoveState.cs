using UnityEngine;

/// <summary>
/// Move 状态：玩家没看着敌人时，敌人朝玩家移动。
/// 每帧按距离选 fastSpeed / lowSpeed，按当前速度播移动关节声。
/// </summary>
public class MoveState : MonoBehaviour, IEnemyState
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
        // 移开视角立刻开始朝玩家走：进入状态马上按当前距离选好目标速度
        if (enemyMove != null) enemyMove.ChangeEnenyTargetSpeed();
    }

    public void Update_()
    {
        //调用Enemy_Move中的Move()
        if (enemyMove != null)
        {
            enemyMove.ChangeEnenyTargetSpeed();   // 追击过程中距离在变，每帧更新目标速度
            enemyMove.Move();                     // 内部会平滑加减速并位移
            enemyMove.PlayMoveSound();
        }

        // 不看向敌人后，头慢慢回正
        if (enemyAnimation != null) enemyAnimation.ResetHead();
    }

    public void Exit()
    {
    }
}
