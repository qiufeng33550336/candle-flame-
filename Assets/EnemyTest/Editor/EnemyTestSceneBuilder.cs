#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 一键生成「敌人系统测试场景」Assets/Scenes/EnemyTestScene.unity。
/// 菜单：Tools/CFL/Build Enemy Test Scene
/// 也可在命令行批处理里调用：-executeMethod EnemyTestSceneBuilder.BuildFromCommandLine
/// 本脚本只读取 Assets/Scripts/Enemy 里的组件并挂到场景物体上，不修改任何 Enemy 代码。
/// </summary>
public static class EnemyTestSceneBuilder
{
    private const string ScenePath = "Assets/Scenes/EnemyTestScene.unity";
    private const string DollFbxPath = "Assets/模型资源/人偶/正常的/Woody (1).fbx";
    private const string FastClipPath = "Assets/EnemyTest/Audio/enemy_fast_click.wav";
    private const string LowClipPath = "Assets/EnemyTest/Audio/enemy_low_click.wav";
    private const string MatPath = "Assets/EnemyTest/Materials/EnemyTest_Floor.mat";
    private const string WallMatPath = "Assets/EnemyTest/Materials/EnemyTest_Wall.mat";

    [MenuItem("Tools/CFL/Build Enemy Test Scene")]
    public static void Build()
    {
        AssetDatabase.Refresh();

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // 光照：夜晚氛围 + 微弱方向光，方便观察
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.16f, 0.17f, 0.22f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.02f, 0.02f, 0.04f);
        RenderSettings.fogStartDistance = 2000f;
        RenderSettings.fogEndDistance = 4500f;

        var dirLightGo = new GameObject("Directional Light");
        var dirLight = dirLightGo.AddComponent<Light>();
        dirLight.type = LightType.Directional;
        dirLight.color = new Color(0.55f, 0.62f, 0.85f);
        dirLight.intensity = 0.45f;
        dirLight.shadows = LightShadows.Soft;
        dirLightGo.transform.rotation = Quaternion.Euler(48f, -30f, 0f);

        // 地面（测试场地 2400 x 2400，玩家与敌人都在这块地上活动）
        Material floorMat = GetOrCreateMaterial(MatPath, new Color(0.22f, 0.22f, 0.25f), 0.05f);
        var ground = CreateBox("TestGround", new Vector3(0f, -2f, 0f), new Vector3(4000f, 4f, 4000f), floorMat);

        // 参考标记：说明地面尺寸与测试布局（不参与逻辑）
        CreateMarker("Marker_Center", new Vector3(0f, 0.2f, 0f), "中心点");

        // ============ 玩家 ============
        // 复用 SampleScene 里已经配好的 Player 结构：手动装配，与 SampleScene 字段一致
        var player = new GameObject("Player");
        player.tag = "Player";
        player.transform.position = new Vector3(0f, 0f, 0f);
        player.transform.rotation = Quaternion.Euler(0f, 0f, 0f); // 面向 +Z，敌人初始在正前方 600 处

        var controller = player.AddComponent<CharacterController>();
        controller.height = 50f;
        controller.radius = 12.5f;
        controller.center = new Vector3(0f, 25f, 0f);
        controller.slopeLimit = 45f;
        controller.stepOffset = 5f;
        controller.skinWidth = 1.25f;
        controller.minMoveDistance = 0f;

        // 简化的玩家胶囊视觉（放在 Camera 下，避免挡住射线/遮挡检测）
        var capsule = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        capsule.name = "Capsule (Visual)";
        Object.DestroyImmediate(capsule.GetComponent<Collider>());
        capsule.transform.SetParent(player.transform, false);
        capsule.transform.localPosition = new Vector3(0f, 24f, 0f);
        capsule.transform.localScale = new Vector3(25f, 25f, 25f);

        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        camGo.transform.SetParent(player.transform, false);
        camGo.transform.localPosition = new Vector3(0f, 34f, 0f); // 接近人眼高度（Player 根在脚底 y=0）
        camGo.transform.localRotation = Quaternion.identity;
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 60f;
        cam.nearClipPlane = 0.3f;
        cam.farClipPlane = 4500f;
        cam.clearFlags = CameraClearFlags.Skybox;
        camGo.AddComponent<AudioListener>();

