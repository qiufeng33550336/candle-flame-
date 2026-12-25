using System;
using UnityEngine;

namespace CandleFlame.Interactions
{
    /// <summary>Imported armatures can be empty or unrelated to the visible door. Bind the panel explicitly.</summary>
    public sealed class CorridorDoors : MonoBehaviour
    {
        [Serializable]
        public sealed class DoorBinding
        {
            public string key;
            public MeshRenderer panel;
            public bool hingeAtPositiveEdge;
            public bool requiresLivingRoom;
            public FocusObject interaction;
        }

        [SerializeField] Transform house;
        [SerializeField] FocusObject doorPrefab;
        [SerializeField] DoorBinding[] doors = Array.Empty<DoorBinding>();

        void Awake()
        {
            if (!house) return;
            var progress = GetComponent<LivingRoomProgress>();
            foreach (var binding in doors)
            {
                if (!binding.panel || !binding.panel.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh)
                {
                    Debug.LogWarning($"Door '{binding.key}' needs a panel MeshRenderer and MeshFilter.", this);
                    continue;
                }
                var bounds = PanelBounds(filter, house);
                bool alongX = bounds.size.x >= bounds.size.z;
                var span = alongX ? Vector3.right : Vector3.forward;
                float width = alongX ? bounds.size.x : bounds.size.z;
                var hinge = bounds.center + span * (width * .5f * (binding.hingeAtPositiveEdge ? 1 : -1));
                var focus = binding.interaction;
                if (!focus)
                {
                    if (!doorPrefab)
                    {
                        Debug.LogWarning($"Door '{binding.key}' needs an interaction prefab.", this);
                        continue;
                    }
                    focus = Instantiate(doorPrefab, house);
                }
                focus.name = binding.key;
                focus.key = binding.key;
                if (binding.requiresLivingRoom) focus.RoomGate = progress;
                focus.transform.SetParent(house, false);
                focus.transform.localPosition = hinge;
                focus.transform.localRotation = Quaternion.identity;
                focus.transform.localScale = Vector3.one;
                focus.leaf.localPosition = Vector3.zero;
                focus.leaf.localRotation = Quaternion.identity;
                focus.leaf.localScale = Vector3.one;
                focus.anchor.localPosition = bounds.center - hinge;
                focus.anchor.localRotation = Quaternion.identity;
                focus.anchor.localScale = bounds.size;
                focus.AttachDoorPanel(binding.panel.transform);
            }
        }

        public static Bounds PanelBounds(MeshFilter filter, Transform space)
        {
            var meshBounds = filter.sharedMesh.bounds;
            var matrix = space.worldToLocalMatrix * filter.transform.localToWorldMatrix;
            var bounds = new Bounds(matrix.MultiplyPoint3x4(meshBounds.center), Vector3.zero);
            for (int i = 0; i < 8; i++)
            {
                var corner = meshBounds.center + Vector3.Scale(meshBounds.extents,
                    new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                bounds.Encapsulate(matrix.MultiplyPoint3x4(corner));
            }
            return bounds;
        }
    }
}
