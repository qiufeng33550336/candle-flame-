using UnityEngine;

namespace CandleFlame.Interactions
{
    /// <summary>
    /// 试作的第一人称手模：按 FBX 里的手腕/中指/拇指骨自己找方向和大小，挂在相机下的 grip 上，
    /// 只跟着当前主手（或副手）的物品走。切换物品时手和物品一起往下缩回、再一起从下方伸到新物品处；
    /// 空手就整只手关掉，不留在镜头里。每件物品可以套一份 HandGripPreset（掌心偏移/朝向/手指弯度）。
    /// </summary>
    internal sealed class CflHandRig
    {
        enum Phase { Hidden, Extending, Shown, Retracting }
        static readonly string[] FingerNames = { "Thumb", "Index", "Middle", "Ring", "Pinky" };

        Transform offsetRoot;   // 只负责上下偏移，手和当前物品都在它下面
        Transform root;         // 手模的根，位置是物品在 grip 空间的基准位
        Transform grip;
        Transform modelRoot;
        float retractDistance;
        float extendSeconds;
        float retractSeconds;

        Quaternion baseRotation;
        Vector3 palmNormalRaw;
        Vector3 palmRaw;
        Vector3 basePalmOffset;
        float baseScale;
        Transform[][] fingerBones;
        Quaternion[][] fingerRest;
        Vector3[] fingerDirections;

        Phase phase = Phase.Hidden;
        Transform target, pending;
        HandGripPreset targetGrip, pendingGrip;
        Vector3 anchor;
        float blend; // 0 = 缩在镜头下，1 = 完全伸出

        public CflHandRig(GameObject prefab, Transform grip, string bonePrefix, bool left,
            float handLength, Vector3 palmOffset, float inwardYaw, float pitch, float roll,
            float retractDistance, float extendSeconds, float retractSeconds)
        {
            this.grip = grip;
            this.retractDistance = retractDistance;
            this.extendSeconds = Mathf.Max(0f, extendSeconds);
            this.retractSeconds = Mathf.Max(0f, retractSeconds);
            offsetRoot = new GameObject(left ? "Left Hand Offset" : "Right Hand Offset").transform;
            offsetRoot.SetParent(grip, false);
            root = new GameObject(left ? "Left Hand Pivot" : "Right Hand Pivot").transform;
            root.SetParent(offsetRoot, false);

            // 场景里现成挂着的手就收编它（Play 结束后 Unity 会还原本地变换），否则从 FBX 资源实例化。
            GameObject model = prefab;
            if (model.scene.IsValid()) model.transform.SetParent(root, false);
            else model = Object.Instantiate(prefab, root);
            model.name = prefab.name;
            model.SetActive(true);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;
            modelRoot = model.transform;

            Transform wrist = Find(model.transform, bonePrefix);
            Transform middleBase = Find(model.transform, bonePrefix + "Middle1");
            Transform middleTip = Find(model.transform, bonePrefix + "Middle4");
            Transform thumbTip = Find(model.transform, bonePrefix + "Thumb4");
            if (wrist == null || middleBase == null || middleTip == null || thumbTip == null)
            {
                Debug.LogWarning("[CFL] 手模缺少需要的骨骼: " + prefab.name);
                root.gameObject.SetActive(false);
                return;
            }

            // 全部先换算到根节点的空间（也就是 grip 的本地空间）。
            Vector3 w = root.InverseTransformPoint(wrist.position);
            Vector3 m1 = root.InverseTransformPoint(middleBase.position);
            Vector3 m4 = root.InverseTransformPoint(middleTip.position);
            Vector3 t4 = root.InverseTransformPoint(thumbTip.position);
            Vector3 fingers = (m4 - m1).normalized;
            Vector3 thumb = (t4 - w).normalized;
            if (fingers.sqrMagnitude < 1e-6f || thumb.sqrMagnitude < 1e-6f ||
                Vector3.Cross(fingers, thumb).sqrMagnitude < 1e-6f)
            {
                Debug.LogWarning("[CFL] 手模骨骼方向无法判定: " + prefab.name);
                root.gameObject.SetActive(false);
                return;
            }

            // 不改 FBX：用真实骨骼方向算出从“骨骼本身朝向”到目标的旋转。
            // 目标：手指朝前，拇指朝外（右手向右、左手向左），这样手心向上，像托着物品。
            Quaternion measured = Quaternion.LookRotation(fingers, thumb);
            Quaternion wanted = Quaternion.Euler(pitch, left ? inwardYaw : -inwardYaw, roll) *
                                Quaternion.LookRotation(Vector3.forward,
                                    left ? Vector3.left : Vector3.right);
            baseRotation = wanted * Quaternion.Inverse(measured);
            palmNormalRaw = Quaternion.Inverse(baseRotation) * Vector3.up;

            float rawLength = Vector3.Distance(w, m4);
            baseScale = rawLength > 1e-6f ? handLength / rawLength : 1f;
            palmRaw = w + (m4 - w) * .42f;         // 手腕到中指尖之间约四成处当掌心
            basePalmOffset = palmOffset;

            // 每根手指的 4 节骨：缓存 rest 姿旋转和“指根→指尖”的原始方向，弯手指时用。
            fingerBones = new Transform[5][];
            fingerRest = new Quaternion[5][];
            fingerDirections = new Vector3[5];
            for (int f = 0; f < 5; f++)
            {
                fingerBones[f] = new Transform[4];
                fingerRest[f] = new Quaternion[4];
                Transform first = null, last = null;
                for (int j = 0; j < 4; j++)
                {
                    Transform bone = Find(model.transform, bonePrefix + FingerNames[f] + (j + 1));
                    fingerBones[f][j] = bone;
                    if (bone == null) continue;
                    fingerRest[f][j] = bone.localRotation;
                    if (j == 0) first = bone;
                    if (j == 3) last = bone;
                }
                if (first != null && last != null)
                    fingerDirections[f] = (root.InverseTransformPoint(last.position) -
                                           root.InverseTransformPoint(first.position)).normalized;
            }

            ApplyGrip(default(HandGripPreset));
            root.gameObject.SetActive(false);
        }

