using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace CandleFlame.Interactions
{
    [RequireComponent(typeof(CharacterController), typeof(InteractionHud))]
    public sealed class InteractionController : MonoBehaviour
    {
        public InventoryPort bag;
        public Camera view;
        public bool testControls;
        public Behaviour[] suspend;
        [Tooltip("Scene units per metre for props and traversal. Zero derives scale from the player height.")]
        [SerializeField, Min(0)] float interactionUnitsPerMeter;
        public float reach = 2.6f, useSeconds = 5;
        public GameObject[] props;
        public GameObject matchPrefab, flamePrefab;
        public event Action<string, string> Report;
        public event Action<FocusObject> StandFirstLit;
        public event Action<Vector3, GameObject> Impact;
        public event Action<bool> InspectionChanged;
        /// <summary>火柴自然烧完时触发；用火柴去点东西而主动熄灭的不触发。</summary>
        public event Action MatchExpired;
        public void SetInspection(bool active)
        {
            Suspend(active);
            InspectionChanged?.Invoke(active);
        }
        public readonly List<Goods> archive = new List<Goods>();
        public int Filled { get; private set; }
        public float MatchTime { get; private set; }
        public bool Busy { get; private set; }
        public float Progress { get; private set; }
        public string Prompt { get; private set; }
        public bool Gamepad { get; private set; }
        public bool ExternalPrompt { get; private set; }

        enum Move { None, Take, Door, Cross, Strike, Light, Hearth, Place, Retrieve, Kindle, Throw, Fill, Read }
        CharacterController body;
        InteractionHud hud;
        Transform eye, grip;
        FirstPersonHands firstPersonHands;
        bool matchInLeftHand, changingThrowFov;
        float throwBaseFov;
        bool throwFollowThrough;
        Vector3 throwHandPosition;
        GameObject throwHandTarget;
        [SerializeField, Range(0, 12)] float throwFovChange = 6f;
        // Local mesh heights of Wax.asset and Stick.asset, excluding the flame.
        const float CandleHeight = .32f;
        const float MatchHeight = .218f;
        const float FlameContactHeight = .176f;
        float unit;
        Vector3 footOffset;
        Goods shown;
        GameObject hand, match, matchFlame, glow;
        GameObject offhandCandle;
        Goods offhandCandleGoods;
        FocusObject target, pending;
        Move holding;
        public bool IsHolding => holding != Move.None;
        bool ownsLock;
        float pitch, elapsed;
        Vector3 home = new Vector3(.16f, -.205f, .52f);
        [SerializeField] Vector3 matchHome = new Vector3(.24f, -.22f, .54f);
        [SerializeField] float matchTilt = 16f;
        readonly List<Behaviour> disabled = new List<Behaviour>();
        readonly HashSet<Item> spoken = new HashSet<Item>();
        Vector3 initialEye, safeSpot;
        Quaternion initialRotation;
        float initialHeight;
        Vector3 initialCenter;
        bool crossing, dead;
        PlayerInteraction shared;
        InputAction action;
        InputAction useAction;
        public void Request(FocusObject item) => pending = item;
        void Start()
        {
            body = GetComponent<CharacterController>();
            hud = GetComponent<InteractionHud>();
            eye = view.transform;
            unit = interactionUnitsPerMeter > 0 ? interactionUnitsPerMeter : body.height / 1.8f;
            footOffset = body.center - Vector3.up * (body.height * .5f);
            grip = new GameObject("Held Item Pivot").transform;
            grip.SetParent(eye, false);
            grip.localScale = Vector3.one * unit;
            firstPersonHands = new FirstPersonHands(grip, view);
            if (testControls) Cursor.lockState = CursorLockMode.Locked;
            shared = GetComponent<PlayerInteraction>();
            if (shared)
            {
                testControls = false;
                reach = shared.MaxInteractionDistance;
                action = GetComponent<PlayerMotor>().InputActions.FindAction("Gameplay/Interact", true);
                useAction = GetComponent<PlayerMotor>().InputActions.FindAction("Gameplay/ItemUse", true);
                useAction.Enable();
                suspend = new Behaviour[] { GetComponent<PlayerLook>(), GetComponent<PlayerMotor>(), shared };
            }
            SyncHand();
        }

        void OnEnable()
        {
            if (useAction != null) useAction.Enable();
        }

        [SerializeField, Range(0, 40)] float knifeForwardTilt = 16f;
        [SerializeField, Range(0, 35)] float knifeInwardAngle = 15f;

        void RestoreHeldPose()
        {
            // The cleaver prefab has its edge along +X and the handle-to-tip axis along +Y.
            var rotation = shown?.item == Item.Knife
                ? Quaternion.Euler(0, -knifeInwardAngle, 0) *
                  Quaternion.Euler(knifeForwardTilt, 0, 0) * Quaternion.Euler(0, -90, 0)
                : Quaternion.identity;
            hand.transform.SetLocalPositionAndRotation(home, rotation);
        }

        void SyncHand()
        {
            if (shown != bag.Held)
            {
                if (hand) Destroy(hand);
                glow = null;
                shown = bag.Held;
                if (shown != null && shown.item != Item.Matches)
                {
                    hand = Instantiate(Model(shown), grip);
                    RestoreHeldPose();
                }
            }
            bool candle = shown != null && shown.lit;
            if (candle && !glow) glow = SpawnCandleFlame(hand.transform);
            if (!candle && glow) Destroy(glow);
            SyncOffhandCandle();
            if (!Busy) SyncMatch();
        }

        // 火焰预制体是火柴/蜡烛共用的：给蜡烛实例的光切到更亮的蜡烛档。
        GameObject SpawnCandleFlame(Transform parent)
        {
            var flame = Instantiate(flamePrefab, parent);
            var fire = flame.GetComponent<global::CflMatchLight>();
            if (fire != null) fire.UseCandlePreset();
            return flame;
        }

        // 主手换到别的东西时，把还点着的蜡烛放到副手；位置和“火柴换到副手”那个点一样（matchHome 的镜像）。
        void SyncOffhandCandle()
        {
            bool mainIsLitCandle = shown != null && shown.item == Item.Candle && shown.lit;
            Goods source = null;
            if (!mainIsLitCandle)
            {
                for (int i = 0; i < bag.Slots.Count; i++)
                {
                    Goods g = bag.Slots[i];
                    if (g != null && g.item == Item.Candle && g.lit && !ReferenceEquals(g, shown))
                    {
                        source = g;
                        break;
                    }
                }
            }

            if (ReferenceEquals(source, offhandCandleGoods) && (source == null || offhandCandle != null)) return;
            if (offhandCandle) Destroy(offhandCandle);
            offhandCandle = null;
            offhandCandleGoods = source;
            if (source == null) return;

            offhandCandle = Instantiate(Model(source), grip);
            offhandCandle.transform.SetLocalPositionAndRotation(
                new Vector3(-matchHome.x, matchHome.y, matchHome.z), Quaternion.identity);
            SpawnCandleFlame(offhandCandle.transform);
        }

        void CreateMatch()
        {
            match = Instantiate(matchPrefab, grip);
            match.transform.localScale = Vector3.one * (CandleHeight * .5f / MatchHeight);
        }

        void SyncMatch()
        {
            bool selected = shown?.item == Item.Matches;
            if (MatchTime <= 0)
            {
                if (matchFlame) Destroy(matchFlame);
                if (!selected || shown.matches <= 0)
                {
                    if (match) Destroy(match);
                    match = null;
                    return;
                }
            }
            if (!match) CreateMatch();
            // 副手已经有蜡烛了就让出同一个位置：火柴模型先藏起来（MatchTime 照样走），没蜡烛时再显示。
            bool hiddenByOffhandCandle = !selected && offhandCandle != null;
            if (match.activeSelf == hiddenByOffhandCandle) match.SetActive(!hiddenByOffhandCandle);
            // Keep an already lit match clear of a newly equipped candle.
            Vector3 position = matchHome;
            if (!selected) position.x = -position.x;
            match.transform.SetLocalPositionAndRotation(position,
                Quaternion.Euler(0, 0, selected ? matchTilt : -matchTilt));
        }

        public GameObject Model(Goods g) => g.displayPrefab ? g.displayPrefab : props[(int)g.item];

        Quaternion unframedEyeRotation;
        bool reachFrameApplied;
        float reachPitch;

        void RestoreReachFrame()
        {
            if (!reachFrameApplied) return;
            eye.localRotation = unframedEyeRotation;
            grip.localRotation = Quaternion.identity;
            reachFrameApplied = false;
        }

        void FrameReach()
        {
            float pitchNeeded = reaching && firstPersonHands != null ? firstPersonHands.RequiredReachPitch : 0f;
            reachPitch = Mathf.Max(pitchNeeded, Mathf.MoveTowards(reachPitch, pitchNeeded, 145f * Time.deltaTime));
            if (reachPitch <= 0f) return;

            // Keep interaction targets and props in the original camera space.
            unframedEyeRotation = eye.localRotation;
            Quaternion offset = Quaternion.Euler(-reachPitch, 0f, 0f);
            eye.localRotation = unframedEyeRotation * offset;
            grip.localRotation = Quaternion.Inverse(offset);
            reachFrameApplied = true;
        }

        void Update()
        {
            RestoreReachFrame();
            if (dead || hud.Inspecting || Time.timeScale == 0) return;
            if (MatchTime > 0f)
            {
                MatchTime = Mathf.Max(0f, MatchTime - Time.deltaTime);
                if (MatchTime <= 0f) MatchExpired?.Invoke();
            }
            // 点着的蜡烛不管在主手还是副手都要继续烧；以前只烧 bag.Held 那根，换手就停表了。
            for (int i = bag.Slots.Count - 1; i >= 0; i--)
            {
                Goods g = bag.Slots[i];
                if (g == null || g.item != Item.Candle || !g.lit) continue;
                g.remaining -= Time.deltaTime;
                if (g.remaining <= 0f)
                {
                    g.lit = false;
                    if (g.count > 1)
                    {
                        // 一摞里烧完一根：只扣一根，剩下的回到没点过的状态。
                        if (bag.RemoveOne(g)) g.remaining = 150f;
                        else bag.Remove(g);
                    }
                    else
                    {
                        bag.Remove(g);
                    }
                    hud.Toast("蜡烛已燃尽");
                }
            }
            SyncHand();
            if (Busy) return;
            if (testControls) Walk();
            if (IsHolding) return;
            SyncHand();
            if ((Input.GetKeyDown(KeyCode.Tab) || InteractionHud.OpenArchive) && archive.Count > 0)
                hud.Show(archive[archive.Count - 1], InteractionHud.OpenArchive);
            else if ((Input.GetKeyDown(KeyCode.I) || InteractionHud.OpenHeld) && shown != null)
                hud.Show(shown, InteractionHud.OpenHeld);
            if (hud.Inspecting) Clear();
        }

        void Walk()
        {
            if (Input.GetKeyDown(KeyCode.Escape)) Cursor.lockState = CursorLockMode.None;
            if (Input.GetMouseButtonDown(0)) Cursor.lockState = CursorLockMode.Locked;
            if (Cursor.lockState != CursorLockMode.Locked) return;
            transform.Rotate(0, Input.GetAxis("Mouse X") * 2, 0);
            pitch = Mathf.Clamp(pitch - Input.GetAxis("Mouse Y") * 2, -80, 80);
            eye.localRotation = Quaternion.Euler(pitch,0,0);
            Vector3 direction = new Vector3(Input.GetAxisRaw("Horizontal"),0,Input.GetAxisRaw("Vertical"));
            body.SimpleMove(transform.TransformDirection(Vector3.ClampMagnitude(direction,1)) * 3);
        }

        void UpdateFirstPersonHands()
        {
            if (firstPersonHands == null) return;
            if (dead || hud.Inspecting)
            {
                firstPersonHands.Pose(null, default, null, default, true);
                return;
            }

            GameObject left = offhandCandle;
            var leftGrip = FirstPersonHands.Grip.Cylinder;
            GameObject right = moving ? moving : hand;
            var rightGrip = moving ? FirstPersonHands.Grip.Candy : shown?.item == Item.Document
                ? FirstPersonHands.Grip.Flat : FirstPersonHands.Grip.Cylinder;

            if (!moving && shown?.item == Item.Bottle) rightGrip = FirstPersonHands.Grip.Bottle;
            if (!moving && shown?.item == Item.Knife) rightGrip = FirstPersonHands.Grip.Handle;
            if (strikingBox)
            {
                left = strikingBox;
                leftGrip = FirstPersonHands.Grip.Box;
                right = match;
                rightGrip = FirstPersonHands.Grip.Pinch;
            }
            else if (match && match.activeInHierarchy)
            {
                if (matchInLeftHand || shown?.item != Item.Matches)
                {
                    left = match;
                    leftGrip = FirstPersonHands.Grip.Pinch;
                }
                else
                {
                    right = match;
                    rightGrip = FirstPersonHands.Grip.Pinch;
                }
            }
            if (throwFollowThrough || returningHand)
            {
                if (!throwHandTarget)
                {
                    throwHandTarget = new GameObject("Throw Hand Target");
                    throwHandTarget.transform.SetParent(grip, false);
                }
                throwHandTarget.transform.localPosition = returningHand ? releasePoint : throwHandPosition;
                right = throwHandTarget;
                rightGrip = FirstPersonHands.Grip.Release;
            }
            firstPersonHands.Pose(left, leftGrip, right, rightGrip, Busy, reaching);
        }

        void LateUpdate()
        {
            UpdateFirstPersonHands();
            FrameReach();
            if (dead || Busy || hud.Inspecting || Time.timeScale == 0)
            {
                pending = null;
                Clear();
                return;
            }
            FocusObject focus = null;
            bool down = Input.GetKeyDown(KeyCode.F) || Input.GetKeyDown(KeyCode.JoystickButton0);
            bool pressed = Input.GetKey(KeyCode.F) || Input.GetKey(KeyCode.JoystickButton0);
            if (down) Gamepad = Input.GetKeyDown(KeyCode.JoystickButton0);
            bool cross = Input.GetKeyDown(KeyCode.Space) || Keyboard.current?.spaceKey.wasPressedThisFrame == true ||
                         UnityEngine.InputSystem.Gamepad.current?.buttonSouth.wasPressedThisFrame == true;
            if (IsHolding)
            {
                if (shared) pressed = action.IsPressed();
                if (!pressed || (target != null && !target.isActiveAndEnabled) ||
                    (target == null && !ReferenceEquals(target,null)) || bag.Held != shown)
                {
                    Clear();
                    return;
                }
                AdvanceHold();
                return;
            }
            if (shared)
            {
                var current = shared.CurrentInteractable;
                focus = current as FocusObject;
                ExternalPrompt = current != null;
                // F 只负责和场景里的东西交互；手里道具的使用走鼠标左键（useAction）。
                down = focus && pending == focus;
                pending = null;
                pressed = focus && action.IsPressed();
                Gamepad = InputDeviceTracker.LastWasGamepad;
                if (PlayerInteraction.InteractionLocked || (current != null && !focus))
                {
                    Clear();
                    return;
                }
                if (focus && focus.GetComponentInChildren<Collider>() is Collider col &&
                    Vector3.Distance(col.ClosestPoint(eye.position),eye.position) > reach)
                {
                    Clear();
                    return;
                }
            }
            else if (Physics.Raycast(eye.position, eye.forward, out var hit, reach))
                focus = hit.collider.GetComponentInParent<FocusObject>();

            var choice = Choose(focus, out string label);
            Prompt = focus ? label : null;

            // 使用物品：鼠标左键、点了就生效，不再长按蓄力。报纸等同按 Tab 打开档案查看器。
            if (useAction != null && useAction.WasPerformedThisFrame())
            {
                InputDeviceTracker.Notify(useAction);
                Move itemChoice = Choose(null, out string itemLabel);
                if (itemChoice == Move.Read)
                {
                    if (archive.Count > 0) hud.Show(archive[archive.Count - 1], false);
                    return;
                }
                if (itemChoice == Move.Strike || itemChoice == Move.Light || itemChoice == Move.Throw)
                {
                    StartCoroutine(Animate(itemChoice, null));
                    return;
                }
            }

            if (choice == Move.Cross)
            {
                if (cross && focus.anchor && focus.opposite) StartCoroutine(Traverse(focus));
                return;
            }
            if (down && holding == Move.None)
            {
                if (choice == Move.Take) { Pickup(focus); return; }
                if (choice == Move.Door)
                {
                    if (focus.DoorBlockReason is string reason) hud.Toast(reason);
                    else focus.Swing(eye.position);
                    return;
                }
                if (choice == Move.None) return;
                holding = choice;
                target = focus;
                if (!focus) Prompt = choice == Move.Strike ? "划燃火柴" : label;
                if (shared)
                {
                    ownsLock = true;
                    PlayerInteraction.InteractionLocked = true;
                    ExternalPrompt = false;
                }
            }
            if (IsHolding) AdvanceHold();
        }

        void AdvanceHold()
        {
            elapsed += Time.deltaTime;
            Progress = Mathf.Clamp01(elapsed / Mathf.Max(.01f, target ? target.holdSeconds : useSeconds));
            if (Progress < 1) return;
            var choice = holding;
            var focus = target;
            Clear();
            if (focus && Choose(focus,out _) != choice) return;
            StartCoroutine(Animate(choice, focus));
        }

        void Clear()
        {
            if (ownsLock) PlayerInteraction.InteractionLocked = false;
            ownsLock = false;
            holding = Move.None;
            elapsed = Progress = 0;
            Prompt = null;
            target = null;
        }

        Goods Matches()
        {
            foreach (var g in bag.Slots) if (g.item == Item.Matches) return g;
            return null;
        }

        Move Choose(FocusObject f, out string label)
        {
            label = null;
            bool canStrike = MatchTime > 0 || Matches()?.matches > 0;
            bool candle = shown?.item == Item.Candle;
            if (f)
            {
                switch (f.kind)
                {
                    case Kind.Door:
                        if (f.Moving) return Move.None;
                        label = f.DoorBlockReason != null ? "已上锁" : f.Open ? "关门" : "开门";
                        return Move.Door;
                    case Kind.Window:
                    case Kind.Tunnel:
                        // 手柄用 A（和交互同一颗键），键盘仍是空格。
                        if (InputDeviceTracker.LastWasGamepad)
                            label = f.kind == Kind.Window ? "翻窗" : "穿洞";
                        else
                            label = f.kind == Kind.Window ? "空格 · 翻窗" : "空格 · 穿洞";
                        return Move.Cross;
                    case Kind.Pickup:
                        if (f.goods.item == Item.Knife && archive.Count < 3)
                        {
                            label = "还需要收集线索";
                            return Move.None;
                        }
                        label = "拾取" + f.goods.title;
                        return Move.Take;
                    case Kind.Sock:
                        label = f.completed ? "已放糖" : "放入糖果";
                        return f.completed ? Move.None : Move.Fill;
                    case Kind.Hearth:
                        label = "壁炉点燃蜡烛";
                        if (candle && !shown.lit) return Move.Hearth;
                        label = "请手持未点燃的蜡烛";
                        return Move.None;
                    case Kind.Stand:
                        if (f.goods == null || string.IsNullOrEmpty(f.goods.title))
                        {
                            label = candle ? "放置蜡烛" : "需要蜡烛";
                            return candle ? Move.Place : Move.None;
                        }
                        if (!f.goods.lit && canStrike && (shown?.item == Item.Matches || MatchTime > 0))
                        {
                            label = "点燃烛台";
                            return Move.Kindle;
                        }
                        label = "取回蜡烛";
                        return Move.Retrieve;
                }
            }
            if (shown?.item == Item.Bottle) { label = "投掷酒瓶"; return Move.Throw; }
            if (shown?.item == Item.Document)
            {
                if (archive.Count <= 0) return Move.None;
                label = "阅读报纸";
                return Move.Read;
            }
            if (shown?.item == Item.Matches && MatchTime <= 0)
            {
                return canStrike ? Move.Strike : Move.None;
            }
            if (candle && !shown.lit && canStrike)
            { label = "点燃蜡烛"; return Move.Light; }
            return Move.None;
        }

        public bool TryGuard()
        {
            foreach (var item in bag.Slots)
            {
                if (item.item != Item.Knife || item.guarded) continue;
                item.guarded = true;
                bag.Changed(item);
                Report?.Invoke("Guard", item.title);
                return true;
            }
            return false;
        }

        public void Pickup(FocusObject f)
        {
            if (!f || !f.gameObject.activeInHierarchy || f.kind != Kind.Pickup || Busy || dead) return;
            var g = f.goods;
            if (g.item == Item.Knife && archive.Count < 3) return;
            bool paper = g.item == Item.Document;
            if (paper)
            {
                if (archive.Exists(entry => entry.id == g.id)) return;
                archive.Add(g);
            }
            else if (!bag.CanAdd(g) || !bag.TryAdd(g))
            {
                hud.Toast("背包已满，无法拾取");
                return;
            }
            f.gameObject.SetActive(false);
            Destroy(f.gameObject);
            Clear();
            hud.Toast(g.title + "已拾取");
            if (spoken.Add(g.item))
            {
                if (paper) hud.Say("一些积灰的纸张，也许记录了什么关于这里的东西吧。");
                if (g.item == Item.Bottle) hud.Say("空着的酒瓶，扔出去砸人会很痛吧");
                if (g.item == Item.Knife) hud.Say("我会...亲手了断这一切");
            }
            if (paper)
            {
                if (archive.Count == 3)
                {
                    hud.Toast("厨房里有重要道具已解锁使用了。");
                    Report?.Invoke("KnifeUnlocked", f.key);
                }
                hud.Show(g, Gamepad);
            }
            Report?.Invoke("Pickup", f.key);
        }

        public void Suspend(bool value)
        {
            if (value)
            {
                if (suspend == null) return;
                // PlayerLook releases the cursor on disable. Only the inspection UI should unlock it.
                var cursorMode = Cursor.lockState;
                bool cursorVisible = Cursor.visible;
                foreach (var component in suspend)
                    if (component && component.enabled)
                    {
                        disabled.Add(component);
                        component.enabled = false;
                    }
                Cursor.lockState = cursorMode;
                Cursor.visible = cursorVisible;
            }
            else if (!dead)
            {
                foreach (var component in disabled) if (component) component.enabled = true;
                disabled.Clear();
            }
        }

        GameObject moving;
        bool reaching, returningHand;
        Vector3 releasePoint;
        IEnumerator Animate(Move move, FocusObject f)
        {
            Busy = true;
            Suspend(true);
            Goods item = shown;
            if (move == Move.Strike || move == Move.Light || move == Move.Kindle)
            {
                if (MatchTime <= 0)
                {
                    var box = Matches();
                    if (box == null || box.matches <= 0) { Finish(); yield break; }
                    strikingBox = Instantiate(props[(int)Item.Matches],grip);
                    // The held case spans roughly one palm. Keep the hand rig and world pickup unchanged.
                    strikingBox.transform.localScale *= .42f;
                    var restingBox = new Vector3(-.14f, -.42f, .56f);
                    var caseRotation = Quaternion.Euler(-45f, 7f, 173f);
                    strikingBox.transform.SetLocalPositionAndRotation(restingBox, caseRotation);
                    yield return Slide(strikingBox.transform, new Vector3(-.114f, -.154f, .46f), 173f, .28f,
                        _ => strikingBox.transform.localRotation = caseRotation);
                    yield return new WaitForSeconds(.15f);
                    if (!match)
                    {
                        CreateMatch();
                        match.transform.localPosition = matchHome;
                    }
                    // Pull the match head along the exposed long edge of the tilted box.
                    var boxPose = strikingBox.transform;
                    Vector3 strip = grip.InverseTransformPoint(boxPose.TransformPoint(new Vector3(0, -.067f, -.031f)));
                    Vector3 across = grip.InverseTransformVector(boxPose.TransformVector(Vector3.right * .075f));
                    yield return Slide(match.transform, MatchBase(strip + across, 65f), 65f, .25f);
                    yield return Slide(match.transform, MatchBase(strip - across, 65f), 65f, .16f);
                    matchFlame = Instantiate(flamePrefab, match.transform);
                    MatchTime = 30;
                    box.matches--;
                    bag.Changed(box);
                    Report?.Invoke("Strike", box.matches.ToString());
                    yield return Slide(match.transform,matchHome,matchTilt,.22f);
                    yield return Slide(strikingBox.transform, restingBox, 173f, .18f,
                        _ => strikingBox.transform.localRotation = caseRotation);
                    ReleaseBox();
                }
                if (move == Move.Light || move == Move.Kindle)
                {
                    if (MatchTime <= 0 || !match) { Finish(); yield break; }
                    if (!f && !hand) { Finish(); yield break; }
                    matchInLeftHand = true;
                    reaching = f != null;
                    match.SetActive(true);
                    if (offhandCandle) offhandCandle.SetActive(false);
                    const float lightAngle = -33f;
                    // Meet the match at wrist height without lifting the forearm into view.
                    const float candleAngle = 32f;
                    Vector3 lightingPose = home + Vector3.down * .05f;
                    Vector3 wick = f
                        ? grip.InverseTransformPoint(f.anchor.position + f.anchor.up * (FlameContactHeight * unit))
                        : lightingPose + Quaternion.Euler(0, 0, candleAngle) * (Vector3.up * (CandleHeight * .5f));
                    yield return Slide(match.transform, new Vector3(-.22f, -.23f, .53f), -matchTilt, .21f);
                    yield return Slide(match.transform, MatchBase(wick + Vector3.left * .003f, lightAngle, FlameContactHeight), lightAngle, .42f, k =>
                    {
                        if (!f && hand)
                            hand.transform.SetLocalPositionAndRotation(Vector3.Lerp(home, lightingPose, k),
                                Quaternion.Euler(0, 0, candleAngle * k));
                    });
                    yield return new WaitForSeconds(.12f);
                    if (match && MatchTime > 0)
                    {
                        if (f) { f.goods.lit = true; RefreshStand(f); }
                        else if (bag.Held == item) Ignite(item);
                        MatchTime = 0;
                        if (f)
                        {
                            if (matchFlame) matchFlame.SetActive(false);
                            yield return Slide(match.transform, new Vector3(-matchHome.x, matchHome.y, matchHome.z), -matchTilt, .32f);
                        }
                        else if (hand)
                        {
                            match.SetActive(false);
                            yield return Slide(hand.transform, home, 0, .28f);
                        }
                    }
                }
            }
            else if (move == Move.Fill)
            {
                if (match) match.SetActive(false);
                if (hand) hand.SetActive(false);
                reaching = true;
                moving = Instantiate(props[5], grip);
                moving.transform.localScale *= .85f;
                moving.transform.localPosition = home + Vector3.down * .30f;
                var candyRotation = f.anchor.rotation;
                moving.transform.rotation = candyRotation;
                yield return Slide(moving.transform, home + new Vector3(.03f, .062f, .045f), 0, .25f, _ => moving.transform.rotation = candyRotation);
                yield return new WaitForSeconds(.38f);
                yield return InsertCandy(moving.transform, f.anchor);
                moving = null;
                var released = grip.InverseTransformPoint(f.anchor.TransformPoint(new Vector3(0f, -.035f, 0f)));
                f.completed = true;
                Filled++;
                Report?.Invoke("Filled", f.key);
                if (Filled == 4) Report?.Invoke("AllStockings", f.key);
                var rest = f.transform.localRotation;
                for (float t = 0; t < .38f; t += Time.deltaTime)
                {
                    Withdraw(released, t / .34f);
                    float sway = 6 * Mathf.Sin(2 * Mathf.PI * t / .38f) * (1 - t / .38f);
                    f.transform.localRotation = rest * Quaternion.Euler(0,0,sway);
                    yield return null;
                }
                f.transform.localRotation = rest;
            }
            else if (move == Move.Retrieve)
            {
                var candle = f.goods;
                if (!bag.CanAdd(candle) || !bag.TryAdd(candle)) hud.Toast("背包已满，无法拾取");
                else
                {
                    f.goods = null;
                    RefreshStand(f);
                    for (int i = 0; i < bag.Slots.Count; i++)
                    {
                        if (!ReferenceEquals(bag.Slots[i], candle)) continue;
                        bag.Select(i);
                        break;
                    }
                    SyncHand();
                    if (ReferenceEquals(bag.Held, candle) && hand)
                    {
                        reaching = true;
                        if (match) match.SetActive(false);
                        hand.transform.SetPositionAndRotation(f.anchor.position, f.anchor.rotation);
                        yield return Slide(hand.transform, home, 0, .5f);
                    }
                }
            }
            else if (move == Move.Throw)
            {
                throwBaseFov = view.fieldOfView;
                changingThrowFov = true;
                float chargedFov = Mathf.Clamp(throwBaseFov - throwFovChange, 1f, 179f);
                yield return Slide(hand.transform, home + new Vector3(.075f, .039f, -.08f), -22f, .48f,
                    t => view.fieldOfView = Mathf.Lerp(throwBaseFov, chargedFov, t));
                yield return Slide(hand.transform, new Vector3(.10f, -.21f, .62f), 20f, .17f);
                var releaseHand = hand ? hand.transform.localPosition : home;
                if (bag.Remove(item))
                {
                    var bottle = hand;
                    hand = null;
                    bottle.transform.SetParent(null,true);
                    var projectile = bottle.AddComponent<ThrownBottle>();
                    projectile.impact = (point, other) => Impact?.Invoke(point, other);
                    projectile.Launch(eye, body, unit);
                    throwFollowThrough = true;
                    throwHandPosition = releaseHand;
                }
                for (float t = 0f; t < .24f; t += Time.deltaTime)
                {
                    float blend = Mathf.SmoothStep(0f, 1f, t / .24f);
                    view.fieldOfView = Mathf.Lerp(chargedFov, throwBaseFov, blend);
                    throwHandPosition = Vector3.Lerp(releaseHand, home + Vector3.down * .35f, blend);
                    yield return null;
                }
            }
            else
            {
                bool hearth = move == Move.Hearth;
                reaching = true;
                if (hearth)
                    yield return Slide(hand.transform, grip.InverseTransformPoint(f.anchor.position), 46, .6f);
                else
                {
                    var socket = f.anchor;
                    var above = socket.position + socket.up * (.04f * unit);
                    var startRotation = hand.transform.rotation;
                    yield return Slide(hand.transform, grip.InverseTransformPoint(above), 0, .5f,
                        k => hand.transform.rotation = Quaternion.Slerp(startRotation, socket.rotation, k));
                    for (float t = 0; t < .23f; t += Time.deltaTime)
                    {
                        hand.transform.position = Vector3.Lerp(above, socket.position, Mathf.SmoothStep(0, 1, t / .23f));
                        yield return null;
                    }
                    hand.transform.position = socket.position;
                }
                if (item == bag.Held && hand)
                {
                    if (hearth)
                    {
                        Ignite(item);
                        yield return new WaitForSeconds(.3f);
                        yield return Slide(hand.transform,home,0,.55f);
                    }
                    else
                    {
                        bool fromStack = item.count > 1;
                        Goods placed = item;
                        bool canPlace;
                        if (fromStack)
                        {
                            // 一摞蜡烛只放一根上烛台：给烛台一根独立的副本，原格剩下一摞没点的。
                            placed = CloneGoods(item);
                            canPlace = bag.RemoveOne(item);
                            if (canPlace)
                            {
                                item.lit = false;
                                item.remaining = 150f;
                            }
                        }
                        else
                        {
                            canPlace = bag.Remove(item);
                        }

                        if (canPlace)
                        {
                            f.goods = placed;
                            RefreshStand(f);
                            var released = grip.InverseTransformPoint(hand.transform.position - hand.transform.up * (.067f * unit));
                            hand.SetActive(false);
                            Destroy(hand);
                            hand = null;
                            if (fromStack) shown = null; // 让 SyncHand 给剩下的一摞重新建手模
                            for (float t = 0; t < .34f; t += Time.deltaTime)
                            {
                                Withdraw(released, t / .34f);
                                yield return null;
                            }
                        }
                    }
                }
            }
            Finish();
        }

        void Withdraw(Vector3 from, float t)
        {
            returningHand = true;
            releasePoint = Vector3.Lerp(from, home + new Vector3(.12f, -.30f, 0f), Mathf.SmoothStep(0, 1, t));
        }

        void Ignite(Goods item)
        {
            item.lit = true;
            bag.Changed(item);
            Report?.Invoke("Ignite",item.title);
        }

        static Goods CloneGoods(Goods g)
        {
            return new Goods
            {
                item = g.item, title = g.title, description = g.description, text = g.text,
                id = g.id, matches = g.matches, remaining = g.remaining, lit = g.lit,
                guarded = g.guarded, displayPrefab = g.displayPrefab, count = 1,
            };
        }

        public void RefreshStand(FocusObject stand)
        {
            foreach (Transform old in stand.anchor) Destroy(old.gameObject);
            if (stand.goods != null && !string.IsNullOrEmpty(stand.goods.title))
            {
                var model = Instantiate(Model(stand.goods),stand.anchor);
                if (stand.goods.lit)
                {
                    SpawnCandleFlame(model.transform);
                    if (!stand.everLit)
                    {
                        stand.everLit = true;
                        Report?.Invoke("FirstLight",stand.key);
                        StandFirstLit?.Invoke(stand);
                    }
                }
            }
            Report?.Invoke(stand.goods?.lit == true ? "Lit" : "Unlit",stand.key);
        }

        IEnumerator InsertCandy(Transform candy, Transform opening)
        {
            // Approach in the stocking's frame, independent of camera pitch and yaw.
            candy.SetParent(opening, true);
            var mesh = candy.GetComponentInChildren<MeshRenderer>();
            var block = new MaterialPropertyBlock();
            mesh.GetPropertyBlock(block);
            yield return Slide(candy, Vector3.up * .145f, 0, .52f);
            // Store the rim in mesh space so the cut follows the stocking as it sways.
            for (float t = 0; ; t += Time.deltaTime)
            {
                float depth = Mathf.SmoothStep(.145f, 0, t / .32f);
                candy.localPosition = Vector3.up * depth;
                var toOpening = opening.worldToLocalMatrix * mesh.localToWorldMatrix;
                block.SetVector("_RimPlane", toOpening.GetRow(1));
                mesh.SetPropertyBlock(block);
                if (t >= .32f) break;
                yield return null;
            }
        }

        Vector3 MatchBase(Vector3 tip, float roll, float height = .153f) =>
            tip - Quaternion.Euler(0f, 0f, roll) * (Vector3.up * (height * match.transform.localScale.y));

        static IEnumerator Slide(Transform piece, Vector3 to, float roll, float duration, Action<float> onProgress = null)
        {
            Vector3 from = piece.localPosition;
            Quaternion angle = piece.localRotation;
            for (float t = 0; piece && t < duration; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0,1,t/duration);
                piece.localPosition = Vector3.Lerp(from,to,k);
                piece.localRotation = Quaternion.Slerp(angle,Quaternion.Euler(0,0,roll),k);
                onProgress?.Invoke(k);
                yield return null;
            }
            if (piece)
            {
                piece.localPosition = to;
                piece.localRotation = Quaternion.Euler(0,0,roll);
                onProgress?.Invoke(1f);
            }
        }

        bool Blocked(Vector3 feet, float height)
        {
            float r = Mathf.Min(body.radius * .94f, height * .47f);
            foreach (var c in Physics.OverlapCapsule(feet + Vector3.up * (r+.04f*unit),
                feet + Vector3.up * (height-r),r,~0,QueryTriggerInteraction.Ignore))
                if (!c.transform.IsChildOf(transform)) return true;
            return false;
        }

        public IEnumerator Traverse(FocusObject f)
        {
            if (Busy || dead) yield break;
            safeSpot = transform.position + footOffset;
            var a = f.anchor.position;
            var b = f.opposite.position;
            Vector3 end = Vector3.Distance(safeSpot,a) < Vector3.Distance(safeSpot,b) ? b : a;
            bool tunnel = f.kind == Kind.Tunnel;
            initialHeight = body.height;
            initialCenter = body.center;
            initialEye = eye.localPosition;
            initialRotation = eye.localRotation;
            if (Blocked(end,initialHeight)) { hud.Toast("出口被挡住了"); yield break; }
            Busy = crossing = true;
            Suspend(true);
            body.enabled = false;
            body.height = Mathf.Max(.85f*unit,body.radius*2);
            body.center = footOffset + Vector3.up * body.height/2;
            float duration = tunnel ? 2 : 1.2f;
            // Target an absolute height above the feet, independent of standing eye height.
            float standingEye = initialEye.y - footOffset.y;
            float crossingEye = Mathf.Min(standingEye, (tunnel ? .60f : 1.17f) * unit);
            // Align with the near landing before lifting, so diagonal approaches clear the jambs.
            Vector3 start = end == a ? b : a;
            bool clear = true;
            float rise = f.crossingRise > 0 ? f.crossingRise : (tunnel ? 0 : 1.05f * unit);
            // A raised exterior landing must not add its height to the window sill.
            float clearance = Mathf.Min(start.y, end.y) + rise;
            var axis = f.transform.forward;
            var direction = axis * Mathf.Sign(Vector3.Dot(end-start, axis));
            var forward = Quaternion.Inverse(eye.parent.rotation) * Quaternion.LookRotation(direction);
            for (float t=0; t < duration; t += Time.deltaTime)
            {
                float u = t/duration;
                float amount = Mathf.SmoothStep(0,1,Mathf.Min(u,1-u)*4);
                float step = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.21f,.79f,u));
                Vector3 approach = Vector3.Lerp(safeSpot, start, Mathf.SmoothStep(0,1,u / .21f));
                Vector3 position = Vector3.Lerp(approach,end,step);
                if (tunnel)
                {
                    // Follow the lip of the opening without adding the full rise to the higher floor.
                    float uphill = start.y < end.y ? step : 1f - step;
                    float crest = Mathf.Max(clearance, Mathf.Max(start.y, end.y) + .04f * unit);
                    float floor = Mathf.Lerp(clearance, crest, Mathf.SmoothStep(0, 1,
                        Mathf.InverseLerp(.30f, .59f, uphill)));
                    position.y = Mathf.Lerp(position.y, floor, amount);
                }
                else
                {
                    // Stay in the opening until clear of the frame, then move to the offset landing.
                    Vector3 lateral = Vector3.Project(position - f.transform.position, f.transform.right);
                    float alignment = Mathf.SmoothStep(0, 1, Mathf.Min(step, 1-step) * 3);
                    position -= lateral * alignment;
                    position.y = Mathf.Lerp(position.y, clearance, amount);
                }
                if (Blocked(position, tunnel ? .70f * unit : body.height))
                {
                    clear = false;
                    hud.Toast("通道被挡住了");
                    break;
                }
                transform.position = position - footOffset;
                float offset = crossingEye - standingEye;
                eye.localPosition = initialEye + Vector3.up * amount * (offset + .035f * unit * Mathf.Sin(25*u));
                // Leave the upward aiming pitch behind when descending from a window.
                var baseRotation = !tunnel && u >= .5f ? Quaternion.identity : initialRotation;
                eye.localRotation = Quaternion.Slerp(baseRotation, forward, amount) *
                    Quaternion.Euler((tunnel ? 1 : 9)*amount, 0, (tunnel ? 2 : 10)*amount);
                yield return null;
            }
            bool landed = clear && !Blocked(end,initialHeight);
            if (landed) safeSpot = end;
            Finish(levelView: landed && !tunnel);
        }

        public void Interrupt(bool death = false)
        {
            dead = death;
            StopAllCoroutines();
            if (hud && hud.Inspecting) hud.Close();
            Clear();
            Finish();
        }

        void Finish(bool levelView = false)
        {
            ReleaseBox();
            RestoreReachFrame();
            reachPitch = 0f;
            reaching = returningHand = false;
            if (hand) hand.SetActive(true);
            matchInLeftHand = throwFollowThrough = false;
            if (offhandCandle) offhandCandle.SetActive(true);
            if (changingThrowFov && view) view.fieldOfView = throwBaseFov;
            changingThrowFov = false;
            if (moving) Destroy(moving);
            if (crossing)
            {
                transform.position = safeSpot - footOffset;
                body.height = initialHeight;
                body.center = initialCenter;
                body.enabled = true;
                if (!dead)
                {
                    eye.localPosition = initialEye;
                    eye.localRotation = levelView ? Quaternion.identity : initialRotation;
                    if (levelView)
                    {
                        pitch = 0;
                        if (TryGetComponent<PlayerLook>(out var look)) look.SyncViewAngles();
                    }
                }
            }
            if (hand) RestoreHeldPose();
            Busy = crossing = false;
            if (grip && !dead) SyncMatch();
            Suspend(false);
        }

        GameObject strikingBox;
        void ReleaseBox()
        {
            if (!strikingBox) return;
            Destroy(strikingBox);
            strikingBox = null;
        }

        void OnDisable()
        {
            if (useAction != null) useAction.Disable();
            if (body) Interrupt(dead);
            firstPersonHands?.Pose(null, default, null, default, true);
        }
    }
}
