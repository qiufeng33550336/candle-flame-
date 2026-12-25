using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// 怪物抓住玩家 → 玩家死亡 → 播放 Woody 死亡动画。
///
/// 判定方式是直接比较「怪物碰撞体」和「玩家碰撞体」的表面距离：
/// 默认 catchPadding = 6，配合敌人 stopDistance = 30、双方胶囊半径 12.5，
/// 怪物刚好走到停止距离时表面只差 5，就会触发。
/// 想严格「撞上才算」，把 catchPadding 调小（例如 0.5），玩家需要主动贴上去。
///
/// 这个组件会由 Enemy_ 在 Awake 里自动挂到敌人身上，不需要改预制体；
/// 也可以手动挂到敌人上，在 Inspector 里调距离和事件。
/// </summary>
[AddComponentMenu("CFL/Enemy/Enemy Catch")]
[DisallowMultipleComponent]
public class Enemy_Catch : MonoBehaviour
{
    [Header("抓取判定")]
    [InspectorName("碰撞体表面间距")]
    [Tooltip("怪物和玩家碰撞体表面小于这个距离就算抓住。\n默认 6：敌人 stopDistance=30、双方半径 12.5 时，刚好在怪物停下时触发。想严格贴身就调小。")]
    [Min(0f)]
    [SerializeField] private float catchPadding = 6f;

    [InspectorName("垂直容差")]
    [Tooltip("玩家跳到怪物头顶/站在高低差处时，垂直方向额外允许的距离。")]
    [Min(0f)]
    [SerializeField] private float catchVerticalPadding = 8f;

    [Header("引用（留空自动找）")]
    [InspectorName("玩家")]
    [Tooltip("留空会自动找 Tag 为 Player 的物体（优先用 Enemy_ 里已经找到的目标）。")]
    [SerializeField] private Transform player;

    [InspectorName("死亡动画相机")]
    [Tooltip("留空会自动找玩家的相机，再退到 Camera.main。")]
    [SerializeField] private Camera deathCamera;

    [Header("事件")]
    [InspectorName("抓住玩家时")]
    [Tooltip("判定抓到的瞬间触发，可以在这里接血量、音效、死亡 UI 等；死亡动画会在之后自动播放。")]
    [SerializeField] private UnityEvent onCaught;

    private Collider playerCollider;
    private Collider selfCollider;
    private bool caught;

    /// <summary>是否已经抓住过玩家。</summary>
    public bool HasCaught => caught;

    /// <summary>允许再次抓取（例如玩家复活/关卡重置后手动调用）。</summary>
    public void ResetCatch()
    {
        caught = false;
    }

    private Enemy_ enemy;

    private void Awake()
    {
        enemy = GetComponent<Enemy_>();
        ResolvePlayer();
        ResolveSelfCollider();
    }

    private void Update()
    {
        if (caught || (enemy != null && enemy.IsStunned)) return;

        if (player == null || playerCollider == null || !playerCollider.enabled)
            ResolvePlayer();
        if (selfCollider == null)
            ResolveSelfCollider();

        if (player == null || playerCollider == null || selfCollider == null)
            return;

        if (!IsTouchingPlayer())
            return;

        CatchPlayer();
    }

    private void CatchPlayer()
    {
        caught = true;

        if (onCaught != null)
            onCaught.Invoke();

        Camera cam = deathCamera;
        if (cam == null && player != null)
            cam = player.GetComponentInChildren<Camera>(true);
        if (cam == null)
            cam = Camera.main;

        if (cam == null)
        {
            Debug.LogError("[Enemy_Catch] 找不到玩家相机，无法播放死亡动画。", this);
            return;
        }

        // startFromCurrentPosition = true：从怪物当前站位直接开演，不先瞬移回远处
        var sequence = WoodyDeathSequence.Spawn(cam, transform, true);
        if (sequence == null)
        {
            Debug.LogError("[Enemy_Catch] 死亡动画资产没加载到（Resources/WoodyDeathSequence.prefab）。", this);
            GameOverUI.ShowAbnormalDeath();
            return;
        }

        // 死亡动画播完（镜头倒地 → 黑屏）后弹出非正常死亡的 GameOver 界面（重新开始游戏）
        if (sequence.IsPlaying)
            sequence.OnFinished.AddListener(OnDeathAnimationFinished);
        else if (sequence.HasFinished)
            OnDeathAnimationFinished();
        else
            GameOverUI.ShowAbnormalDeath();

        Debug.Log("[Enemy_Catch] 怪物抓到玩家，开始播放死亡动画。", this);
    }

    private void OnDeathAnimationFinished()
    {
        GameOverUI.ShowAbnormalDeath();
    }

    /// <summary>直接用两个碰撞体的世界包围盒估算表面间距（CharacterController 也是 Collider）。</summary>
    private bool IsTouchingPlayer()
    {
        if (playerCollider == null || selfCollider == null) return false;

        Bounds self = selfCollider.bounds;
        Bounds other = playerCollider.bounds;

        Vector2 selfFlat = new Vector2(self.center.x, self.center.z);
        Vector2 otherFlat = new Vector2(other.center.x, other.center.z);

        float horizontalGap = Vector2.Distance(selfFlat, otherFlat) - (self.extents.x + other.extents.x);
        if (horizontalGap > catchPadding) return false;

        float verticalGap = Mathf.Abs(self.center.y - other.center.y) - (self.extents.y + other.extents.y);
        return verticalGap <= catchVerticalPadding;
    }

    private void ResolvePlayer()
    {
        if (player == null)
        {
            if (enemy != null && enemy.Target != null)
                player = enemy.Target.transform;
            else
            {
                var found = GameObject.FindGameObjectWithTag("Player");
                if (found != null) player = found.transform;
            }
        }

        if (player == null) return;

        if (playerCollider == null || !playerCollider.enabled)
            playerCollider = FindCollider(player);
    }

    private void ResolveSelfCollider()
    {
        selfCollider = GetComponent<CharacterController>();
        if (selfCollider == null) selfCollider = GetComponent<Collider>();
        if (selfCollider == null) selfCollider = GetComponentInChildren<Collider>();
    }

    private static Collider FindCollider(Transform root)
    {
        var controller = root.GetComponent<CharacterController>();
        if (controller != null) return controller;

        var collider = root.GetComponent<Collider>();
        if (collider != null) return collider;

        return root.GetComponentInChildren<Collider>(true);
    }
}
