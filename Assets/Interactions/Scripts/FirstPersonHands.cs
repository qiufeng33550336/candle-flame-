using UnityEngine;

namespace CandleFlame.Interactions
{
    // Both models are driven from the same prop transforms as the gameplay animation.
    internal sealed class FirstPersonHands
    {
        internal enum Grip { Pinch, Cylinder, Bottle, Handle, Box, Flat, Candy, Release }

        readonly Hand left;
        readonly Hand right;

        public FirstPersonHands(Transform parent, Camera view)
        {
            left = new Hand(parent, view, true);
            right = new Hand(parent, view, false);
        }

        public void Pose(GameObject leftProp, Grip leftGrip, GameObject rightProp, Grip rightGrip, bool busy, bool reaching = false)
        {
            left.Pose(leftProp, leftGrip, busy, reaching && leftGrip == Grip.Pinch);
            right.Pose(rightProp, rightGrip, busy, reaching);
        }

        public float RequiredReachPitch
        {
            get
            {
                return Mathf.Max(left.RequiredReachPitch, right.RequiredReachPitch);
            }
        }

        sealed class Hand
        {
            readonly Transform root;
            readonly Camera view;
            readonly Vector3 wrist;
            readonly Quaternion restFrame;
            readonly FingerJoint[] joints;
            readonly Transform indexTip, thumbTip;
            readonly Transform[] knuckles;
            public float RequiredReachPitch { get; private set; }
            const float HandScale = 1.22f;
            readonly ArmBone shoulder, elbow, deltoid, collar;
            readonly Vector3 upperDirection, lowerDirection;
            readonly float upperLength, lowerLength;
            readonly float side;

            struct ArmBone
            {
                public Transform bone;
                public Vector3 restPosition;
                public Quaternion restRotation;

                public ArmBone(Transform bone, Transform model)
                {
                    this.bone = bone;
                    restPosition = bone ? model.InverseTransformPoint(bone.position) : Vector3.zero;
                    restRotation = bone ? Quaternion.Inverse(model.rotation) * bone.rotation : Quaternion.identity;
                }

                public void Place(Transform model, Vector3 position, Quaternion delta)
                {
                    if (bone) bone.SetPositionAndRotation(position, delta * model.rotation * restRotation);
                }
            }

            struct FingerJoint
            {
                public Transform bone;
                public Quaternion rest;
                public Vector3 axis;
                public bool index, thumb, tip;
            }

            public Hand(Transform parent, Camera camera, bool isLeft)
            {
                view = camera;
                side = isLeft ? -1f : 1f;
                var model = Resources.Load<GameObject>(isLeft ? "InteractionHands/LeftHand" : "InteractionHands/RightHand");
                if (!model) return;

                root = Object.Instantiate(model, parent).transform;
                var suffix = isLeft ? ".L" : ".R";
                var bones = root.GetComponentsInChildren<Transform>(true);
                Transform Bone(string name) => System.Array.Find(bones, b => b.name == name + suffix);
                var hand = Bone("hand");
                var middle = Bone("f_middle.01");
                var index = Bone("f_index.01");
                var pinky = Bone("f_pinky.01");
                if (!hand || !middle || !index || !pinky) { root.gameObject.SetActive(false); return; }

                indexTip = System.Array.Find(bones, b => b.name == "f_index.03" + suffix + "_end");
                thumbTip = System.Array.Find(bones, b => b.name == "thumb.03" + suffix + "_end");
                knuckles = new[] { index, middle, Bone("f_ring.01"), pinky };
                wrist = root.InverseTransformPoint(hand.position);
                shoulder = new ArmBone(Bone("upper_arm"), root);
                elbow = new ArmBone(Bone("forearm"), root);
                deltoid = new ArmBone(Bone("deltoid"), root);
                collar = new ArmBone(Bone("clavicle"), root);
                upperDirection = elbow.restPosition - shoulder.restPosition;
                lowerDirection = wrist - elbow.restPosition;
                upperLength = upperDirection.magnitude;
                lowerLength = lowerDirection.magnitude;
                Vector3 fingers = root.InverseTransformPoint(middle.position) - wrist;
                Vector3 thumbSide = root.InverseTransformDirection(index.position - pinky.position);
                restFrame = Quaternion.LookRotation(fingers, thumbSide);
                // The thumb lies on the palm side of the knuckle plane on both mirrored rigs.
                Vector3 palm = Vector3.Cross(middle.position - hand.position, index.position - pinky.position).normalized;
                var thumbPad = Bone("thumb.03");
                if (thumbPad && Vector3.Dot(palm, thumbPad.position - hand.position) < 0f)
                    palm = -palm;
                var result = new System.Collections.Generic.List<FingerJoint>();
                foreach (var bone in bones)
                {
                    bool thumb = bone.name.StartsWith("thumb.");
                    if ((!thumb && !bone.name.StartsWith("f_")) || !bone.name.EndsWith(suffix)) continue;
                    Vector3 tangent = bone.childCount > 0
                        ? (bone.GetChild(0).position - bone.position).normalized : bone.up;
                    Vector3 inward = thumb ? middle.position - bone.position : palm;
                    result.Add(new FingerJoint {
                        bone = bone, rest = bone.localRotation,
                        axis = bone.InverseTransformDirection(Vector3.Cross(tangent, inward)).normalized,
                        thumb = thumb, index = bone.name.StartsWith("f_index."),
                        tip = bone.name.Contains(".02.") || bone.name.Contains(".03.")
                    });
                }
                joints = result.ToArray();
                root.localScale = Vector3.one * HandScale;
                root.gameObject.SetActive(false);
            }

