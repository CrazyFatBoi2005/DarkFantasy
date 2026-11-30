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
        private CastleHudView view;
        private Text contextText, hint, voteTitle, voteProgress, voteVoters, voteAnswer, stats;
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
            view = CastleHudView.Build(canvas.transform);
            contextText = CastleUi.Label(canvas.transform, "Context", string.Empty, 26, new Vector2(900f, 40f), new Vector2(350f, -730f));
            contextText.alignment = TextAnchor.UpperCenter;
            hint = AshenUi.Body(CastleUi.Label(canvas.transform, "Hint", string.Empty, 18, new Vector2(900f, 28f), new Vector2(24f, -850f), AshenUi.Muted));
            stats = AshenUi.Body(CastleUi.Label(canvas.transform, "Stats", string.Empty, 18, new Vector2(700f, 28f), new Vector2(24f, -18f), AshenUi.Muted));
            votePanel = AshenUi.FramedPanel(canvas.transform, "Vote panel", new Vector2(560f, 212f), new Vector2(520f, -610f));
            voteTitle = CastleUi.Label(canvas.transform, "Vote title", CastleText.VoteTitle, 22, new Vector2(520f, 30f), new Vector2(540f, -624f), AshenUi.Ember);
            voteProgress = AshenUi.Body(CastleUi.Label(canvas.transform, "Vote progress", string.Empty, 22, new Vector2(520f, 28f), new Vector2(540f, -658f)));
            voteVoters = AshenUi.Body(CastleUi.Label(canvas.transform, "Vote voters", string.Empty, 20, new Vector2(520f, 92f), new Vector2(540f, -692f)));
            voteAnswer = AshenUi.Body(CastleUi.Label(canvas.transform, "Vote answer", string.Empty, 20, new Vector2(520f, 44f), new Vector2(540f, -770f), AshenUi.Muted));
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
            bool showBalance = controller != null && controller.IsSpawned && !balanceHidden;
            view.SetBalance(showBalance ? controller.CurrencyName : null, showBalance ? controller.Balance(manager.LocalClientId) : 0);
            view.SetToast(toast, Time.unscaledTime - toastAt, ToastSeconds);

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
                string label = CastleText.PlayerLabel(pair.Key);
                if (pair.Key == manager.LocalClientId) label = CastleLocale.Format("vote.player.self", label);
                builder.AppendLine(CastleText.VoteMark(label, pair.Value));
            }
            Set(voteVoters, builder.ToString());
            Set(voteAnswer, rejected ? string.Empty : runtime.ViewVotedByMe ? CastleText.VoteVoted : CastleText.VoteAnswer);
        }
    }

    /// <summary>
    /// The reward toast and the balance badge in the equipment window's look. The badge sits in the top right corner: a small framed panel with the
    /// currency name in muted capitals and the amount in bone. The toast drops in under the top edge as a framed strip with the amount in the warm
    /// accent, holds, then fades. Public so editor captures can draw it without a session.
    /// </summary>
    public sealed class CastleHudView
    {
        public RectTransform Badge, Toast;
        public Text BadgeLabel, BadgeValue, ToastText;
        private CanvasGroup toastGroup, badgeGroup;
        private string shownCurrency; private int shownValue = int.MinValue;

        public static CastleHudView Build(Transform canvas)
        {
            var v = new CastleHudView();
            var badge = AshenUi.FramedPanel(canvas, "Balance badge", new Vector2(250f, 62f), Vector2.zero, null, 5f);
            v.Badge = badge.rectTransform;
            v.Badge.anchorMin = v.Badge.anchorMax = v.Badge.pivot = new Vector2(1f, 1f);
            v.Badge.anchoredPosition = new Vector2(-22f, -20f);
            v.badgeGroup = badge.gameObject.AddComponent<CanvasGroup>();
            v.BadgeLabel = AshenUi.Body(CastleUi.Label(v.Badge, "Label", string.Empty, 13, new Vector2(226f, 18f), new Vector2(12f, -8f), AshenUi.Muted, TextAnchor.UpperRight));
            v.BadgeValue = CastleUi.Label(v.Badge, "Value", string.Empty, 22, new Vector2(226f, 30f), new Vector2(12f, -27f), AshenUi.Bone, TextAnchor.UpperRight);
            AshenUi.Body(v.BadgeValue); v.BadgeValue.fontSize = 24;

            var toast = AshenUi.FramedPanel(canvas, "Reward toast", new Vector2(460f, 54f), Vector2.zero, null, 5f);
            v.Toast = toast.rectTransform;
            v.Toast.anchorMin = v.Toast.anchorMax = v.Toast.pivot = new Vector2(.5f, 1f);
            v.toastGroup = toast.gameObject.AddComponent<CanvasGroup>();
            v.ToastText = CastleUi.Label(v.Toast, "Text", string.Empty, 22, new Vector2(436f, 54f), new Vector2(12f, 0f), AshenUi.Ember, TextAnchor.MiddleCenter);
            AshenUi.Body(v.ToastText); v.ToastText.fontSize = 21;
            v.ToastText.horizontalOverflow = HorizontalWrapMode.Overflow;
            v.toastGroup.alpha = 0f;
            return v;
        }

        /// <summary>Null currency hides the badge.</summary>
        public void SetBalance(string currency, int value)
        {
            badgeGroup.alpha = currency == null ? 0f : 1f;
            if (currency == null || (currency == shownCurrency && value == shownValue)) return;
            shownCurrency = currency; shownValue = value;
            BadgeLabel.text = currency.ToUpperInvariant();
            BadgeValue.text = value.ToString();
        }

        /// <summary>Places and fades the toast: a short drop-in, a hold, a fade over the last 0.6 s.</summary>
        public void SetToast(string text, float age, float lifetime)
        {
            bool on = !string.IsNullOrEmpty(text) && age >= 0f && age < lifetime;
            if (!on) { toastGroup.alpha = 0f; return; }
            if (ToastText.text != text)
            {
                ToastText.text = text;
                Toast.sizeDelta = new Vector2(Mathf.Clamp(ToastText.preferredWidth + 56f, 240f, 760f), Toast.sizeDelta.y);
                ToastText.rectTransform.sizeDelta = new Vector2(Toast.sizeDelta.x - 24f, Toast.sizeDelta.y);
            }
            float drop = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(age / .25f));
            Toast.anchoredPosition = new Vector2(0f, Mathf.Lerp(-56f, -92f, drop));
            toastGroup.alpha = Mathf.Min(drop, Mathf.Clamp01((lifetime - age) / .6f));
        }
    }
}
