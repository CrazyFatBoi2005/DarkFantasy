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

    /// <summary>
    /// Debug surface of the GroupDialogueLab scene. One person can see every situation without a second machine:
    /// buttons add simulated voters to the host so the unanimous flow, the wheel, 3:1, 2:1:1 and Charisma 2:1 can all be
    /// produced alone. Everything here goes through the same public API a real scene uses; the simulated voters are the
    /// documented test seam <see cref="SimulatedParticipants"/> and exist only on the host.
    /// </summary>
    public sealed class GroupDialogueLab : MonoBehaviour
    {
        [SerializeField] private DialogueSource groupSource, soloSource;
        [SerializeField] private Camera previewCamera;
        private string address = "127.0.0.1";
        private string log = "";
        private string scenario = "Выберите сценарий справа или просто нажмите «Начать Group».";
        private Vector2 scroll, helpScroll;
        private int frameCap;
        private readonly HashSet<ulong> pretendDead = new HashSet<ulong>();
        private GUIStyle wrap, header;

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

        private void OnDestroy() { DialogueDirector.AliveCheck = null; if (frameCap != 0) Application.targetFrameRate = -1; }

        private void Log(string line) { log = line + "\n" + log; if (log.Length > 1800) log = log.Substring(0, 1800); }

        private void Update()
        {
            var manager = NetworkManager.Singleton;
            if (previewCamera != null) previewCamera.gameObject.SetActive(manager == null || !manager.IsConnectedClient);
        }

        private void OnGUI()
        {
            var manager = NetworkManager.Singleton; if (manager == null) return;
            if (wrap == null)
            {
                wrap = new GUIStyle(GUI.skin.label) { wordWrap = true, richText = false };
                header = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, wordWrap = true };
            }
            float scale = Mathf.Clamp(Screen.height / 800f, 1f, 2.2f);
            var saved = GUI.matrix; GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float width = Screen.width / scale, height = Screen.height / scale;
            // Help is on the left, controls on the right; the dialogue UI owns the bottom and the middle of the screen.
            GUILayout.BeginArea(new Rect(10, 10, 360, height - 20), GUI.skin.box);
            Help(manager);
            GUILayout.EndArea();
            GUILayout.BeginArea(new Rect(width - 400, 10, 390, height - 20), GUI.skin.box);
            GUILayout.Label("Лаборатория диалогов", header);
            if (!manager.IsListening) Connect(manager); else Controls(manager);
            GUILayout.EndArea();
            GUI.matrix = saved;
        }

        private void Help(NetworkManager manager)
        {
            helpScroll = GUILayout.BeginScrollView(helpScroll);
            GUILayout.Label("Как это попробовать одному", header);
            if (!manager.IsListening)
                GUILayout.Label("1. Справа нажмите «Хост» (один компьютер) или «Подключиться» (второй игрок).\n2. Подойдите к красной капсуле «Страж ворот» (группа) или синей «Старый привратник» (соло) и нажмите F.", wrap);
            else
            {
                GUILayout.Label("Group (красная капсула): разговор для всей команды. Если игрок один, нужны боты: кнопки сценариев справа. Все голосуют, потом решает единогласие или колесо.", wrap);
                GUILayout.Label("Выбор ответа: стрелки ↑↓ или цифры или мышь. Подтвердить: Enter или двойной щелчок. Прервать для всех: удерживать Esc или Backspace, или кнопка на панели. Короткое нажатие Esc открывает системное меню и не голосует.", wrap);
                GUILayout.Label("Solo (синяя капсула): отвечает один игрок, остальные видят реплики над говорящим.", wrap);
                GUILayout.Space(6); GUILayout.Label("Сейчас:", header); GUILayout.Label(scenario, wrap);
                var director = DialogueDirector.Instance;
                if (director != null)
                {
                    var presenter = director.GetComponent<DialoguePresenter>();
                    GUILayout.Label("Групповых сессий на хосте: " + director.ActiveGroupCount + ", соло: " + director.ActiveSoloCount, wrap);
                    if (presenter != null && presenter.ShownGroupSession != 0) GUILayout.Label("У вас открыт Group, фаза: " + presenter.ShownGroupPhase, wrap);
                    if (manager.IsServer && director.Simulated.Count > 0) GUILayout.Label("Боты на хосте: " + director.Simulated.Count + ", план: " + director.Simulated.Plan, wrap);
                }
            }
            GUILayout.EndScrollView();
        }

        private void Connect(NetworkManager manager)
        {
            GUILayout.Label("Адрес хоста для клиента:");
            address = GUILayout.TextField(address);
            if (GUILayout.Button("Хост")) { manager.GetComponent<UnityTransport>().SetConnectionData("127.0.0.1", 7792, "0.0.0.0"); manager.StartHost(); }
            if (GUILayout.Button("Подключиться")) { manager.GetComponent<UnityTransport>().SetConnectionData(address, 7792); manager.StartClient(); }
        }

        private void Controls(NetworkManager manager)
        {
            var director = DialogueDirector.Instance;
            if (director != null)
            {
                GUILayout.Label("Начать разговор", header);
                if (GUILayout.Button("Начать Group (страж)")) director.RequestStart(GroupDialogueLabSamples.GroupSourceId);
                if (GUILayout.Button("Начать Solo (привратник)")) director.RequestStart(GroupDialogueLabSamples.SoloSourceId);
                var presenter = director.GetComponent<DialoguePresenter>();
                if (presenter != null) presenter.ReducedMotion = GUILayout.Toggle(presenter.ReducedMotion, "Уменьшенное движение (колесо без вращения)");
                if (GUILayout.Button(frameCap == 0 ? "Проверка колеса: ограничить 10 кадров/с" : "Снять ограничение кадров (сейчас 10 кадров/с)"))
                { frameCap = frameCap == 0 ? 10 : 0; QualitySettings.vSyncCount = 0; Application.targetFrameRate = frameCap == 0 ? -1 : frameCap; }
            }
            if (manager.IsServer && director != null) HostControls(manager, director);
            else GUILayout.Label("Боты, амулеты и сбросы доступны только на хосте.", wrap);
            GUILayout.Label("Журнал", header);
            scroll = GUILayout.BeginScrollView(scroll, GUILayout.Height(140));
            GUILayout.Label(log, wrap);
            GUILayout.EndScrollView();
            if (GUILayout.Button("Отключиться")) manager.Shutdown();
        }

        private void HostControls(NetworkManager manager, DialogueDirector director)
        {
            var bots = director.Simulated;
            GUILayout.Space(4); GUILayout.Label("Только хост: боты вместо второго игрока", header);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Боты: " + bots.Count, GUILayout.Width(90));
            if (GUILayout.Button("−")) bots.SetCount(bots.Count - 1);
            if (GUILayout.Button("+")) bots.SetCount(bots.Count + 1);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Случайно")) { bots.Plan = SimulatedVotePlan.Random; Say("Боты голосуют случайно."); }
            if (GUILayout.Button("Как я")) { bots.Plan = SimulatedVotePlan.FollowHuman; Say("Боты повторят ваш голос: будет единогласие."); }
            GUILayout.EndHorizontal();
            for (int i = 0; i < bots.Count; i++)
                bots.SetCharisma(i, GUILayout.Toggle(bots.HasCharisma(i), "Бот " + (i + 1) + ": Харизма (вес 2)"));
            GUILayout.Label("Готовые сценарии (боты начнут голосовать сами):", wrap);
            if (GUILayout.Button("Единогласие: все как вы")) Preset(director, 3, SimulatedVotePlan.FollowHuman, null, false, "Голосуйте за любой ответ: боты повторят. Колеса не будет.");
            if (GUILayout.Button("3 : 1")) Preset(director, 3, SimulatedVotePlan.Fixed, new[] { 0, 0, 0 }, false, "Боты за ответ 1. Голосуйте за ответ 2: веса 3 и 1, решает колесо.");
            if (GUILayout.Button("2 : 1 : 1")) Preset(director, 3, SimulatedVotePlan.Fixed, new[] { 0, 0, 2 }, false, "Боты за ответы 1, 1, 3. Голосуйте за ответ 2: веса 2, 1, 1.");
            if (GUILayout.Button("Харизма 2 : 1")) Preset(director, 1, SimulatedVotePlan.Fixed, new[] { 0 }, true, "Вам выдан амулет, вес вашего голоса 2. Бот за ответ 1. Голосуйте за ответ 2: 2 против 1, но бот тоже может победить.");
            if (GUILayout.Button("Харизма 2 : 3")) Preset(director, 3, SimulatedVotePlan.Fixed, new[] { 1, 1, 1 }, true, "Вес вашего голоса 2. Три бота за ответ 2. Голосуйте за ответ 1: 2 против 3.");
            GUILayout.Space(4); GUILayout.Label("Только хост: прочее", header);
            if (groupSource != null) groupSource.AllowSoloFallback = GUILayout.Toggle(groupSource.AllowSoloFallback, "Group → Solo, если игрок один");
            if (GUILayout.Button("Сбросить контрольные точки")) { director.ResetPlaythrough(director.PlaythroughId); Log("контрольные точки сброшены"); }
            if (GUILayout.Button("Прервать все разговоры")) Log("прервано разговоров: " + director.CancelAll("Разговор прерван из лаборатории"));
            foreach (var id in manager.ConnectedClientsIds)
            {
                GUILayout.Label("Игрок " + (id + 1) + (id == manager.LocalClientId ? " (вы)" : ""), header);
                var body = manager.ConnectedClients[id].PlayerObject;
                var equipment = body != null ? body.GetComponent<NetworkEquipment>() : null;
                if (equipment != null && equipment.Ready)
                {
                    bool worn = equipment.Snapshot.Neck == CharismaRule.ItemId;
                    GUILayout.BeginHorizontal();
                    if (GUILayout.Button("Выдать амулет")) equipment.ServerGrant(CharismaRule.ItemId);
                    if (GUILayout.Button(worn ? "Снять" : "Надеть")) SetCharisma(equipment, !worn);
                    GUILayout.EndHorizontal();
                    GUILayout.Label("Харизма: " + (worn ? "надета, вес голоса 2" : "не надета, вес голоса 1"), wrap);
                }
                bool dead = pretendDead.Contains(id);
                if (GUILayout.Button(dead ? "Вернуть в игру" : "Имитировать смерть (отменит разговор)")) { if (dead) pretendDead.Remove(id); else pretendDead.Add(id); }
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
