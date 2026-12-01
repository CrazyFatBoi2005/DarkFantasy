using Bindings = DarkFantasy.UI.ControlBindings;
using System;
using System.Collections.Generic;
using DarkFantasy.EventFocus;
using DarkFantasy.UI;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DarkFantasy.Dialogue
{
    /// <summary>
    /// Client-side presentation and input for Group and Solo dialogues. It keeps only what the local player did
    /// (selection, "sent" flag, cancel hold) and renders the latest server snapshot; it never decides a result.
    /// Created automatically by <see cref="DialogueDirector"/>.
    /// Input: keyboard (arrows or digits to select, Enter to confirm, hold Esc or Backspace to cancel for everybody, M for reduced
    /// motion) and mouse (click an answer, double click or button to confirm, two-step cancel button). A short Esc tap opens the system
    /// menu, which stays available and never votes for anybody; in Solo, Esc leaves at once.
    /// </summary>
    [DisallowMultipleComponent, RequireComponent(typeof(DialogueDirector))]
    public sealed class DialoguePresenter : MonoBehaviour
    {
        private const string ReducedMotionKey = "DarkFantasy.Dialogue.ReducedMotion";

        [Header("Wheel")]
        [SerializeField, Range(2, 8), Tooltip("Extra full turns before settling; purely visual.")] private int wheelFullTurns = 5;
        [SerializeField, Range(.05f, .6f), Tooltip("Fraction of the spin spent accelerating.")] private float accelFraction = WheelMath.DefaultAccelerationFraction;
        [Header("Input")]
        [SerializeField, Min(.3f), Tooltip("Hold Esc or Backspace this long to cancel a Group dialogue for everybody. A tap does nothing, so it cannot be done by accident.")] private float cancelHoldSeconds = 1f;
        [SerializeField, Min(.05f), Tooltip("An Esc press shorter than this opens the system menu instead of counting towards cancel.")] private float tapSeconds = .3f;
        [SerializeField, Min(.1f), Tooltip("Two clicks on the same answer within this time confirm it.")] private float doubleClickSeconds = .45f;
        [Header("Presentation")]
        [SerializeField] private int sortingOrder = 220;
        [SerializeField, Min(.5f)] private float noticeSeconds = 3.5f;

        private DialogueDirector director;
        private SoloObserverLabels labels;
        private Canvas canvas;
        private GroupVotePanel votePanel;
        private WheelPanel wheelPanel;
        private SoloPanel soloPanel;
        private RectTransform noticeBox;
        private Text notice;
        private GroupSnapshot group; private bool hasGroup;
        private LocalVoteView local;
        private SoloNodeMsg solo; private bool hasSolo; private int soloSelection; private int soloAnsweredRevision = -1;
        private readonly HashSet<int> endedSessions = new HashSet<int>();
        private int chosenShownSession = -1; private string chosenShownNode; private double chosenShownStart;
        private float cancelHeld, mouseCancelHeld;
        private double noticeUntil, lastClickAt;
        private string noticeText, lineSkipProgress;
        private int lastClickRow = -1;
        private bool reducedMotion, reducedMotionLoaded;
        private IDisposable clientLease;
        private NetworkObject leaseBody;
        private string labelHiddenSource;
        private readonly DialogueVoicePlayer lineVoice = new DialogueVoicePlayer();
        private IDisposable closingSubtitle; private int closingSession = -1, closingRevision = -1;
        private bool cursorHeld;
        private CursorLockMode savedLock;

        private static int busyFrame = -10;
        private float escHeld;
        private bool ignoreBackUntilRelease;
        /// <summary>
        /// True while a dialogue panel is up and the system menu is closed: the main menu then leaves Esc to the dialogue
        /// (same mechanism as <c>WorkerDialogueInteractor.ReservesEscape</c>). A short tap of Esc in a Group dialogue still
        /// opens the system menu, from here.
        /// </summary>
        public static bool ReservesEscape => busyFrame >= Time.frameCount - 1 && !DarkFantasy.UI.AdaptiveMainMenu.IsOpen;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { busyFrame = -10; }

        public bool IsBusy => hasGroup || hasSolo;
        /// <summary>True while this client holds its own input lease on its own body.</summary>
        public bool HoldsInputLease => clientLease != null;
        /// <summary>Session id of the Group dialogue shown now, or 0.</summary>
        public int ShownGroupSession => hasGroup ? group.SessionId : 0;
        public GroupPhase ShownGroupPhase => hasGroup ? group.Kind : GroupPhase.Ended;
        /// <summary>Wheel and waiting animation off: the wheel jumps to its final pose, the moment of the result stays the same for everybody. Remembered between runs.</summary>
        public bool ReducedMotion
        {
            get { LoadReducedMotion(); return reducedMotion; }
            set
            {
                LoadReducedMotion(); reducedMotion = value;
                try { PlayerPrefs.SetInt(ReducedMotionKey, value ? 1 : 0); } catch (Exception) { /* preference storage is optional */ }
            }
        }

        private void LoadReducedMotion()
        {
            if (reducedMotionLoaded) return;
            reducedMotionLoaded = true;
            try { reducedMotion = PlayerPrefs.GetInt(ReducedMotionKey, 0) != 0; } catch (Exception) { reducedMotion = false; }
        }

        private void Awake() { director = GetComponent<DialogueDirector>(); labels = GetComponent<SoloObserverLabels>(); }

        private void OnEnable()
        {
            if (director == null) director = GetComponent<DialogueDirector>();
            if (labels == null) labels = GetComponent<SoloObserverLabels>();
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
            lineVoice.Stop(); StopClosing();
            ReleaseLease(); ReleaseCursor(); SetSourceLabels(null);
        }

        private void OnDestroy() { if (canvas != null) Destroy(canvas.gameObject); }

        // ------------------------------------------------------------------ server messages

        private ulong LocalId => director.NetworkManager != null ? director.NetworkManager.LocalClientId : ulong.MaxValue;

        private void OnGroup(GroupSnapshot s)
        {
            var nm = director.NetworkManager; if (nm == null) return;
            if (!s.IsTerminal && endedSessions.Contains(s.SessionId)) return; // a late packet of a session that already ended
            if (hasGroup && s.SessionId == group.SessionId && s.Version <= group.Version) return; // duplicate or reordered
            if (s.IsTerminal)
            {
                endedSessions.Add(s.SessionId);
                if (hasGroup && s.SessionId != group.SessionId) return; // the end of some other session does not close this one
                if (hasGroup) UiAudio.Play(UiCue.Close, .25f);
                ShowNotice(s.Notice);
                lineVoice.Stop(); StopClosing();
                if (labels != null) labels.HideGroupLine(s.SessionId);
                hasGroup = false; chosenShownSession = -1;
                return;
            }
            bool newSession = !hasGroup || s.SessionId != group.SessionId;
            if (newSession) { UiAudio.Play(UiCue.Open, .38f); local = new LocalVoteView { Selection = 0 }; lastClickRow = -1; }
            bool revisionChanged = !newSession && s.Revision != group.Revision;
            bool startedNpcLine = newSession || !DialoguePresentationState.ContinuesNpcLine(group, s);
            bool newNode = newSession || group.NodeId != s.NodeId;
            bool voteAccepted = !newSession && local.Sent && MyVoteAccepted(s, nm.LocalClientId);
            bool skipAccepted = !newSession && s.Kind == GroupPhase.Wheel
                && HasConfirmedSkip(s, nm.LocalClientId) && !HasConfirmedSkip(group, nm.LocalClientId);
            lineSkipProgress = null;
            if (s.LineSkipVotes > 0)
            {
                int humans = Array.FindAll(s.Voters, v => !SimulatedParticipants.IsSimulated(v.ClientId)).Length;
                int required = humans / 2 + 1;
                if (s.LineSkipVotes < required)
                    lineSkipProgress = UiLanguage.Text("Голоса за пропуск", "Votes to skip") + $" · {s.LineSkipVotes}/{required}";
            }
            group = s; hasGroup = true;
            if (voteAccepted) UiAudio.Play(UiCue.Confirm, .22f);
            if (skipAccepted) UiAudio.Play(UiCue.Advance, .22f);
            if (s.Kind == GroupPhase.Line || s.Kind == GroupPhase.Voting)
            {
                if (startedNpcLine && !GroupClosing)
                    lineVoice.Play(gameObject, s.NodeSpeaker, s.Line, s.VoiceTempo, RemainingLine(nm, s),
                        profile: DialogueSource.Find(s.SourceId)?.VoiceFor(s.NodeSpeaker));
                else if (GroupClosing) lineVoice.Stop();
            }
            else if (!DialoguePresentationState.ResultIsSpeaking(s, nm.ServerTime.Time)) lineVoice.Stop();
            if (revisionChanged) { if (newNode) local.Selection = 0; local.Sent = false; local.Rejection = null; lastClickRow = -1; }
            // The server counted this vote, so the local "sent" state is over.
            foreach (var v in s.Voters) if (v.ClientId == nm.LocalClientId && v.Pick >= 0) local.Sent = false;
            UpdateChosenLabel(nm, s);
            UpdateClosingLine(nm, s);
        }

        // A closing line (a node without choices) has no vote and no panel: it is spoken as a subtitle for its reading time.
        private bool GroupClosing => hasGroup && group.Kind == GroupPhase.Line && group.Choices.Length == 0;

        private void UpdateClosingLine(NetworkManager nm, GroupSnapshot s)
        {
            if (s.Kind != GroupPhase.Line || s.Choices.Length != 0) { StopClosing(); return; }
            if (closingSession == s.SessionId && closingRevision == s.Revision) return;
            StopClosing(); closingSession = s.SessionId; closingRevision = s.Revision;
            float remaining = s.PhaseEnd > 0.0 ? (float)(s.PhaseEnd - nm.ServerTime.Time) : DialogueSpeech.ReadingSeconds(s.Line);
            closingSubtitle = DialogueSpeech.ShowVoicedSubtitle(s.NodeSpeaker, s.Line, Mathf.Max(.5f, remaining), s.VoiceTempo,
                () => director.RequestGroupLineSkip(s.SessionId, s.Revision), DialogueSource.Find(s.SourceId)?.VoiceFor(s.NodeSpeaker));
        }

        private static float RemainingLine(NetworkManager nm, GroupSnapshot snapshot)
            => snapshot.PhaseEnd > 0d ? Mathf.Max(0f, (float)(snapshot.PhaseEnd - nm.ServerTime.Time)) : float.PositiveInfinity;

        private void StopClosing() { closingSubtitle?.Dispose(); closingSubtitle = null; closingSession = closingRevision = -1; }

        // The winning line is shown over the player who speaks it, for everybody, once per result.
        private void UpdateChosenLabel(NetworkManager nm, GroupSnapshot s)
        {
            if (!DialoguePresentationState.ResultIsSpeaking(s, nm.ServerTime.Time))
            {
                labels?.HideGroupLine(s.SessionId);
                if(DialoguePresentationState.IsNpcLine(s.Kind)){chosenShownSession=-1;chosenShownNode=null;}
                return;
            }
            if (chosenShownSession == s.SessionId && chosenShownNode == s.NodeId && Math.Abs(chosenShownStart-s.ResultLineStart)<.0001) return;
            chosenShownSession = s.SessionId; chosenShownNode = s.NodeId; chosenShownStart=s.ResultLineStart;
            var choice = s.Choices[s.ChosenIndex];
            float remaining = s.ResultLineEnd > 0 ? Mathf.Max(.05f, (float)(s.ResultLineEnd - nm.ServerTime.Time)) : DialogueSpeech.ReadingSeconds(choice.Text);
            float duration=s.ResultLineEnd>s.ResultLineStart?(float)(s.ResultLineEnd-s.ResultLineStart):remaining;
            float elapsed=s.ResultLineStart>0?(float)Math.Max(0,nm.ServerTime.Time-s.ResultLineStart):0;
            lineVoice.Play(gameObject, "Watcher", choice.Text, choice.VoiceTempo, duration,elapsed);
            labels?.ShowGroupLine(s.SessionId, s.ResultSpeakerId, s.ResultSpeakerName, choice.Text, remaining, lineVoice.VisibleLength);
        }

        private void OnSolo(SoloNodeMsg node)
        {
            if (node.Choices == null) node.Choices = Array.Empty<ChoiceMsg>();
            if (node.Ended)
            {
                if (hasSolo && node.RunId == solo.RunId) UiAudio.Play(UiCue.Close, .25f);
                hasSolo = false; lineVoice.Stop(); StopClosing(); ShowNotice(node.Text); return;
            }
            if (!hasSolo || node.RunId != solo.RunId) soloAnsweredRevision = -1;
            bool newLine = !hasSolo || node.RunId != solo.RunId || node.Revision != solo.Revision
                || node.Waiting != solo.Waiting || node.Closing != solo.Closing || node.Text != solo.Text;
            if (newLine)
            {
                StopClosing();
                float seconds = node.LineSeconds > 0f ? node.LineSeconds : DialogueSpeech.ReadingSeconds(node.Text);
                if (node.Closing)
                {
                    lineVoice.Stop();
                    closingSession = node.RunId; closingRevision = node.Revision;
                    closingSubtitle = DialogueSpeech.ShowVoicedSubtitle(node.Speaker, node.Text, seconds, node.VoiceTempo,
                        () => director.RequestSoloLineSkip(node.RunId, node.Revision, closing: true),
                        DialogueSource.Find(node.SourceId)?.VoiceFor(node.Speaker));
                }
                else lineVoice.Play(gameObject, node.Waiting ? "Watcher" : node.Speaker, node.Text, node.VoiceTempo,
                    node.Waiting ? seconds : float.PositiveInfinity,
                    profile: node.Waiting ? null : DialogueSource.Find(node.SourceId)?.VoiceFor(node.Speaker));
            }
            if (!hasSolo || node.RunId != solo.RunId) UiAudio.Play(UiCue.Open, .38f);
            if (!hasSolo || node.RunId != solo.RunId || node.Revision != solo.Revision) soloSelection = 0;
            solo = node; hasSolo = true;
        }

        private void OnRefused(string reason)
        {
            UiAudio.Play(UiCue.Denied, .2f);
            ShowNotice(reason);
        }

        private void OnVoteRejected(int sessionId, DialogueVoteStatus status)
        {
            if (!hasGroup || sessionId != group.SessionId) return;
            local.Sent = false;
            if (MyVoteAccepted(group, LocalId)) return; // our vote is already counted; the refusal was about a second packet
            switch (status)
            {
                case DialogueVoteStatus.Duplicate: local.Rejection = null; break;
                case DialogueVoteStatus.Closed: local.Rejection = "Voting is closed"; break;
                default: local.Rejection = "Vote rejected: the situation changed. Choose again"; break;
            }
            if (!string.IsNullOrEmpty(local.Rejection)) UiAudio.Play(UiCue.Denied, .2f);
        }

        private void OnReset()
        {
            hasGroup = false; hasSolo = false; chosenShownSession = -1; endedSessions.Clear(); lineVoice.Stop(); StopClosing();
            ReleaseLease(); ReleaseCursor(); HideAll(); SetSourceLabels(null);
        }

        private void ShowNotice(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            EnsureUi(); noticeText = text; noticeUntil = Time.unscaledTimeAsDouble + noticeSeconds;
        }

        // ------------------------------------------------------------------ per-frame

        private void Update()
        {
            var nm = director != null ? director.NetworkManager : null;
            if (nm == null || !nm.IsClient || !director.IsSpawned)
            {
                if (canvas != null) HideAll();
                lineVoice.Stop(); StopClosing();
                ReleaseLease(); ReleaseCursor(); SetSourceLabels(null);
                return;
            }
            EnsureUi();
            if(DarkFantasy.UI.WindowRouter.BackConsumedThisFrame)ignoreBackUntilRelease=true;
            if(ignoreBackUntilRelease && (Keyboard.current==null || !Keyboard.current[Bindings.Back].isPressed))
            {ignoreBackUntilRelease=false;escHeld=cancelHeld=0;}
            bool menu = ignoreBackUntilRelease || DarkFantasy.UI.AdaptiveMainMenu.IsOpen || DarkFantasy.UI.WindowRouter.HasOpenWindows; // the system menu stays available and takes the input while open
            UpdateLease(nm);
            UpdateCursor(menu);
            if (noticeBox != null)
            {
                string message = Time.unscaledTimeAsDouble < noticeUntil ? noticeText : hasGroup ? lineSkipProgress : null;
                notice.text = message;
                noticeBox.gameObject.SetActive(!menu && !string.IsNullOrEmpty(message));
            }
            if ((hasGroup || hasSolo) && !menu) busyFrame = Time.frameCount;
            // World text of the NPC would shine through the panel: hide it while a panel of that source is on screen.
            SetSourceLabels(hasGroup ? group.SourceId : hasSolo && !solo.Closing ? solo.SourceId : null);
            if (menu) escHeld = 0f;
            if (hasGroup) { soloPanel.Hide(); UpdateGroup(nm, menu); if(menu){votePanel.Hide();wheelPanel.Hide();} }
            else
            {
                votePanel.Hide(); wheelPanel.Hide(); cancelHeld = 0f; mouseCancelHeld = 0f;
                if (hasSolo) { UpdateSolo(menu); if(menu)soloPanel.Hide(); } else soloPanel.Hide();
            }
        }

        private void UpdateGroup(NetworkManager nm, bool menu)
        {
            var s = group;
            local.ReducedMotion = ReducedMotion; local.Clock = Time.unscaledTimeAsDouble;
            UpdateChosenLabel(nm, s);
            bool wheelPhase = s.Kind == GroupPhase.Wheel;
            if (!menu) HandleGroupInput(s, wheelPhase);
            else { cancelHeld = 0f; mouseCancelHeld = 0f; }
            local.CancelProgress = Mathf.Max(cancelHeld, mouseCancelHeld) / cancelHoldSeconds;
            if (GroupClosing) { votePanel.Hide(); wheelPanel.Hide(); return; }
            if (DialoguePresentationState.ResultIsSpeaking(s,nm.ServerTime.Time) && labels != null)
                labels.SetGroupVisibleLength(s.SessionId, lineVoice.VisibleLength);
            if (wheelPhase) { votePanel.Hide(); wheelPanel.Render(s, nm.LocalClientId, nm.ServerTime.Time, local, wheelFullTurns, accelFraction); }
            else { wheelPanel.Hide(); votePanel.Render(s, nm.LocalClientId, local, lineVoice.VisibleLength); }
        }

        private bool groupEscapeConsumed;

        private void HandleGroupInput(GroupSnapshot s, bool wheelPhase)
        {
            if (GroupClosing) return;
            var kb = Keyboard.current; var mouse = Mouse.current;
            bool click = PointerPressed(mouse);
            bool cancelClick = click && (wheelPhase ? wheelPanel.CancelHit(mouse.position.ReadValue()) : votePanel.CancelHit(mouse.position.ReadValue()));
            if(click && wheelPhase && wheelPanel.ActionAt(mouse.position.ReadValue(),local)==FooterAction.ToggleMotion){ ToggleMotion(); return; }
            if (s.Kind == GroupPhase.Wheel && director.NetworkManager.ServerTime.Time < s.ResultLineStart
                && (DialogueSpeech.AdvancePressed(kb) || click && !cancelClick))
            {
                if (!HasConfirmedSkip(s, LocalId)) director.RequestWheelSkip(s.SessionId, s.Revision);
                return;
            }
            bool resultSpeaking = DialoguePresentationState.ResultIsSpeaking(s, director.NetworkManager.ServerTime.Time);
            bool singleReply = s.Kind == GroupPhase.Voting && s.Choices.Length == 1 && !MyVoteAccepted(s, LocalId);
            bool escapeAdvances = resultSpeaking || lineVoice.IsPresenting || singleReply;
            if (kb != null)
            {
                if (!kb.escapeKey.isPressed && !kb.escapeKey.wasReleasedThisFrame) groupEscapeConsumed = false;
                if (escapeAdvances && kb.escapeKey.wasPressedThisFrame)
                {
                    groupEscapeConsumed = true;
                    escHeld = 0f;
                }
            }
            bool advance = DialogueSpeech.AdvancePressed(kb, allowEscape: escapeAdvances);
            if (advance || click && !cancelClick)
            {
                if (RevealCurrentLine()) return;
                if (resultSpeaking)
                {
                    director.RequestGroupLineSkip(s.SessionId, s.Revision);
                    return;
                }
                if (advance && singleReply && !local.Sent)
                {
                    local.Selection = 0;
                    ConfirmVote(s, 1);
                    return;
                }
            }
            ulong me = LocalId;
            bool voting = s.Kind == GroupPhase.Voting && !MyVoteAccepted(s, me);
            int count = Mathf.Min(s.Choices.Length, GroupVotePanel.MaxRows);

            if (kb != null)
            {
                if (kb[Bindings.DialogueMotion].wasPressedThisFrame) ToggleMotion();
                if (voting && count > 0 && !local.Sent)
                {
                    int previous = local.Selection;
                    if (kb[Bindings.MenuNext].wasPressedThisFrame) local.Selection = (local.Selection + 1 + count) % count;
                    if (kb[Bindings.MenuPrevious].wasPressedThisFrame) local.Selection = local.Selection < 0 ? count - 1 : (local.Selection - 1 + count) % count;
                    int digit = DigitPressed(kb);
                    if (digit >= 0 && digit < count) local.Selection = digit;
                    if (local.Selection != previous) UiAudio.Play(UiCue.Select, .17f);
                    // Confirm is explicit; the selection stays changeable until then.
                    if (Bindings.ConfirmPressed(kb)) ConfirmVote(s, count);
                }
                // Esc or Backspace, held: cancel for everybody. A short Esc tap opens the system menu instead (nothing is voted).
                bool callbackEscape = Bindings.Back == Key.Escape && groupEscapeConsumed;
                if ((!callbackEscape && kb[Bindings.Back].isPressed) || kb.backspaceKey.isPressed)
                {
                    cancelHeld += Time.unscaledDeltaTime;
                    if (kb[Bindings.Back].isPressed) escHeld += Time.unscaledDeltaTime;
                    if (cancelHeld >= cancelHoldSeconds) { cancelHeld = 0f; escHeld = -1000f; director.RequestCancel(s.SessionId); }
                }
                else cancelHeld = 0f;
                if (kb[Bindings.Back].wasReleasedThisFrame)
                {
                    if (!callbackEscape && escHeld > 0f && escHeld < tapSeconds) OpenSystemMenu();
                    escHeld = 0f;
                }
            }

            if (mouse == null || Cursor.lockState == CursorLockMode.Locked) { mouseCancelHeld = 0f; return; }
            HandleGroupPointer(s, wheelPhase, mouse.position.ReadValue(), mouse.leftButton.isPressed, mouse.leftButton.wasPressedThisFrame);
        }

        private static bool PointerPressed(Mouse mouse)
            => mouse != null && Cursor.lockState != CursorLockMode.Locked && mouse.leftButton.wasPressedThisFrame;

        private bool RevealCurrentLine()
        {
            if (!lineVoice.Reveal()) return false;
            UiAudio.Play(UiCue.Advance, .17f);
            return true;
        }

        private void ToggleMotion()
        {
            ReducedMotion = !ReducedMotion;
            UiAudio.Play(UiCue.Adjust, .18f);
        }

        private void HandleGroupPointer(GroupSnapshot s, bool wheelPhase, Vector2 point, bool held, bool pressed)
        {
            bool voting = s.Kind == GroupPhase.Voting && !MyVoteAccepted(s, LocalId);
            int count = Mathf.Min(s.Choices.Length, GroupVotePanel.MaxRows);
            // The mouse cancel control also needs a held press (a fill shows the progress), so a stray click cannot end it for everybody.
            bool overCancel = wheelPhase ? wheelPanel.CancelHit(point) : votePanel.CancelHit(point);
            if (held && overCancel && (mouseCancelHeld > 0f || pressed))
            {
                mouseCancelHeld += Mathf.Max(Time.unscaledDeltaTime, .0001f);
                if (mouseCancelHeld >= cancelHoldSeconds) { mouseCancelHeld = 0f; director.RequestCancel(s.SessionId); return; }
            }
            else mouseCancelHeld = 0f;
            int row = wheelPhase ? -1 : votePanel.RowAt(point);
            if (!pressed) return;
            if (voting && !local.Sent && row >= 0 && row < count)
            {
                bool second = row == lastClickRow && Time.unscaledTimeAsDouble - lastClickAt <= doubleClickSeconds;
                if (local.Selection != row) UiAudio.Play(UiCue.Select, .17f);
                local.Selection = row; lastClickRow = row; lastClickAt = Time.unscaledTimeAsDouble;
                if (second) ConfirmVote(s, count);
                return;
            }
            var action = wheelPhase ? wheelPanel.ActionAt(point, local) : votePanel.ActionAt(point, local);
            switch (action)
            {
                case FooterAction.Confirm: if (voting) ConfirmVote(s, count); break;
                case FooterAction.ToggleMotion: ToggleMotion(); break;
            }
        }

        private void OpenSystemMenu()
        {
            var menu = FindFirstObjectByType<DarkFantasy.UI.AdaptiveMainMenu>();
            if (menu != null) menu.SetSessionMenu(true);
        }

        private void ConfirmVote(GroupSnapshot s, int count)
        {
            if (local.Selection < 0 || local.Selection >= count || local.Sent) return;
            local.Sent=true;local.Rejection=null;
            if(!director.SendVote(s.SessionId,s.NodeId,s.Revision,s.Choices[local.Selection].Id))local.Sent=false;
        }

        private static bool HasConfirmedSkip(GroupSnapshot snapshot, ulong id)
        {
            foreach (var voter in snapshot.Voters)
                if (voter.ClientId == id) return voter.SkipConfirmed;
            return false;
        }

        private static bool MyVoteAccepted(GroupSnapshot s, ulong id)
        {
            foreach (var v in s.Voters) if (v.ClientId == id) return v.Pick >= 0;
            return false;
        }

        private static int DigitPressed(Keyboard kb)
        {
            if (kb.digit1Key.wasPressedThisFrame) return 0; if (kb.digit2Key.wasPressedThisFrame) return 1;
            if (kb.digit3Key.wasPressedThisFrame) return 2; if (kb.digit4Key.wasPressedThisFrame) return 3;
            if (kb.digit5Key.wasPressedThisFrame) return 4; if (kb.digit6Key.wasPressedThisFrame) return 5;
            if (kb.digit7Key.wasPressedThisFrame) return 6; if (kb.digit8Key.wasPressedThisFrame) return 7;
            return -1;
        }

        private void UpdateSolo(bool menu)
        {
            var kb = Keyboard.current; var mouse = Mouse.current;
            bool singleReply = !solo.Waiting && solo.Choices.Length == 1;
            bool escapeAdvances = solo.Waiting || lineVoice.IsPresenting || lineVoice.RevealedByInput || singleReply;
            bool back = kb != null && (kb.backspaceKey.wasPressedThisFrame ||
                (Bindings.Back != Key.Escape || !escapeAdvances) && kb[Bindings.Back].wasPressedThisFrame);
            bool click = PointerPressed(mouse);
            bool leaveClick = click && soloPanel.LeaveHit(mouse.position.ReadValue());
            if (!menu && !solo.Closing && (back || leaveClick)) { director.RequestCancel(solo.RunId); return; }
            if (solo.Closing) { soloPanel.Hide(); return; } // The visible subtitle owns reveal and advance.
            bool advance = DialogueSpeech.AdvancePressed(kb, allowEscape: escapeAdvances) || click;
            bool reveal = !menu && (advance || kb != null && DigitPressed(kb) >= 0) && RevealCurrentLine();
            soloPanel.Render(solo, soloSelection, lineVoice.VisibleLength, escapeAdvances);
            if (menu || reveal) return;
            if (solo.Waiting && advance)
            {
                director.RequestSoloLineSkip(solo.RunId, solo.Revision, closing: false);
                return;
            }
            int count = Mathf.Min(solo.Choices.Length, SoloPanel.MaxRows);
            bool canAnswer = !solo.Waiting && count > 0 && soloAnsweredRevision != solo.Revision;
            int choice = -1;
            if (kb != null)
            {
                if (canAnswer)
                {
                    int previous = soloSelection;
                    if (kb[Bindings.MenuNext].wasPressedThisFrame) soloSelection = (soloSelection + 1) % count;
                    if (kb[Bindings.MenuPrevious].wasPressedThisFrame) soloSelection = (soloSelection + count - 1) % count;
                    choice = DigitPressed(kb); if (choice >= count) choice = -1;
                    if (Bindings.ConfirmPressed(kb)) choice = soloSelection;
                    else if (singleReply && DialogueSpeech.AdvancePressed(kb, allowEscape: true)) choice = 0;
                    if (soloSelection != previous && choice < 0) UiAudio.Play(UiCue.Select, .17f);
                }
            }
            if (mouse != null && Cursor.lockState != CursorLockMode.Locked)
            {
                Vector2 point = mouse.position.ReadValue();
                int row = soloPanel.RowAt(point);
                if (canAnswer && row >= 0 && row < count && mouse.delta.ReadValue().sqrMagnitude > .01f) soloSelection = row;
                if (mouse.leftButton.wasPressedThisFrame)
                {
                    if (canAnswer && row >= 0 && row < count) { soloSelection = row; choice = row; }
                }
            }
            if (choice < 0 || !canAnswer) return;
            // Guard against double submission until the server sends the next state.
            int submittedRevision=solo.Revision;
            if (director.SendSoloChoice(solo.RunId, submittedRevision, solo.Choices[choice].Id))
            {
                soloAnsweredRevision = submittedRevision;
                UiAudio.Play(UiCue.Confirm, .22f);
            }
        }

        // ------------------------------------------------------------------ locks and cursor

        /// <summary>
        /// A remote client holds its own lease on its own body so local input stops at once; the server holds its
        /// own lease for server-side validation. Each side disposes only the lease it acquired.
        /// </summary>
        private void UpdateLease(NetworkManager nm)
        {
            bool want = (hasGroup || hasSolo) && !nm.IsServer;
            if (!want) { ReleaseLease(); return; }
            if (nm.LocalClient == null || nm.LocalClient.PlayerObject == null) return;
            var body = nm.LocalClient.PlayerObject;
            if (clientLease != null && leaseBody == body) return;
            ReleaseLease(); // the body was replaced (respawn): move the lease to the new one
            var locks = body.GetComponent<PlayerActionLocks>();
            if (locks == null) locks = body.gameObject.AddComponent<PlayerActionLocks>();
            clientLease = locks.Acquire(); leaseBody = body;
        }

        private void SetSourceLabels(string sourceId)
        {
            if (sourceId == labelHiddenSource) return;
            if (labelHiddenSource != null) { var old = DialogueSource.Find(labelHiddenSource); if (old != null) old.SetWorldLabelsHidden(false); }
            labelHiddenSource = sourceId;
            if (sourceId != null) { var next = DialogueSource.Find(sourceId); if (next != null) next.SetWorldLabelsHidden(true); }
        }

        private void ReleaseLease() { clientLease?.Dispose(); clientLease = null; leaseBody = null; }

        // Mouse choosing needs a free pointer: unlock it while a dialogue panel is up and give it back afterwards.
        private void UpdateCursor(bool menu)
        {
            bool need = (hasGroup && !GroupClosing) || (hasSolo && !solo.Closing);
            if (need && !cursorHeld) { savedLock = Cursor.lockState; cursorHeld = true; }
            if (need) { if (!menu) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; } }
            else ReleaseCursor();
        }

        private void ReleaseCursor()
        {
            if (!cursorHeld) return;
            cursorHeld = false;
            if (!DarkFantasy.UI.AdaptiveMainMenu.IsOpen && savedLock == CursorLockMode.Locked)
            { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
        }

        // ------------------------------------------------------------------ ui

        private void HideAll()
        {
            votePanel?.Hide(); soloPanel?.Hide(); wheelPanel?.Hide();
            if (noticeBox != null) noticeBox.gameObject.SetActive(false);
        }

        private void EnsureUi()
        {
            if (canvas != null) return;
            canvas = DialogueUi.MakeCanvas(null, "Dialogue UI", sortingOrder);
            votePanel = new GroupVotePanel(canvas.transform);
            soloPanel = new SoloPanel(canvas.transform);
            wheelPanel = new WheelPanel(canvas.transform);
            noticeBox=DarkFantasy.UI.UiPrefabLibrary.Instantiate("Dialogue/Notice",canvas.transform);
            notice=DarkFantasy.UI.UiPrefabLibrary.Require<Text>(noticeBox,"Text");
            noticeBox.gameObject.SetActive(false);
        }
    }
}
