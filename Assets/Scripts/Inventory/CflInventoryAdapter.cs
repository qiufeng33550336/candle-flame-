using System;
using System.Collections.Generic;
using CandleFlame.Interactions;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 把我们的五格 Inventory 接到 InteractionController 预留的 InventoryPort 上。
/// 划火柴、扣数量、拾取仍由 InteractionController 驱动，数量落到 Inventory；HotbarUI 从这里读划燃状态。
/// 挂在 Player 上后会自己接管 InteractionController.bag（原来的 SampleBag 就闲着了）。
/// </summary>
[DefaultExecutionOrder(-40)]
[RequireComponent(typeof(Inventory))]
[RequireComponent(typeof(InteractionController))]
public class CflInventoryAdapter : InventoryPort
{
    // 跟 InteractionController.Animate(Strike) 里的 MatchTime = 30 保持一致。
    private const float MatchDurationSeconds = 30f;

    [SerializeField] private Inventory inventory;
    [SerializeField] private InteractionController controller;

    private readonly Goods[] goodsBySlot = new Goods[Inventory.SlotCount];
    private readonly List<Goods> slots = new List<Goods>(Inventory.SlotCount);
    private readonly List<int> slotIndexes = new List<int>(Inventory.SlotCount);
    private InteractionHud interactionHud;
    private InputAction scrollAction;
    private InputAction[] hotbarActions;
    private int litMatchSlotIndex = -1;
    private bool subscribed;

    public override IReadOnlyList<Goods> Slots => slots;

    public override Goods Held
    {
        get
        {
            if (inventory == null) return null;
            int index = inventory.SelectedIndex;
            return index >= 0 && index < goodsBySlot.Length ? goodsBySlot[index] : null;
        }
    }

    /// <summary>给 HotbarUI 读的口，名字和含义跟原来 PlayerItemController 上的一致。</summary>
    public int LitMatchSlotIndex => controller != null && controller.MatchTime > 0f ? litMatchSlotIndex : -1;
    public float LitMatchRemaining => controller != null ? controller.MatchTime : 0f;
    public float LitMatchDuration => MatchDurationSeconds;
    /// <summary>火柴自然烧完时转发给 HotbarUI（主动拿去点东西熄灭的不算）。</summary>
    public event Action MatchExpired;

    private void Awake()
    {
        if (inventory == null) inventory = GetComponent<Inventory>();
        if (controller == null) controller = GetComponent<InteractionController>();
        interactionHud = GetComponent<InteractionHud>();
        if (controller != null) controller.bag = this;

        var motor = GetComponent<PlayerMotor>();
        if (motor != null && motor.InputActions != null)
        {
            var gameplay = motor.InputActions.FindActionMap("Gameplay", false);
            if (gameplay != null)
            {
                scrollAction = gameplay.FindAction("HotbarScroll", false);
                hotbarActions = new InputAction[Inventory.SlotCount];
                for (int i = 0; i < Inventory.SlotCount; i++)
                    hotbarActions[i] = gameplay.FindAction("Hotbar" + (i + 1), false);
            }
        }
        Rebuild();
    }

    private void OnEnable()
    {
        if (inventory != null && !subscribed)
        {
            inventory.Changed += OnInventoryChanged;
            subscribed = true;
        }
        if (controller != null) controller.Report += OnReport;
        if (controller != null) controller.MatchExpired += HandleMatchExpired;
        if (scrollAction != null) scrollAction.Enable();
        if (hotbarActions != null)
            for (int i = 0; i < hotbarActions.Length; i++) hotbarActions[i]?.Enable();
    }

    private void OnDisable()
    {
        if (inventory != null && subscribed)
        {
            inventory.Changed -= OnInventoryChanged;
            subscribed = false;
        }
        if (controller != null) controller.Report -= OnReport;
        if (controller != null) controller.MatchExpired -= HandleMatchExpired;
        if (scrollAction != null) scrollAction.Disable();
        if (hotbarActions != null)
            for (int i = 0; i < hotbarActions.Length; i++) hotbarActions[i]?.Disable();
    }

    private void Update()
    {
        if (inventory == null) return;
        SyncArchivedNewspapers();
        HandleScroll();
        HandleHotbarKeys();
        bool changed = false;
        for (int i = 0; i < goodsBySlot.Length; i++)
        {
            Goods goods = goodsBySlot[i];
            if (goods == null || !inventory.Slots[i].IsEmpty) continue;
            // 最后一根划掉后格子已经空了，但这根火柴还要烧到计时结束；
            // 这段时间继续把同一个 Goods 给 InteractionController，手里的火柴和火焰才不会提前跳掉。
            if (goods.item == Item.Matches && controller != null && controller.MatchTime > 0f) continue;
            goodsBySlot[i] = null;
            changed = true;
        }
        if (changed) RefreshSlots();
    }

    private void HandleMatchExpired() => MatchExpired?.Invoke();

