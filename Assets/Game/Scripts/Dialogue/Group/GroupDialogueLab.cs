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
            "{\"id\":\"ask\",\"speaker\":\"Страж ворот\",\"text\":\"Стойте. Кто вы такие и зачем пришли в замок?\",\"choices\":[" +
            "{\"id\":\"friends\",\"text\":\"Мы друзья. Нам нужна помощь.\",\"next\":\"deal\",\"effect\":\"lab.trust\"}," +
            "{\"id\":\"threat\",\"text\":\"Отойди, или пожалеешь.\",\"next\":\"deal\"}," +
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
    /// Debug surface of the GroupDialogueLab scene: host/join, start buttons, Charisma amulet toggles (host only)
    /// and a short event log. Everything here goes through the same public API a real scene would use.
    /// </summary>
    public sealed class GroupDialogueLab : MonoBehaviour
    {
        [SerializeField] private DialogueSource groupSource, soloSource;
        [SerializeField] private Camera previewCamera;
        private string address = "127.0.0.1";
        private string log = "";
        private Vector2 scroll;

        private void Awake()
        {
            if (groupSource != null) groupSource.Configure(GroupDialogueLabSamples.GroupSourceId, GroupDialogueLabSamples.GroupJson, "Страж ворот", 6f, false);
            if (soloSource != null) soloSource.Configure(GroupDialogueLabSamples.SoloSourceId, GroupDialogueLabSamples.SoloJson, "Старый привратник", 6f, false);
            // Completion and effect events are raised on the server only; subscribing everywhere is harmless.
            foreach (var source in new[] { groupSource, soloSource })
            {
                if (source == null) continue;
                var captured = source;
                captured.Completed += c => Log(captured.SourceId + ": " + c.Reason + (c.RanAsSoloFallback ? " (solo fallback)" : "") + (string.IsNullOrEmpty(c.Notice) ? "" : " — " + c.Notice));
                captured.EffectApplied += e => Log(captured.SourceId + ": эффект " + e.EffectId + " (узел " + e.NodeId + ")");
            }
        }

        private void Log(string line) { log = line + "\n" + log; if (log.Length > 1500) log = log.Substring(0, 1500); }

        private void Update()
        {
            var manager = NetworkManager.Singleton;
            if (previewCamera != null) previewCamera.gameObject.SetActive(manager == null || !manager.IsConnectedClient);
        }

        private void OnGUI()
        {
            var manager = NetworkManager.Singleton; if (manager == null) return;
            GUILayout.BeginArea(new Rect(Screen.width - 400, 20, 380, Screen.height - 40), GUI.skin.box);
            GUILayout.Label("Лаборатория диалогов");
            if (!manager.IsListening) Connect(manager); else Controls(manager);
            GUILayout.EndArea();
        }

        private void Connect(NetworkManager manager)
        {
            address = GUILayout.TextField(address);
            if (GUILayout.Button("Хост")) { manager.GetComponent<UnityTransport>().SetConnectionData("127.0.0.1", 7792, "0.0.0.0"); manager.StartHost(); }
            if (GUILayout.Button("Подключиться")) { manager.GetComponent<UnityTransport>().SetConnectionData(address, 7792); manager.StartClient(); }
        }

        private void Controls(NetworkManager manager)
        {
            var director = DialogueDirector.Instance;
            GUILayout.Label("F у собеседника — начать. Esc (удерживать) — прервать групповой разговор.");
            if (director != null)
            {
                if (GUILayout.Button("Начать Group (страж)")) director.RequestStart(GroupDialogueLabSamples.GroupSourceId);
                if (GUILayout.Button("Начать Solo (привратник)")) director.RequestStart(GroupDialogueLabSamples.SoloSourceId);
                GUILayout.Label("Групповых сессий: " + director.ActiveGroupCount + ", соло: " + director.ActiveSoloCount);
                var presenter = director.GetComponent<DialoguePresenter>();
                if (presenter != null) presenter.ReducedMotion = GUILayout.Toggle(presenter.ReducedMotion, "Уменьшенное движение (без вращения)");
            }
            if (manager.IsServer)
            {
                GUILayout.Label("— Только хост —");
                if (groupSource != null) groupSource.AllowSoloFallback = GUILayout.Toggle(groupSource.AllowSoloFallback, "Group → Solo, если игрок один");
                if (director != null && GUILayout.Button("Сбросить контрольные точки")) { director.ResetPlaythrough(director.PlaythroughId); Log("контрольные точки сброшены"); }
                foreach (var id in manager.ConnectedClientsIds)
                {
                    var body = manager.ConnectedClients[id].PlayerObject;
                    var equipment = body != null ? body.GetComponent<NetworkEquipment>() : null;
                    if (equipment == null || !equipment.Ready) continue;
                    bool worn = equipment.Snapshot.Neck == CharismaRule.ItemId;
                    if (!GUILayout.Button("Игрок " + (id + 1) + ": амулет харизмы — " + (worn ? "снять" : "надеть"))) continue;
                    if (worn) equipment.ServerUnequip(equipment.OwnerClientId, EquipmentSlot.Neck);
                    else if (equipment.ServerGrant(CharismaRule.ItemId)) equipment.ServerEquip(equipment.OwnerClientId, CharismaRule.ItemId);
                }
            }
            scroll = GUILayout.BeginScrollView(scroll, GUILayout.Height(160));
            GUILayout.Label(log);
            GUILayout.EndScrollView();
            if (GUILayout.Button("Отключиться")) manager.Shutdown();
        }
    }
}