            public void Pose(GameObject prop, Grip grip, bool busy, bool reaching)
            {
                RequiredReachPitch = 0f;
                if (!root || joints == null) return;
                bool show = prop && prop.activeInHierarchy;
                if (root.gameObject.activeSelf != show) root.gameObject.SetActive(show);
                if (!show) return;

                var p = prop.transform;
                Vector3 towardFingers = new Vector3(-side * .42f, .36f, .83f);
                Vector3 up = Vector3.up;
                Vector3 contact;
                Vector3 palmToContact;
                switch (grip)
                {
                    case Grip.Pinch:
                        contact = Vector3.up * (-.016f * p.localScale.y);
                        palmToContact = new Vector3(side * .018f, .006f, .086f);
                        break;
                    case Grip.Box:
                        contact = Vector3.zero;
                        palmToContact = Vector3.zero;
                        break;
                    case Grip.Flat:
                        contact = new Vector3(side * .045f, -.055f, -.015f);
                        palmToContact = new Vector3(-side * .014f, 0f, .09f);
                        break;
                    default:
                        contact = new Vector3(0f, .018f, 0f);
                        palmToContact = new Vector3(-side * .038f, 0f, .079f);
                        break;
                }

                // Position and scale are expressed in the same camera-local units as the props.
                Quaternion propRotation = Quaternion.Inverse(root.parent.rotation) * p.rotation;
                Vector3 position = root.parent.InverseTransformPoint(p.position);
                bool candy = grip == Grip.Candy;
                if (candy)
                {
                    // Grip the straight stem regardless of which way the hook faces.
                    position += propRotation * (Vector3.down * .035f);
                    propRotation = Quaternion.FromToRotation(Vector3.up, propRotation * Vector3.up);
                }
                // Carry the lower part of tall props during a reach so the contact point stays in frame.
                if (reaching && grip == Grip.Cylinder)
                    position += propRotation * (Vector3.down * .067f);
                Vector3 holdPoint = position + propRotation * contact;
                Quaternion frame = Quaternion.LookRotation(towardFingers, up);
                bool round = candy || grip == Grip.Bottle || grip == Grip.Cylinder;
                float radius = candy ? .0115f : grip == Grip.Bottle ? .044f : .019f;
                if (round)
                {
                    frame = Quaternion.LookRotation(new Vector3(-side * .08f, .50f, .86f), Vector3.up);
                    if (candy || (grip == Grip.Cylinder && busy)) frame = propRotation * frame;
                    holdPoint = position + propRotation * new Vector3(side * (radius + .021f), -.038f, -.055f);
                    palmToContact = Vector3.zero;
                }
                // The printed case is rolled 180 degrees relative to its visual top.
                var caseFrame = propRotation * Quaternion.AngleAxis(180f, Vector3.forward);
                if (grip == Grip.Box)
                {
                    frame = caseFrame * Quaternion.LookRotation(new Vector3(.06f, .38f, .92f), Vector3.up);
                    holdPoint = position + caseFrame * new Vector3(-.057f, -.021f, -.051f);
                }
                Quaternion rotation = frame * Quaternion.Inverse(restFrame);
                root.SetLocalPositionAndRotation(
                    holdPoint - frame * palmToContact - rotation * (wrist * HandScale),
                    rotation);

                float breathing = busy ? 0f : Mathf.Sin(Time.time * 2.3f) * 1.2f;
                foreach (var joint in joints)
                {
                    float curl;
                    if (grip == Grip.Release) curl = 7f;
                    else if (joint.thumb) curl = grip == Grip.Pinch ? 9f : 12f;
                    else if (grip == Grip.Pinch && joint.index) curl = joint.tip ? 21f : 31f;
                    else if (grip == Grip.Pinch) curl = joint.tip ? 49f : 30f;
                    else if (grip == Grip.Flat) curl = joint.tip ? 17f : 22f;
                    else curl = joint.tip ? 39f : 30f;
                    joint.bone.localRotation = joint.rest * Quaternion.AngleAxis(curl + breathing, joint.axis);
                }

                if (grip == Grip.Pinch && indexTip && thumbTip)
                {
                    // Keep the pinch facing the camera while the stick rolls through the strike.
                    var knuckle = knuckles[0];
                    Vector3 Pad(float x, float y, float z) =>
                        root.parent.TransformPoint(holdPoint + new Vector3(side * x, y, z));
                    root.position += Pad(.045f, .002f, .012f) - knuckle.position;
                    Bend(indexTip, Pad(.031f, .014f, .017f), Pad(.011f, .008f, .0097f), Pad(-.011f, .001f, .0086f));
                    Bend(thumbTip, Pad(.041f, -.021f, -.024f), Pad(.014f, -.008f, -.012f), Pad(-.010f, .007f, -.0055f));
                }
                if (grip == Grip.Box && thumbTip)
                {
                    // Thumb on the label, fingers hooked around the short edge onto the back.
                    Vector3 Case(float x, float y, float z) =>
                        root.parent.TransformPoint(position + caseFrame * new Vector3(x, y, z));
                    Bend(thumbTip, Case(-.035f, -.006f, -.023f), Case(-.003f, -.004f, -.024f), Case(.021f, -.003f, -.022f));
                    for (int i = 0; i < knuckles.Length; i++)
                    {
                        var joint = knuckles[i];
                        float y = .024f - .015f * i;
                        for (int j = 0; j < 3 && joint && joint.childCount > 0; j++)
                        {
                            var child = joint.GetChild(0);
                            Aim(joint, child, Case(-.036f + j * .022f, y, j == 0 ? .024f : .021f));
                            joint = child;
                        }
                    }
                }
                if ((candy || grip == Grip.Cylinder) && thumbTip)
                {
                    for (int i = 0; i < knuckles.Length; i++)
                        Wrap(knuckles[i], position, propRotation, radius + (i < 2 ? .010f : .007f));
                    Vector3 Surface(float x, float y, float z) =>
                        root.parent.TransformPoint(position + propRotation * new Vector3(side * x, y, z));
                    Bend(thumbTip, Surface(.015f, .009f, -radius - .009f), Surface(-.016f, .024f, -radius - .009f), Surface(-radius - .011f, .018f, -.010f));
                }
                else if (grip == Grip.Bottle && thumbTip)
                {
                    // Lay the thumb across the near face. The other fingers wrap behind the cylinder.
                    Transform first = thumbTip.parent.parent.parent;
                    Transform second = thumbTip.parent.parent;
                    Transform last = thumbTip.parent;
                    Vector3 ToWorld(float x, float y, float z) =>
                        root.parent.TransformPoint(position + propRotation * new Vector3(side * x, y, z));
                    Aim(first, second, ToWorld(radius * .65f, .006f, -radius - .014f));
                    Aim(second, last, ToWorld(-.015f, .019f, -radius - .011f));
                    // Continue around the shaft without turning back towards a point already passed.
                    Vector3 distalDirection = new Vector3(-side, .18f, .28f);
                    Aim(last, thumbTip, last.position + root.parent.TransformDirection(propRotation * distalDirection));
                }
                PoseArm(reaching, grip == Grip.Box);
            }