    // 数字键 1–5 永远对应物品栏的第 1–5 格；那一格空了就选到空格，绝不跳到后面的物品。
    private void HandleHotbarKeys()
    {
        if (hotbarActions == null) return;
        if (Time.timeScale == 0f) return;
        if (interactionHud != null && interactionHud.Inspecting) return;
        if (controller != null && (controller.Busy || controller.IsHolding)) return;
        if (PlayerInteraction.InteractionLocked) return;

        for (int i = 0; i < hotbarActions.Length; i++)
        {
            InputAction action = hotbarActions[i];
            if (action == null || !action.WasPerformedThisFrame()) continue;
            InputDeviceTracker.Notify(action);
            inventory.Select(i);
            return;
        }
    }

    // 滚轮只在内有的物品格之间循环（滚上=往左一件，滚下=往右一件），不会选中空格。
    // 查看文件/长按交互时滚动另有用途，不抢。
    private void HandleScroll()
    {
        if (scrollAction == null || !scrollAction.WasPerformedThisFrame()) return;
        if (Time.timeScale == 0f) return;
        if (interactionHud != null && interactionHud.Inspecting) return;
        if (controller != null && (controller.Busy || controller.IsHolding)) return;
        if (PlayerInteraction.InteractionLocked) return;
        InputDeviceTracker.Notify(scrollAction);

        Vector2 scroll = scrollAction.ReadValue<Vector2>();
        int direction;
        if (Mathf.Abs(scroll.x) > 0.5f) direction = scroll.x > 0f ? 1 : -1;      // 手柄方向键：右 = 下一格
        else if (Mathf.Abs(scroll.y) > 0.01f) direction = scroll.y > 0f ? -1 : 1; // 滚轮上 = 往左一格
        else return;
        int start = inventory.SelectedIndex;
        for (int step = 1; step <= Inventory.SlotCount; step++)
        {
            int index = (start + direction * step) % Inventory.SlotCount;
            if (index < 0) index += Inventory.SlotCount;
            if (inventory.Slots[index].IsEmpty) continue;
            inventory.Select(index);
            return;
        }
    }

    // 报纸（Document）在 InteractionController 里是进 archive 而不是进 bag 的；
    // 我们只在物品栏里显示份数，所以把 archive.Count 抄一份进 Inventory 的「报纸」格。
    private void SyncArchivedNewspapers()
    {
        if (controller == null) return;
        int wanted = controller.archive.Count;
        int have = 0;
        for (int i = 0; i < Inventory.SlotCount; i++)
        {
            InventorySlot slot = inventory.Slots[i];
            if (!slot.IsEmpty && slot.type == CflItemType.Newspaper) have += slot.count;
        }
        if (wanted > have) inventory.AddItem(CflItemType.Newspaper, wanted - have);
    }

    private void OnInventoryChanged() => Rebuild();

    private void Rebuild()
    {
        if (inventory == null) return;
        for (int i = 0; i < Inventory.SlotCount; i++)
        {
            InventorySlot slot = inventory.Slots[i];
            Goods goods = goodsBySlot[i];
            if (slot.IsEmpty)
            {
                if (goods != null && goods.item == Item.Matches && goods.matches <= 0 &&
                    controller != null && controller.MatchTime > 0f) continue;
                goodsBySlot[i] = null;
                continue;
            }
            if (!TryToItem(slot.type, out Item item))
            {
                goodsBySlot[i] = null;
                continue;
            }
            if (goods == null || goods.item != item)
            {
                goods = new Goods
                {
                    item = item,
                    title = CflItems.GetDisplayName(slot.type),
                    description = item == Item.Matches ? "可划燃十根火柴，单根照明三十秒。" : string.Empty,
                };
                goodsBySlot[i] = goods;
            }
            if (item == Item.Matches) goods.matches = slot.count;
            if (item == Item.Candle) goods.count = slot.count;
        }
        RefreshSlots();
    }

    private void RefreshSlots()
    {
        slots.Clear();
        slotIndexes.Clear();
        for (int i = 0; i < goodsBySlot.Length; i++)
        {
            if (goodsBySlot[i] == null) continue;
            slots.Add(goodsBySlot[i]);
            slotIndexes.Add(i);
        }
    }

    private void OnReport(string name, string key)
    {
        if (name != "Strike") return;
        int index = IndexOf(Held);
        if (index >= 0) litMatchSlotIndex = index;
    }

    /// <summary>InteractionController 划火柴时先 box.matches-- 再调这里：把根数落回 Inventory，并记住是哪一格在烧。</summary>
    public override void Changed(Goods goods)
    {
        if (goods == null || inventory == null) return;
        int index = IndexOf(goods);
        if (index < 0) return;
        if (goods.item != Item.Matches) return;
        if (controller != null && controller.MatchTime > 0f) litMatchSlotIndex = index;
        InventorySlot slot = inventory.Slots[index];
        if (slot.type != CflItemType.Matchbox) return;
        int target = Mathf.Clamp(goods.matches, 0, CflItems.MatchboxMaxCharges);
        if (target < slot.count) inventory.RemoveAt(index, slot.count - target);
    }

