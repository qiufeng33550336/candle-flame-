using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 玩家的快捷栏输入：数字键 / 滚轮切格；没对可交互物时左键用道具。
/// 选中火柴盒时左键划一根；点燃的火柴在 30 秒内切到别的格也不会掉，相当于换到另一只手拿着。
/// 蜡烛等可点燃物以后用 HasLitMatch / ConsumeLitMatch 来判断能不能被手里的火柴点着。
/// </summary>
[DefaultExecutionOrder(100)]
[RequireComponent(typeof(Inventory))]
[RequireComponent(typeof(PlayerInteraction))]
public class PlayerItemController : MonoBehaviour
{
    [Header("引用")]
    [InspectorName("物品栏")]
    [SerializeField] private Inventory inventory;

    [InspectorName("交互组件")]
    [SerializeField] private PlayerInteraction interaction;

    [InspectorName("输入资产")]
    [Tooltip("留空会从同一个物体上的 PlayerMotor 拿，一般不用手动拖。")]
    [SerializeField] private InputActionAsset inputActions;

    [Header("火柴")]
    [InspectorName("划燃后持续时间（秒）")]
    [Tooltip("策划案写的是 30 秒。")]
    [Min(1f)]
    [SerializeField] private float litMatchDuration = 30f;

    [Header("开局")]
    [InspectorName("开局手里已有一支点燃的火柴")]
    [Tooltip("这根是开局送的，不扣火柴盒里的十根；需要当前格是火柴盒。")]
    [SerializeField] private bool startWithLitMatch = true;

    /// <summary>手里正在发光的光源变了（当前是点燃的火柴；以后加蜡烛也走这个事件）。</summary>
    public event Action ActiveLightSourceChanged;

    /// <summary>左键使用了某个道具。空瓶、菜刀等具体效果以后订阅这里。</summary>
    public event Action<CflItemType> ItemUsed;

    private InputAction[] hotbarActions;
    private InputAction scrollAction;
    private InputAction useAction;

    private float litMatchRemaining;
    private int litMatchSlot = -1;

    public bool HasLitMatch => litMatchRemaining > 0f;
    public float LitMatchRemaining => litMatchRemaining;
    public float LitMatchDuration => litMatchDuration;
    public int LitMatchSlotIndex => HasLitMatch ? litMatchSlot : -1;

    /// <summary>当前手里生效的光源种类；点燃的火柴即使切到别的格也继续生效，相当于换手拿着。</summary>
    public CflLightKind ActiveLightKind => HasLitMatch ? CflLightKind.Match : CflLightKind.None;

    /// <summary>手上有没有启用的光源道具。PlayerHandLight 只认这个口，别直接判断某个道具有没有火。</summary>
    public bool HasActiveLightSource => ActiveLightKind != CflLightKind.None;

    public PlayerInteraction Interaction => interaction;

    private void Awake()
    {
        if (inventory == null) inventory = GetComponent<Inventory>();
        if (interaction == null) interaction = GetComponent<PlayerInteraction>();

        if (inputActions == null)
        {
            var motor = GetComponent<PlayerMotor>();
            if (motor != null) inputActions = motor.InputActions;
        }

        if (inputActions == null)
        {
            Debug.LogError("PlayerItemController：没有输入资产（PlayerControls.inputactions）。", this);
            enabled = false;
            return;
        }

        var gameplay = inputActions.FindActionMap("Gameplay", true);
        hotbarActions = new InputAction[Inventory.SlotCount];
        for (int i = 0; i < Inventory.SlotCount; i++)
            hotbarActions[i] = gameplay.FindAction("Hotbar" + (i + 1), true);

        scrollAction = gameplay.FindAction("HotbarScroll", true);
        useAction = gameplay.FindAction("ItemUse", true);

        BeginInitialLitMatch();
    }

    private void OnEnable()
    {
        if (hotbarActions == null) return;

        for (int i = 0; i < hotbarActions.Length; i++) hotbarActions[i].Enable();
        scrollAction.Enable();
        useAction.Enable();
    }

    private void OnDisable()
    {
        if (hotbarActions != null)
        {
            for (int i = 0; i < hotbarActions.Length; i++) hotbarActions[i].Disable();
            scrollAction.Disable();
            useAction.Disable();
        }

        ConsumeLitMatch();
    }

