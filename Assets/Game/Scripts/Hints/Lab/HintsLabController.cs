using System.Collections.Generic;
using System.Text;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace DarkFantasy.Hints
{
    /// <summary>Ids used by the lab scene. Shared by the editor builder and the lab panel.</summary>
    public static class HintsLabIds
    {
        public const string PersonalHint = "lab.personal", TeamHint = "lab.team", HatchHint = "lab.hatch", ContactHint = "lab.contact";
        public const string PersonalBarrier = "lab.barrier.personal", TeamBarrier = "lab.barrier.team", Warning = "lab.warning";
        public const string PlateText = "lab.text.plate", TeamText = "lab.text.team";
        public const string ExitSignal = "lab.signal.exit", TeamSignal = "lab.signal.team";
        public const ushort Port = 7793;
    }

    /// <summary>
    /// Lab only. Host/Client buttons, Russian instructions, buttons that call the same public server API a real scene would use, and a panel
    /// showing the signal data that arrives at a test <see cref="IHintSignalSink"/> (the contract the future map will use). Not a game UI.
    /// </summary>
    public sealed class HintsLabController : MonoBehaviour
    {
        [SerializeField] private Camera previewCamera;
        private string address = "127.0.0.1";
        private Vector2 scroll;
        private HintSignalRecordingSink sink;
        private HintDirector sinkDirector;
        private readonly List<string> log = new List<string>();
        private readonly StringBuilder text = new StringBuilder();

        private void Log(string line) { log.Insert(0, Time.unscaledTime.ToString("0.0") + "  " + line); if (log.Count > 14) log.RemoveAt(log.Count - 1); }

        private void Update()
        {
            var manager = NetworkManager.Singleton;
            if (previewCamera != null) previewCamera.gameObject.SetActive(manager == null || !manager.IsListening);
            var director = HintDirector.Instance;
            if (director != null && director.IsSpawned && sinkDirector != director)
            {
                if (sinkDirector != null && sink != null) sinkDirector.RemoveSignalSink(sink);
                sinkDirector = director; sink = new HintSignalRecordingSink();
                sink.Changed += () => { var last = sink.History[sink.History.Count - 1]; Log("карта ← " + last); };
                director.AddLocalSignalSink(sink);
                if (director.IsServerActive) director.RunEnded += e => Log("конец: " + e.EncounterId + " #" + e.RunId + " — " + e.Reason + " (кому: " + e.Recipients.Length + ")");
            }
        }

        private bool collapsed;
        private GUIStyle label, header;

        private void OnGUI()
        {
            var manager = NetworkManager.Singleton; if (manager == null) return;
            if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.F1) collapsed = !collapsed;
            // Scale with screen height and keep the panel in the upper right: the subtitle strip (bottom) and the raven's approach (left) stay free.
            float scale = Mathf.Max(1f, Screen.height / 900f);
            var old = GUI.matrix; var oldColor = GUI.color;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float vw = Screen.width / scale, vh = Screen.height / scale;
            if (label == null)
            {
                label = new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = true };
                header = new GUIStyle(label) { fontSize = 16, fontStyle = FontStyle.Bold };
            }
            label.normal.textColor = new Color(.92f, .9f, .82f); header.normal.textColor = new Color(1f, .85f, .55f);
            if (collapsed)
            {
                var tab = new Rect(vw - 190f, 8f, 182f, 26f);
                GUI.color = new Color(.05f, .045f, .04f, 1f); GUI.DrawTexture(tab, Texture2D.whiteTexture); GUI.color = oldColor;
                if (GUI.Button(tab, "F1 — панель подсказок")) collapsed = false;
            }
            else
            {
                var panel = new Rect(vw - 458f, 8f, 450f, Mathf.Min(vh * .66f, vh - 280f));
                GUI.color = new Color(.05f, .045f, .04f, 1f); GUI.DrawTexture(panel, Texture2D.whiteTexture); GUI.color = oldColor;
                GUILayout.BeginArea(new Rect(panel.x + 8f, panel.y + 6f, panel.width - 16f, panel.height - 12f));
                scroll = GUILayout.BeginScrollView(scroll);
                GUILayout.BeginHorizontal();
                GUILayout.Label("Подсказки некроманта", header);
                if (GUILayout.Button("F1 — скрыть", GUILayout.Width(110f))) collapsed = true;
                GUILayout.EndHorizontal();
                if (!manager.IsListening) Connect(manager); else Controls(manager);
                GUILayout.EndScrollView();
                GUILayout.EndArea();
            }
            GUI.matrix = old; GUI.color = oldColor;
        }

        private void Connect(NetworkManager manager)
        {
            Instructions();
            GUILayout.Space(6);
            address = GUILayout.TextField(address);
            if (GUILayout.Button("Хост")) { manager.GetComponent<UnityTransport>().SetConnectionData("127.0.0.1", HintsLabIds.Port, "0.0.0.0"); manager.StartHost(); }
            if (GUILayout.Button("Клиент (второй экземпляр)")) { manager.GetComponent<UnityTransport>().SetConnectionData(address, HintsLabIds.Port); manager.StartClient(); }
        }

        private void Instructions()
        {
            GUILayout.Label("Как проверить:", header);
            GUILayout.Label("1. Нажмите «Хост» (для проверки на двоих — «Клиент» во втором экземпляре).", label);
            GUILayout.Label("2. Идите вперёд в квадрат перед плитой: прилетит ворон и заговорит.", label);
            GUILayout.Label("3. X — голос за пропуск речи. Проход от этого не откроется.", label);
            GUILayout.Label("4. Встаньте на плиту: решётка пропустит вас. Сигнал цели обновится в панели «карта».", label);
            GUILayout.Label("5. E — взять камень, бросить в ворона: вспышка щита, речь не прерывается.", label);
            GUILayout.Label("6. Справа — общая подсказка, слева — люк в стене.", label);
        }

        private void Controls(NetworkManager manager)
        {
            var director = HintDirector.Instance;
            GUILayout.Label((manager.IsHost ? "Хост" : "Клиент") + ", мой id " + manager.LocalClientId + ", игроков: " + (manager.IsServer ? manager.ConnectedClientsIds.Count.ToString() : "?"), label);
            if (director == null) { GUILayout.Label("Директор подсказок ещё не создан.", label); return; }
            if (manager.IsServer)
            {
                GUILayout.Label("— Только хост —", label);
                if (GUILayout.Button("Личная подсказка: плита (мне)")) Log(director.ServerTriggerFor(HintsLabIds.PersonalHint, manager.LocalClientId) ? "запущено: личная" : "отказ: уже идёт или уже выполнено");
                if (GUILayout.Button("Общая подсказка (команда, фокус на вороне)")) Log(director.ServerTrigger(HintsLabIds.TeamHint) ? "запущено: общая" : "отказ: уже идёт");
                if (GUILayout.Button("Подсказка из люка (мне)")) Log(director.ServerTriggerFor(HintsLabIds.HatchHint, manager.LocalClientId) ? "запущено: люк" : "отказ");
                if (GUILayout.Button("Отладка: личное действие выполнено (мне)")) director.ServerReportTaskDone(HintsLabIds.PersonalHint, manager.LocalClientId);
                if (GUILayout.Button("Отменить все подсказки")) { foreach (var id in new[] { HintsLabIds.PersonalHint, HintsLabIds.TeamHint, HintsLabIds.HatchHint, HintsLabIds.ContactHint }) director.ServerCancel(id); }
                if (GUILayout.Button("Вернуть время: закрыть все барьеры, сбросить задачи"))
                { director.ServerApplyProgress((b, c) => false, (e, c) => false); Log("прогресс восстановлен: ничего не пройдено"); }
                if (GUILayout.Button("Вернуть время: считать всё пройденным"))
                { director.ServerApplyProgress((b, c) => true, (e, c) => true); Log("прогресс восстановлен: всё пройдено"); }
            }
            else GUILayout.Label("Кнопки запуска доступны хосту. Клиент играет, голосует и проходит.", label);
            RunsPanel(director);
            BarrierPanel(director);
            SignalPanel(director);
            GUILayout.Label("Журнал:", label);
            foreach (var line in log) GUILayout.Label(line, label);
            GUILayout.Space(6); Instructions();
            if (GUILayout.Button("Отключиться")) manager.Shutdown();
        }

        private void RunsPanel(HintDirector director)
        {
            GUILayout.Space(4); GUILayout.Label("Подсказки на этой машине: " + director.ClientRunCount + "  · щитов показано: " + director.ShieldsShown + "  · ударов: " + director.LocalHitCount, label);
            foreach (var run in director.ClientRuns)
                GUILayout.Label("  " + run.EncounterId + " #" + run.RunId + " — " + run.Phase + (run.IsTeam ? "  голоса " + run.Votes + "/" + run.Listeners : "") + (run.HasFocus ? "  [фокус]" : ""), label);
            if (director.IsServerActive) GUILayout.Label("Сервер: возвратов игрока от барьера: " + director.CorrectionCount, label);
        }

        private void BarrierPanel(HintDirector director)
        {
            GUILayout.Space(4); GUILayout.Label("Барьеры (для меня):", label);
            foreach (var b in HintBarrier.All)
                GUILayout.Label("  " + b.Id + " [" + (b.Kind == HintBarrierKind.Physical ? "стена" : "знак") + "] — " + (b.IsAdmitted(director.LocalClientId) ? "проход открыт" : "держит") + ", вид: " + b.VisualState + (b.ColliderEnabledLocally ? ", коллайдер вкл." : ""), label);
        }

        private void SignalPanel(HintDirector director)
        {
            GUILayout.Space(4); GUILayout.Label("Панель «карта» (тестовый приёмник данных сигналов):", label);
            if (sink == null || sink.Latest.Count == 0) { GUILayout.Label("  данных пока нет", label); return; }
            foreach (var kv in sink.Latest)
                GUILayout.Label("  " + kv.Value.Id + " → цель «" + kv.Value.TargetId + "»  " + kv.Value.State + "  ×" + kv.Value.Intensity.ToString("0.0") + "  якорь " + kv.Value.Anchor.ToString("0.0"), label);
            GUILayout.Label("  получено сообщений: " + sink.History.Count, label);
        }
    }
}
