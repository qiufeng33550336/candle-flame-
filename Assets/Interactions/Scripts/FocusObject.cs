using UnityEngine;

namespace CandleFlame.Interactions
{
    public sealed class FocusObject : global::InteractableBase
    {
        public Kind kind;
        public string key;
        public Goods goods;
        public Transform anchor;
        public Transform opposite;
        public Transform leaf;
        [Tooltip("Optional imported door panel attached to the hinge on play.")]
        public Transform doorPanel;
        [Tooltip("Vertical clearance above the landing points in scene units. Zero uses the default.")]
        [Min(0)] public float crossingRise;
        public bool locked, completed, everLit;
        public float angle = 90, seconds = .8f;
        [Min(0)] public float holdSeconds = 5;
        public bool UsesTraversalKey => kind == Kind.Window || kind == Kind.Tunnel;
        internal LivingRoomProgress RoomGate { get; set; }
        public string DoorBlockReason => locked ? "无法开启，门已上锁" : RoomGate ? RoomGate.BlockReason : null;
        public bool Open { get; private set; }
        public bool Moving { get; private set; }
        Quaternion shut, swingStart, goal;
        float swingElapsed;

        public override void OnInteract()
        {
            var player = FindObjectOfType<InteractionController>();
            if (player) player.Request(this);
        }
        void Awake()
        {
            if (leaf) shut = leaf.localRotation;
            if (leaf && doorPanel) AttachDoorPanel(doorPanel);
        }

        public void AttachDoorPanel(Transform panel)
        {
            if (!leaf || !panel) return;
            doorPanel = panel;
            // Replace imported static colliders with the moving panel's interaction box.
            foreach (var collider in panel.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            foreach (var part in panel.GetComponentsInChildren<Transform>(true)) part.gameObject.isStatic = false;
            panel.SetParent(leaf, true);
            shut = leaf.localRotation;
        }

        public void Swing(Vector3 viewer)
        {
            if (DoorBlockReason != null || Moving || !leaf || !anchor) return;
            // The cross product gives the direction the free edge travels for positive yaw.
            Vector3 edge = leaf.parent.TransformDirection(shut * (anchor.localPosition));
            float sign = Vector3.Dot(Vector3.Cross(leaf.up, edge), viewer - leaf.position) > 0 ? -1 : 1;
            goal = Open ? shut : shut * Quaternion.Euler(0, sign * angle, 0);
            swingStart = leaf.localRotation;
            swingElapsed = 0f;
            Moving = true;
        }

        void Update()
        {
            if (!Moving || Time.timeScale == 0) return;
            float nextElapsed = swingElapsed + Time.deltaTime;
            float progress = Mathf.Clamp01(nextElapsed / Mathf.Max(.01f, seconds));
            var old = leaf.localRotation;
            leaf.localRotation = Quaternion.Slerp(swingStart, goal, Mathf.SmoothStep(0f, 1f, progress));
            foreach (var hit in Physics.OverlapBox(anchor.position, anchor.lossyScale * .5f, anchor.rotation))
            {
                if (!(hit is CharacterController)) continue;
                leaf.localRotation = old;
                return;
            }
            swingElapsed = nextElapsed;
            if (progress < 1f) return;
            Moving = false;
            Open = !Open;
        }
    }
}
