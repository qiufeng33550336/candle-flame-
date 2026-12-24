using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CandleFlame.Interactions.Editor
{
    public static class SampleSceneDoorSetup
    {
        const string ScenePath = "Assets/Scenes/SampleScene.unity";
        const string PrefabPath = "Assets/Interactions/Prefabs/InteractionDoor.prefab";

        // Batch entry point. The menu only edits the already open scene.
        public static void Run()
        {
            EditorSceneManager.OpenScene(ScenePath);
            Configure();
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        }

        [MenuItem("Tools/Interactions/Configure SampleScene Doors")]
        static void Configure()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath)
                throw new InvalidOperationException("Open SampleScene before configuring its doors.");
            var roots = scene.GetRootGameObjects();
            var house = roots.Single(root => root.name == "房子2").transform;
            var owner = roots.Single(root => root.name == "HouseInteractions");
            var panels = house.GetComponentsInChildren<MeshRenderer>(true)
                .Where(r => r.name.StartsWith("01_01_0.", StringComparison.Ordinal) &&
                    r.transform.parent.parent.parent.name.StartsWith("f0ceb5b874334088815ebd8f234d8677.fbx.", StringComparison.Ordinal))
                .OrderBy(r => r.name).ToArray();
            var entrance = house.GetComponentsInChildren<MeshRenderer>(true)
                .Where(r => r.name == "Asylum Entrance - Left Door_AsylumEntranceDoors_MTL_0" ||
                            r.name == "Asylum Entrance - Right Door_AsylumEntranceDoors_MTL_0")
                .OrderBy(r => r.bounds.center.x).ToArray();
            if (panels.Length != 7 || entrance.Length != 2)
                throw new InvalidOperationException($"Expected 7 interior panels and 2 entrance panels, found {panels.Length} and {entrance.Length}.");

            var prefab = AssetDatabase.LoadAssetAtPath<FocusObject>(PrefabPath);
            if (!prefab)
            {
                var rig = new GameObject("InteractionDoor");
                var hinge = new GameObject("Hinge").transform;
                hinge.SetParent(rig.transform, false);
                var panel = new GameObject("Panel").transform;
                panel.SetParent(hinge, false);
                panel.localPosition = Vector3.right * .5f;
                panel.gameObject.AddComponent<BoxCollider>();
                var focus = rig.AddComponent<FocusObject>();
                focus.kind = Kind.Door;
                focus.key = "Door";
                focus.leaf = hinge;
                focus.anchor = panel;
                prefab = PrefabUtility.SaveAsPrefabAsset(rig, PrefabPath).GetComponent<FocusObject>();
                UnityEngine.Object.DestroyImmediate(rig);
            }

            Undo.RecordObject(owner, "Configure doors");
            var setup = owner.GetComponent<CorridorDoors>();
            if (!setup) setup = Undo.AddComponent<CorridorDoors>(owner);
            var data = new SerializedObject(setup);
            data.FindProperty("house").objectReferenceValue = house;
            data.FindProperty("doorPrefab").objectReferenceValue = prefab;
            var bindings = data.FindProperty("doors");
            bindings.arraySize = panels.Length + entrance.Length;
            for (int i = 0; i < panels.Length; i++)
                Bind(bindings.GetArrayElementAtIndex(i), "InteriorDoor" + (i + 1), panels[i], HingeAtPositiveEdge(panels[i], house), null);
            for (int i = 0; i < entrance.Length; i++)
            {
                string key = i == 0 ? "EntranceDoorWest" : "EntranceDoorEast";
                var focus = owner.GetComponentsInChildren<FocusObject>(true).Single(f => f.key == key);
                Bind(bindings.GetArrayElementAtIndex(panels.Length + i), key, entrance[i], i == 1, focus);
            }
            data.ApplyModifiedProperties();
            EditorSceneManager.MarkSceneDirty(scene);
        }

        static void Bind(SerializedProperty entry, string key, MeshRenderer panel, bool positive, FocusObject interaction)
        {
            entry.FindPropertyRelative("key").stringValue = key;
            entry.FindPropertyRelative("panel").objectReferenceValue = panel;
            entry.FindPropertyRelative("hingeAtPositiveEdge").boolValue = positive;
            entry.FindPropertyRelative("interaction").objectReferenceValue = interaction;
        }

        static bool HingeAtPositiveEdge(MeshRenderer panel, Transform house)
        {
            var filter = panel.GetComponent<MeshFilter>();
            var bounds = CorridorDoors.PanelBounds(filter, house);
            bool alongX = bounds.size.x >= bounds.size.z;
            var matrix = house.worldToLocalMatrix * filter.transform.localToWorldMatrix;
            float depth = alongX ? bounds.size.z : bounds.size.x;
            float handle = 0;
            int count = 0;
            // The handle protrudes beyond both faces. The hinge is at the opposite edge.
            foreach (var vertex in filter.sharedMesh.vertices)
            {
                var offset = matrix.MultiplyPoint3x4(vertex) - bounds.center;
                if (Mathf.Abs(alongX ? offset.z : offset.x) < depth * .4f) continue;
                handle += alongX ? offset.x : offset.z;
                count++;
            }
            if (count == 0 || Mathf.Abs(handle / count) < .1f * (alongX ? bounds.size.x : bounds.size.z))
                throw new InvalidOperationException("Cannot resolve the handle side for " + panel.name);
            return handle < 0;
        }
    }
}
