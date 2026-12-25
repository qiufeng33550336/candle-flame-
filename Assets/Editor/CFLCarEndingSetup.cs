#if UNITY_EDITOR
using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 一键把 SampleScene 里的车内结局布置好：
///   • 司机（Man in Coat）放到驾驶座、朝向车头，挂上 DriverSeatPose 并摆好坐姿；
///   • 把 Player 放到副驾驶座，相机对准司机 + 收音机；
///   • 创建 CarEndingSequence 根物体并接好引用；
///   • 在车厢里补一盏暖色车内灯（场景里的方向光默认是关掉的）。
///
/// 菜单：Tools/CFL/Story/重新布置车内结局场景
/// 可重复执行；不会破坏已保存的其它场景改动。
/// </summary>
public static class CFLCarEndingSetup
{
    // ---- 布置参数（世界坐标）----
    private const float DriverScale = 83.2f;
    private static readonly Vector3 DriverHipWorld = new Vector3(-582f, 1892f, -1522f);
    private static readonly Vector3 CameraWorld = new Vector3(-503f, 1939f, -1509f);
    private const float CameraPitch = 7f;
    private const float CameraWorldYaw = -60f;

    // ---- 坐姿参数（写入 DriverSeatPose，重复执行也能保持一致）----
    private const float PoseTorsoLean = 16f;
    private const float PoseHipRecline = 2f;
    private const float PoseThighAngle = 82f;
    private const float PoseKneeAngle = 90f;
    private const float PoseLegSplay = 6f;
    private const float PoseFootPitch = -18f;
    private const float PoseRimRadius = 11.5f;
    private const float PoseLeftHandAngle = 136f;
    private const float PoseRightHandAngle = 40f;
    private const float PoseHandBackOffset = 4f;
    private const float PoseHandHeightOffset = 0f;
    private const float PoseFingerCurl = 32f;

    // ---- 演出参数（写入 CarEndingSequence，重复执行保持一致）----
    private const float SeqRadioLookYaw = 2f;
    private const float SeqDriverLookYaw = -14f;
    private const float SeqPanDuration = 0.55f;

    private static readonly Vector3 InteriorLightPos = new Vector3(-546f, 1958f, -1518f);
    private const float InteriorLightIntensity = 1.8f;
    private const float InteriorLightRange = 170f;

    [MenuItem("Tools/CFL/Story/重新布置车内结局场景", false, 32)]
    public static void SetupMenu()
    {
        string log = Apply();
        Debug.Log("[CFLCarEndingSetup] " + log);
    }

    public static void ApplyAndSave(string outPath)
    {
        try
        {
            string log = Apply();
            File.WriteAllText(outPath, log, Encoding.UTF8);
        }
        catch (Exception e)
        {
            File.WriteAllText(outPath, "ERROR: " + e, Encoding.UTF8);
            Debug.LogError("[CFLCarEndingSetup] " + e);
        }
    }