            static void Aim(Transform joint, Transform child, Vector3 target)
            {
                joint.rotation = Quaternion.FromToRotation(child.position - joint.position, target - joint.position) * joint.rotation;
            }

            static void Bend(Transform tip, Vector3 first, Vector3 second, Vector3 end)
            {
                Transform last = tip.parent;
                Aim(last.parent.parent, last.parent, first);
                Aim(last.parent, last, second);
                Aim(last, tip, end);
            }

            // Aim each segment along the far side of the wax, leaving room for the finger pad.
            void Wrap(Transform joint, Vector3 center, Quaternion rotation, float radius)
            {
                for (int i = 0; i < 3 && joint && joint.childCount > 0; i++)
                {
                    Transform child = joint.GetChild(0);
                    var offset = Quaternion.Inverse(rotation) * (root.parent.InverseTransformPoint(joint.position) - center);
                    float angle = Mathf.Atan2(offset.z, side * offset.x);
                    float length = root.parent.InverseTransformVector(child.position - joint.position).magnitude;
                    float turn = Mathf.Min(.98f, 2f * Mathf.Asin(Mathf.Clamp01(length / (2f * radius))));
                    angle += turn;
                    Vector3 goal = new Vector3(side * radius * Mathf.Cos(angle), offset.y, radius * Mathf.Sin(angle));
                    Aim(joint, child, root.parent.TransformPoint(center + rotation * goal));
                    joint = child;
                }
            }

