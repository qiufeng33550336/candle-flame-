using UnityEngine;

/// <summary>
/// 房间入口触发器：挂在一个 isTrigger 的 Box Collider 上（放在有圣诞树的房间门口）。
/// 检测到玩家（Tag = Player 的碰撞体）进入这个盒子的范围后，把所有待机的 Enemy_ 唤醒（Activate）。
/// 注意：现在敌人的唤醒时机已经改由 CandleBellSequence 在烛台演出结束后控制，
/// 所以「进入时唤醒敌人」默认关闭（旧场景里没有这个字段，也就是 false），不会提前激活敌人。
/// 用包围盒相交判断，不依赖物理层的 OnTrigger 回调，CharacterController 也能稳定检测。
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class RoomEntryActivator : MonoBehaviour
{
    [Header("触发条件")]
    [InspectorName("玩家标签")]
    [SerializeField] private string playerTag = "Player";

    [Header("开关")]
    [InspectorName("进入时唤醒敌人")]
    [Tooltip("默认关闭：敌人的唤醒由 CandleBellSequence 在烛台演出结束后控制，避免玩家提前进房间就把它唤醒。")]
    [SerializeField] private bool activateEnemies = false;

    [Header("被唤醒的敌人")]
    [InspectorName("敌人（留空自动找场景里所有 Enemy_）")]
    [Tooltip("留空会在 Awake 时自动收集场景里所有 Enemy_（包括未激活的）。")]
    [SerializeField] private Enemy_[] enemies;

    private BoxCollider triggerBox;
    private Transform player;
    private bool triggered;

    private void Awake()
    {
        triggerBox = GetComponent<BoxCollider>();
        triggerBox.isTrigger = true;

        if (!activateEnemies)
        {
            enabled = false;
            return;
        }

        if (enemies == null || enemies.Length == 0)
            enemies = FindObjectsOfType<Enemy_>(true);
    }

    private void Start()
    {
        ResolvePlayer();
    }

    private void Update()
    {
        if (triggered) return;
        if (player == null)
        {
            ResolvePlayer();
            if (player == null) return;
        }

        if (!OverlapsPlayer()) return;

        triggered = true;
        if (enemies == null) return;
        foreach (Enemy_ enemy in enemies)
            if (enemy != null) enemy.Activate();
    }

    private void ResolvePlayer()
    {
        GameObject p = GameObject.FindGameObjectWithTag(playerTag);
        if (p != null) player = p.transform;
    }

    private bool OverlapsPlayer()
    {
        Collider[] colliders = player.GetComponentsInChildren<Collider>(false);
        Bounds boxBounds = triggerBox.bounds;
        foreach (Collider col in colliders)
        {
            if (col == null || !col.enabled) continue;
            if (col.bounds.Intersects(boxBounds)) return true;
        }
        return false;
    }

    private void OnDrawGizmos()
    {
        BoxCollider box = triggerBox != null ? triggerBox : GetComponent<BoxCollider>();
        if (box == null) return;
        Gizmos.color = new Color(1f, 0.8f, 0.2f, 0.35f);
        Gizmos.DrawCube(box.bounds.center, box.bounds.size);
    }
}
