using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace CandleFlame.Interactions
{
    public sealed class InteractionHud : MonoBehaviour
    {
        public bool Inspecting => document != null;
        Goods document;
        InteractionController player;
        Camera display;
        RenderTexture surface;
        GameObject replica;
        Font font;
        Texture2D ring;
        float previousTime;
        CursorLockMode previousCursor;
        bool previousVisible, usingPad;
        int recaptureCursorFrames;
        int openedFrame;
        float maxScroll;
        GUIStyle bodyStyle;
        static readonly Rect Page = new Rect(700,154,500,468);
        string Body => string.IsNullOrWhiteSpace(document.text) ? document.description : document.text;
#if ENABLE_INPUT_SYSTEM
        public static bool OpenArchive => Gamepad.current?.buttonNorth.wasPressedThisFrame == true;
        public static bool OpenHeld => Gamepad.current?.buttonWest.wasPressedThisFrame == true;
#else
        public static bool OpenArchive => Input.GetKeyDown(KeyCode.JoystickButton3);
        public static bool OpenHeld => Input.GetKeyDown(KeyCode.JoystickButton2);
#endif
        Vector2 scroll;
        readonly List<(string message,float expires)> notices = new List<(string,float)>();
        readonly Queue<string> lines = new Queue<string>();
        float lineTime;
        public void Toast(string text)
        {
            if (notices.Count >= 3) notices.RemoveAt(0);
            notices.Add((text,Time.time + 2.6f));
        }
        public void Say(string text) => lines.Enqueue(text);

        void Awake()
        {
            player = GetComponent<InteractionController>();
            font = Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei","SimHei","Arial"},24);
            bodyStyle = new GUIStyle {font=font,fontSize=22,wordWrap=true};
            bodyStyle.normal.textColor = bodyStyle.hover.textColor = new Color(.93f,.89f,.81f);
            ring = new Texture2D(80,80, TextureFormat.RGBA32,false);
            ring.filterMode = FilterMode.Bilinear;
            Paint(0);
        }

        float last;
        void Paint(float fill)
        {
            for (int x=0; x<80; x++)
            for (int y=0; y<80; y++)
            {
                Vector2 delta = new Vector2(x-39.5f,y-39.5f);
                float part = Mathf.Repeat(Mathf.Atan2(delta.x,delta.y)/(2*Mathf.PI),1);
                float alpha = Mathf.Clamp01(2.5f-Mathf.Abs(delta.magnitude-36));
                ring.SetPixel(x,y,new Color(1,.78f,.46f,alpha*(part<fill ? 1 : .18f)));
            }
            ring.Apply();
            last = fill;
        }

        public void Show(Goods goods, bool gamepad = false)
        {
            if (Inspecting || goods == null) return;
            if (!isActiveAndEnabled)
            {
                // 组件被禁用时（例如 GameOver 界面弹出）不再打开档案预览，免得留下半初始化状态
                return;
            }
            usingPad = gamepad;
            openedFrame = Time.frameCount;
            previousTime = Time.timeScale;
            previousCursor = Cursor.lockState;
            previousVisible = Cursor.visible;
            player.SetInspection(true);
            Time.timeScale = 0;
            // 阅读档案时不放出鼠标：继续锁住并隐藏，免得光标在画面上乱跑。
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            surface = new RenderTexture(768,768,24);
            display = new GameObject("Inspection").AddComponent<Camera>();
            display.transform.position = new Vector3(0,-200,0);
            display.targetTexture = surface;
            display.clearFlags = CameraClearFlags.SolidColor;
            display.backgroundColor = new Color(.09f,.087f,.08f);
            display.orthographic = true;
            display.orthographicSize = .32f;
            display.farClipPlane = 4;
            var light = display.gameObject.AddComponent<Light>();
            light.range = 3;
            light.intensity = 2;
            SetItem(goods);
        }

        void SetItem(Goods goods)
        {
            if (goods == null) return;
            document = goods;
            if (replica) Destroy(replica);
            replica = null;
            GameObject prefab = player != null ? player.Model(goods) : null;
            if (display != null && prefab != null)
            {
                replica = Instantiate(prefab, display.transform);
                if (replica != null)
                {
                    replica.transform.localPosition = Vector3.forward;
                    replica.transform.localRotation = Quaternion.identity;
                }
            }
            else if (prefab == null)
            {
                Debug.LogWarning("[InteractionHud] 物品没有可预览的模型：" + goods.title, this);
            }
            scroll = Vector2.zero;
            if (display != null) display.orthographicSize = .32f;
            float textHeight = bodyStyle.CalcHeight(new GUIContent(Body),470)+6;
            maxScroll = Mathf.Max(0,textHeight-Page.height);
        }

        public void Close()
        {
            if (!Inspecting) return;
            document = null;
            if (display != null)
            {
                display.targetTexture = null;
                Destroy(display.gameObject);
            }
            display = null;
            // replica 是 display 的子物体，随 display 一起销毁；立刻清空字段，避免销毁延迟期间访问到空引用
            replica = null;
            if (surface != null)
            {
                surface.Release();
                Destroy(surface);
            }
            surface = null;
            Time.timeScale = previousTime;
            Cursor.lockState = previousCursor;
            Cursor.visible = previousVisible;
            if (player != null) player.SetInspection(false);
            // Unity 编辑器的 Game 视图会在按 Esc 时自己解锁鼠标；关完档案后再抢回来两帧，免得编辑器把锁覆盖掉。
            if (previousCursor == CursorLockMode.Locked) recaptureCursorFrames = 2;
        }

        void Update()
        {
            if (!Inspecting)
            {
                if (recaptureCursorFrames > 0)
                {
                    Cursor.lockState = previousCursor;
                    Cursor.visible = previousVisible;
                    recaptureCursorFrames--;
                }
                while (notices.Count > 0 && notices[0].expires <= Time.time) notices.RemoveAt(0);
                Tick(lines,ref lineTime,3.8f);
                if (last != player.Progress) Paint(player.Progress);
                return;
            }
            if (Time.frameCount == openedFrame) return;
#if ENABLE_INPUT_SYSTEM
            var pad = Gamepad.current;
            bool back = pad?.buttonEast.wasPressedThisFrame == true;
            bool prev = pad?.leftShoulder.wasPressedThisFrame == true;
            bool next = pad?.rightShoulder.wasPressedThisFrame == true;
            float vertical = pad == null ? 0 : pad.leftStick.ReadValue().y + pad.dpad.ReadValue().y;
            Vector2 turn = pad == null ? Vector2.zero : pad.rightStick.ReadValue();
            float zoom = pad == null ? 0 : pad.rightTrigger.ReadValue() - pad.leftTrigger.ReadValue();
#else
            bool back = Input.GetKeyDown(KeyCode.JoystickButton1);
            bool prev = Input.GetKeyDown(KeyCode.JoystickButton4);
            bool next = Input.GetKeyDown(KeyCode.JoystickButton5);
            bool hasPad = Input.GetJoystickNames().Length > 0;
            float vertical = hasPad ? Input.GetAxisRaw("Vertical") : 0;
            Vector2 turn = hasPad ? new Vector2(Input.GetAxisRaw("Horizontal"),0) : Vector2.zero;
            float zoom = 0;
#endif
            if (Input.GetKeyDown(KeyCode.Escape) || back) { Close(); return; }
            if (Mathf.Abs(vertical)<.18f) vertical = 0;
            if (turn.magnitude<.18f) turn = Vector2.zero;
            if (prev || next || OpenHeld || vertical!=0 || turn!=Vector2.zero || Mathf.Abs(zoom)>.1f)
                usingPad = true;
            if (Input.mouseScrollDelta.y!=0 || Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Tab))
                usingPad = false;
            if (document.item == Item.Document && player.archive.Count > 1 &&
                (prev || next || Input.GetKeyDown(KeyCode.Tab)))
            {
                int count = player.archive.Count;
                int index = (player.archive.IndexOf(document) + (prev ? -1 : 1) + count) % count;
                SetItem(player.archive[index]);
                return;
            }
            float dt = Mathf.Min(Time.unscaledDeltaTime,.05f);
            scroll.y = Mathf.Clamp(scroll.y - Mathf.Clamp(vertical,-1,1)*440*dt,0,maxScroll);
            // 鼠标被锁在屏幕中间时，滚轮照样直接滚报纸文本（原来靠指针在右半页才滚）。
            if (document.item == Item.Document && Mathf.Abs(Input.mouseScrollDelta.y) > 0.0001f)
                scroll.y = Mathf.Clamp(scroll.y + Input.mouseScrollDelta.y * 20f, 0, maxScroll);
            if (replica != null)
            {
                replica.transform.Rotate(Vector3.up,-turn.x*135*dt,Space.World);
                replica.transform.Rotate(Vector3.right,turn.y*135*dt,Space.World);
            }
            if (display != null)
                display.orthographicSize = Mathf.Clamp(display.orthographicSize-zoom*.35f*dt,.12f,.65f);
            if (Input.GetMouseButton(0) && Input.mousePosition.x < Screen.width*.55f)
            {
                if (replica != null)
                {
                    replica.transform.Rotate(Vector3.up,-Input.GetAxis("Mouse X")*6,Space.World);
                    replica.transform.Rotate(Vector3.right,Input.GetAxis("Mouse Y")*6,Space.World);
                }
            }
            if (document.item != Item.Document && Input.mousePosition.x < Screen.width*.55f && display != null)
                display.orthographicSize = Mathf.Clamp(display.orthographicSize-Input.mouseScrollDelta.y*.03f,.12f,.65f);
            if (Input.GetMouseButtonDown(1) || OpenHeld)
            {
                if (replica != null) replica.transform.localRotation = Quaternion.identity;
                if (display != null) display.orthographicSize = .32f;
            }
        }

        static void Tick(Queue<string> queue, ref float timer, float length)
        {
            if (queue.Count == 0) return;
            if (timer <= 0) timer = length;
            timer -= Time.deltaTime;
            if (timer <= 0) queue.Dequeue();
        }

        void Label(Rect rect,string text,int size=22,bool center=false,float alpha=1)
        {
            text = CflLang.T(text);
            var style = new GUIStyle {font=font,fontSize=size,wordWrap=true,
                alignment=center ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft};
            if (!Inspecting)
            {
                style.normal.textColor = style.hover.textColor = new Color(0,0,0,alpha);
                GUI.Label(new Rect(rect.x+1,rect.y+2,rect.width,rect.height),text,style);
            }
            style.normal.textColor = style.hover.textColor = new Color(1,.91f,.76f,alpha);
            GUI.Label(rect,text,style);
        }

        void OnGUI()
        {
            var matrix = GUI.matrix;
            float scale = Mathf.Min(Screen.width/1280f,Screen.height/720f);
            GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width-1280*scale)/2,(Screen.height-720*scale)/2,0),
                Quaternion.identity,Vector3.one*scale);
            Draw();
            GUI.matrix = matrix;
        }

        void Draw()
        {
            if (Inspecting)
            {
                GUI.color = new Color(.045f,.04f,.04f);
                GUI.DrawTexture(new Rect(-2000,-2000,5280,4720),Texture2D.whiteTexture);
                GUI.color = Color.white;
                if (surface != null) GUI.DrawTexture(new Rect(68,74,560,560),surface);
                string modelHelp = CflLang.Pick("拖动旋转   ·   滚轮缩放   ·   右键复位", "Drag to rotate   ·   Scroll to zoom   ·   Right-click to reset");
#if ENABLE_INPUT_SYSTEM
                if (usingPad) modelHelp = CflLang.Pick("右摇杆旋转   ·   LT / RT 缩放   ·   X 复位", "Right stick: rotate   ·   LT / RT: zoom   ·   X: reset");
#else
                if (usingPad) modelHelp = CflLang.Pick("左摇杆左右旋转   ·   X 复位", "Left stick: rotate   ·   X: reset");
#endif
                Label(new Rect(68,640,560,42),modelHelp,18,true);
                Label(new Rect(700,74,520,60),document.title,32);
                var current = Event.current;
                if (current.type == EventType.ScrollWheel && Page.Contains(current.mousePosition))
                {
                    scroll.y = Mathf.Clamp(scroll.y + current.delta.y * 20,0,maxScroll);
                    current.Use();
                }
                GUI.BeginGroup(Page);
                GUI.Label(new Rect(0,-scroll.y,470,Page.height+maxScroll),Body,bodyStyle);
                if (maxScroll > 0)
                {
                    float thumb = Page.height * Page.height / (Page.height + maxScroll);
                    float top = (Page.height-thumb)*scroll.y/maxScroll;
                    GUI.color = new Color(.93f,.89f,.81f,.45f);
                    GUI.DrawTexture(new Rect(493,top,3,thumb),Texture2D.whiteTexture);
                    GUI.color = Color.white;
                }
                GUI.EndGroup();
                string help = maxScroll>0 ? (usingPad ? CflLang.Pick("左摇杆上下滚动", "Left stick: scroll") : CflLang.Pick("滚轮阅读", "Scroll: read")) : "";
                if (document.item==Item.Document && player.archive.Count>1)
                    help += usingPad ? CflLang.Pick("    LB / RB 切换", "    LB / RB: switch") : CflLang.Pick("    Tab 切换", "    Tab: switch");
                Label(new Rect(700,640,350,42),help,18);
                var exit = new Rect(1070,640,130,42);
                Label(exit,usingPad ? CflLang.Pick("B  退出", "B  Exit") : CflLang.Pick("Esc  退出", "Esc  Exit"),20,true);
                if (GUI.Button(exit,GUIContent.none,GUIStyle.none)) Close();
                return;
            }
            if (player == null) return;
            for (int i=0;i<notices.Count;i++)
            {
                float left = notices[i].expires - Time.time;
                float alpha = Mathf.Clamp01(Mathf.Min(left/.4f,(2.6f-left)/.2f));
                Label(new Rect(32,648-(notices.Count-1-i)*35,600,40),notices[i].message,21,false,alpha);
            }
            if (lines.Count>0) Label(new Rect(180,540,920,55),lines.Peek(),24,true,Mathf.Clamp01(lineTime*3));
            if (player.Busy) return;
            if (!player.IsHolding)
                Label(new Rect(32,22,320,40),player.Gamepad ? CflLang.Pick("Y 查看文件", "Y  Files") : CflLang.Pick("Tab 查看文件", "Tab  Files"),18);
            string prompt = player.Prompt;
            // 只在真要显示按键时才画；不显示无提示时的「·」中心点。
            if (!player.ExternalPrompt && prompt != null && !prompt.StartsWith("空格"))
                Label(new Rect(600,328,80,64), player.Gamepad ? "A" : "F", 24, true);
            if (prompt!=null) Label(new Rect(390,404,500,40),prompt,20,true);
            if (player.Progress>0) GUI.DrawTexture(new Rect(600,320,80,80),ring);
        }

        void OnDisable() => Close();
        void OnDestroy() { Destroy(ring); Destroy(font); }
    }
}
