using System;
using System.Linq;
using UnityEngine;

namespace CandleFlame.Interactions
{
    public sealed class CorridorDoors : MonoBehaviour
    {
        [SerializeField] Transform house;

        void Awake()
        {
            if (!house) return;

            foreach (var model in house.GetComponentsInChildren<Transform>(false))
            {
                if (!IsImportedPart(model.name, "woodenDoor_01_v1_ANIM.fbx")) continue;
                AddDoor(model);
            }
        }

        void AddDoor(Transform model)
        {
            var parts = model.GetComponentsInChildren<Transform>(false);
            var panel = parts.FirstOrDefault(part => IsImportedPart(part.name, "Door"));
            var bone = parts.FirstOrDefault(part => IsImportedPart(part.name, "DoorBone"));
            var skin = model.GetComponentsInChildren<SkinnedMeshRenderer>()
                .FirstOrDefault(renderer => bone && renderer.bones.Contains(bone));
            var visual = panel ? panel.GetComponentInChildren<Renderer>() : null;
            if (!visual) visual = skin;
            if (!visual || (!skin && !panel))
            {
                Debug.LogWarning("Interior door mesh could not be resolved.", model);
                return;
            }

            var bounds = visual.bounds;
            bool alongX = bounds.size.x >= bounds.size.z;
            var span = alongX ? Vector3.right : Vector3.forward;
            float width = alongX ? bounds.size.x : bounds.size.z;
            float depth = alongX ? bounds.size.z : bounds.size.x;
            if (width < .01f || bounds.size.y < .01f) return;

            var movingPart = skin ? bone : panel;
            float edge = Vector3.Dot(movingPart.position - bounds.center, span);
            var hingePosition = bounds.center + span * (edge > 0f ? width * .5f : -width * .5f);
            if (skin) hingePosition = new Vector3(bone.position.x, bounds.center.y, bone.position.z);

            foreach (var animator in model.GetComponentsInChildren<Animator>())
                animator.enabled = false;
            foreach (var animation in model.GetComponentsInChildren<Animation>())
                animation.enabled = false;
            if (panel)
                foreach (var collider in panel.GetComponentsInChildren<Collider>())
                    collider.enabled = false;

            const string importedName = "woodenDoor_01_v1_ANIM.fbx";
            string suffix = model.name.Length > importedName.Length
                ? model.name.Substring(importedName.Length + 1)
                : "000";
            var door = new GameObject("CorridorDoor_" + suffix);
            door.SetActive(false);
            door.transform.SetParent(transform, false);
            door.transform.position = hingePosition;
            var hinge = new GameObject("Hinge").transform;
            hinge.SetParent(door.transform, false);
            var hitbox = new GameObject("Panel").transform;
            hitbox.SetParent(hinge, false);
            hitbox.position = bounds.center;
            depth = Mathf.Min(depth, width * .16f);
            depth = Mathf.Max(depth, width * .045f);
            hitbox.localScale = alongX
                ? new Vector3(width, bounds.size.y, depth)
                : new Vector3(depth, bounds.size.y, width);
            hitbox.gameObject.AddComponent<BoxCollider>();

            var focus = door.AddComponent<FocusObject>();
            focus.kind = Kind.Door;
            focus.key = door.name;
            focus.anchor = hitbox;
            focus.leaf = hinge;
            focus.doorPanel = movingPart;
            door.SetActive(true);
        }

        static bool IsImportedPart(string name, string original)
        {
            if (name.Equals(original, StringComparison.OrdinalIgnoreCase)) return true;
            if (!name.StartsWith(original + ".", StringComparison.OrdinalIgnoreCase)) return false;
            return int.TryParse(name.Substring(original.Length + 1), out _);
        }
    }
}