    private void Update()
    {
        if (inventory == null || hotbarActions == null) return;

        // 点燃的火柴在 30 秒内一直算“拿着”：切到别的格不熄灭，相当于换到另一只手。
        TickLitMatch();

        if (PlayerInteraction.InteractionLocked) return;

        HandleSelection();

        bool hasInteractable = interaction != null && interaction.isActiveAndEnabled && interaction.CurrentInteractable != null;
        if (hasInteractable) return;

        if (useAction.WasPerformedThisFrame())
        {
            InputDeviceTracker.Notify(useAction);
            UseSelectedItem();
        }
    }

    private void HandleSelection()
    {
        for (int i = 0; i < hotbarActions.Length; i++)
        {
            if (!hotbarActions[i].WasPerformedThisFrame()) continue;

            InputDeviceTracker.Notify(hotbarActions[i]);
            inventory.Select(i);
            return;
        }

        if (!scrollAction.WasPerformedThisFrame()) return;

        float scrollY = scrollAction.ReadValue<Vector2>().y;
        InputDeviceTracker.Notify(scrollAction);

        // 和 Minecraft 一样：滚轮向上往左一格，向下往右一格。
        if (scrollY > 0.01f) inventory.Cycle(-1);
        else if (scrollY < -0.01f) inventory.Cycle(1);
    }

    /// <summary>左键使用当前选中格的物品。物品栏自己不认识道具效果，要做的动作在这里分派。</summary>
    public void UseSelectedItem()
    {
        InventorySlot slot = inventory.SelectedSlot;
        if (slot.IsEmpty) return;

        switch (slot.type)
        {
            case CflItemType.Matchbox:
                StrikeMatch();
                break;
            default:
                // 空瓶投掷、菜刀挥砍等先留给以后的玩法脚本订阅；这里不假装已经有效果。
                ItemUsed?.Invoke(slot.type);
                break;
        }
    }

    private void StrikeMatch()
    {
        if (litMatchRemaining > 0f) return;

        InventorySlot slot = inventory.SelectedSlot;
        if (slot.IsEmpty || slot.type != CflItemType.Matchbox) return;

        int index = inventory.SelectedIndex;
        if (inventory.RemoveAt(index, 1) <= 0) return;

        litMatchSlot = index;
        litMatchRemaining = litMatchDuration;
        ActiveLightSourceChanged?.Invoke();
        ItemUsed?.Invoke(CflItemType.Matchbox);
    }

    private void BeginInitialLitMatch()
    {
        if (!startWithLitMatch || litMatchRemaining > 0f) return;

        int index = inventory.SelectedIndex;
        if (inventory.Slots[index].IsEmpty || inventory.Slots[index].type != CflItemType.Matchbox)
        {
            index = -1;
            for (int i = 0; i < Inventory.SlotCount; i++)
            {
                if (inventory.Slots[i].IsEmpty || inventory.Slots[i].type != CflItemType.Matchbox) continue;
                index = i;
                break;
            }
        }

        if (index < 0) return;

        if (index != inventory.SelectedIndex) inventory.Select(index);
        litMatchSlot = index;
        litMatchRemaining = litMatchDuration;
        ActiveLightSourceChanged?.Invoke();
    }

    private void TickLitMatch()
    {
        if (litMatchRemaining <= 0f) return;

        // 切物品不掐灭火柴；它只在持续时间走完后消失。
        litMatchRemaining -= Time.deltaTime;
        if (litMatchRemaining <= 0f) ConsumeLitMatch();
    }

    /// <summary>
    /// 手里的火柴点着了就返回 true，并把它灭掉（一根火柴只够点一次）。
    /// 以后蜡烛 / 烛台的交互脚本可以靠这个实现“手持点燃的火柴按 F 点燃”。
    /// </summary>
    public bool ConsumeLitMatch()
    {
        // 计时到点那帧 remaining 可能已经是负数了，所以用 slot 判断还有没有未收尾的火柴，
        // 不能再写 remaining <= 0 就 return，否则状态清不掉、点光源也收不到熄灭事件。
        if (litMatchSlot < 0) return false;

        litMatchRemaining = 0f;
        litMatchSlot = -1;
        ActiveLightSourceChanged?.Invoke();
        return true;
    }
}
