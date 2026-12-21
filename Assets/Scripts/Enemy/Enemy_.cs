using UnityEngine;

/// <summary>
/// 敌人总控：持有玩家引用和当前状态，每帧根据「玩家是否看向敌人」在 Stay / Move 之间切换，
/// 并驱动当前状态对象（MoveState / StayState）的 Update_()。
/// 另外在 Awake 里自动挂上 Enemy_Catch：怪物碰到玩家时触发死亡动画。
/// </summary>
public class Enemy_ : MonoBehaviour
{
    ///变量
    [Header("检测参数")]
    [InspectorName("远近距离阈值（距离平方）")]
    [Tooltip("玩家和敌人的距离平方大于这个值用 fastSpeed（远离玩家），小于等于用 lowSpeed（离玩家较近）。"
     + "\n注意填的是距离的平方：想以 200 单位为界就填 200*200 = 40000。")]
    [SerializeField] private float disThrehold_squ = 40000f;

    [InspectorName("目标（玩家）")]
    [Tooltip("留空会自动找 Tag 为 Player 的物体。")]
    [SerializeField] private GameObject target;

    [Header("组件引用（留空会自动在同一个物体上找）")]
    [SerializeField] private Enemy_Move enemyMove;
    [SerializeField] private MoveState moveState;
    [SerializeField] private StayState stayState;

    //玩家引用
    //在 Awake 里通过 target（Tag = Player）拿到玩家引用，之后统一用 target 字段。

    //状态
    private EnemyState curState;
    private bool hasEnteredState;

    /// <summary>玩家物体引用，Enemy_Move 等组件从这里取。</summary>
    public GameObject Target => target;

    /// <summary>远近距离阈值（距离平方），Enemy_Move.ChangeEnenyTargetSpeed 用来选 fastSpeed / lowSpeed。</summary>
    public float DisThresholdSqu => disThrehold_squ;

    /// <summary>当前状态（调试用）。</summary>
    public EnemyState CurState => curState;

    /// <summary>核心函数</summary>
    private void Awake()
    {
        if (target == null)
        {
            target = GameObject.FindGameObjectWithTag("Player");
            if (target == null)
                Debug.LogError("Enemy_：场景里找不到 Tag 为 Player 的物体，敌人无法工作。", this);
        }

        if (enemyMove == null) enemyMove = GetComponent<Enemy_Move>();
        if (moveState == null) moveState = GetComponent<MoveState>();
        if (stayState == null) stayState = GetComponent<StayState>();

        if (enemyMove == null)
            Debug.LogError("Enemy_：找不到 Enemy_Move（需要和 Enemy_ 挂在同一个物体上）。", this);
        if (moveState == null)
            Debug.LogError("Enemy_：找不到 MoveState（需要和 Enemy_ 挂在同一个物体上）。", this);
        if (stayState == null)
            Debug.LogError("Enemy_：找不到 StayState（需要和 Enemy_ 挂在同一个物体上）。", this);

        if (enemyMove != null)
            enemyMove.SetTarget(target != null ? target.transform : null);

        // 抓住玩家 / 玩家死亡：自动挂上抓取组件，不用改预制体和现有场景。
        // 默认参数在 stopDistance=30、双方胶囊半径 12.5 时刚好在怪物停下时触发；
        // 需要调距离/事件时，可以手动把 Enemy_Catch 挂到敌人上，这里不会重复添加。
        if (GetComponent<Enemy_Catch>() == null)
            gameObject.AddComponent<Enemy_Catch>();
    }

    private void Start()
    {
        // 开局先按当前视角决定一次初始状态：玩家正看着它就是 Stay，否则 Move
        ChangeEnemyState();
    }

    private void Update()
    {
        ChangeEnemyState();

        IEnemyState stateObject = GetStateObject(curState);
        if (stateObject != null)
            stateObject.Update_();
    }

    private void ChangeEnemyState()
    {
        //根据DetectPlayerView()，改变敌人的状态。返回真时，让当前状态变为 Stay，假时当前状态变为 Move。
        EnemyState newState = DetectPlayerView() ? EnemyState.Stay : EnemyState.Move;

        if (hasEnteredState && newState == curState)
            return;

        if (hasEnteredState)
        {
            IEnemyState oldState = GetStateObject(curState);
            if (oldState != null) oldState.Exit();
        }

        curState = newState;
        hasEnteredState = true;

        IEnemyState nextState = GetStateObject(curState);
        if (nextState != null) nextState.Enter();
    }

    /// <summary>玩家视角是否正看着敌人（走 Enemy_Move 的扇形/视锥检测）。</summary>
    private bool DetectPlayerView()
    {
        if (enemyMove == null) return false;
        return enemyMove.Is_In_PlayerView();
    }

    private IEnemyState GetStateObject(EnemyState state)
    {
        return state == EnemyState.Move ? (IEnemyState)moveState : stayState;
    }
}
