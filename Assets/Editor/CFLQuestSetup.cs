#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 一键在当前场景建任务管理器：挂 QuestManager + QuestUI，把 Assets/Quests 里的任务按文件名顺序塞进去。
/// </summary>
public static class CFLQuestSetup
{
    private const string QuestFolder = "Assets/Quests";

    [MenuItem("CFL/Setup Quest System (任务管理器与任务栏)")]
    [MenuItem("Tools/CFL/Setup Quest System (任务管理器与任务栏)")]
    public static void SetupQuests()
    {
        var scene = EditorSceneManager.GetActiveScene();

        QuestManager manager = UnityEngine.Object.FindObjectOfType<QuestManager>(true);
        GameObject go;
        if (manager == null)
        {
            go = new GameObject("Quest Manager");
            Undo.RegisterCreatedObjectUndo(go, "Create Quest Manager");
            manager = Undo.AddComponent<QuestManager>(go);
        }
        else
        {
            go = manager.gameObject;
        }

        if (go.GetComponent<QuestUI>() == null) Undo.AddComponent<QuestUI>(go);

        var paths = new List<string>();
        foreach (string guid in AssetDatabase.FindAssets("t:QuestSO", new[] { QuestFolder }))
            paths.Add(AssetDatabase.GUIDToAssetPath(guid));
        paths.Sort(System.StringComparer.Ordinal);

        var found = new List<QuestSO>();
        foreach (string path in paths)
        {
            var quest = AssetDatabase.LoadAssetAtPath<QuestSO>(path);
            if (quest != null) found.Add(quest);
        }

        var managerSo = new SerializedObject(manager);
        SerializedProperty questsProp = managerSo.FindProperty("quests");
        questsProp.arraySize = found.Count;
        for (int i = 0; i < found.Count; i++)
            questsProp.GetArrayElementAtIndex(i).objectReferenceValue = found[i];

        SerializedProperty startProp = managerSo.FindProperty("startingQuest");
        startProp.objectReferenceValue = found.Count > 0 ? found[0] : null;
        managerSo.ApplyModifiedProperties();

        EditorUtility.SetDirty(manager);
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = go;

        Debug.Log("CFL Quest Setup：已配好 " + found.Count + " 条任务（开局自动开始第一条），Quest Manager + QuestUI 挂在 \"" + go.name + "\"。记得 Ctrl+S 保存场景。");
    }
}
#endif
