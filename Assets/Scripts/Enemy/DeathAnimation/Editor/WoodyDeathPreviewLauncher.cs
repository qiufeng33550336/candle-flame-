#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>
/// 一键预览入口。
/// 菜单：Tools/CFL/Death Animation/播放死亡动画预览 (Enter Play Mode)
///
/// 流程：设置一个 SessionState 标记 → 进入 Play 模式 → 在 Play 场景里临时补
/// 相机 / 地面 / 灯光（只在缺的时候）→ 挂上 WoodyDeathPreview 自动播放。
/// 临时物体只存在于本次 Play，退出后自动消失，不会修改场景文件。
/// </summary>
[InitializeOnLoad]
public static class WoodyDeathPreviewLauncher
{
    private const string PendingKey = "CFL.WoodyDeathPreview.Pending";
    private const string PrefabPath =
        "Assets/Scripts/Enemy/DeathAnimation/Resources/WoodyDeathSequence.prefab";

    static WoodyDeathPreviewLauncher()
    {
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
    }

    [MenuItem("Tools/CFL/Death Animation/播放死亡动画预览 (Enter Play Mode)", false, 20)]
    public static void Preview()
    {
        // 已经在 Play：直接在当前相机上再放一遍
        if (EditorApplication.isPlaying)
        {
            WoodyDeathSequence.Spawn(Camera.main);
            return;
        }

        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null)
        {
            Debug.LogError("[WoodyDeathPreview] 找不到预制体：" + PrefabPath +
                           "\n先执行 Tools/CFL/Death Animation/Rebuild Woody Death Sequence Prefab。");
            return;
        }

        SessionState.SetBool(PendingKey, true);
        EditorApplication.EnterPlaymode();
    }

    [MenuItem("Tools/CFL/Death Animation/选中 WoodyDeathSequence 预制体", false, 21)]
    public static void SelectPrefab()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null)
        {
            Debug.LogError("[WoodyDeathPreview] 找不到预制体：" + PrefabPath +
                           "\n先执行 Tools/CFL/Death Animation/Rebuild Woody Death Sequence Prefab。");
            return;
        }

        Selection.activeObject = prefab;
        EditorGUIUtility.PingObject(prefab);
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredPlayMode) return;
        if (!SessionState.GetBool(PendingKey, false)) return;

        SessionState.SetBool(PendingKey, false);
        SetupPreview();
    }

    private static void SetupPreview()
    {
        Camera cam = Camera.main;
        if (cam == null)
            cam = CreatePreviewCamera();

        EnsureGround(cam);
        EnsureLight();

        var driver = new GameObject("__WoodyDeathPreview");
        driver.AddComponent<WoodyDeathPreview>();

        Debug.Log("[WoodyDeathPreview] 预览开始：Woody 会冲到镜头前、抓住你、把镜头砸倒。退出 Play 模式即可结束。");
    }

    private static Camera CreatePreviewCamera()
    {
        var camGo = new GameObject("Preview Main Camera");
        camGo.tag = "MainCamera";
        camGo.transform.position = new Vector3(0f, 34f, 0f);
        camGo.transform.rotation = Quaternion.identity;

        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 60f;
        cam.nearClipPlane = 0.3f;
        cam.farClipPlane = 4500f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.03f, 0.04f, 0.07f);

        if (Object.FindObjectOfType<AudioListener>() == null)
            camGo.AddComponent<AudioListener>();

        return cam;
    }

    private static void EnsureGround(Camera cam)
    {
        // 场景里已经有能站的地面就不管
        Vector3 origin = cam.transform.position + Vector3.up * 1f;
        if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 100000f, ~0, QueryTriggerInteraction.Ignore))
        {
            bool hitPlayer = hit.transform == cam.transform.root || hit.transform.IsChildOf(cam.transform.root);
            if (!hitPlayer) return;
        }

        // 没有地面：在相机脚下 34 单位处铺一块临时地面（和项目里的眼高一致）
        float groundY = cam.transform.position.y - 34f;
        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Preview Ground";
        ground.transform.position = new Vector3(cam.transform.position.x, groundY, cam.transform.position.z);
        ground.transform.localScale = new Vector3(80f, 1f, 80f);

        var renderer = ground.GetComponent<Renderer>();
        if (renderer != null)
        {
            var material = new Material(Shader.Find("Standard"))
            {
                color = new Color(0.28f, 0.26f, 0.24f)
            };
            renderer.sharedMaterial = material;
        }
    }

    private static void EnsureLight()
    {
        if (Object.FindObjectsOfType<Light>().Length > 0) return;

        var lightGo = new GameObject("Preview Directional Light");
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1f;
        light.shadows = LightShadows.Soft;
        lightGo.transform.rotation = Quaternion.Euler(50f, -35f, 0f);
    }
}
#endif