        SetupPlayerScripts(player, camGo.transform);

        // ============ 敌人 ============
        var enemyRoot = new GameObject("Enemy");
        enemyRoot.transform.position = new Vector3(0f, 0f, 600f);
        enemyRoot.transform.rotation = Quaternion.Euler(0f, 180f, 0f); // 面向玩家

        // 碰撞/角色控制器（Enemy_Move 支持 CharacterController；用它处理地面与重力）
        var enemyController = enemyRoot.AddComponent<CharacterController>();
        enemyController.height = 50f;
        enemyController.radius = 12.5f;
        enemyController.center = new Vector3(0f, 25f, 0f);
        enemyController.slopeLimit = 45f;
        enemyController.stepOffset = 5f;
        enemyController.skinWidth = 1.25f;
        enemyController.minMoveDistance = 0f;

        // 敌人音源（Enemy_Move.SetupAudio 也会自动配置，这里先挂上并填好参数）
        var enemyAudio = enemyRoot.AddComponent<AudioSource>();
        enemyAudio.playOnAwake = false;
        enemyAudio.spatialBlend = 1f;   // 3D 音源：近大远小
        enemyAudio.rolloffMode = AudioRolloffMode.Linear;
        enemyAudio.minDistance = 60f;
        enemyAudio.maxDistance = 1400f;

        var enemy = enemyRoot.AddComponent<Enemy_>();
        var enemyMove = enemyRoot.AddComponent<Enemy_Move>();
        var moveState = enemyRoot.AddComponent<MoveState>();
        var stayState = enemyRoot.AddComponent<StayState>();
        var enemyAnim = enemyRoot.AddComponent<Enemy_Animation>();

