using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>快捷栏里的一格。火柴盒的 count 是剩余根数，空瓶的 count 是叠了几个。</summary>
[Serializable]
public struct InventorySlot
{
    [InspectorName("物品")]
    public CflItemType type;

    [InspectorName("数量")]
    [Min(0)]
    public int count;

    public bool IsEmpty => type == CflItemType.None || count <= 0;
}

/// <summary>
/// 玩家身上的五格物品栏。只管“有什么、选中哪格、增减数量”，
/// 不碰 UI，也不做道具效果；HotbarUI 和 PlayerItemController 都读它。
/// </summary>
[DefaultExecutionOrder(-50)]
public class Inventory : MonoBehaviour
{
    public const int SlotCount = 5;

    [Header("运行中的格子（初始为空，按 Inspector 里的初始物品补）")]
    [SerializeField] private InventorySlot[] slots = new InventorySlot[SlotCount];

    [SerializeField, Range(0, SlotCount - 1)] private int selectedIndex;

    [Header("初始物品")]
    [InspectorName("开局带火柴盒")]
    [SerializeField] private bool startWithMatchbox = true;

    [InspectorName("火柴初始根数")]
    [SerializeField, Min(0)] private int startingMatches = CflItems.MatchboxMaxCharges;

    /// <summary>任何一格的内容或数量发生变化。</summary>
    public event Action Changed;

    /// <summary>选中的格子换了，参数是新的下标。</summary>
    public event Action<int> SelectionChanged;

    public IReadOnlyList<InventorySlot> Slots => slots;
    public int SelectedIndex => selectedIndex;
    public InventorySlot SelectedSlot => slots[Mathf.Clamp(selectedIndex, 0, SlotCount - 1)];

    private void Awake()
    {
        EnsureSlots();

        for (int i = 0; i < SlotCount; i++)
        {
            var slot = slots[i];
            Normalize(ref slot);
            slots[i] = slot;
        }

        selectedIndex = Mathf.Clamp(selectedIndex, 0, SlotCount - 1);

        if (startWithMatchbox && !Contains(CflItemType.Matchbox))
        {
            int matches = Mathf.Clamp(startingMatches, 0, CflItems.MatchboxMaxCharges);
            if (matches > 0) AddItem(CflItemType.Matchbox, matches);
        }
    }

    /// <summary>
    /// 尽量往已有同类堆叠里塞，再塞第一个空格。返回没塞下的数量；0 表示全收下了。
    /// 以后做拾取物时，拿到返回值就知道地上该不该留东西。
    /// </summary>
    public int AddItem(CflItemType type, int amount = 1)
    {
        if (amount <= 0 || !CflItems.IsValid(type)) return amount;

        int remaining = amount;
        int maxStack = CflItems.GetMaxStack(type);

        for (int i = 0; i < SlotCount && remaining > 0; i++)
        {
            if (slots[i].IsEmpty || slots[i].type != type) continue;
            if (slots[i].count >= maxStack) continue;

            int take = Mathf.Min(maxStack - slots[i].count, remaining);
            slots[i].count += take;
            remaining -= take;
        }

        for (int i = 0; i < SlotCount && remaining > 0; i++)
        {
            if (!slots[i].IsEmpty) continue;

            int take = Mathf.Min(maxStack, remaining);
            slots[i].type = type;
            slots[i].count = take;
            remaining -= take;
        }

        if (remaining != amount) RaiseChanged();
        return remaining;
    }

    /// <summary>从指定格拿走最多 amount 个，返回实际拿走几个。划火柴扣根数就靠它。</summary>
    public int RemoveAt(int index, int amount = 1)
    {
        if (index < 0 || index >= SlotCount || amount <= 0) return 0;

        var slot = slots[index];
        if (slot.IsEmpty) return 0;

        int removed = Mathf.Min(slot.count, amount);
        slot.count -= removed;
        if (slot.count <= 0)
        {
            slot.type = CflItemType.None;
            slot.count = 0;
        }

        slots[index] = slot;
        RaiseChanged();
        return removed;
    }

    public bool Contains(CflItemType type)
    {
        for (int i = 0; i < SlotCount; i++)
            if (!slots[i].IsEmpty && slots[i].type == type) return true;
        return false;
    }

    /// <summary>直接数字键选格。越界就忽略，免得滚轮和数字键行为不一致。</summary>
    public void Select(int index)
    {
        if (index < 0 || index >= SlotCount || index == selectedIndex) return;

        selectedIndex = index;
        SelectionChanged?.Invoke(selectedIndex);
    }

    /// <summary>滚轮换格。+1 往右，-1 往左，首尾循环。</summary>
    public void Cycle(int direction)
    {
        if (direction == 0) return;

        int next = (selectedIndex + direction) % SlotCount;
        if (next < 0) next += SlotCount;
        Select(next);
    }

    private void RaiseChanged()
    {
        Changed?.Invoke();
    }

    private void EnsureSlots()
    {
        if (slots == null || slots.Length != SlotCount)
            Array.Resize(ref slots, SlotCount);
    }

    private static void Normalize(ref InventorySlot slot)
    {
        if (!CflItems.IsValid(slot.type) || slot.count <= 0)
        {
            slot.type = CflItemType.None;
            slot.count = 0;
            return;
        }

        slot.count = Mathf.Clamp(slot.count, 1, CflItems.GetMaxStack(slot.type));
    }

    private void OnValidate()
    {
        selectedIndex = Mathf.Clamp(selectedIndex, 0, SlotCount - 1);
        EnsureSlots();
        for (int i = 0; i < SlotCount; i++)
        {
            var slot = slots[i];
            Normalize(ref slot);
            slots[i] = slot;
        }
    }

#if UNITY_EDITOR
    /// <summary>只在 Play 里用：不用等拾取物做好，先在组件右键菜单里填满看看 HUD。</summary>
    [ContextMenu("测试：填入各种道具")]
    private void DebugFillAll()
    {
        if (!Application.isPlaying) return;

        for (int i = 0; i < SlotCount; i++) slots[i] = default;
        AddItem(CflItemType.Candle, 1);
        AddItem(CflItemType.EmptyBottle, 3);
        AddItem(CflItemType.Knife, 1);
        AddItem(CflItemType.Matchbox, CflItems.MatchboxMaxCharges);
        RaiseChanged();
        SelectionChanged?.Invoke(selectedIndex);
    }
#endif
}
