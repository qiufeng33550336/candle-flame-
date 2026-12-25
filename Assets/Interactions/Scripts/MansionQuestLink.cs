using UnityEngine;

namespace CandleFlame.Interactions
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(LivingRoomProgress))]
    public sealed class MansionQuestLink : MonoBehaviour
    {
        const string Enter = "enter_mansion";
        const string Center = "center_candlestick";
        const string Remaining = "remaining_candlesticks_and_stockings";
        const string Leave = "leave_through_front_door";

        [SerializeField] QuestManager quests;
        [Tooltip("世界坐标下的房屋内部，南边界与大门门槛重合")]
        [SerializeField] Bounds interior;
        [Tooltip("正门两扇门的世界坐标 X 范围")]
        [SerializeField] Vector2 entranceX;

        LivingRoomProgress room;
        Vector3 previous;
        bool dirty;
        public int StandsLit { get; private set; }
        public int StandsTotal { get; private set; }
        public int StockingsFilled { get; private set; }
        public int StockingsTotal { get; private set; }

        void OnEnable()
        {
            room = GetComponent<LivingRoomProgress>();
            if (!quests || !room.player || !room.stocking || !room.candleHolder)
            {
                Debug.LogError("豪宅任务缺少任务管理器、玩家或客厅点位。", this);
                enabled = false;
                return;
            }
            previous = room.player.transform.position;
            room.player.Report += OnInteraction;
            dirty = true;
        }

        void OnDisable()
        {
            if (room && room.player) room.player.Report -= OnInteraction;
        }

        void OnInteraction(string action, string key)
        {
            if (action == "FirstLight" || action == "Filled") dirty = true;
        }

        void LateUpdate()
        {
            Vector3 current = room.player.transform.position;
            if (quests.IsInProgress(Enter) && interior.Contains(current))
            {
                quests.AddProgress(Enter);
                dirty = true;
            }

            if (dirty)
            {
                dirty = false;
                Recount();
                if (quests.IsInProgress(Center) && room.candleHolder.everLit && room.stocking.completed)
                    quests.AddProgress(Center);

                // 包含客厅点位，提前完成的操作也有效。
                if (quests.IsInProgress(Remaining) && StandsTotal > 0 && StockingsTotal > 0 &&
                    StandsLit == StandsTotal && StockingsFilled == StockingsTotal)
                    quests.AddProgress(Remaining);
            }

            if (quests.IsInProgress(Leave) && CrossedEntrance(previous, current))
                quests.AddProgress(Leave);
            previous = current;
        }

        void Recount()
        {
            // 预制体实例可能共用 key，按实际组件计数。只在入屋或交互状态改变时扫描。
            StandsLit = StandsTotal = StockingsFilled = StockingsTotal = 0;
            foreach (var point in FindObjectsByType<FocusObject>(FindObjectsSortMode.None))
            {
                if (point.gameObject.scene != gameObject.scene || !point.isActiveAndEnabled) continue;
                if (point.kind == Kind.Stand)
                {
                    StandsTotal++;
                    if (point.everLit) StandsLit++;
                }
                else if (point.kind == Kind.Sock)
                {
                    StockingsTotal++;
                    if (point.completed) StockingsFilled++;
                }
            }
        }

        bool CrossedEntrance(Vector3 from, Vector3 to)
        {
            float threshold = interior.min.z;
            if (!interior.Contains(from) || to.z >= threshold) return false;
            // 取移动线段与门槛的交点，避免斜向通过时漏判。
            var crossing = Vector3.Lerp(from, to, (threshold - from.z) / (to.z - from.z));
            return crossing.x >= entranceX.x && crossing.x <= entranceX.y &&
                   crossing.y >= interior.min.y && crossing.y <= interior.max.y;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireCube(interior.center, interior.size);
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireCube(new Vector3((entranceX.x + entranceX.y) / 2, interior.center.y, interior.min.z),
                new Vector3(entranceX.y - entranceX.x, interior.size.y, 1));
        }
    }
}
