#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 从 Woody (1).fbx 一键重建死亡动画预制体（可调用资产）。
/// 菜单：Tools/CFL/Death Animation/Rebuild Woody Death Sequence Prefab
///
/// 预制体会放在 Resources 下，运行时可以直接
/// WoodyDeathSequence.Spawn(相机) 自动加载。
/// </summary>
public static class WoodyDeathSequencePrefabBuilder
{
    private const string PrefabPath = "Assets/Scripts/Enemy/DeathAnimation/Resources/WoodyDeathSequence.prefab";
    private const string ModelPath = "Assets/模型资源/人偶/正常的/Woody (1).fbx";

    // 与 EnemyTestSceneBuilder / Enemy.prefab 保持一致：Woody 原模型约 1.83 高，放大 28 倍约 51 单位
    private const float ModelScale = 28f;

    [MenuItem("Tools/CFL/Death Animation/Rebuild Woody Death Sequence Prefab")]
    public static void Rebuild()
    {
        if (!EditorUtility.DisplayDialog(
                "重建死亡动画预制体",
                "将覆盖：\n" + PrefabPath + "\n\n预制体上手动调过的参数会丢失，确定重建吗？",
                "重建", "取消"))
        {
            return;
        }

        BuildPrefab();
    }

    /// <summary>不弹确认框，供命令行/批处理调用。</summary>
    public static void BuildPrefabFromCommandLine()
    {
        BuildPrefab();
        if (Application.isBatchMode)
            EditorApplication.Exit(0);
    }

    private static void BuildPrefab()
    {
        AssetDatabase.Refresh();

        var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        if (modelAsset == null)
        {
            Debug.LogError("[WoodyDeathSequence] 找不到人偶模型：" + ModelPath);
            return;
        }

        var root = new GameObject("WoodyDeathSequence");
        try
        {
            var model = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset, root.transform);
            model.name = "DollModel";
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one * ModelScale;

            var sequence = root.AddComponent<WoodyDeathSequence>();

            var so = new SerializedObject(sequence);
            var woodyProp = so.FindProperty("woodyRoot");
            if (woodyProp != null)
                woodyProp.objectReferenceValue = model.transform;
            so.ApplyModifiedPropertiesWithoutUndo();

            Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath));
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        Selection.activeObject = prefab;
        EditorGUIUtility.PingObject(prefab);
        Debug.Log("[WoodyDeathSequence] 已生成预制体：" + PrefabPath);
    }
}
#endif