        static Transform Find(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        /// <summary>把手的根贴到物品在 grip 空间里的位置；没有物品就把整只手藏掉。</summary>
        public void Follow(Transform next) =>
            Follow(next, default(HandGripPreset), true);

        public void Follow(Transform next, bool animate) =>
            Follow(next, default(HandGripPreset), animate);

        /// <summary>
        /// next 是这一帧该跟着的物品，preset 是它的握持姿势（每帧套用，Inspector 里改数值能立刻看到）；
        /// animate=false 用于放糖这种临时拿着道具的使用动作：直接贴，不先缩手再伸手。
        /// </summary>
        public void Follow(Transform next, HandGripPreset preset, bool animate)
        {
            if (!animate)
            {
                if (next == null)
                {
                    if (phase != Phase.Hidden)
                    {
                        root.gameObject.SetActive(false);
                        phase = Phase.Hidden;
                        target = null;
                        pending = null;
                        blend = 0f;
                    }
                    return;
                }
                if (phase != Phase.Shown || !ReferenceEquals(target, next))
                {
                    target = next;
                    pending = null;
                    blend = 1f;
                    phase = Phase.Shown;
                    root.gameObject.SetActive(true);
                }
                targetGrip = preset;
                // 临时道具（糖）会被挂到袜子等别的父物体下，所以用 grip 空间的世界位置。
                anchor = grip.InverseTransformPoint(next.position);
                offsetRoot.localPosition = Vector3.zero;
                root.localPosition = anchor;
                ApplyGrip(targetGrip);
                return;
            }

            if (next != null) Adopt(next);

            switch (phase)
            {
                case Phase.Hidden:
                    if (next == null) return;
                    target = next;
                    targetGrip = preset;
                    blend = 0f;
                    anchor = target.localPosition;
                    phase = Phase.Extending;
                    root.gameObject.SetActive(true);
                    break;
                case Phase.Extending:
                    if (next == null)
                    {
                        pending = null;
                        phase = Phase.Retracting;
                        break;
                    }
                    if (!ReferenceEquals(next, target))
                    {
                        target = next;
                        targetGrip = preset;
                    }
                    anchor = target.localPosition;
                    blend = Mathf.MoveTowards(blend, 1f, Step(extendSeconds));
                    if (blend >= 1f) phase = Phase.Shown;
                    break;
                case Phase.Shown:
                    if (next != null && ReferenceEquals(next, target))
                    {
                        targetGrip = preset;
                        anchor = next.localPosition;
                    }
                    else
                    {
                        pending = next;
                        pendingGrip = preset;
                        phase = Phase.Retracting;
                    }
                    break;
                case Phase.Retracting:
                    if (next != null && ReferenceEquals(next, target))
                    {
                        targetGrip = preset;
                        phase = Phase.Extending;   // 还没缩完又回到了原来的物品
                        break;
                    }
                    pending = next;
                    pendingGrip = preset;
                    blend = Mathf.MoveTowards(blend, 0f, Step(retractSeconds));
                    if (blend <= 0f)
                    {
                        if (pending != null)
                        {
                            target = pending;
                            targetGrip = pendingGrip;
                            pending = null;
                            anchor = target.localPosition;
                            phase = Phase.Extending;
                        }
                        else
                        {
                            target = null;
                            phase = Phase.Hidden;
                            offsetRoot.localPosition = Vector3.down * retractDistance;
                            root.gameObject.SetActive(false);
                            return;
                        }
                    }
                    break;
            }

            if (phase != Phase.Hidden)
            {
                float amount = Mathf.SmoothStep(0f, 1f, blend);
                offsetRoot.localPosition = Vector3.down * ((1f - amount) * retractDistance);
                root.localPosition = anchor;
                ApplyGrip(targetGrip);
            }
        }

        /// <summary>把当前物品挂到这只手的偏移根下，这样缩手时它跟着一起缩。</summary>
        void Adopt(Transform next)
        {
            if (next.parent != offsetRoot) next.SetParent(offsetRoot, false);
        }

        /// <summary>套用一套握持：掌心位置/朝向 + 手指每节骨的弯曲。每帧调用，所以改 Inspector 马上生效。</summary>
        void ApplyGrip(HandGripPreset preset)
        {
            if (modelRoot == null) return;

            Quaternion rotation = Quaternion.Euler(preset.euler) * baseRotation;
            modelRoot.localRotation = rotation;
            modelRoot.localScale = Vector3.one * baseScale;
            modelRoot.localPosition = basePalmOffset + preset.palmDelta -
                                      rotation * (palmRaw * baseScale);

            Vector3 palmNormal = rotation * palmNormalRaw;
            for (int f = 0; f < 5; f++)
            {
                Transform[] bones = fingerBones[f];
                for (int j = 0; j < 4; j++)
                    if (bones[j] != null) bones[j].localRotation = fingerRest[f][j];

                // 指尖往掌心弯：绕“手指方向 × 掌心法线的反向”这根轴转；每节骨各自一个角度。
                Vector3 axis = Vector3.Cross(rotation * fingerDirections[f], -palmNormal);
                if (axis.sqrMagnitude < 1e-8f) continue;
                Vector3 axisWorld = root.TransformDirection(axis.normalized);
                for (int j = 0; j < 4; j++)
                {
                    float angle = preset.Joint(f, j);
                    if (Mathf.Abs(angle) < .001f) continue;
                    if (bones[j] != null)
                        bones[j].rotation = Quaternion.AngleAxis(angle, axisWorld) * bones[j].rotation;
                }
            }
        }

        float Step(float seconds) => seconds > 0f ? Time.deltaTime / seconds : 1f;
    }
}
