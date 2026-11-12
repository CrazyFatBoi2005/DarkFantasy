using System;
using DarkFantasy.EventFocus;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DarkFantasy.Dialogue
{
    /// <summary>
    /// Client-side presentation and input for Group and Solo dialogues. It keeps only what the local player did
    /// (selection, "sent" flag, Esc hold) and renders the latest server snapshot; it never decides a result.
    /// Created automatically by <see cref="DialogueDirector"/>.
    /// </summary>
    [DisallowMultipleComponent, RequireComponent(typeof(DialogueDirector))]
    public sealed class DialoguePresenter : MonoBehaviour
    {
        [Header("Wheel")]
        [SerializeField, Range(2, 8), Tooltip("Extra full turns before settling; purely visual.")] private int wheelFullTurns = 4;
        [SerializeField, Range(.05f, .6f), Tooltip("Fraction of the spin spent accelerating.")] private float accelFraction = .25f;
        [SerializeField, Tooltip("Reduced motion: no spinning. The wheel jumps to its final pose when the spin starts and the winner is revealed at the same moment as for everybody else.")] private bool reducedMotion;
        [Header("Input")]
        [SerializeField, Min(.3f), Tooltip("Hold Esc this long to cancel a Group dialogue for everybody. A tap does nothing, so it cannot be done by accident.")] private float cancelHoldSeconds = 1f;
        [Header("Presentation")]
        [SerializeField] private int sortingOrder = 220;
        [SerializeField, Min(.5f)] private float noticeSeconds = 3f;

        private DialogueDirector director;
        private Canvas canvas;
        private GroupVotePanel groupPanel;
        private WheelView wheel;
        private SoloPanel soloPanel;
        private Text notice, wheelResult, wheelLegend, wheelHint;
        private RectTransform wheelRoot;
        private GroupSnapshot group; private bool hasGroup;
        private LocalVoteView local;
        private SoloNodeMsg solo; private bool hasSolo; private int soloSelection; private int soloAnsweredRevision = -1;
        private int wheelBuiltFor = -1, wheelBuiltVersion = -1;
        private float cancelHeld;
        private double noticeUntil;
        private IDisposable clientLease;

        public bool IsBusy => hasGroup || hasSolo;
        public bool ReducedMotion { get => reducedMotion; set => reducedMotion = value; }

        private void Awake() { director = GetComponent<DialogueDirector>(); }

        private void OnEnable()
        {
            if (director == null) director = GetComponent<DialogueDirector>();
            director.GroupSnapshotReceived += OnGroup; director.StartRefused += OnRefused; director.VoteRejected += OnVoteRejected;
            director.SoloNodeReceived += OnSolo; director.ClientReset += OnReset;
        }

        private void OnDisable()
        {
            if (director != null)
            {
                director.GroupSnapshotReceived -= OnGroup; director.StartRefused -= OnRefused; director.VoteRejected -= OnVoteRejected;
                director.SoloNodeReceived -= OnSolo; director.ClientReset -= OnReset;
            }
            ReleaseLease();
        }

        private void OnDestroy() { if (canvas != null) Destroy(canvas.gameObject); }

        // ------------------------------------------------------------------ server messages

        private void OnGroup(GroupSnapshot s)
        {
            var nm = NetworkManager.Singleton; if (nm == null) return;
            if (hasGroup && s.SessionId == group.SessionId && s.Version <= group.Version) return; // duplicate or reordered
            bool newSession = !hasGroup || s.SessionId != group.SessionId;
            if (newSession) local = new LocalVoteView { Selection = -1 };
            if (s.IsTerminal)
            {
                if (hasGroup && s.SessionId == group.SessionId || newSession) ShowNotice(s.Notice);
                hasGroup = false; return;
            }
            bool revisionChanged = !newSession && s.Revision != group.Revision;
            group = s; hasGroup = true;
            if (revisionChanged) { local.Selection = -1; local.Sent = false; local.Rejection = null; }
            // The server counted this vote, so the local "sent" state is over.
            foreach (var v in s.Voters) if (v.ClientId == nm.LocalClientId && v.Pick >= 0) local.Sent = false;
        }

        private void OnSolo(SoloNodeMsg node)
        {
            if (node.Ended) { hasSolo = false; ShowNotice(node.Text); return; }
            if (!hasSolo || node.RunId != solo.RunId || node.Revision != solo.Revision) soloSelection = 0;
            solo = node; hasSolo = true;
        }

        private void OnRefused(string reason) => ShowNotice(reason);

        private void OnVoteRejected(int sessionId, DialogueVoteStatus status)
        {
            if (!hasGroup || sessionId != group.SessionId) return;
            local.Sent = false;
            local.Rejection = status == DialogueVoteStatus.Duplicate ? null : "Голос не принят: ситуация изменилась";
        }

        private void OnReset()
        {
            hasGroup = false; hasSolo = false; ReleaseLease(); HideAll();
        }

        private void ShowNotice(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            EnsureUi(); notice.text = text; noticeUntil = Time.unscaledTimeAsDouble + noticeSeconds;
        }

        // ------------------------------------------------------------------ per-frame

        private void Update()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsClient || director == null || !director.IsSpawned) { if (canvas != null) HideAll(); return; }
            EnsureUi();
            UpdateLease(nm);
            if (notice != null) notice.transform.parent.gameObject.SetActive(Time.unscaledTimeAsDouble < noticeUntil);
            if (hasGroup) { UpdateGroup(nm); soloPanel.Hide(); }
            else
            {
                groupPanel.Hide(); wheelRoot.gameObject.SetActive(false); cancelHeld = 0f;
                if (hasSolo) UpdateSolo(); else soloPanel.Hide();
            }
        }

        private void UpdateGroup(NetworkManager nm)
        {
            var s = group; var kb = Keyboard.current;
            bool wheelPhase = s.Kind == GroupPhase.Wheel;
            if (wheelPhase) { groupPanel.Hide(); RenderWheel(nm, s); }
            else { wheelRoot.gameObject.SetActive(false); groupPanel.Render(s, nm.LocalClientId, local); }

            if (kb == null) return;
            if (s.Kind == GroupPhase.Voting && !MyVoteAccepted(s, nm.LocalClientId)) HandleVoteInput(kb, s);
            if (kb.escapeKey.isPressed)
            {
                cancelHeld += Time.unscaledDeltaTime;
                if (cancelHeld >= cancelHoldSeconds) { cancelHeld = 0f; director.RequestCancel(s.SessionId); }
            }
            else cancelHeld = 0f;
            local.CancelProgress = cancelHeld / cancelHoldSeconds;
        }

        private static bool MyVoteAccepted(GroupSnapshot s, ulong id)
        {
            foreach (var v in s.Voters) if (v.ClientId == id) return v.Pick >= 0;
            return false;
        }

        private void HandleVoteInput(Keyboard kb, GroupSnapshot s)
        {
            int count = Mathf.Min(s.Choices.Length, GroupVotePanel.MaxRows);
            if (count == 0 || local.Sent) return;
            if (kb.downArrowKey.wasPressedThisFrame) local.Selection = (local.Selection + 1 + count) % count;
            if (kb.upArrowKey.wasPressedThisFrame) local.Selection = local.Selection < 0 ? count - 1 : (local.Selection - 1 + count) % count;
            int digit = DigitPressed(kb);
            if (digit >= 0 && digit < count) local.Selection = digit;
            // Confirm is explicit; the selection stays changeable until then.
            if (kb.enterKey.wasPressedThisFrame && local.Selection >= 0 && local.Selection < count)
            {
                local.Sent = director.SendVote(s.SessionId, s.NodeId, s.Revision, s.Choices[local.Selection].Id);
                local.Rejection = null;
            }
        }

        private static int DigitPressed(Keyboard kb)
        {
            if (kb.digit1Key.wasPressedThisFrame) return 0; if (kb.digit2Key.wasPressedThisFrame) return 1;
            if (kb.digit3Key.wasPressedThisFrame) return 2; if (kb.digit4Key.wasPressedThisFrame) return 3;
            if (kb.digit5Key.wasPressedThisFrame) return 4; if (kb.digit6Key.wasPressedThisFrame) return 5;
            return -1;
        }

        private void RenderWheel(NetworkManager nm, GroupSnapshot s)
        {
            wheelRoot.gameObject.SetActive(true); wheel.Show();
            if (wheelBuiltFor != s.SessionId || wheelBuiltVersion != s.Revision)
            {
                wheel.Build(s); wheelBuiltFor = s.SessionId; wheelBuiltVersion = s.Revision;
                var legend = new System.Text.StringBuilder();
                for (int i = 0; i < s.Choices.Length; i++)
                {
                    int total = 0; foreach (var sector in s.Sectors) if (sector.ChoiceIndex == i) total += sector.Weight;
                    if (total > 0) legend.Append(i + 1).Append(". ").Append(s.Choices[i].Text).Append("  — вес ").Append(total).Append('\n');
                }
                wheelLegend.text = legend.ToString();
            }
            double now = nm.ServerTime.Time;
            double unitDegrees = 360.0 * (s.WinningUnit + .5) / Math.Max(1, s.TotalWeight);
            double final = WheelMath.FinalRotation(unitDegrees, wheelFullTurns);
            double t = WheelMath.Normalized(now, s.WheelStart, s.SpinSeconds);
            bool started = now >= s.WheelStart, finished = t >= 1.0;
            // Rotation depends only on shared server time, so every client ends on the same sector at the same moment.
            wheel.SetRotation(!started ? 0.0 : reducedMotion ? final : WheelMath.RotationAt(t, final, accelFraction));
            wheel.Paint(finished ? s.WinnerSector : -1);
            string chosen = s.ChosenIndex >= 0 && s.ChosenIndex < s.Choices.Length ? s.Choices[s.ChosenIndex].Text : "";
            wheelResult.text = finished ? DialogueTexts.Chosen(chosen) : "Голоса разошлись — решает колесо";
            wheelHint.text = "удерживайте Esc — прервать для всех" + (local.CancelProgress > 0f ? "  [" + Mathf.RoundToInt(local.CancelProgress * 100f) + "%]" : "");
        }

        private void UpdateSolo()
        {
            groupPanel.Hide(); wheelRoot.gameObject.SetActive(false);
            soloPanel.Render(solo, soloSelection);
            var kb = Keyboard.current; if (kb == null) return;
            if (kb.escapeKey.wasPressedThisFrame) { director.RequestCancel(solo.RunId); return; }
            int count = solo.Choices.Length;
            if (solo.Waiting || count == 0 || soloAnsweredRevision == solo.Revision) return;
            if (kb.downArrowKey.wasPressedThisFrame) soloSelection = (soloSelection + 1) % count;
            if (kb.upArrowKey.wasPressedThisFrame) soloSelection = (soloSelection + count - 1) % count;
            int choice = DigitPressed(kb); if (choice >= count) choice = -1;
            if (kb.enterKey.wasPressedThisFrame) choice = soloSelection;
            if (choice < 0) return;
            // Guard against double submission until the server sends the next state.
            if (director.SendSoloChoice(solo.RunId, solo.Revision, solo.Choices[choice].Id)) soloAnsweredRevision = solo.Revision;
        }

        // ------------------------------------------------------------------ locks

        /// <summary>
        /// A remote client holds its own lease on its own body so local input stops at once; the server holds its
        /// own lease for server-side validation. Each side disposes only the lease it acquired.
        /// </summary>
        private void UpdateLease(NetworkManager nm)
        {
            bool want = (hasGroup || hasSolo) && !nm.IsServer;
            if (!want) { ReleaseLease(); return; }
            if (clientLease != null || nm.LocalClient == null || nm.LocalClient.PlayerObject == null) return;
            var body = nm.LocalClient.PlayerObject;
            var locks = body.GetComponent<PlayerActionLocks>();
            if (locks == null) locks = body.gameObject.AddComponent<PlayerActionLocks>();
            clientLease = locks.Acquire();
        }

        private void ReleaseLease() { clientLease?.Dispose(); clientLease = null; }

        // ------------------------------------------------------------------ ui

        private void HideAll()
        {
            groupPanel?.Hide(); soloPanel?.Hide();
            if (wheelRoot != null) wheelRoot.gameObject.SetActive(false);
        }

        private void EnsureUi()
        {
            if (canvas != null) return;
            canvas = DialogueUi.MakeCanvas(null, "Dialogue UI", sortingOrder);
            groupPanel = new GroupVotePanel(canvas.transform);
            soloPanel = new SoloPanel(canvas.transform);
            wheelRoot = DialogueUi.Rect("Wheel panel", canvas.transform);
            wheelRoot.anchorMin = wheelRoot.anchorMax = wheelRoot.pivot = new Vector2(.5f, .5f);
            wheelRoot.sizeDelta = new Vector2(1000f, 560f); wheelRoot.anchoredPosition = new Vector2(0f, 40f);
            DialogueUi.Box(wheelRoot, DialogueUi.Backdrop);
            wheel = new WheelView(wheelRoot, 400f);
            wheel.Root.anchorMin = wheel.Root.anchorMax = wheel.Root.pivot = new Vector2(0f, .5f);
            wheel.Root.anchoredPosition = new Vector2(40f, 10f);
            wheelLegend = DialogueUi.Label(DialogueUi.At("Legend", wheelRoot, 480, 60, 490, 360), 22, DialogueUi.Ink);
            wheelResult = DialogueUi.Label(DialogueUi.At("Result", wheelRoot, 24, 470, 952, 44), 28, DialogueUi.Accent, TextAnchor.MiddleCenter);
            wheelHint = DialogueUi.Label(DialogueUi.At("Hint", wheelRoot, 24, 520, 952, 28), 17, DialogueUi.Dim, TextAnchor.MiddleCenter, false);
            var noticeRect = DialogueUi.Rect("Notice", canvas.transform);
            noticeRect.anchorMin = noticeRect.anchorMax = noticeRect.pivot = new Vector2(.5f, 1f);
            noticeRect.sizeDelta = new Vector2(900f, 90f); noticeRect.anchoredPosition = new Vector2(0f, -40f);
            DialogueUi.Box(noticeRect, DialogueUi.Backdrop);
            // Image and Text are both Graphics and cannot share a GameObject.
            notice = DialogueUi.Label(DialogueUi.At("Text", noticeRect, 20, 8, 860, 74), 26, DialogueUi.Accent, TextAnchor.MiddleCenter);
            noticeRect.gameObject.SetActive(false); wheelRoot.gameObject.SetActive(false);
        }
    }
}