    public static string Apply()
    {
        var sb = new StringBuilder();
        var scene = EditorSceneManager.GetActiveScene();
        if (string.IsNullOrEmpty(scene.path) || !scene.path.Replace('\\', '/').EndsWith("SampleScene.unity"))
        {
            scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
            UnityEngine.SceneManagement.SceneManager.SetActiveScene(scene);
        }

        Transform car = FindRoot(scene, "Car");
        Transform driver = FindRoot(scene, "Driver");
        Transform radio = FindRoot(scene, "Radio") ?? FindRoot(scene, "收音机");
        Transform player = GameObject.FindGameObjectWithTag("Player")?.transform;
        Camera cam = Camera.main;
        if (car == null || driver == null || player == null || cam == null)
            throw new Exception("缺少对象：car=" + (car != null) + " driver=" + (driver != null) +
                                " player=" + (player != null) + " cam=" + (cam != null));

        // ---- 司机 ----
        Transform model = FindChildByName(driver, "Man in Coat");
        if (model == null)
        {
            // 取第一个带 SkinnedMeshRenderer 的顶层子物体
            foreach (var smr in driver.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                Transform top = smr.transform;
                while (top.parent != null && top.parent != driver) top = top.parent;
                model = top;
                break;
            }
        }
        if (model == null) throw new Exception("找不到司机模型 Man in Coat");

        Transform wheel = FindChildContaining(car, "Steering_Wheel");
        if (wheel == null) throw new Exception("找不到方向盘节点");

        driver.rotation = Quaternion.identity;
        model.localPosition = Vector3.zero;
        model.localRotation = Quaternion.identity;
        model.localScale = Vector3.one * DriverScale;

        // 用 Hips 骨骼把模型根对齐到目标胯部位置
        Transform hips = FindChildByName(model, "mixamorig:Hips");
        if (hips == null) throw new Exception("司机模型里找不到 mixamorig:Hips");
        Vector3 hipsOffset = hips.position - driver.position;
        driver.position = DriverHipWorld - hipsOffset;
        sb.AppendLine("driver root=" + driver.position.ToString("F2") + " model=" + model.position.ToString("F2") + " hips=" + hips.position.ToString("F2"));

        // ---- 司机坐姿组件 ----
        DriverSeatPose pose = driver.GetComponent<DriverSeatPose>();
        if (pose == null) pose = driver.gameObject.AddComponent<DriverSeatPose>();
        pose.SetModelRoot(model);
        pose.SetSteeringWheel(wheel);
        pose.SetLookTarget(cam.transform);
        var poseSo = new SerializedObject(pose);
        SetFloat(poseSo, "torsoLean", PoseTorsoLean);
        SetFloat(poseSo, "hipRecline", PoseHipRecline);
        SetFloat(poseSo, "thighAngle", PoseThighAngle);
        SetFloat(poseSo, "kneeAngle", PoseKneeAngle);
        SetFloat(poseSo, "legSplay", PoseLegSplay);
        SetFloat(poseSo, "footPitch", PoseFootPitch);
        SetFloat(poseSo, "rimRadius", PoseRimRadius);
        SetFloat(poseSo, "leftHandAngle", PoseLeftHandAngle);
        SetFloat(poseSo, "rightHandAngle", PoseRightHandAngle);
        SetFloat(poseSo, "handBackOffset", PoseHandBackOffset);
        SetFloat(poseSo, "handHeightOffset", PoseHandHeightOffset);
        SetFloat(poseSo, "fingerCurl", PoseFingerCurl);
        poseSo.ApplyModifiedPropertiesWithoutUndo();
        if (!pose.RestCaptured)
            pose.CaptureRestPose();
        pose.ApplyPose();

        // ---- 玩家 / 相机 ----
        Transform camT = cam.transform;
        camT.localPosition = new Vector3(0f, -7.3f, 12.5f);
        camT.localRotation = Quaternion.Euler(CameraPitch, 0f, 0f);
        player.rotation = Quaternion.Euler(0f, CameraWorldYaw, 0f);
        player.position = CameraWorld - player.rotation * camT.localPosition;
        // 第一人称不需要的占位胶囊（如果存在）隐藏掉，免得挡住车内镜头
        Transform capsule = FindChildByName(player, "Capsule");
        if (capsule != null) capsule.gameObject.SetActive(false);
        sb.AppendLine("player=" + player.position.ToString("F2") + " cam=" + camT.position.ToString("F2") + " camRot=" + camT.eulerAngles.ToString("F2"));

        // ---- 车内灯 ----
        GameObject lightGo = FindRootObject(scene, "CarInteriorLight");
        if (lightGo == null)
        {
            lightGo = new GameObject("CarInteriorLight");
            lightGo.transform.position = InteriorLightPos;
        }
        lightGo.transform.position = InteriorLightPos;
        Light interior = lightGo.GetComponent<Light>();
        if (interior == null) interior = lightGo.AddComponent<Light>();
        interior.type = LightType.Point;
        interior.color = new Color(1f, 0.84f, 0.66f, 1f);
        interior.intensity = InteriorLightIntensity;
        interior.range = InteriorLightRange;
        interior.shadows = LightShadows.Soft;
        interior.shadowStrength = 0.6f;

        // ---- 演出组件 ----
        GameObject seqGo = FindRootObject(scene, "CarEndingSequence");
        if (seqGo == null) seqGo = new GameObject("CarEndingSequence");
        CarEndingSequence seq = seqGo.GetComponent<CarEndingSequence>();
        if (seq == null) seq = seqGo.AddComponent<CarEndingSequence>();
        seq.ConfigureReferences(player, cam, driver, pose, radio, car);
        var seqSo = new SerializedObject(seq);
        SetFloat(seqSo, "radioLookYaw", SeqRadioLookYaw);
        SetFloat(seqSo, "driverLookYaw", SeqDriverLookYaw);
        SetFloat(seqSo, "panDuration", SeqPanDuration);
        // 记录副驾驶落座位置：真实触发时玩家可能站在车外任何地方，演出开始时靠这组数据摆进车里
        var seatPos = seqSo.FindProperty("seatPlayerPosition");
        if (seatPos != null) seatPos.vector3Value = player.position;
        var seatRot = seqSo.FindProperty("seatPlayerRotation");
        if (seatRot != null) seatRot.vector3Value = player.eulerAngles;
        var camPos = seqSo.FindProperty("seatCameraLocalPosition");
        if (camPos != null) camPos.vector3Value = camT.localPosition;
        var camRot = seqSo.FindProperty("seatCameraLocalRotation");
        if (camRot != null) camRot.vector3Value = camT.localEulerAngles;
        var useSeat = seqSo.FindProperty("useSeatPlacement");
        if (useSeat != null) useSeat.boolValue = true;
        seqSo.ApplyModifiedPropertiesWithoutUndo();

        // ---- 任务完成 + 回到车前 触发 ----
        CarEndingTrigger trigger = seqGo.GetComponent<CarEndingTrigger>();
        if (trigger == null) trigger = seqGo.AddComponent<CarEndingTrigger>();
        QuestSO finalQuest = AssetDatabase.LoadAssetAtPath<QuestSO>("Assets/Quests/Quest04_LeaveThroughFrontDoor.asset");
        if (finalQuest == null)
        {
            // 兜底：从任务管理器里取最后一条没有下一步的任务
            QuestManager qm = UnityEngine.Object.FindObjectOfType<QuestManager>(true);
            if (qm != null)
            {
                foreach (var q in qm.Quests)
                    if (q != null && q.NextQuest == null) finalQuest = q;
            }
        }
        var triggerSo = new SerializedObject(trigger);
        var seqProp = triggerSo.FindProperty("sequence");
        if (seqProp != null) seqProp.objectReferenceValue = seq;
        var questProp = triggerSo.FindProperty("finalQuest");
        if (questProp != null) questProp.objectReferenceValue = finalQuest;
        var carProp = triggerSo.FindProperty("carRoot");
        if (carProp != null) carProp.objectReferenceValue = car;
        var props = triggerSo.FindProperty("carProps");
        props.arraySize = 3;
        props.GetArrayElementAtIndex(0).objectReferenceValue = driver.gameObject;
        props.GetArrayElementAtIndex(1).objectReferenceValue = radio != null ? radio.gameObject : null;
        props.GetArrayElementAtIndex(2).objectReferenceValue = lightGo;
        car.gameObject.SetActive(false);
        driver.gameObject.SetActive(false);
        if (radio != null) radio.gameObject.SetActive(false);
        lightGo.SetActive(false);
        var playerProp = triggerSo.FindProperty("playerRoot");
        if (playerProp != null) playerProp.objectReferenceValue = player;
        triggerSo.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(trigger);
        sb.AppendLine("trigger finalQuest=" + (finalQuest != null ? finalQuest.QuestId : "null"));

        // ---- 任务进度桥（让玩法事件推进任务，最终完成 leave_through_front_door）----
        QuestManager questManager = UnityEngine.Object.FindObjectOfType<QuestManager>(true);
        if (questManager != null && questManager.GetComponent<QuestProgressBridge>() == null)
        {
            questManager.gameObject.AddComponent<QuestProgressBridge>();
            EditorUtility.SetDirty(questManager.gameObject);
        }

        EditorUtility.SetDirty(pose);
        EditorUtility.SetDirty(seq);
        EditorUtility.SetDirty(lightGo);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        sb.AppendLine("saved " + scene.path);
        return sb.ToString();
    }

    private static void SetFloat(SerializedObject so, string prop, float value)
    {
        var p = so.FindProperty(prop);
        if (p != null) p.floatValue = value;
    }

    private static Transform FindRoot(UnityEngine.SceneManagement.Scene scene, string name)
    {
        foreach (var root in scene.GetRootGameObjects())
            if (root.name == name) return root.transform;
        return null;
    }

    private static GameObject FindRootObject(UnityEngine.SceneManagement.Scene scene, string name)
    {
        foreach (var root in scene.GetRootGameObjects())
            if (root.name == name) return root;
        return null;
    }

    private static Transform FindChildByName(Transform root, string name)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t;
        return null;
    }

    private static Transform FindChildContaining(Transform root, string part)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name.Contains(part)) return t;
        return null;
    }
}
#endif
