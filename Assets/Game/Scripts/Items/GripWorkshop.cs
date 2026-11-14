using System.Collections.Generic;
using DarkFantasy.Locomotion;
using DarkFantasy.Map;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DarkFantasy.Items
{
    [DefaultExecutionOrder(250)]
    public sealed partial class GripWorkshop : MonoBehaviour
    {
        [SerializeField] private PlayerBodyMover player;
        [SerializeField] private ItemHands hands;
        [SerializeField] private Camera eye;
        [SerializeField] private Camera studio;
        [SerializeField] private HeldItem[] items;
        [SerializeField] private GameObject stairs;
        [SerializeField] private WatcherMapPose mapPose;
        private bool mapMode;
        public bool MapMode => mapMode;
        public WatcherMapPose MapPose => mapPose;
        public void SetMapMode(bool value)
        {
            if (!mapPose || mapMode == value) return;
            mapMode = value;
            if (value)
            {
                if (hands.Held) { var item = hands.Held; hands.Place(); item.gameObject.SetActive(false); }
                SetMovement(0);
                view = 0; distance = .85f; elevation = -18f; orbit = -20f;
                mapPose.SetOpen(true);
            }
            else { mapPose.Cancel(); SelectItem(selected); }
        }
        [SerializeField, Range(.2f, 2f)] private float walkSpeed = 1.2f;
        private GripPoseProfile[] originals, drafts;
        private Stack<string>[] undo;
        private int selected, view, movement, section, finger, joint;
        private float orbit = 25, elevation = 12, distance = .65f, turnTime = -1, captureAt;
        private bool returning;
        private Vector2 scroll;
        private string message = "Черновик. Сохраните до выхода из Play.";
        private float undoAt;
        private float lookPitch;
        private bool pickContact, advancedFingers;
        private Vector3 worldRotationSliders;
        public Transform PalmSocket => hands ? hands.RightSocket : null;
        private void PrepareContacts()
        {
            if (!Draft || !hands.RightSocket) return;
            var grasp = hands.GetComponent<HeldItemGrasp>();
            grasp.GetPalmFrame(hands.RightSocket, out var point, out var rotation);
            bool imported = !Draft.ContactFramesReady;
            Draft.InitializeContacts(point, rotation, CurrentItem.transform.localScale);
            // Keep the saved object pose until the user explicitly aligns the two contacts.
            if (imported) Draft.SetObjectContact(CurrentItem.transform.InverseTransformPoint(CurrentItem.Grip.position), Draft.ObjectRotation);
            grasp.PrepareSqueeze(Draft);
        }
        public void AlignGrip()
        {
            PrepareContacts(); Remember(); Draft.AlignContacts(CurrentItem.transform.localScale);
            CurrentItem.RefreshAuthoredGrip(); message = "Точки совмещены. Сохраните результат для игры.";
        }
        public void SetObjectGripPoint(Vector3 point)
        {
            Remember(); Draft.SetObjectContact(point, Draft.ObjectRotation);
            message = "Точка предмета установлена. Нажмите «Совместить хват».";
        }
        public void RotateObjectWorld(Quaternion delta)
        {
            Remember(); Draft.RotateInWorld(delta, PalmSocket.rotation, CurrentItem.transform.localScale);
            CurrentItem.RefreshAuthoredGrip(); message = "Поворот вокруг мировой оси. Точка хвата остаётся на месте.";
        }
        public bool PickContactAt(Vector2 guiPoint)
        {
            var camera = view == 2 ? eye : studio;
            var screen = new Vector2(guiPoint.x, Screen.height - guiPoint.y);
            if (!camera.pixelRect.Contains(screen)) return false;
            if (GripSurfacePicker.Pick(CurrentItem, camera.ScreenPointToRay(screen), out var point))
            { SetObjectGripPoint(point); pickContact = false; return true; }
            message = "Нет попадания по предмету. Поверните обзор и нажмите на видимую часть ручки.";
            return false;
        }
        public void RebaseFingerPose() { Remember(); Draft.RebaseSqueeze(); }

        public GripPoseProfile Draft => drafts != null ? drafts[selected] : null;
        public HeldItem CurrentItem => items != null && items.Length > selected ? items[selected] : null;
        public void Configure(PlayerBodyMover mover, ItemHands carrier, Camera first, Camera preview, HeldItem[] props, GameObject course)
        { player = mover; hands = carrier; eye = first; studio = preview; items = props; stairs = course; }
        private void Start()
        {
            if (!player || !hands || items == null || items.Length == 0) { enabled = false; return; }
            originals = new GripPoseProfile[items.Length]; drafts = new GripPoseProfile[items.Length]; undo = new Stack<string>[items.Length];
            for (int i = 0; i < items.Length; i++)
            {
                originals[i] = items[i].GripProfile;
                if (!originals[i]) { Debug.LogError("[DarkFantasy] Workshop item needs a grip profile.", items[i]); enabled = false; return; }
                drafts[i] = Instantiate(originals[i]); drafts[i].name = originals[i].name + " (черновик)";
                drafts[i].hideFlags = HideFlags.DontSave;
                if (!drafts[i].AuthoredFingers) hands.GetComponent<HeldItemGrasp>().CaptureRestTo(drafts[i]);
                undo[i] = new Stack<string>(); items[i].SetGripProfile(drafts[i]); items[i].gameObject.SetActive(false);
            }
            player.Autopilot = true; SelectItem(0); SetMovement(0);
        }
        public void SelectItem(int index)
        {
            if (drafts == null || index < 0 || index >= items.Length) return;
            if (hands.Held) { var old = hands.Held; hands.Place(); old.gameObject.SetActive(false); }
            selected = index; items[index].gameObject.SetActive(true);
            if (!hands.EquipForPreview(items[index])) { message = "Не удалось взять предмет"; return; }
            captureAt = Time.time + .45f; pickDisplay = false; pickContact = false; worldRotationSliders = Vector3.zero;
            PrepareContacts();
            message = "Черновик: " + items[index].DisplayName;
        }
        public void SaveProfile()
        {
            if (!Draft) return;
#if UNITY_EDITOR
            UnityEditor.Undo.RecordObject(originals[selected], "Save authored grip");
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(Draft), originals[selected]);
            UnityEditor.EditorUtility.SetDirty(originals[selected]);
            UnityEditor.AssetDatabase.SaveAssetIfDirty(originals[selected]);
            message = "Сохранено для игры: " + originals[selected].name;
#endif
        }
        public void ReloadProfile()
        {
            if (!Draft) return;
            Remember(); JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(originals[selected]), Draft);
            if (!Draft.AuthoredFingers) hands.GetComponent<HeldItemGrasp>().CaptureRestTo(Draft);
            PrepareContacts(); CurrentItem.RefreshAuthoredGrip(); captureAt = 0;
            message = "Возвращён сохранённый профиль";
        }
        private void Remember()
        {
            if (Draft) undo[selected].Push(JsonUtility.ToJson(Draft));
        }
        public void UndoDraft()
        {
            if (!Draft || undo[selected].Count == 0) return;
            JsonUtility.FromJsonOverwrite(undo[selected].Pop(), Draft); CurrentItem.RefreshAuthoredGrip();
            message = "Отменено последнее изменение";
        }
        public void SetView(int value) { view = Mathf.Clamp(value, 0, 2); }
        public void SetMovement(int value)
        {
            movement = value; returning = false; turnTime = -1;
            if (!player) return;
            stairs.SetActive(value == 2);
            var watcher = player.GetComponent<WatcherUhpaLocomotion>(); watcher.enabled = false;
            var capsule = player.GetComponent<CharacterController>(); capsule.enabled = false;
            player.transform.SetPositionAndRotation(new Vector3(0, .03f, value == 2 ? -3 : 0), Quaternion.identity);
            capsule.enabled = true; player.ResetMotionAfterRecovery(); watcher.enabled = true;
            player.AutoMove = Vector2.zero; player.AutoTurn = 0;
        }
        private void Update()
        {
            if (!Draft) return;
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            if (!mapMode) CurrentItem.RefreshAuthoredGrip();
            float speed = walkSpeed / Mathf.Max(.1f, player.WalkSpeed);
            player.SetEventFocusLook(player.transform.rotation * Quaternion.Euler(lookPitch, 0, 0));
            player.AutoMove = movement == 0 ? Vector2.zero : Vector2.up * speed;
            player.AutoTurn = movement == 1 ? walkSpeed / 2.5f * Mathf.Rad2Deg / 220f : 0;
            if (movement == 2)
            {
                if (turnTime < 0 && ((!returning && player.transform.position.z > 3) || (returning && player.transform.position.z < -3))) turnTime = 0;
                if (turnTime >= 0)
                {
                    player.AutoMove = Vector2.zero; player.AutoTurn = 180f / 220f;
                    turnTime += Time.deltaTime;
                    if (turnTime >= 1) { returning = !returning; turnTime = -1; player.transform.rotation = Quaternion.Euler(0, returning ? 180 : 0, 0); }
                }
            }
            var mouse = Mouse.current;
            if (pickContact || pickDisplay) { player.AutoMove = Vector2.zero; player.AutoTurn = 0; }
            if (view != 2 && mouse != null && mouse.position.ReadValue().x > Screen.width * .36f)
            {
                if (mouse.rightButton.isPressed) { var delta = mouse.delta.ReadValue(); orbit += delta.x * .25f; elevation = Mathf.Clamp(elevation - delta.y * .2f, -75, 75); }
                distance = Mathf.Clamp(distance - mouse.scroll.ReadValue().y * .002f, .25f, 2f);
            }
        }
        private void LateUpdate()
        {
            if (!Draft) return;
            if (!mapMode && captureAt > 0 && Time.time >= captureAt)
            {
                captureAt = 0;
                if (!Draft.AuthoredFingers) hands.GetComponent<HeldItemGrasp>().CaptureTo(Draft);
            }
            eye.enabled = view == 2; studio.enabled = view != 2;
            studio.rect = new Rect(.36f, 0, .64f, 1);
            // Letterbox preserves the gameplay aspect ratio instead of cropping the held item.
            eye.rect = new Rect(.36f, .18f, .64f, .64f);
            var focus = view == 0
                ? (mapMode && mapPose.Sheet && mapPose.Sheet.gameObject.activeSelf ? mapPose.Sheet.position : hands.RightSocket.position)
                : player.transform.position + Vector3.up * .9f;
            studio.fieldOfView = view == 0 ? 36 : 42;
            studio.transform.position = focus + player.transform.rotation * Quaternion.Euler(elevation, orbit, 0) * Vector3.forward * (view == 0 ? distance : 3.5f);
            studio.transform.LookAt(focus);
        }
        private void OnDestroy()
        {
            if (drafts != null) foreach (var draft in drafts) if (draft) Destroy(draft);
        }
        private void OnGUI()
        {
            if (!Draft) return;
            // IMGUI supplies Game View coordinates even when its controls consume InputSystem clicks.
            var click = Event.current;
            if (!mapMode && pickContact && click.type == EventType.MouseDown && click.button == 0 && click.mousePosition.x > Screen.width * .36f)
            { PickContactAt(click.mousePosition); click.Use(); }
            if (!mapMode && pickDisplay && click.type == EventType.MouseDown && click.button == 0 && click.mousePosition.x > Screen.width * .36f)
            { PickDisplayAt(click.mousePosition); click.Use(); }
            if (!mapMode) { DrawContactMarkers(); DrawDisplayGuides(); }
            float scale = Mathf.Clamp(Screen.height / 900f, .65f, 1.6f);
            var old = GUI.matrix; GUI.matrix = Matrix4x4.Scale(Vector3.one * scale);
            float width = Screen.width * .36f / scale;
            if (view == 2)
            {
                var barColor = GUI.color; GUI.color = Color.black;
                float height = Screen.height / scale;
                GUI.DrawTexture(new Rect(width, 0, Screen.width / scale - width, height * .18f), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(width, height * .82f, Screen.width / scale - width, height * .18f), Texture2D.whiteTexture);
                GUI.color = barColor;
            }
            var color = GUI.color; GUI.color = new Color(.17f,.18f,.2f);
            GUI.DrawTexture(new Rect(0, 0, width, Screen.height / scale), Texture2D.whiteTexture); GUI.color = color;
            GUILayout.BeginArea(new Rect(12, 10, width - 24, Screen.height / scale - 20));
            GUILayout.Label("МАСТЕРСКАЯ ХВАТОВ · WATCHER", GUI.skin.box);
            if (mapPose && GUILayout.Button(mapMode ? "К хватам предметов" : "Карта · хват двумя руками"))
                SetMapMode(!mapMode);
            if (mapMode)
            {
                view = GUILayout.Toolbar(view, new[] { "Кисти", "Персонаж", "Первое лицо" });
                if (GUILayout.Button("Достать карту")) mapPose.SetOpen(true);
                if (GUILayout.Button("Убрать карту")) mapPose.SetOpen(false);
                GUILayout.Label("Точки контакта, поворот и сжатие каждой кисти — в Inspector мастерской.");
                GUILayout.EndArea();
                GUI.matrix = old;
                return;
            }
            string[] names = new string[items.Length]; for (int i = 0; i < names.Length; i++) names[i] = items[i].DisplayName;
            int next = GUILayout.SelectionGrid(selected, names, 3); if (next != selected) SelectItem(next);
            view = GUILayout.Toolbar(view, new[] { "Кисть", "Персонаж", "Первое лицо" });
            int move = GUILayout.Toolbar(movement, new[] { "Стоя", "Ходьба", "Ступени" }); if (move != movement) SetMovement(move);
            GUILayout.Label("ПКМ — вращать обзор · колесо — приблизить");
            if (view == 2) lookPitch = Slider("Наклон взгляда", lookPitch, -65, 70);
            GUILayout.BeginHorizontal(); if (GUILayout.Button("Сохранить для игры")) SaveProfile(); if (GUILayout.Button("Вернуть")) ReloadProfile(); if (GUILayout.Button("Отмена")) UndoDraft(); GUILayout.EndHorizontal();
            GUILayout.Label(message, GUI.skin.box);
            GUILayout.Label("Несохранённое пропадёт после Stop. Поза — для кисти Watcher.");
            section = GUILayout.Toolbar(section, new[] { "Точки хвата", "Рука", "Сжатие", "В кадре" });
            scroll = GUILayout.BeginScrollView(scroll);
            string before = JsonUtility.ToJson(Draft); bool previousChanged = GUI.changed; GUI.changed = false;
            if (section == 0)
            {
                GUILayout.Label("Зелёный — ладонь. Оранжевый — точка предмета.");
                if (GUILayout.Button(pickContact ? "Выберите точку на ручке в окне справа…" : "Указать точку на предмете мышью")) pickContact = !pickContact;
                if (GUILayout.Button("Использовать существующую точку ручки"))
                    SetObjectGripPoint(CurrentItem.transform.InverseTransformPoint(CurrentItem.Grip.position));
                if (GUILayout.Button("СОВМЕСТИТЬ ХВАТ")) AlignGrip();
                GUILayout.Label("Поправка в плоскости ладони, см");
                var offset = Draft.ContactOffset * 100;
                offset.x = Slider("Поперёк ладони", offset.x, -10, 10);
                offset.y = Slider("Вдоль ладони", offset.y, -10, 10);
                offset.z = Slider("От ладони / к ладони", offset.z, -10, 10);
                if (GUI.changed && offset / 100 != Draft.ContactOffset)
                { Draft.SetContactTrim(offset / 100, Draft.ContactAngles); Draft.AlignContacts(CurrentItem.transform.localScale); }
                GUILayout.Label("Вращение вокруг МИРОВЫХ осей (точка хвата неподвижна)");
                string[] axisNames = { "Мировая X", "Мировая Y", "Мировая Z" };
                Vector3[] axes = { Vector3.right, Vector3.up, Vector3.forward };
                for (int axis = 0; axis < 3; axis++)
                {
                    float oldAngle = worldRotationSliders[axis];
                    float angle = Slider(axisNames[axis], oldAngle, -180, 180);
                    if (!Mathf.Approximately(angle, oldAngle)) RotateObjectWorld(Quaternion.AngleAxis(angle-oldAngle,axes[axis]));
                    worldRotationSliders[axis] = angle;
                    GUILayout.BeginHorizontal();
                    if (GUILayout.Button("−5°")) RotateObjectWorld(Quaternion.AngleAxis(-5, axes[axis]));
                    if (GUILayout.Button("+5°")) RotateObjectWorld(Quaternion.AngleAxis(5, axes[axis]));
                    GUILayout.EndHorizontal();
                }
                GUILayout.Label("В Scene: зелёный маркер ладони, оранжевый — контакт; кольца вращают предмет по мировым осям.");
#if UNITY_EDITOR
                if (GUILayout.Button("Выбрать маркеры в Scene")) UnityEditor.Selection.activeGameObject = gameObject;
#endif
            }
            else if (section == 1)
            {
                GUILayout.Label("Положение запястья: вправо / вверх / вперёд"); var offset = VectorControls(Draft.WristOffset, -1.2f, 1.5f);
                GUILayout.Label("Поворот запястья"); var rot = VectorControls(GripPoseProfile.SignedEuler(Draft.WristEuler), -180, 180);
                GUILayout.Label("Направление локтя"); var elbow = VectorControls(Draft.ElbowPole, -1, 1);
                bool eyeHeight = GUILayout.Toggle(Draft.EyeHeight, "Стабилизировать высоту относительно глаз");
                float height = Slider("Высота", Draft.EyeOffset, -.8f, .3f);
                Draft.SetArm(offset, rot, elbow, eyeHeight, height);
            }
            else if (section == 2)
            {
                GUILayout.Label("−1: открыть · 0: ваша поза · +1: сжать");
                string[] fingerNames = { "Указательный", "Средний", "Безымянный", "Мизинец", "Большой" };
                float all = Draft.GetSqueeze(0);
                float together = Slider("Четыре пальца вместе", all, -1, 1);
                if (!Mathf.Approximately(all,together)) for (int f=0;f<4;f++) Draft.SetSqueeze(f,together);
                for (int f=0;f<5;f++)
                {
                    float oldValue=Draft.GetSqueeze(f); float value=Slider(fingerNames[f],oldValue,-1,1);
                    if (!Mathf.Approximately(oldValue,value)) Draft.SetSqueeze(f,value);
                }
                if (GUILayout.Button("Принять текущую кисть за ноль")) RebaseFingerPose();
                advancedFingers = GUILayout.Toggle(advancedFingers,"Дополнительно: отдельные суставы");
                if (advancedFingers)
                {
                    finger = GUILayout.SelectionGrid(finger, fingerNames, 2);
                    joint = GUILayout.Toolbar(joint, new[] { "Основание", "Средний", "Кончик" });
                    var previous=Draft.GetFinger(finger*3+joint);
                    var angles=VectorControls(GripPoseProfile.SignedEuler(previous),-180,180);
                    if (Quaternion.Angle(Quaternion.Euler(previous),Quaternion.Euler(angles))>.001f)
                    { Draft.SetFinger(finger*3+joint,angles); Draft.RebaseSqueeze(); }
                }
                Draft.SetTiming(Slider("Закрытие, с", Draft.CloseSeconds, .05f, 1), Slider("Открытие, с", Draft.OpenSeconds, .05f, 1));
            }
            else DrawDisplayControls();
            if (GUI.changed && JsonUtility.ToJson(Draft) != before)
            {
                if (Time.unscaledTime - undoAt > .3f) { undo[selected].Push(before); undoAt = Time.unscaledTime; }
                CurrentItem.RefreshAuthoredGrip(); message = "Есть несохранённые изменения";
            }
            GUI.changed |= previousChanged;
            GUILayout.EndScrollView(); GUILayout.EndArea(); GUI.matrix = old;
        }
        private void DrawContactMarkers()
        {
            if (!Draft.ContactFramesReady || !PalmSocket) return;
            var camera = view == 2 ? eye : studio;
            var palm = PalmSocket.TransformPoint(Draft.PalmPoint);
            var palmFrame = PalmSocket.rotation * Draft.PalmRotation;
            var point = CurrentItem.transform.TransformPoint(Draft.ObjectPoint);
            DrawMarker(camera,palm,palmFrame,Color.green,"Ладонь");
            DrawMarker(camera,point,CurrentItem.transform.rotation*Draft.ObjectRotation,new Color(1,.6f,.1f),"Хват предмета");
            var right=palmFrame*Vector3.right*.035f; var up=palmFrame*Vector3.up*.045f;
            WorldLine(camera,palm-right-up,palm+right-up,Color.green);
            WorldLine(camera,palm+right-up,palm+right+up,Color.green);
            WorldLine(camera,palm+right+up,palm-right+up,Color.green);
            WorldLine(camera,palm-right+up,palm-right-up,Color.green);
        }
        private static void DrawMarker(Camera camera,Vector3 point,Quaternion frame,Color color,string label)
        {
            WorldLine(camera,point-frame*Vector3.right*.012f,point+frame*Vector3.right*.012f,color);
            WorldLine(camera,point-frame*Vector3.up*.012f,point+frame*Vector3.up*.012f,color);
            WorldLine(camera,point,point+frame*Vector3.forward*.03f,color);
            var p=camera.WorldToScreenPoint(point);if(p.z<=0)return;
            var old=GUI.color;GUI.color=color;GUI.Label(new Rect(p.x+8,Screen.height-p.y+(label=="Ладонь" || label=="Цель кадра"?-24:8),160,24),label);GUI.color=old;
        }
        private static void WorldLine(Camera camera,Vector3 a,Vector3 b,Color color)
        {
            var p=camera.WorldToScreenPoint(a);var q=camera.WorldToScreenPoint(b);if(p.z<=0||q.z<=0)return;
            var from=new Vector2(p.x,Screen.height-p.y);var to=new Vector2(q.x,Screen.height-q.y);
            var matrix=GUI.matrix;var old=GUI.color;GUI.color=color;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(to.y-from.y,to.x-from.x)*Mathf.Rad2Deg,from);
            GUI.DrawTexture(new Rect(from.x,from.y,Vector2.Distance(from,to),2),Texture2D.whiteTexture);
            GUI.matrix=matrix;GUI.color=old;
        }
        private static Vector3 VectorControls(Vector3 value, float min, float max)
            => new Vector3(Slider("X", value.x, min, max), Slider("Y", value.y, min, max), Slider("Z", value.z, min, max));
        private static float Slider(string label, float value, float min, float max)
        {
            GUILayout.Label(label + "   " + value.ToString("F3"));
            return GUILayout.HorizontalSlider(value, min, max);
        }
    }
}
