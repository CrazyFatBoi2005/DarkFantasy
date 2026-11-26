using System.Collections.Generic;
using DarkFantasy.Equipment;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace DarkFantasy.Dialogue
{
    /// <summary>Sample content for the lab: a 3-choice node followed by a single-choice node, and a short Solo talk.</summary>
    public static class GroupDialogueLabSamples
    {
        public const string GroupSourceId = "lab.group";
        public const string SoloSourceId = "lab.solo";
        public const string GroupJson = "{\"mode\":\"group\",\"entry_rules_first_match\":[{\"node\":\"ask\"}],\"nodes\":[" +
            "{\"id\":\"ask\",\"speaker\":\"Страж ворот\",\"text\":\"Стойте. Кто вы такие и зачем пришли в замок? Говорите быстро: ночь холодная, а ворота давно пора закрывать.\",\"choices\":[" +
            "{\"id\":\"friends\",\"text\":\"Мы друзья. Нам нужна помощь, и мы готовы заплатить за ночлег.\",\"next\":\"deal\",\"effect\":\"lab.trust\"}," +
            "{\"id\":\"threat\",\"text\":\"Отойди, или пожалеешь. У нас нет времени на твои вопросы.\",\"next\":\"deal\"}," +
            "{\"id\":\"silence\",\"text\":\"Мы ничего не скажем.\",\"next\":\"END\"}]}," +
            "{\"id\":\"deal\",\"speaker\":\"Страж ворот\",\"text\":\"Хорошо. Проходите, но держитесь вместе.\",\"choices\":[" +
            "{\"id\":\"go\",\"text\":\"Идём.\",\"next\":\"END\",\"effect\":\"lab.gate_open\"}]}]}";
        public const string SoloJson = "{\"entry_rules_first_match\":[{\"node\":\"hello\"}],\"nodes\":[" +
            "{\"id\":\"hello\",\"speaker\":\"Старый привратник\",\"text\":\"Холодная ночь. Что тебе нужно?\",\"choices\":[" +
            "{\"id\":\"ask\",\"text\":\"Расскажи про замок.\",\"next\":\"tale\"}," +
            "{\"id\":\"bye\",\"text\":\"Ничего, прощай.\",\"next\":\"END\"}]}," +
            "{\"id\":\"tale\",\"speaker\":\"Старый привратник\",\"text\":\"Там, наверху, давно никто не смеётся.\",\"choices\":[" +
            "{\"id\":\"thanks\",\"text\":\"Спасибо.\",\"next\":\"END\"}]}]}";
    }

    /// <summary>Makes a world-space label face the camera that renders the game view. Used by the lab's NPC names.</summary>
    public sealed class GroupDialogueLabBillboard : MonoBehaviour
    {
        private void LateUpdate()
        {
            Camera cam = Camera.main;
            if (cam == null) foreach (var c in Camera.allCameras) if (c.cameraType == CameraType.Game) { cam = c; break; }
            if (cam == null) return;
            transform.rotation = Quaternion.LookRotation(transform.position - cam.transform.position, Vector3.up);
        }
    }

    /// <summary>
    /// Debug surface of the GroupDialogueLab scene. One person can see every situation without a second machine:
    /// buttons add simulated voters to the host so the unanimous flow, the wheel, 3:1, 2:1:1 and Charisma 2:1 can all be
    /// produced alone. Everything here goes through the same public API a real scene uses; the simulated voters are the
    /// documented test seam <see cref="SimulatedParticipants"/> and exist only on the host.
    /// The panels are drawn opaque and dark, scale with the screen height, and disappear while a dialogue is on screen so
    /// they can never cover it.
    /// </summary>
    public sealed class GroupDialogueLab : MonoBehaviour
    {
        [SerializeField] private DialogueSource groupSource, soloSource;
        [SerializeField] private Camera previewCamera;
        private string address = "127.0.0.1";
        private string log = "";
        private string scenario = "Выберите сценарий справа или просто нажмите «Начать Group».";
        private Vector2 scroll, helpScroll, controlScroll;
        private int frameCap;
        private readonly HashSet<ulong> pretendDead = new HashSet<ulong>();
        private GUIStyle panel, label, header, button, field;
        private readonly List<Texture2D> textures = new List<Texture2D>();
        private int stylesFor = -1;

        private static readonly Color Dark = new Color(.07f, .07f, .08f, 1f), Light = new Color(.93f, .91f, .84f), Accent = new Color(.95f, .74f, .40f);

        private void Awake()
        {
            if (groupSource != null) groupSource.Configure(GroupDialogueLabSamples.GroupSourceId, GroupDialogueLabSamples.GroupJson, "Страж ворот", 6f, false);
            if (soloSource != null) soloSource.Configure(GroupDialogueLabSamples.SoloSourceId, GroupDialogueLabSamples.SoloJson, "Старый привратник", 6f, false);
            // Completion and effect events are raised on the server only; subscribing everywhere is harmless.
            foreach (var source in new[] { groupSource, soloSource })
            {
                if (source == null) continue;
                var captured = source;
                captured.Completed += c => Log(captured.SourceId + ": " + (c.Reason == DialogueEndReason.Completed ? "завершён" : "отменён") + (c.RanAsSoloFallback ? " (как Solo)" : "") + (string.IsNullOrEmpty(c.Notice) ? "" : " — " + c.Notice));
                captured.EffectApplied += e => Log(captured.SourceId + ": эффект " + e.EffectId + " (узел " + e.NodeId + ")");
            }
            DialogueDirector.AliveCheck = id => !pretendDead.Contains(id);
        }

        private void OnDestroy()
        {
            DialogueDirector.AliveCheck = null; if (frameCap != 0) Application.targetFrameRate = -1;
            foreach (var t in textures) if (t != null) Destroy(t);
        }

        private void Log(string line) { log = line + "\n" + log; if (log.Length > 1800) log = log.Substring(0, 1800); }

        private void Update()
        {
            var manager = NetworkManager.Singleton;
            if (previewCamera != null) previewCamera.gameObject.SetActive(manager == null || !manager.IsConnectedClient);
        }

        // ------------------------------------------------------------------ drawing

        private Texture2D Solid(Color color)
        {
            var t = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            t.SetPixel(0, 0, color); t.Apply(); textures.Add(t); return t;
        }

        // Everything scales with the screen height, so the same panels are readable at 1080p and at 3000 pixels.
        private void EnsureStyles()
        {
            int size = Mathf.Clamp(Mathf.RoundToInt(Screen.height / 58f), 15, 40);
            if (stylesFor == size) return;
            stylesFor = size;
            foreach (var t in textures) if (t != null) Destroy(t);
            textures.Clear();
            int pad = Mathf.Max(6, size / 2);
            panel = new GUIStyle { padding = new RectOffset(pad, pad, pad, pad) }; panel.normal.background = Solid(Dark);
            label = new GUIStyle { fontSize = size, wordWrap = true, richText = false, padding = new RectOffset(2, 2, size / 5, size / 5) };
            label.normal.textColor = Light;
            header = new GUIStyle(label) { fontStyle = FontStyle.Bold, padding = new RectOffset(2, 2, size / 2, size / 4) };
            header.normal.textColor = Accent;
            button = new GUIStyle { fontSize = size, wordWrap = true, alignment = TextAnchor.MiddleCenter, padding = new RectOffset(pad, pad, pad / 2 + 2, pad / 2 + 2), margin = new RectOffset(0, 0, size / 5, size / 5) };
            button.normal.background = Solid(new Color(.20f, .21f, .25f)); button.normal.textColor = Light;
            button.hover.background = Solid(new Color(.32f, .33f, .40f)); button.hover.textColor = Color.white;
            button.active.background = Solid(new Color(.55f, .45f, .25f)); button.active.textColor = Color.white;
            field = new GUIStyle(GUI.skin.textField) { fontSize = size, padding = new RectOffset(pad, pad, pad / 2, pad / 2) };
            field.normal.textColor = Color.black; field.focused.textColor = Color.black;
        }

        private bool Toggle(string text, bool value)
            => GUILayout.Button((value ? "[вкл]  " : "[выкл]  ") + text, button) ? !value : value;

        private void OnGUI()
        {
            var manager = NetworkManager.Singleton; if (manager == null) return;
            EnsureStyles();
            var director = DialogueDirector.Instance;
            var presenter = director != null ? director.GetComponent<DialoguePresenter>() : null;
            // The dialogue panel is wide and sits at the bottom centre; nothing of the lab may cover it.
            if (presenter != null && presenter.IsBusy)
            {
                GUILayout.BeginArea(new Rect(10, 10, Mathf.Max(260f, Screen.width * .2f), stylesFor * 3.4f), panel);
                GUILayout.Label("Лаборатория скрыта, пока идёт разговор", label);
                GUILayout.EndArea();
                return;
            }
            float left = Mathf.Max(320f, Screen.width * .2f), right = Mathf.Max(360f, Screen.width * .22f), margin = 10f;
            GUILayout.BeginArea(new Rect(margin, margin, left, Screen.height - 2 * margin), panel);
            Help(manager);
            GUILayout.EndArea();
            GUILayout.BeginArea(new Rect(Screen.width - right - margin, margin, right, Screen.height - 2 * margin), panel);
            GUILayout.Label("Лаборатория диалогов", header);
            if (!manager.IsListening) Connect(manager); else Controls(manager);
            GUILayout.EndArea();
        }

        private void Help(NetworkManager manager)
        {
            helpScroll = GUILayout.BeginScrollView(helpScroll);
            GUILayout.Label("Как попробовать", header);
            if (!manager.IsListening)
            {
                GUILayout.Label("1. Справа нажмите «Хост».", label);
                GUILayout.Label("2. Второй игрок: «Подключиться».", label);
                GUILayout.Label("3. Подойдите к красной капсуле (группа) или синей (соло).", label);
                GUILayout.Label("4. Нажмите F.", label);
            }
            else
            {
                GUILayout.Label("1. Подойдите к красной капсуле (группа) и нажмите F.", label);
                GUILayout.Label("2. Играете один? Справа включите ботов: выберите сценарий.", label);
                GUILayout.Label("3. Выберите ответ: ↑↓, цифры или мышь. Enter — голос.", label);
                GUILayout.Label("4. Прервать: держать Esc. Коротко Esc — меню.", label);
                GUILayout.Label("5. Синяя капсула — соло: отвечает один игрок.", label);
                GUILayout.Label("Сейчас", header); GUILayout.Label(scenario, label);
                var director = DialogueDirector.Instance;
                if (director != null)
                {
                    GUILayout.Label("Группа: " + director.ActiveGroupCount + ", соло: " + director.ActiveSoloCount, label);
                    if (manager.IsServer && director.Simulated.Count > 0) GUILayout.Label("Боты: " + director.Simulated.Count + " (" + director.Simulated.Plan + ")", label);
                }
            }
            GUILayout.EndScrollView();
        }

        private void Connect(NetworkManager manager)
        {
            GUILayout.Label("Адрес хоста (для клиента):", label);
            address = GUILayout.TextField(address, field);
            if (GUILayout.Button("Хост", button)) { manager.GetComponent<UnityTransport>().SetConnectionData("127.0.0.1", 7792, "0.0.0.0"); manager.StartHost(); }
            if (GUILayout.Button("Подключиться", button)) { manager.GetComponent<UnityTransport>().SetConnectionData(address, 7792); manager.StartClient(); }
        }

        private void Controls(NetworkManager manager)
        {
            var director = DialogueDirector.Instance;
            controlScroll = GUILayout.BeginScrollView(controlScroll);
            if (director != null)
            {
                GUILayout.Label("Начать разговор", header);
                if (GUILayout.Button("Начать Group (страж)", button)) director.RequestStart(GroupDialogueLabSamples.GroupSourceId);
                if (GUILayout.Button("Начать Solo (привратник)", button)) director.RequestStart(GroupDialogueLabSamples.SoloSourceId);
                var presenter = director.GetComponent<DialoguePresenter>();
                if (presenter != null) presenter.ReducedMotion = Toggle("Уменьшенное движение", presenter.ReducedMotion);
                if (GUILayout.Button(frameCap == 0 ? "Колесо при 10 кадрах/с: включить" : "Снять ограничение 10 кадров/с", button))
                { frameCap = frameCap == 0 ? 10 : 0; QualitySettings.vSyncCount = 0; Application.targetFrameRate = frameCap == 0 ? -1 : frameCap; }
            }
            if (manager.IsServer && director != null) HostControls(manager, director);
            else GUILayout.Label("Боты, амулеты и сбросы есть только у хоста.", label);
            GUILayout.Label("Журнал", header);
            GUILayout.Label(log, label);
            if (GUILayout.Button("Отключиться", button)) manager.Shutdown();
            GUILayout.EndScrollView();
        }

        private void HostControls(NetworkManager manager, DialogueDirector director)
        {
            var bots = director.Simulated;
            GUILayout.Label("Хост: боты вместо второго игрока", header);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Боты: " + bots.Count, label);
            if (GUILayout.Button("−", button)) bots.SetCount(bots.Count - 1);
            if (GUILayout.Button("+", button)) bots.SetCount(bots.Count + 1);
            GUILayout.EndHorizontal();
            if (GUILayout.Button("Боты голосуют случайно", button)) { bots.Plan = SimulatedVotePlan.Random; Say("Боты голосуют случайно."); }
            if (GUILayout.Button("Боты повторяют мой голос", button)) { bots.Plan = SimulatedVotePlan.FollowHuman; Say("Боты повторят ваш голос: будет единогласие."); }
            for (int i = 0; i < bots.Count; i++) bots.SetCharisma(i, Toggle("Бот " + (i + 1) + ": Харизма (вес 2)", bots.HasCharisma(i)));
            GUILayout.Label("Готовые сценарии", header);
            if (GUILayout.Button("Единогласие", button)) Preset(director, 3, SimulatedVotePlan.FollowHuman, null, false, "Голосуйте за любой ответ: боты повторят. Колеса не будет.");
            if (GUILayout.Button("3 : 1", button)) Preset(director, 3, SimulatedVotePlan.Fixed, new[] { 0, 0, 0 }, false, "Боты за ответ 1. Голосуйте за ответ 2: веса 3 и 1, решает колесо.");
            if (GUILayout.Button("2 : 1 : 1", button)) Preset(director, 3, SimulatedVotePlan.Fixed, new[] { 0, 0, 2 }, false, "Боты за ответы 1, 1, 3. Голосуйте за ответ 2: веса 2, 1, 1.");
            if (GUILayout.Button("Харизма 2 : 1", button)) Preset(director, 1, SimulatedVotePlan.Fixed, new[] { 0 }, true, "Вам выдан амулет: вес 2. Бот за ответ 1. Голосуйте за ответ 2: 2 против 1, бот тоже может победить.");
            if (GUILayout.Button("Харизма 2 : 3", button)) Preset(director, 3, SimulatedVotePlan.Fixed, new[] { 1, 1, 1 }, true, "Вес вашего голоса 2. Три бота за ответ 2. Голосуйте за ответ 1: 2 против 3.");
            GUILayout.Label("Хост: прочее", header);
            if (groupSource != null) groupSource.AllowSoloFallback = Toggle("Group → Solo, если игрок один", groupSource.AllowSoloFallback);
            if (GUILayout.Button("Сбросить контрольные точки", button)) { director.ResetPlaythrough(director.PlaythroughId); Log("контрольные точки сброшены"); }
            if (GUILayout.Button("Прервать все разговоры", button)) Log("прервано разговоров: " + director.CancelAll("Разговор прерван из лаборатории"));
            foreach (var id in manager.ConnectedClientsIds)
            {
                GUILayout.Label("Игрок " + (id + 1) + (id == manager.LocalClientId ? " (вы)" : ""), header);
                var body = manager.ConnectedClients[id].PlayerObject;
                var equipment = body != null ? body.GetComponent<NetworkEquipment>() : null;
                if (equipment != null && equipment.Ready)
                {
                    bool worn = equipment.Snapshot.Neck == CharismaRule.ItemId;
                    if (GUILayout.Button("Выдать амулет харизмы", button)) equipment.ServerGrant(CharismaRule.ItemId);
                    if (GUILayout.Button(worn ? "Снять амулет" : "Надеть амулет", button)) SetCharisma(equipment, !worn);
                    GUILayout.Label("Харизма: " + (worn ? "надета, вес голоса 2" : "не надета, вес голоса 1"), label);
                }
                bool dead = pretendDead.Contains(id);
                if (GUILayout.Button(dead ? "Вернуть в игру" : "Имитировать смерть", button)) { if (dead) pretendDead.Remove(id); else pretendDead.Add(id); }
            }
        }

        private void Preset(DialogueDirector director, int botCount, SimulatedVotePlan plan, int[] picks, bool humanCharisma, string text)
        {
            var bots = director.Simulated; bots.SetCount(botCount); bots.Plan = plan; bots.FixedPicks = picks ?? new int[0];
            for (int i = 0; i < botCount; i++) bots.SetCharisma(i, false);
            var manager = director.NetworkManager;
            var body = manager != null && manager.LocalClient != null ? manager.LocalClient.PlayerObject : null;
            var equipment = body != null ? body.GetComponent<NetworkEquipment>() : null;
            if (equipment != null && equipment.Ready) SetCharisma(equipment, humanCharisma);
            Say(text + (humanCharisma && (equipment == null || !equipment.Ready) ? " (амулет выдать не удалось: нет экипировки)" : ""));
        }

        private static void SetCharisma(NetworkEquipment equipment, bool on)
        {
            if (on) { if (equipment.ServerGrant(CharismaRule.ItemId)) equipment.ServerEquip(equipment.OwnerClientId, CharismaRule.ItemId); }
            else equipment.ServerUnequip(equipment.OwnerClientId, EquipmentSlot.Neck);
        }

        private void Say(string text) { scenario = text; Log(text); }
    }
}
