#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 开发用的一键装配菜单：把 Player 上缺的组件配齐。
/// 只动场景里的 Player，不改别的物体。
/// </summary>
public static class CFLPlayerSetup
{
    private const string ActionsPath = "Assets/Input/PlayerControls.inputactions";

    [MenuItem("CFL/Setup Player (添加移动与视角)")]
    [MenuItem("Tools/CFL/Setup Player (添加移动与视角)")]
    public static void SetupPlayer()
    {
        var scene = EditorSceneManager.GetActiveScene();
        // 按 Tag 找，不按名字——玩家对象改名也不影响
        var player = GameObject.FindGameObjectWithTag("Player");
        if (player == null)
        {
            Debug.LogError("CFL Setup：当前场景里找不到 Tag 为 Player 的物体。");
            return;
        }

        var capsule = player.transform.Find("Capsule");

        // Capsule 只是占位显示，碰撞交给 CharacterController。
        // 留着子物体的 CapsuleCollider 会挡住自己，角色一步都走不动。
        if (capsule != null)
        {
            var visualCollider = capsule.GetComponent<Collider>();
            if (visualCollider != null && visualCollider.enabled)
            {
                visualCollider.enabled = false;
                Debug.Log("CFL Setup：已禁用 Capsule 子物体的 Collider（碰撞改由 CharacterController 负责）。");
            }
        }

        var controller = player.GetComponent<CharacterController>();
        if (controller == null)
            controller = Undo.AddComponent<CharacterController>(player);

        // 场景是放大过的，CharacterController 默认的 2/0.5 太小了；按 Capsule 的实际尺寸配
        if (capsule != null)
        {
            var capsuleRenderer = capsule.GetComponent<Renderer>();
            if (capsuleRenderer != null)
            {
                var bounds = capsuleRenderer.bounds;
                controller.height = Mathf.Max(0.01f, bounds.size.y);
                controller.radius = Mathf.Max(0.01f, Mathf.Min(bounds.extents.x, controller.height * 0.5f));
                controller.center = player.transform.InverseTransformPoint(bounds.center);
                controller.skinWidth = controller.radius * 0.1f;
                controller.stepOffset = controller.height * 0.1f;
                controller.slopeLimit = 45f;
                controller.minMoveDistance = 0f;
            }
        }
        EditorUtility.SetDirty(controller);

        var actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(ActionsPath);
        if (actions == null)
        {
            Debug.LogError("CFL Setup：找不到 " + ActionsPath);
            return;
        }

        var motor = player.GetComponent<PlayerMotor>();
        if (motor == null)
            motor = Undo.AddComponent<PlayerMotor>(player);

        var motorSo = new SerializedObject(motor);
        motorSo.FindProperty("inputActions").objectReferenceValue = actions;
        motorSo.ApplyModifiedProperties();

        var look = player.GetComponent<PlayerLook>();
        if (look == null)
            look = Undo.AddComponent<PlayerLook>(player);

        var camera = player.GetComponentInChildren<Camera>(true);
        var lookSo = new SerializedObject(look);
        lookSo.FindProperty("inputActions").objectReferenceValue = actions;
        if (camera != null)
            lookSo.FindProperty("cameraTransform").objectReferenceValue = camera.transform;
        lookSo.ApplyModifiedProperties();

        // 体力 + 屏幕中心的体力圆
        var stamina = player.GetComponent<PlayerStamina>();
        if (stamina == null)
            stamina = Undo.AddComponent<PlayerStamina>(player);

        var hud = player.GetComponent<StaminaHUD>();
        if (hud == null)
            hud = Undo.AddComponent<StaminaHUD>(player);

        var hudSo = new SerializedObject(hud);
        hudSo.FindProperty("stamina").objectReferenceValue = stamina;
        hudSo.ApplyModifiedProperties();

        // 交互 + 屏幕下方的「按 F 交互」提示
        var interaction = player.GetComponent<PlayerInteraction>();
        if (interaction == null)
            interaction = Undo.AddComponent<PlayerInteraction>(player);

        var interactionSo = new SerializedObject(interaction);
        interactionSo.FindProperty("inputActions").objectReferenceValue = actions;
        if (camera != null)
            interactionSo.FindProperty("viewTransform").objectReferenceValue = camera.transform;
        interactionSo.ApplyModifiedProperties();

        if (player.GetComponent<InteractionPromptUI>() == null)
            Undo.AddComponent<InteractionPromptUI>(player);

        // 五格快捷栏 + 接 InteractionController 的 InventoryPort 适配器（不再加 PlayerItemController）
        ConfigureInventoryBridge(player);

        EditorUtility.SetDirty(player);
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = player;

        Debug.Log("CFL Setup：Player 已配好 —— CharacterController / PlayerMotor / PlayerLook / PlayerStamina / StaminaHUD / PlayerInteraction / InteractionPromptUI / Inventory / HotbarUI / CflInventoryAdapter 都加上了。记得 Ctrl+S 保存场景。");
    }

    /// <summary>只给当前场景的 Player 挂五格物品栏，并把它的 Inventory 接到 InteractionController 的 InventoryPort 上。</summary>
    [MenuItem("CFL/Setup Inventory Bridge (五格物品栏接火柴)")]
    public static void SetupInventoryBridge()
    {
        var player = GameObject.FindGameObjectWithTag("Player");
        if (player == null)
        {
            Debug.LogError("CFL Setup：当前场景里找不到 Tag 为 Player 的物体。");
            return;
        }

        ConfigureInventoryBridge(player);
        var scene = EditorSceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = player;
        Debug.Log("CFL Setup：Player 已加好 Inventory / HotbarUI / CflInventoryAdapter，InteractionController.bag 已指到适配器。记得 Ctrl+S 保存场景。");
    }

    private static void ConfigureInventoryBridge(GameObject player)
    {
        var inventory = player.GetComponent<Inventory>();
        if (inventory == null)
            inventory = Undo.AddComponent<Inventory>(player);

        var hotbar = player.GetComponent<HotbarUI>();
        if (hotbar == null)
            hotbar = Undo.AddComponent<HotbarUI>(player);

        var adapter = player.GetComponent<CflInventoryAdapter>();
        if (adapter == null)
            adapter = Undo.AddComponent<CflInventoryAdapter>(player);

        var controller = player.GetComponent<CandleFlame.Interactions.InteractionController>();
        var adapterSo = new SerializedObject(adapter);
        adapterSo.FindProperty("inventory").objectReferenceValue = inventory;
        adapterSo.FindProperty("controller").objectReferenceValue = controller;
        adapterSo.ApplyModifiedProperties();

        var hotbarSo = new SerializedObject(hotbar);
        hotbarSo.FindProperty("inventory").objectReferenceValue = inventory;
        hotbarSo.FindProperty("matchState").objectReferenceValue = adapter;
        hotbarSo.ApplyModifiedProperties();

        if (controller != null)
        {
            var controllerSo = new SerializedObject(controller);
            controllerSo.FindProperty("bag").objectReferenceValue = adapter;
            controllerSo.ApplyModifiedProperties();
        }

        Undo.RecordObject(hotbar, "Setup CFL Inventory Bridge");
        Undo.RecordObject(adapter, "Setup CFL Inventory Bridge");
        EditorUtility.SetDirty(hotbar);
        EditorUtility.SetDirty(adapter);
        EditorUtility.SetDirty(inventory);
    }
}
#endif
