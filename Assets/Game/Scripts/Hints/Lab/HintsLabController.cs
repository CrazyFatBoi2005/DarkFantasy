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
        private GUIStyle small;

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

        private void OnGUI()
        {
            var manager = NetworkManager.Singleton; if (manager == null) return;
            if (small == null) small = new GUIStyle(GUI.skin.label) { fontSize = 12, wordWrap = true };
            GUILayout.BeginArea(new Rect(12, 12, 430, Screen.height - 24), GUI.skin.box);
            scroll = GUILayout.BeginScrollView(scroll);
            GUILayout.Label("Лаборатория подсказок некроманта");
            if (!manager.IsListening) Connect(manager); else Controls(manager);
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private void Connect(NetworkManager manager)
        {
            GUILayout.Label("1. Нажмите «Хост». Второй экземпляр игры (или второй редактор) нажмите «Клиент» — проверить личные подсказки и допуск.", small);
            address = GUILayout.TextField(address);
            if (GUILayout.Button("Хост")) { manager.GetComponent<UnityTransport>().SetConnectionData("127.0.0.1", HintsLabIds.Port, "0.0.0.0"); manager.StartHost(); }
            if (GUILayout.Button("Клиент")) { manager.GetComponent<UnityTransport>().SetConnectionData(address, HintsLabIds.Port); manager.StartClient(); }
            GUILayout.Space(6);
            Instructions();
        }

        private void Instructions()
        {
            GUILayout.Label("Что проверить:", small);
            GUILayout.Label("• Войдите в квадрат перед плитой: прилетит ворон (личная подсказка), субтитры идут без озвучки.", small);
            GUILayout.Label("• X — голос за пропуск речи. Пропуск не открывает проход и не убирает надпись в мире.", small);
            GUILayout.Label("• Встаньте на плиту: проход откроется только вам, сигнал цели обновится (см. панель карты ниже).", small);
            GUILayout.Label("• Подойдите к решётке до плиты: сработает подсказка о закрытом проходе. Знак-предупреждение проходим.", small);
            GUILayout.Label("• Поднимите камень (E) и бросьте в ворона: вспышка щита, ворон продолжает говорить, урона нет.", small);
            GUILayout.Label("• Общая подсказка: пропуск только если проголосуют все. Плита справа открывает общую решётку всем.", small);
            GUILayout.Label("• Люк слева: ворон толкает заслонку головой, говорит из отверстия и уходит.", small);
        }

        private void Controls(NetworkManager manager)
        {
            var director = HintDirector.Instance;
            GUILayout.Label((manager.IsHost ? "Хост" : "Клиент") + ", мой id " + manager.LocalClientId + ", игроков: " + (manager.IsServer ? manager.ConnectedClientsIds.Count.ToString() : "?"), small);
            if (director == null) { GUILayout.Label("Директор подсказок ещё не создан.", small); return; }
            if (manager.IsServer)
            {
                GUILayout.Label("— Только хост —", small);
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
            else GUILayout.Label("Кнопки запуска доступны хосту. Клиент играет, голосует и проходит.", small);
            RunsPanel(director);
            BarrierPanel(director);
            SignalPanel(director);
            GUILayout.Label("Журнал:", small);
            foreach (var line in log) GUILayout.Label(line, small);
            if (GUILayout.Button("Отключиться")) manager.Shutdown();
        }

        private void RunsPanel(HintDirector director)
        {
            GUILayout.Space(4); GUILayout.Label("Подсказки на этой машине: " + director.ClientRunCount + "  · щитов показано: " + director.ShieldsShown + "  · ударов: " + director.LocalHitCount, small);
            foreach (var run in director.ClientRuns)
                GUILayout.Label("  " + run.EncounterId + " #" + run.RunId + " — " + run.Phase + (run.IsTeam ? "  голоса " + run.Votes + "/" + run.Listeners : "") + (run.HasFocus ? "  [фокус]" : ""), small);
            if (director.IsServerActive) GUILayout.Label("Сервер: возвратов игрока от барьера: " + director.CorrectionCount, small);
        }

        private void BarrierPanel(HintDirector director)
        {
            GUILayout.Space(4); GUILayout.Label("Барьеры (для меня):", small);
            foreach (var b in HintBarrier.All)
                GUILayout.Label("  " + b.Id + " [" + (b.Kind == HintBarrierKind.Physical ? "стена" : "знак") + "] — " + (b.IsAdmitted(director.LocalClientId) ? "проход открыт" : "держит") + ", вид: " + b.VisualState + (b.ColliderEnabledLocally ? ", коллайдер вкл." : ""), small);
        }

        private void SignalPanel(HintDirector director)
        {
            GUILayout.Space(4); GUILayout.Label("Панель «карта» (тестовый приёмник данных сигналов):", small);
            if (sink == null || sink.Latest.Count == 0) { GUILayout.Label("  данных пока нет", small); return; }
            foreach (var kv in sink.Latest)
                GUILayout.Label("  " + kv.Value.Id + " → цель «" + kv.Value.TargetId + "»  " + kv.Value.State + "  ×" + kv.Value.Intensity.ToString("0.0") + "  якорь " + kv.Value.Anchor.ToString("0.0"), small);
            GUILayout.Label("  получено сообщений: " + sink.History.Count, small);
        }
    }
}