    public override bool CanAdd(Goods goods)
    {
        if (goods == null || inventory == null) return false;
        if (!TryToType(goods.item, out CflItemType type)) return false;
        int amount = AmountOf(goods);
        int room = 0;
        int max = CflItems.GetMaxStack(type);
        for (int i = 0; i < Inventory.SlotCount; i++)
        {
            InventorySlot slot = inventory.Slots[i];
            if (slot.IsEmpty) room += max;
            else if (slot.type == type) room += max - slot.count;
        }
        return room >= amount;
    }

    public override bool TryAdd(Goods goods)
    {
        if (!CanAdd(goods) || !TryToType(goods.item, out CflItemType type)) return false;

        int candleSlot = -1;
        bool candleSlotWasEmpty = false;
        if (goods.item == Item.Candle)
        {
            int max = CflItems.GetMaxStack(type);
            // 先找能叠的蜡烛格（AddItem 也是先填已有堆叠）。
            for (int i = 0; i < Inventory.SlotCount; i++)
            {
                InventorySlot slot = inventory.Slots[i];
                if (!slot.IsEmpty && slot.type == type && slot.count < max)
                {
                    candleSlot = i;
                    break;
                }
            }
            if (candleSlot < 0)
            {
                for (int i = 0; i < Inventory.SlotCount; i++)
                {
                    if (!inventory.Slots[i].IsEmpty) continue;
                    candleSlot = i;
                    candleSlotWasEmpty = true;
                    break;
                }
            }
        }

        if (inventory.AddItem(type, AmountOf(goods)) != 0) return false;

        if (goods.item == Item.Candle && candleSlot >= 0)
        {
            if (candleSlotWasEmpty)
            {
                // 新占的格子：用捡来这份 Goods 保留它的模型 / 剩余时间 / 点燃状态。
                goodsBySlot[candleSlot] = goods;
                goods.count = inventory.Slots[candleSlot].count;
            }
            else
            {
                // 并进已有的一摞：原来没点、新来的点着，就接新来的点燃状态。
                Goods existing = goodsBySlot[candleSlot];
                if (existing != null && !ReferenceEquals(existing, goods))
                {
                    if (goods.lit && !existing.lit)
                    {
                        existing.lit = true;
                        existing.remaining = goods.remaining;
                    }
                    existing.count = inventory.Slots[candleSlot].count;
                }
            }
            RefreshSlots();
        }
        return true;
    }

    public override bool Remove(Goods goods)
    {
        if (goods == null || inventory == null) return false;
        int index = IndexOf(goods);
        if (index < 0) return false;
        InventorySlot slot = inventory.Slots[index];
        if (slot.IsEmpty)
        {
            goodsBySlot[index] = null;
            RefreshSlots();
            return true;
        }
        // Goods 在别人那边代表「这一格的东西」，整格拿走时我们这边也清掉这一格。
        int removed = inventory.RemoveAt(index, slot.count);
        if (removed <= 0) return false;
        goodsBySlot[index] = null;
        RefreshSlots();
        return true;
    }

    public override bool RemoveOne(Goods goods)
    {
        if (goods == null || inventory == null) return false;
        int index = IndexOf(goods);
        if (index < 0) return false;
        if (inventory.Slots[index].IsEmpty) return false;
        return inventory.RemoveAt(index, 1) > 0;
    }

    public override void Select(int index)
    {
        if (inventory == null || index < 0 || index >= slotIndexes.Count) return;
        inventory.Select(slotIndexes[index]);
    }

    private int IndexOf(Goods goods)
    {
        if (goods == null) return -1;
        for (int i = 0; i < goodsBySlot.Length; i++)
            if (ReferenceEquals(goodsBySlot[i], goods)) return i;
        return -1;
    }

    private static bool TryToItem(CflItemType type, out Item item)
    {
        switch (type)
        {
            case CflItemType.Matchbox: item = Item.Matches; return true;
            case CflItemType.Candle: item = Item.Candle; return true;
            case CflItemType.EmptyBottle: item = Item.Bottle; return true;
            case CflItemType.Knife: item = Item.Knife; return true;
            case CflItemType.Newspaper: item = Item.Document; return true;
            default: item = default; return false;
        }
    }

    private static bool TryToType(Item item, out CflItemType type)
    {
        switch (item)
        {
            case Item.Matches: type = CflItemType.Matchbox; return true;
            case Item.Candle: type = CflItemType.Candle; return true;
            case Item.Bottle: type = CflItemType.EmptyBottle; return true;
            case Item.Knife: type = CflItemType.Knife; return true;
            case Item.Document: type = CflItemType.Newspaper; return true;
            default: type = CflItemType.None; return false;
        }
    }

    private static int AmountOf(Goods goods)
    {
        return goods.item == Item.Matches ? Mathf.Max(1, goods.matches) : 1;
    }
}
