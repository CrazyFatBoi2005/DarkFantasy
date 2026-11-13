using System.Text;
using DarkFantasy.UI;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace DarkFantasy.Castle
{
    /// <summary>
    /// Small uGUI overlay in the project's font: the currency balance (while the castle tutorial is alive), reward toasts, and the
    /// return-vote panel during a sortie. There is deliberately no task list or goal text: the only tutorial feedback is the
    /// reward amount. The vote panel shows how to open the vote, who voted, how to answer, and the sortie's falls and returns.
    /// </summary>
    public sealed class CastleHud : MonoBehaviour
    {
        private const float ToastSeconds = 3.2f, HintSeconds = 25f;
        private static string toast;
        private static float toastAt = -100f;
        private static string context;
        private static float contextAt = -100f;
        private static bool balanceHidden;

        private GameObject root;
        private Text balance, toastText, contextText, hint, voteTitle, voteProgress, voteVoters, voteAnswer, stats;
        private Image votePanel;
        private readonly StringBuilder builder = new StringBuilder();

        // Fast play mode keeps statics alive between sessions.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { toast = null; toastAt = -100f; context = null; contextAt = -100f; balanceHidden = false; }

        public static void Show(string text) { toast = text; toastAt = Time.unscaledTime; }

        /// <summary>A one-line hint of the local player that is on screen only while it is renewed every frame (it vanishes by itself a moment after the caller stops).</summary>
        public static void ShowContext(string text) { context = text; contextAt = Time.unscaledTime; }

        /// <summary>The balance in the top right corner is hidden while the shop menu shows its own.</summary>
        public static void SetBalanceHidden(bool hidden) => balanceHidden = hidden;

        private void Build()
        {
            var canvas = MenuUi.Canvas("Castle HUD", transform, 150);
            root = canvas.gameObject;
            balance = CastleUi.Label(canvas.transform, "Balance", string.Empty, 22, new Vector2(520f, 30f), new Vector2(1060f, -16f), MenuUi.Gold);
            balance.alignment = TextAnchor.UpperRight;
            toastText = CastleUi.Label(canvas.transform, "Toast", string.Empty, 28, new Vector2(900f, 44f), new Vector2(350f, -150f), MenuUi.Gold);
            toastText.alignment = TextAnchor.UpperCenter;
            contextText = CastleUi.Label(canvas.transform, "Context", string.Empty, 26, new Vector2(900f, 40f), new Vector2(350f, -730f));
            contextText.alignment = TextAnchor.UpperCenter;
            hint = CastleUi.Label(canvas.transform, "Hint", string.Empty, 18, new Vector2(900f, 28f), new Vector2(24f, -850f), MenuUi.Muted);
            stats = CastleUi.Label(canvas.transform, "Stats", string.Empty, 18, new Vector2(700f, 28f), new Vector2(24f, -18f), MenuUi.Muted);
            votePanel = MenuUi.Panel(canvas.transform, "Vote panel", new Vector2(560f, 212f), new Vector2(520f, -610f), new Color(.04f, .03f, .03f, .88f));
            voteTitle = CastleUi.Label(canvas.transform, "Vote title", CastleText.VoteTitle, 24, new Vector2(520f, 30f), new Vector2(540f, -622f), MenuUi.Gold);
            voteProgress = CastleUi.Label(canvas.transform, "Vote progress", string.Empty, 22, new Vector2(520f, 28f), new Vector2(540f, -658f));
            voteVoters = CastleUi.Label(canvas.transform, "Vote voters", string.Empty, 20, new Vector2(520f, 92f), new Vector2(540f, -692f));
            voteAnswer = CastleUi.Label(canvas.transform, "Vote answer", string.Empty, 20, new Vector2(520f, 44f), new Vector2(540f, -790f), MenuUi.Muted);
            CastleUiFont.Apply(root);
            votePanel.gameObject.SetActive(false);
            SetVoteVisible(false);
        }

        private void SetVoteVisible(bool visible)
        {
            if (votePanel.gameObject.activeSelf != visible) votePanel.gameObject.SetActive(visible);
            foreach (var t in new[] { voteTitle, voteProgress, voteVoters, voteAnswer }) if (t.gameObject.activeSelf != visible) t.gameObject.SetActive(visible);
        }

        private static void Set(Text text, string value) { if (text.text != value) text.text = value; }

        private void Update()
        {
            var manager = NetworkManager.Singleton;
            if (manager == null || !manager.IsListening) { if (root != null && root.activeSelf) root.SetActive(false); return; }
            if (root == null) Build();
            if (!root.activeSelf) root.SetActive(true);

            var controller = CastleTutorialController.Instance;
            Set(contextText, context != null && Time.unscaledTime - contextAt < .3f ? context : string.Empty);
            Set(balance, controller != null && controller.IsSpawned && !balanceHidden ? CastleText.ShopBalance(controller.CurrencyName, controller.Balance(manager.LocalClientId)) : string.Empty);

            bool showToast = toast != null && Time.unscaledTime - toastAt < ToastSeconds;
            Set(toastText, showToast ? toast : string.Empty);
            if (showToast) toastText.color = new Color(MenuUi.Gold.r, MenuUi.Gold.g, MenuUi.Gold.b, Mathf.Clamp01((ToastSeconds - (Time.unscaledTime - toastAt)) / .6f));

            var runtime = CastleSessionRuntime.Find(manager);
            if (runtime == null || !runtime.ViewInSortie)
            {
                Set(hint, string.Empty); Set(stats, string.Empty); SetVoteVisible(false);
                return;
            }
            Set(stats, runtime.ViewFalls > 0 || runtime.ViewReturns > 0 ? string.Format(CastleText.SortieStatistics, runtime.ViewFalls, runtime.ViewReturns) : string.Empty);
            bool pending = runtime.ViewVote == VoteStatus.Pending;
            bool rejected = runtime.ViewVote == VoteStatus.Rejected;
            bool showHint = !pending && !rejected && Time.unscaledTimeAsDouble - runtime.ViewSortieStartedAt < HintSeconds;
            Set(hint, showHint ? CastleText.VoteHint : string.Empty);
            if (!pending && !rejected) { SetVoteVisible(false); return; }

            SetVoteVisible(true);
            Set(voteProgress, rejected ? CastleText.VoteRejected : CastleText.VoteProgress(runtime.ViewYes, runtime.ViewTotal));
            builder.Clear();
            for (int i = 0; i < runtime.ViewVoters.Count; i++)
            {
                var pair = runtime.ViewVoters[i];
                string label = CastleText.PlayerLabel(pair.Key) + (pair.Key == manager.LocalClientId ? " (ты)" : string.Empty);
                builder.AppendLine(CastleText.VoteMark(label, pair.Value));
            }
            Set(voteVoters, builder.ToString());
            Set(voteAnswer, rejected ? string.Empty : runtime.ViewVotedByMe ? CastleText.VoteVoted : CastleText.VoteAnswer);
        }
    }
}
