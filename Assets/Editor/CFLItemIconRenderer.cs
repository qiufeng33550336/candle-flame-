#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 物品栏图标快照：用工程里的真实模型在编辑器里渲染 256×256 PNG 到 Assets/Resources/ItemIcons/。
/// 火柴盒那张把火柴盒和火柴摆在一起拍。模型换了/要重出图：点菜单 CFL/Render Inventory Icons。
/// </summary>
public static class CFLItemIconRenderer
{
    private const string OutDir = "Assets/Resources/ItemIcons";
    private const int Size = 256;
    private const string RequestFile = "Temp/cfl_icon_render.request";

    private const string MatchBoxModel = "Assets/模型资源/火柴盒子/source/MatchBox.fbx";
    private const string MatchModel = "Assets/模型资源/火柴/source/Match.fbx";
    private const string BottleModel = "Assets/模型资源/瓶子/source/model/model/model.dae";
    private const string CandleModel = "Assets/模型资源/烛台/source/Antique Candle Holder.fbx";

    [InitializeOnLoadMethod]
    private static void OnScriptsReloaded()
    {
        if (File.Exists(RequestFile)) EditorApplication.delayCall += RenderFromRequest;
    }

    private static void RenderFromRequest()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!File.Exists(RequestFile)) return;
        File.Delete(RequestFile);
        RenderAll();
    }

    [MenuItem("Tools/CFL/Render Inventory Icons (物品图标快照)")]
    public static void RenderAll()
    {
        Directory.CreateDirectory(OutDir);

        var boxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MatchBoxModel);
        var matchPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MatchModel);
        if (boxPrefab != null && matchPrefab != null)
        {
            GameObject root = BuildMatchboxRoot(boxPrefab, matchPrefab);
            RenderRoot(root, "matchbox", 1.05f);
        }
        else
        {
            Debug.LogWarning("CFLItemIconRenderer：火柴/火柴盒模型没找到，跳过 matchbox。");
        }

        RenderSingle(BottleModel, "empty_bottle", Quaternion.identity, 0.9f,
            "Assets/模型资源/瓶子/source/model/model/textures/Wine_empty_albedo.jpg");
        RenderSingle(CandleModel, "candle", Quaternion.identity, 1.0f,
            "Assets/模型资源/烛台/textures/Candle_Holder_Base_color.png");

        AssetDatabase.Refresh();
        Debug.Log("CFLItemIconRenderer：图标已渲染到 " + OutDir + "（matchbox / empty_bottle / candle）");
    }

    private static void RenderSingle(string modelPath, string fileName, Quaternion rotation, float fill, string albedoPath = null)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
        if (prefab == null)
        {
            Debug.LogWarning("CFLItemIconRenderer：找不到模型 " + modelPath);
            return;
        }

        var root = new GameObject("CFLIconRoot_" + fileName);
        var model = Object.Instantiate(prefab);
        model.transform.SetParent(root.transform, false);
        ApplyAlbedo(model, albedoPath);
        CenterAt(root, model.transform);

        if (rotation != Quaternion.identity)
        {
            model.transform.rotation = rotation * model.transform.rotation;
            CenterAt(root, model.transform);
        }

        RenderRoot(root, fileName, fill);
    }

    private static GameObject BuildMatchboxRoot(GameObject boxPrefab, GameObject matchPrefab)
    {
        var root = new GameObject("CFLIconRoot_matchbox");
        var box = Object.Instantiate(boxPrefab);
        var match = Object.Instantiate(matchPrefab);
        box.transform.SetParent(root.transform, false);
        match.transform.SetParent(root.transform, false);
        CenterAt(root, box.transform);
        CenterAt(root, match.transform);

        Bounds boxBounds = CalcBounds(box);
        Bounds matchBounds = CalcBounds(match);

        // 火柴最长的一边先对齐到 X 轴，再斜着摆。
        Vector3 longestAxis = Vector3.right;
        if (matchBounds.size.y >= matchBounds.size.x && matchBounds.size.y >= matchBounds.size.z) longestAxis = Vector3.up;
        else if (matchBounds.size.z >= matchBounds.size.x && matchBounds.size.z >= matchBounds.size.y) longestAxis = Vector3.forward;

        match.transform.rotation = Quaternion.FromToRotation(longestAxis, Vector3.right) * match.transform.rotation;
        CenterAt(root, match.transform);
        matchBounds = CalcBounds(match);

        float boxSpan = Mathf.Max(boxBounds.size.x, boxBounds.size.z);
        float matchSpan = Mathf.Max(matchBounds.size.x, matchBounds.size.y, matchBounds.size.z);
        if (matchSpan > 0.0001f && boxSpan > 0.0001f)
            match.transform.localScale *= (boxSpan * 1.18f) / matchSpan;

        CenterAt(root, match.transform);
        match.transform.RotateAround(Vector3.zero, Vector3.forward, -18f);
        CenterAt(root, match.transform);

        // 摆在盒子上方，稍微压进去一点，像放上去的。
        Bounds placedBox = CalcBounds(box);
        Bounds placedMatch = CalcBounds(match);
        Vector3 offset = new Vector3(0f, placedBox.extents.y + placedMatch.extents.y * 0.55f, 0f);
        match.transform.position += offset;

        return root;
    }

    private static void ApplyAlbedo(GameObject model, string albedoPath)
    {
        if (string.IsNullOrEmpty(albedoPath)) return;

        Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath);
        if (albedo == null)
        {
            Debug.LogWarning("CFLItemIconRenderer：找不到贴图 " + albedoPath);
            return;
        }

        Shader shader = Shader.Find("Standard");
        if (shader == null) shader = Shader.Find("Diffuse");
        if (shader == null) return;

        var material = new Material(shader);
        material.mainTexture = albedo;
        material.color = Color.white;

        foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
        {
            Material[] mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++) mats[i] = material;
            r.sharedMaterials = mats;
        }
    }

    private static void CenterAt(GameObject root, Transform child)
    {
        Bounds b = CalcBounds(child.gameObject);
        child.position -= b.center;
    }

    private static Bounds CalcBounds(GameObject go)
    {
        Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
        bool has = false;
        Bounds bounds = new Bounds(Vector3.zero, Vector3.zero);
        foreach (Renderer r in renderers)
        {
            if (r == null) continue;
            if (!has) { bounds = r.bounds; has = true; }
            else bounds.Encapsulate(r.bounds);
        }
        if (!has) bounds = new Bounds(go.transform.position, Vector3.one);
        return bounds;
    }

    private static void RenderRoot(GameObject root, string fileName, float fill)
    {
        if (root == null) return;

        const float fov = 28f;
        Bounds bounds = CalcBounds(root);
        float radius = Mathf.Max(bounds.extents.magnitude, 0.0001f);

        var preview = new PreviewRenderUtility();
        try
        {
            preview.BeginStaticPreview(new Rect(0f, 0f, Size, Size));
            preview.cameraFieldOfView = fov;
            preview.camera.nearClipPlane = 0.001f;
            preview.camera.farClipPlane = 10000f;
            preview.camera.clearFlags = CameraClearFlags.SolidColor;
            preview.camera.backgroundColor = new Color(0f, 0f, 0f, 0f);

            // 3/4 视角，光从左上打过来，右边补一点冷光。
            Vector3 dir = new Vector3(0.48f, 0.34f, -1f).normalized;
            float distance = radius / Mathf.Sin(fov * 0.5f * Mathf.Deg2Rad) * (fill > 0f ? 1f / fill * 0.82f : 1.15f);
            Vector3 center = bounds.center;
            preview.camera.transform.position = center + dir * distance;
            preview.camera.transform.LookAt(center, Vector3.up);

            if (preview.lights != null)
            {
                if (preview.lights.Length > 0)
                {
                    Light key = preview.lights[0];
                    key.enabled = true;
                    key.color = Color.white;
                    key.intensity = 1.35f;
                    key.transform.rotation = Quaternion.Euler(32f, -35f, 0f);
                }
                if (preview.lights.Length > 1)
                {
                    Light fillLight = preview.lights[1];
                    fillLight.enabled = true;
                    fillLight.color = new Color(0.72f, 0.82f, 1f);
                    fillLight.intensity = 0.65f;
                    fillLight.transform.rotation = Quaternion.Euler(18f, 145f, 0f);
                }
            }

            preview.AddSingleGO(root);
            preview.Render(true);

            Texture2D result = preview.EndStaticPreview();
            if (result == null)
            {
                Debug.LogWarning("CFLItemIconRenderer：" + fileName + " 渲染结果为空。");
                return;
            }

            string path = Path.Combine(OutDir, fileName + ".png");
            File.WriteAllBytes(path, result.EncodeToPNG());
            Debug.Log("CFLItemIconRenderer：写了 " + path + "  bounds=" + bounds.size + " center=" + bounds.center);
        }
        finally
        {
            preview.Cleanup();
        }
    }
}
#endif