        // 模型：Woody 人偶 FBX（正常的/Woody (1).fbx，怪物也用它）
        var dollPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DollFbxPath);
        GameObject dollInstance = null;
        if (dollPrefab != null)
        {
            dollInstance = (GameObject)PrefabUtility.InstantiatePrefab(dollPrefab, enemyRoot.transform);
            dollInstance.name = "DollModel";
            // Woody 原模型高约 1.83 单位（按真人比例做的模型），场景放大：x28 => 约 51 单位高，和玩家胶囊（50）一致
            dollInstance.transform.localPosition = Vector3.zero;
            dollInstance.transform.localRotation = Quaternion.identity;
            dollInstance.transform.localScale = Vector3.one * 28f;
        }
        else
        {
            Debug.LogWarning("[EnemyTestSceneBuilder] 找不到人偶 FBX：" + DollFbxPath + "，将用胶囊代替模型。");
            var visual = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            visual.name = "DollModel (Fallback)";
            Object.DestroyImmediate(visual.GetComponent<Collider>());
            visual.transform.SetParent(enemyRoot.transform, false);
            visual.transform.localPosition = new Vector3(0f, 30f, 0f);
            visual.transform.localScale = new Vector3(20f, 25f, 20f);
        }

        // 给敌人加一个带 Head 名字的子物体兜底？不需要：Enemy_Animation 会从 SkinnedMeshRenderer.bones 里找 mixamorig:Head

        // ============ 遮挡墙（用于测试 checkOcclusion） ============
        Material wallMat = GetOrCreateMaterial(WallMatPath, new Color(0.45f, 0.32f, 0.24f), 0.1f);
        var wall = CreateBox("OcclusionWall", new Vector3(0f, 40f, 700f), new Vector3(600f, 80f, 20f), wallMat);

        // ============ 测试 HUD ============
        var hudGo = new GameObject("EnemyTestHUD");
        var hud = hudGo.AddComponent<EnemyTestHUD>();
        hud.fontSize = 18;

        // 配置序列化字段（SerializeField 私有字段用 SerializedObject 写）
        ConfigureEnemy(enemy, enemyMove, enemyAnim, enemyAudio, moveState, stayState, player.transform, enemyController, FastClipPath, LowClipPath);
        ConfigurePlayerScripts(player, camGo.transform);

        EditorSceneManager.MarkSceneDirty(scene);
        Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
        EditorSceneManager.SaveScene(scene, ScenePath);

        // 把测试场景加入 Build Settings（排第一，方便直接 Build & Run）
        AddSceneToBuildSettings(ScenePath);

        Debug.Log("[EnemyTestSceneBuilder] 已生成测试场景：" + ScenePath);
    }

    /// <summary>命令行入口：Unity -batchmode -quit -projectPath ... -executeMethod EnemyTestSceneBuilder.BuildFromCommandLine</summary>
    public static void BuildFromCommandLine()
    {
        try
        {
            Build();
            EditorApplication.Exit(0);
        }
        catch (System.Exception e)
        {
            Debug.LogError("[EnemyTestSceneBuilder] 生成失败：" + e);
            EditorApplication.Exit(1);
        }
    }

    private static void SetupPlayerScripts(GameObject player, Transform cameraTransform)
    {
        player.AddComponent<PlayerLook>();
        player.AddComponent<PlayerMotor>();
        player.AddComponent<PlayerStamina>();
        player.AddComponent<StaminaHUD>();
        player.AddComponent<PlayerInteraction>();
        player.AddComponent<InteractionPromptUI>();
        player.AddComponent<PlayerHandLight>();
    }

    private static void ConfigurePlayerScripts(GameObject player, Transform cameraTransform)
    {
        var actions = AssetDatabase.LoadAssetAtPath<UnityEngine.InputSystem.InputActionAsset>("Assets/Input/PlayerControls.inputactions");

        SetObjectRef(player.GetComponent<PlayerLook>(), "inputActions", actions);
        SetObjectRef(player.GetComponent<PlayerLook>(), "cameraTransform", cameraTransform);
        SetFloat(player.GetComponent<PlayerLook>(), "mouseSensitivity", 0.1f);
        SetFloat(player.GetComponent<PlayerLook>(), "stickSensitivity", 160f);
        SetFloat(player.GetComponent<PlayerLook>(), "minPitch", -80f);
        SetFloat(player.GetComponent<PlayerLook>(), "maxPitch", 80f);

        SetObjectRef(player.GetComponent<PlayerMotor>(), "inputActions", actions);
        SetFloat(player.GetComponent<PlayerMotor>(), "walkSpeed", 60f);
        SetFloat(player.GetComponent<PlayerMotor>(), "sprintSpeed", 120f);
        SetFloat(player.GetComponent<PlayerMotor>(), "gravity", -290f);

        SetObjectRef(player.GetComponent<StaminaHUD>(), "stamina", player.GetComponent<PlayerStamina>());
        SetObjectRef(player.GetComponent<PlayerInteraction>(), "inputActions", actions);
        SetObjectRef(player.GetComponent<PlayerInteraction>(), "viewTransform", cameraTransform);
        SetFloat(player.GetComponent<PlayerInteraction>(), "maxInteractionDistance", 80f);

        SetFloat(player.GetComponent<PlayerHandLight>(), "intensity", 2f);
        SetFloat(player.GetComponent<PlayerHandLight>(), "range", 250f);
        SetBool(player.GetComponent<PlayerHandLight>(), "lit", true);
        SetBool(player.GetComponent<PlayerHandLight>(), "castShadows", false);
    }

    private static void ConfigureEnemy(Enemy_ enemy, Enemy_Move move, Enemy_Animation anim, AudioSource audioSource,
        MoveState moveState, StayState stayState, Transform player, CharacterController controller,
        string fastClipPath, string lowClipPath)
    {
        // Enemy_
        SetFloat(enemy, "disThrehold_squ", 400f * 400f);      // 200 单位为界 => 40000
        SetObjectRef(enemy, "target", player.gameObject);
        SetObjectRef(enemy, "enemyMove", move);
        SetObjectRef(enemy, "moveState", moveState);
        SetObjectRef(enemy, "stayState", stayState);

        // Enemy_Move
        SetObjectRef(move, "target", player);
        SetObjectRef(move, "controller", controller);
        SetObjectRef(move, "moveAudioSource", audioSource);
        SetFloat(move, "fastSpeed", 90f);
        SetFloat(move, "lowSpeed", 60f);
        SetFloat(move, "accelerateTime", 2f);
        SetFloat(move, "decelerateTime", 1f);
        SetFloat(move, "stopDistance", 30f);
        SetFloat(move, "gravity", -290f);
        SetFloat(move, "bodyTurnSpeed", 180f);
        SetFloat(move, "viewMaxDistance", 1500f);
        SetBool(move, "checkOcclusion", true);
        SetFloat(move, "viewPointHeight", 25f);
        SetObjectRef(move, "fastStepClip", AssetDatabase.LoadAssetAtPath<AudioClip>(fastClipPath));
        SetObjectRef(move, "lowStepClip", AssetDatabase.LoadAssetAtPath<AudioClip>(lowClipPath));
        SetFloat(move, "stepInterval", 0.5f);
        SetVector2(move, "stepPitchRange", new Vector2(0.92f, 1.08f));
        SetFloat(move, "soundMinDistance", 60f);
        SetFloat(move, "soundMaxDistance", 1400f);

        // Enemy_Animation
        // headTransform 留空，让脚本按 SkinnedMeshRenderer 骨骼名自动找 mixamorig:Head
        SetObjectRef(anim, "target", player);
        SetFloat(anim, "headTurnSpeed", 45f);
        SetFloat(anim, "headResetSpeed", 120f);
        SetFloat(anim, "maxHeadYaw", 75f);
        SetFloat(anim, "maxHeadPitch", 25f);
    }

    private static Material GetOrCreateMaterial(string path, Color color, float smoothness)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            mat = new Material(Shader.Find("Standard"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.color = color;
        mat.SetFloat("_Glossiness", smoothness);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static GameObject CreateBox(string name, Vector3 center, Vector3 size, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.position = center;
        go.transform.localScale = size;
        var renderer = go.GetComponent<Renderer>();
        if (renderer != null && mat != null) renderer.sharedMaterial = mat;
        return go;
    }

    private static void CreateMarker(string name, Vector3 pos, string label)
    {
        // 用空物体做位置标记，名字带说明
        var go = new GameObject(name + "_" + label);
        go.transform.position = pos;
    }

    private static void AddSceneToBuildSettings(string scenePath)
    {
        var scenes = EditorBuildSettings.scenes;
        foreach (var s in scenes)
        {
            if (s.path == scenePath) return;
        }
        var list = new System.Collections.Generic.List<EditorBuildSettingsScene>();
        list.Add(new EditorBuildSettingsScene(scenePath, true));
        list.AddRange(scenes);
        EditorBuildSettings.scenes = list.ToArray();
    }

    // ---------- SerializedObject 工具 ----------
    private static SerializedProperty Find(UnityEngine.Object obj, string fieldName)
    {
        var so = new SerializedObject(obj);
        var p = so.FindProperty(fieldName);
        if (p == null) Debug.LogWarning($"[EnemyTestSceneBuilder] {obj.GetType().Name} 上找不到序列化字段 {fieldName}");
        return p;
    }

    private static void SetFloat(UnityEngine.Object obj, string fieldName, float value)
    {
        var so = new SerializedObject(obj);
        var p = so.FindProperty(fieldName);
        if (p == null) { Debug.LogWarning($"[EnemyTestSceneBuilder] {obj.GetType().Name}.{fieldName} 不存在"); return; }
        p.floatValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetBool(UnityEngine.Object obj, string fieldName, bool value)
    {
        var so = new SerializedObject(obj);
        var p = so.FindProperty(fieldName);
        if (p == null) { Debug.LogWarning($"[EnemyTestSceneBuilder] {obj.GetType().Name}.{fieldName} 不存在"); return; }
        p.boolValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetVector2(UnityEngine.Object obj, string fieldName, Vector2 value)
    {
        var so = new SerializedObject(obj);
        var p = so.FindProperty(fieldName);
        if (p == null) { Debug.LogWarning($"[EnemyTestSceneBuilder] {obj.GetType().Name}.{fieldName} 不存在"); return; }
        p.vector2Value = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetObjectRef(UnityEngine.Object obj, string fieldName, UnityEngine.Object value)
    {
        var so = new SerializedObject(obj);
        var p = so.FindProperty(fieldName);
        if (p == null) { Debug.LogWarning($"[EnemyTestSceneBuilder] {obj.GetType().Name}.{fieldName} 不存在"); return; }
        p.objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
#endif
