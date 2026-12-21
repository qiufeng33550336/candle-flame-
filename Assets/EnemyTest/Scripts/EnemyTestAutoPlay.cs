using System.Collections;
using UnityEngine;

/// <summary>
/// 仅用于开发期自检：在 Play 模式下自动执行一串断言，把结果打到 Console，然后退出。
/// 不属于交付场景的默认组件（由自检入口临时挂载）。
/// </summary>
public class EnemyTestAutoPlay : MonoBehaviour
{
    private Enemy_ enemy;
    private Enemy_Move move;
    private Enemy_Animation anim;
    private GameObject player;
    private Camera cam;

    private int pass;
    private int fail;
    private CharacterController enemyCC;

    /// <summary>CharacterController 需要先禁用再改位置，否则 Move 会按旧位置把物体拉回去。</summary>
    private void TeleportEnemy(Vector3 pos)
    {
        if (enemyCC == null) enemyCC = enemy.GetComponent<CharacterController>();
        if (enemyCC != null) enemyCC.enabled = false;
        enemy.transform.position = pos;
        Physics.SyncTransforms();
        if (enemyCC != null) enemyCC.enabled = true;
    }

    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) { pass++; Debug.Log($"[AUTOPLAY][PASS] {name} {detail}"); }
        else { fail++; Debug.LogError($"[AUTOPLAY][FAIL] {name} {detail}"); }
    }

    private IEnumerator Start()
    {
        yield return null;
        enemy = FindObjectOfType<Enemy_>();
        enemyCC = enemy != null ? enemy.GetComponent<CharacterController>() : null;
        move = FindObjectOfType<Enemy_Move>();
        anim = FindObjectOfType<Enemy_Animation>();
        player = GameObject.FindGameObjectWithTag("Player");
        cam = Camera.main;

        if (enemy == null || move == null || anim == null || player == null || cam == null)
        {
            Debug.LogError("[AUTOPLAY] 场景缺组件");
            Quit(1);
            yield break;
        }

        // --- 场景初始：玩家面向 +Z，敌人 z=600 在正前方，距离 600 < viewMaxDistance 1500 => 应进入 Stay
        yield return new WaitForSeconds(1.0f);
        Check("初始看向敌人 -> Stay", enemy.CurState == EnemyState.Stay, $"cur={enemy.CurState}");
        Check("Stay 时目标速度为 0", move.TargetSpeed <= 0.01f, $"tar={move.TargetSpeed}");
        Check("Enemy_ 自动找到目标", enemy.Target == player, enemy.Target != null ? enemy.Target.name : "null");

        // 头部转向：玩家在正前方水平，头应基本正对玩家（yaw 接近 180? 取决于模型朝向）。只检查头在转（非零旋转或有限值）
        var headField = typeof(Enemy_Animation).GetField("headTransform", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        Transform head = headField.GetValue(anim) as Transform;
        Check("自动找到头部 Transform", head != null, head != null ? head.name : "null");
        yield return new WaitForSeconds(1.5f);
        if (head != null)
        {
            var neutralField = typeof(Enemy_Animation).GetField("neutralLocalRotation", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Quaternion neutral = (Quaternion)neutralField.GetValue(anim);
            float angle = Quaternion.Angle(neutral, head.localRotation);
            Check("Stay 时头部转向玩家（有偏转）", angle > 1f, $"偏转={angle:F1}°");
        }

        // --- 玩家水平转身 90°（背对/侧对敌人）=> 敌人应切到 Move，且加速
        player.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
        yield return new WaitForSeconds(0.2f);
        Check("移开视角 -> Move", enemy.CurState == EnemyState.Move, $"cur={enemy.CurState}");
        Check("距离 600 > 400 阈值 => 目标 fastSpeed=90", Mathf.Approximately(move.TargetSpeed, 90f), $"tar={move.TargetSpeed}");

        float spd0 = move.CurrentSpeed;
        yield return new WaitForSeconds(2.1f);
        float spd1 = move.CurrentSpeed;
        Check("加速在约 2 秒内到 90", spd1 > 85f && spd0 < 30f, $"0s={spd0:F1} -> 2.1s={spd1:F1}");

        // 移动方向：朝玩家（z 减小）
        float z0 = enemy.transform.position.z;
        yield return new WaitForSeconds(0.5f);
        float z1 = enemy.transform.position.z;
        Check("Move 时朝玩家移动", z1 < z0 - 1f, $"z {z0:F1} -> {z1:F1}");

        // --- 玩家转回看向敌人 => Stay，减速到 0（1 秒内）
        player.transform.rotation = Quaternion.Euler(0f, 0f, 0f);
        yield return new WaitForSeconds(0.15f);
        Check("重新被看 -> Stay", enemy.CurState == EnemyState.Stay, $"cur={enemy.CurState}");
        yield return new WaitForSeconds(1.05f);
        Check("Stay 后 1 秒内速度减到 0", move.CurrentSpeed < 1f, $"cur={move.CurrentSpeed:F2}");

        // --- 近距离：把敌人放到 150 处（< 400 阈值），玩家转开 => lowSpeed=60
        TeleportEnemy(new Vector3(0f, enemy.transform.position.y, 150f));
        player.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
        yield return new WaitForSeconds(0.2f);
        Check("近距 Move 目标 lowSpeed=60", Mathf.Approximately(move.TargetSpeed, 60f), $"tar={move.TargetSpeed}");
        yield return new WaitForSeconds(2.2f);
        Check("近距 Move 速度到 60", Mathf.Abs(move.CurrentSpeed - 60f) < 2f, $"cur={move.CurrentSpeed:F1}");

        // --- 停止距离：放到 20（< stopDistance 30），应不再靠近
        TeleportEnemy(new Vector3(0f, enemy.transform.position.y, 20f));
        yield return new WaitForSeconds(0.2f);
        float before = enemy.transform.position.z;
        yield return new WaitForSeconds(0.4f);
        Check("靠近到 stopDistance 内停止移动", Mathf.Abs(enemy.transform.position.z - before) < 0.5f, $"z {before:F1} -> {enemy.transform.position.z:F1}");

        // --- 离得远（600）但玩家转头 => View 检测；遮挡：把敌人放到墙后
        player.transform.rotation = Quaternion.Euler(0f, 0f, 0f);
        var wall = GameObject.Find("OcclusionWall");
        if (wall != null)
        {
            TeleportEnemy(new Vector3(0f, enemy.transform.position.y, 900f)); // 墙在 z=700
            yield return new WaitForSeconds(0.15f);
            Check("视线被墙遮挡 -> 不算看见 -> Move", enemy.CurState == EnemyState.Move, $"cur={enemy.CurState} inView={move.Is_In_PlayerView()}");
        }

        // --- 视距限制：放到 z=1600 (>1500)
        TeleportEnemy(new Vector3(0f, enemy.transform.position.y, 1600f));
        yield return new WaitForSeconds(0.15f);
        Check("超过 viewMaxDistance 不算看见 -> Move", enemy.CurState == EnemyState.Move, $"inView={move.Is_In_PlayerView()}");

        // --- 侧面视野外（玩家面向 +Z，敌人在右侧 90°）
        TeleportEnemy(new Vector3(600f, enemy.transform.position.y, 0f));
        yield return new WaitForSeconds(0.15f);
        Check("视野扇形外不算看见 -> Move", enemy.CurState == EnemyState.Move, $"inView={move.Is_In_PlayerView()}");

        Debug.Log($"[AUTOPLAY] DONE pass={pass} fail={fail}");
        Quit(fail == 0 ? 0 : 1);
    }

    private void Quit(int code)
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.Exit(code);
#else
        Application.Quit(code);
#endif
    }
}