            // Keep the arm entering along the lower edge even when the prop rolls in the fingers.
            void PoseArm(bool reaching, bool box)
            {
                if (!shoulder.bone || !elbow.bone || upperLength <= 0f || lowerLength <= 0f) return;

                Transform cameraGrip = root.parent;
                Vector3 wristInGrip = cameraGrip.InverseTransformPoint(root.TransformPoint(wrist));
                // Use the live frustum, including the changing FOV during a throw.
                float bottom = -wristInGrip.z * Mathf.Tan(view.fieldOfView * Mathf.Deg2Rad * .5f);
                float excess = wristInGrip.y - (bottom + .018f);
                if (!reaching && !box && excess > 0f)
                {
                    // Withdraw below the frame as the prop transitions to its world socket.
                    float drop = excess + Mathf.SmoothStep(0f, .14f, (excess - .055f) / .16f);
                    root.localPosition -= Vector3.up * drop;
                    wristInGrip.y -= drop;
                }
                Vector3 elbowInGrip = wristInGrip + new Vector3(side * .46f, -.82f, -.33f).normalized * lowerLength * HandScale;
                if (reaching)
                {
                    // Frame the wrist at the lower edge and keep the forearm at its rig length.
                    float edge = Mathf.Atan(Mathf.Tan(view.fieldOfView * Mathf.Deg2Rad * .5f) * .82f);
                    float wristAngle = Mathf.Atan2(wristInGrip.y, wristInGrip.z);
                    if (wristInGrip.z > 0f)
                        RequiredReachPitch = Mathf.Max(0f, (wristAngle + edge) * Mathf.Rad2Deg);
                    float angle = RequiredReachPitch * Mathf.Deg2Rad;
                    var down = new Vector3(0f, -Mathf.Cos(angle), -Mathf.Sin(angle));
                    var towardPlayer = new Vector3(0f, Mathf.Sin(angle), -Mathf.Cos(angle));
                    var direction = (Vector3.right * side * .25f + down + towardPlayer * .42f).normalized;
                    elbowInGrip = wristInGrip + direction * lowerLength * HandScale;
                }
                Vector3 shoulderInGrip = elbowInGrip + new Vector3(side * .28f, -.57f, -.77f).normalized * upperLength * HandScale;

                Vector3 wristWorld = cameraGrip.TransformPoint(wristInGrip);
                Vector3 elbowWorld = cameraGrip.TransformPoint(elbowInGrip);
                Vector3 shoulderWorld = cameraGrip.TransformPoint(shoulderInGrip);
                Quaternion upper = Quaternion.FromToRotation(root.TransformDirection(upperDirection), elbowWorld - shoulderWorld);
                Quaternion lower = Quaternion.FromToRotation(root.TransformDirection(lowerDirection), wristWorld - elbowWorld);

                collar.Place(root, shoulderWorld + upper * root.TransformVector(collar.restPosition - shoulder.restPosition), upper);
                deltoid.Place(root, shoulderWorld + upper * root.TransformVector(deltoid.restPosition - shoulder.restPosition), upper);
                shoulder.Place(root, shoulderWorld, upper);
                elbow.Place(root, elbowWorld, lower);
            }
        }
    }
}
