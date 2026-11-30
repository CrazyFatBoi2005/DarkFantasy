using System;
using DarkFantasy.Dialogue;
using DarkFantasy.EventFocus;
using DarkFantasy.UI;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DarkFantasy.FranksConveyor
{
    [DisallowMultipleComponent, RequireComponent(typeof(ConveyorLevel))]
    public sealed class LowerShiftEvents : MonoBehaviour
    {
        [Header("Worker and first landing")]
        [SerializeField] private BoxCollider briefingZone;
        [SerializeField] private Transform workerHead, workerHand, workerVoicePoint;
        [Header("Inspection window")]
        [SerializeField] private GameObject reflectionVisual, apparitionVisual;
        [SerializeField] private Animator apparitionRig;
        [SerializeField] private Light apparitionLight;
        [SerializeField] private Transform apparitionBody;
        private static readonly int RevealMotion = Animator.StringToHash("Base Layer.NightReveal");
        private const float RevealHold = .84f;
        [SerializeField] private Transform sideLookTarget, rustContactPoint, scareSoundPoint;
        [SerializeField, Range(1f, 2f)] private float emptyWindowSeconds = 1.55f;
        [SerializeField, Range(.35f, .65f)] private float focusSeconds = .48f;
        [SerializeField, Range(160f, 900f)] private float focusSpeed = 520f;
        [SerializeField, Min(5f)] private float promptDelay = 12f;

        private static LowerShiftEvents localSession;
        private static int backHandledFrame = -1;
        public static bool ReservesEscape => backHandledFrame == Time.frameCount || localSession &&
            (localSession.caption != null || localSession.SuppressInspectionText);

        public event Action<LowerShiftCue> Cue;
        public LowerShiftStory State => story;
        public float ApparitionAt => emptyWindowSeconds;
        public bool TryGetIncident(out ShiftIncident incident, out float age)
        {
            incident = story.Active;
            age = incident == ShiftIncident.None ? 0f : Mathf.Max(0f, (float)(Clock - story.Started));
            return incident != ShiftIncident.None && level && level.CanTeach &&
                level.CargoState.Generation == story.Generation && level.CargoState.Motion == CargoMotion.Docked &&
                level.CargoState.AtInspection && age < (incident == ShiftIncident.Rust ? 1.65f : emptyWindowSeconds + Mathf.Max(RevealHold, focusSeconds) + .08f);
        }
        public bool SuppressInspectionText => story.Active == ShiftIncident.Dog && IsInspector && !dismissedIncident;
        public Transform CuePoint(LowerShiftCue cue) => cue switch
        {
            LowerShiftCue.RustBrush or LowerShiftCue.RustTap => rustContactPoint,
            LowerShiftCue.Reflection or LowerShiftCue.Apparition => scareSoundPoint,
            _ => workerVoicePoint,
        };

        private ConveyorLevel level;
        private LowerShiftStory story;
        private Renderer[] coat;
        private bool[] previousVisibility;
        private bool coatHidden, greeted, later, dismissedIncident, hinted, hadSession, sawFirstRelease;
        private int liveGeneration = -1, beat, observedCargo = -1;
        private double promptAt, gestureAt, captionUntil;
        private int taughtLines;
        private LowerShiftCue previousInstruction, gesture;
        private IDisposable caption;
        private string focusId;
        private EventFocusPlayer focus;
        private Quaternion headRest, handRest;
        private Vector3 reflectionRest, apparitionRest;
        private float apparitionIntensity;
        private bool presentedIncident;
        private DialoguePresenter presenter;
        private Transform subtitleAnchor;
        private LowerShiftCue captionCue;
        private bool spokeHere;
        private int serverGeneration = -1;
        private LowerShiftCue serverInstruction;
        private double serverHintAt;
        private bool serverHinted;

        private static ulong LocalPeer => NetworkManager.Singleton && NetworkManager.Singleton.IsListening ?
            NetworkManager.Singleton.LocalClientId : 0;
        private bool IsInspector => LocalPeer == story.Inspector;
        private double Clock => ConveyorSorting.Clock;

        private void Awake()
        {
            level = GetComponent<ConveyorLevel>();
            if (workerHead) headRest = workerHead.localRotation;
            if (workerHand) handRest = workerHand.localRotation;
            if (reflectionVisual) reflectionRest = reflectionVisual.transform.localPosition;
            if (apparitionBody) apparitionRest = apparitionBody.localPosition;
            if (apparitionLight) apparitionIntensity = apparitionLight.intensity;
            Show(reflectionVisual, false);
            Show(apparitionVisual, false);
        }

        internal void Accept(StationCommand cmd, int direction, ulong sender)
        {
            var cargo = level.CargoState;
            if (cmd == StationCommand.Catalogue) story.TurnGuide(direction, Clock);
            if (level.Phase == ConveyorPhase.Arrival || level.Phase == ConveyorPhase.DayDelivery && cargo.Index == 0)
            {
                if (cmd == StationCommand.Catalogue) story.ReadBook = true;
                if (cmd is StationCommand.Species or StationCommand.Pen) story.Edited = true;
            }
            if (cmd == StationCommand.Repeat) SendWorkerLine(Current);
            if (cmd != StationCommand.Inspect || !story.Inspect(level.Phase, cargo, sender, Clock)) return;
            if (level.ShiftRound && level.ShiftRound.IsSpawned) level.ShiftRound.BeginShiftIncident(story);
            else ObserveStart(story);
        }

        internal void ObserveStart(LowerShiftStory s)
        {
            if (s.Active == ShiftIncident.None || liveGeneration == s.Generation || level.CargoState.Generation > s.Generation) return;
            liveGeneration = s.Generation;
            dismissedIncident = false;
            beat = 0;
            story = s;
        }

        internal void CancelBy(ulong sender, int generation)
        {
            if (!ConveyorSorting.Authority || story.Active == ShiftIncident.None || story.Inspector != sender ||
                story.Generation != generation) return;
            story.Active = ShiftIncident.None;
            EndPresentation();
        }

        internal void Receive(LowerShiftStory s)
        {
            // The reliable start cue may precede the variable update in the same NGO tick.
            if (story.Active != ShiftIncident.None && liveGeneration == story.Generation &&
                level.CargoState.Generation == story.Generation && (s.Seen & story.Active) == 0) return;
            story = s;
        }

        internal void Restore(LowerShiftStory saved)
        {
            GetComponent<LowerConveyorAudio>()?.ResetPlayback();
            story.Rewind(saved);
            EndPresentation();
            ClearCaption();
            observedCargo = -1;
            sawFirstRelease = (level.CargoState.Released & 1) != 0;
            hinted = false;
            promptAt = Clock + promptDelay;
        }

        private void Update()
        {
            if (!level.HasSessionPlayer)
            {
                if (hadSession)
                {
                    EndPresentation();
                    ClearCaption();
                    hadSession = false;
                    if (localSession == this) localSession = null;
                }
                return;
            }
            hadSession = true;
            localSession = this;
            var cargo = level.CargoState;
            if (story.Active != ShiftIncident.None)
            {
                double length = story.Active == ShiftIncident.Rust ? 1.65 : emptyWindowSeconds + Mathf.Max(RevealHold, focusSeconds) + .08;
                bool expired = Clock >= story.Started + length;
                bool departed = level.ShiftRound && level.ShiftRound.IsSpawned && level.ShiftRound.IsServer &&
                    !level.ShiftRound.ConnectedInspector(story.Inspector);
                bool invalid = !level.CanTeach || cargo.Generation != story.Generation || !cargo.AtInspection ||
                    cargo.Motion != CargoMotion.Docked || departed;
                if (!expired && !invalid) PresentIncident(Clock - story.Started);
                else
                {
                    if (ConveyorSorting.Authority) story.Active = ShiftIncident.None;
                    EndPresentation();
                }
            }
            else EndPresentation();
            if (ConveyorSorting.Authority && level.CanTeach) NarrateShift(cargo);
            Teach(cargo);
        }

        private void PresentIncident(double elapsed)
        {
            presentedIncident = true;
            bool live = liveGeneration == story.Generation;
            if (story.Active == ShiftIncident.Rust)
            {
                if (live)
                {
                    AtBeat(elapsed, .375, 0, LowerShiftCue.RustBrush);
                    AtBeat(elapsed, .875, 1, LowerShiftCue.RustTap);
                    AtBeat(elapsed, 1.25, 2, LowerShiftCue.RustTap);
                }
                return;
            }

            if (IsInspector && Keyboard.current != null &&
                Keyboard.current[ControlBindings.Back].wasPressedThisFrame)
            {
                backHandledFrame = Time.frameCount;
                dismissedIncident = true;
                EndFocus();
                if (level.ShiftRound && level.ShiftRound.IsSpawned) level.ShiftRound.SkipShiftIncident(story.Generation);
                else CancelBy(0, story.Generation);
                EndPresentation();
                return;
            }
            bool hideForViewer = !IsInspector || !dismissedIncident;
            HideDog(hideForViewer);
            bool climax = elapsed >= emptyWindowSeconds;
            Show(reflectionVisual, hideForViewer && !climax && elapsed > .25f);
            if (reflectionVisual && reflectionVisual.activeSelf)
                reflectionVisual.transform.localPosition = reflectionRest + Vector3.right *
                    (.22f * Mathf.SmoothStep(0, 1, (float)(elapsed - .25) / emptyWindowSeconds));
            PresentApparition(hideForViewer, (float)(elapsed - emptyWindowSeconds));
            if (!live) return;
            AtBeat(elapsed, .25, 0, LowerShiftCue.Reflection);
            if (!climax || beat >= 2 || elapsed >= emptyWindowSeconds + focusSeconds) return;
            beat = 2;
            if (!dismissedIncident) Cue?.Invoke(LowerShiftCue.Apparition);
            if (!story.CanFocus(LocalPeer, liveGeneration, Clock, emptyWindowSeconds, focusSeconds) || dismissedIncident || !sideLookTarget || !sideLookTarget.gameObject.activeInHierarchy ||
                IsInConversation() || ReducedMotion()) return;
            var actor = level.ShiftPlayer;
            if (!actor || !actor.TryGetComponent(out focus) || focus.IsFocusing || PlayerActionLocks.Blocks(actor)) return;
            focusId = $"farm-inspection-{story.Generation}-{story.Inspector}";
            focus.Begin(focusId, sideLookTarget, sideLookTarget.position, focusSpeed,
                (float)(emptyWindowSeconds + focusSeconds - elapsed), true, false);
        }

        private void PresentApparition(bool visible, float age)
        {
            if (!apparitionVisual) return;
            bool show = visible && age >= 0 && age < RevealHold;
            bool firstFrame = show && !apparitionVisual.activeSelf;
            Show(apparitionVisual, show);
            if (!show) return;
            if (firstFrame && apparitionRig && apparitionRig.HasState(0, RevealMotion))
                apparitionRig.PlayInFixedTime(RevealMotion, 0, age);

            float lunge = Mathf.SmoothStep(0, 1, age / .14f);
            float withdraw = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.55f, RevealHold, age));
            if (apparitionBody)
                apparitionBody.localPosition = apparitionRest + Vector3.forward * (.21f * lunge - .31f * withdraw);
            if (apparitionLight)
                apparitionLight.intensity = apparitionIntensity * Mathf.Lerp(.68f, 1f, lunge) * (1f - withdraw);
        }

        private bool ReducedMotion()
        {
            if (!presenter && DialogueDirector.Instance) presenter = DialogueDirector.Instance.GetComponent<DialoguePresenter>();
            return presenter && presenter.ReducedMotion;
        }

        private void AtBeat(double elapsed, double at, int expected, LowerShiftCue cue)
        {
            if (beat != expected || elapsed < at) return;
            beat++;
            Cue?.Invoke(cue);
        }

        private void HideDog(bool hide)
        {
            if (coatHidden == hide) return;
            if (hide && coat == null)
            {
                var dog = level.ShiftAnimal(6);
                if (!dog) return;
                coat = dog.GetComponentsInChildren<Renderer>(true);
                previousVisibility = new bool[coat.Length];
            }
            coatHidden = hide;
            for (int i = 0; i < coat.Length; i++)
            {
                if (!coat[i]) continue;
                if (hide) previousVisibility[i] = coat[i].forceRenderingOff;
                coat[i].forceRenderingOff = hide || previousVisibility[i];
            }
        }

        private void EndPresentation()
        {
            if (!presentedIncident && focusId == null) return;
            presentedIncident = false;
            EndFocus();
            HideDog(false);
            Show(apparitionVisual, false);
            Show(reflectionVisual, false);
            if (reflectionVisual) reflectionVisual.transform.localPosition = reflectionRest;
            Cue?.Invoke(LowerShiftCue.Stop);
        }

        private void EndFocus()
        {
            if (focus && focusId != null) focus.Complete(focusId);
            focusId = null;
            focus = null;
        }

        private static void Show(GameObject go, bool value)
        {
            if (go && go.activeSelf != value) go.SetActive(value);
        }

        private bool InBriefingArea(Transform member)
        {
            if (!member || !briefingZone) return false;
            var p = briefingZone.transform.InverseTransformPoint(member.position + Vector3.up * .8f) - briefingZone.center;
            var half = briefingZone.size * .5f;
            return Mathf.Abs(p.x) <= half.x && Mathf.Abs(p.y) <= half.y && Mathf.Abs(p.z) <= half.z;
        }

        private bool IsInConversation() =>
            level.ShiftPlayer && level.ShiftPlayer.TryGetComponent<WorkerDialogueInteractor>(out var talk) && talk.IsTalking ||
            DialogueDirector.Instance && DialogueDirector.Instance.GetComponent<DialoguePresenter>() is { IsBusy: true };

        private LowerShiftCue Current => story.Instruction(level.Phase, level.CargoState, level.RequiredPen);

        private bool WithinPost(LowerShiftCue cue, Transform actor)
        {
            if (InBriefingArea(actor)) return true;
            return cue switch
            {
                LowerShiftCue.Welcome => workerVoicePoint && (workerVoicePoint.position - actor.position).sqrMagnitude <= 121,
                LowerShiftCue.Incoming or LowerShiftCue.Inspect or LowerShiftCue.NightInspect or LowerShiftCue.Latch =>
                    level.AtWorkArea(FarmAction.Inspect, actor, 7),
                LowerShiftCue.Route => level.AtWorkArea(FarmAction.Operator, actor, 6),
                LowerShiftCue.Catalogue or LowerShiftCue.Stamp or LowerShiftCue.Accepted or LowerShiftCue.LastFreight =>
                    level.AtWorkArea(FarmAction.Catalogue, actor, 6) || level.AtWorkArea(FarmAction.Clerk, actor, 6),
                _ => false,
            };
        }

        private bool WithinPost(LowerShiftCue cue) => WithinPost(cue, level.ShiftPlayer);

        private bool ParticipantNear(LowerShiftCue cue)
        {
            var manager = NetworkManager.Singleton;
            if (!manager || !manager.IsListening) return WithinPost(cue);
            foreach (var client in manager.ConnectedClientsList)
                if (client.PlayerObject && WithinPost(cue, client.PlayerObject.transform)) return true;
            return false;
        }

        private void NarrateShift(CargoSnapshot cargo)
        {
            var cue = Current;
            bool nightStart = level.LowerPreviewActive && level.Phase == ConveyorPhase.NightDelivery && cargo.Index == 7 &&
                (story.SpokenLines & (1 << (int)LowerShiftCue.Welcome)) == 0;
            if (serverGeneration != cargo.Generation || serverInstruction != cue)
            {
                serverGeneration = cargo.Generation;
                serverInstruction = cue;
                serverHinted = false;
                serverHintAt = Clock + promptDelay;
            }
            if (level.Phase == ConveyorPhase.DayDelivery && (cargo.Released & 1) != 0 &&
                SendOnce(LowerShiftCue.Accepted)) return;
            if (level.Phase == ConveyorPhase.Rest)
            {
                SendOnce(LowerShiftCue.Rest);
                return;
            }
            if ((cargo.Index <= 0 || nightStart) && (nightStart || ParticipantNear(cue))) SendOnce(cue);
            else if (level.Phase == ConveyorPhase.DayDelivery && cargo.Index > 0 && !serverHinted &&
                Clock >= serverHintAt && cargo.Motion == CargoMotion.Docked && ParticipantNear(cue))
            {
                serverHinted = true;
                SendWorkerLine(cue);
            }
        }

        private bool SendOnce(LowerShiftCue cue)
        {
            int bit = 1 << (int)cue;
            if ((story.SpokenLines & bit) != 0) return false;
            story.SpokenLines |= bit;
            SendWorkerLine(cue);
            return true;
        }

        private void SendWorkerLine(LowerShiftCue cue)
        {
            if (level.ShiftRound && level.ShiftRound.IsSpawned) level.ShiftRound.SpeakToShift(cue, level.CargoState.Generation);
            else HearWorker(cue);
        }

        internal void HearWorker(LowerShiftCue cue)
        {
            gesture = cue;
            gestureAt = Clock;
            Cue?.Invoke(cue);
        }

        private void Teach(CargoSnapshot cargo)
        {
            if (!level.CanTeach || IsInConversation())
            {
                ClearCaption();
                return;
            }
            if (caption != null && Clock >= captionUntil) ClearCaption();
            if (caption != null && (subtitleAnchor && (level.ShiftPlayer.position-subtitleAnchor.position).sqrMagnitude > 64 ||
                !subtitleAnchor && !WithinPost(captionCue))) ClearCaption();
            if (caption != null && Keyboard.current != null && Keyboard.current[ControlBindings.Back].wasPressedThisFrame)
            {
                backHandledFrame = Time.frameCount;
                later = true;
                ClearCaption();
            }
            var current = Current;
            bool newCargo = cargo.Generation != observedCargo;
            bool changed = current != previousInstruction || newCargo;
            if (changed)
            {
                ClearCaption();
                observedCargo = cargo.Generation;
                previousInstruction = current;
                hinted = spokeHere = false;
                promptAt = Clock + promptDelay;
            }
            if (!greeted)
            {
                if (!WithinPost(current) && !(level.LowerPreviewActive && level.Phase == ConveyorPhase.NightDelivery)) return;
                greeted = true;
                sawFirstRelease = (cargo.Released & 1) != 0;
                Speak(current);
                spokeHere = true;
                return;
            }
            if (later) return;
            bool firstReleased = (cargo.Released & 1) != 0;
            if (firstReleased && !sawFirstRelease)
            {
                sawFirstRelease = true;
                Speak(LowerShiftCue.Accepted, WithinPost(LowerShiftCue.Accepted));
                return;
            }
            bool near = WithinPost(current);
            if (!spokeHere && (taughtLines & (1 << (int)current)) == 0 && cargo.Index <= 0 && near)
            {
                spokeHere = true;
                Speak(current);
            }
            else if (!hinted && Clock >= promptAt && near && cargo.Index > 0 &&
                level.Phase == ConveyorPhase.DayDelivery && cargo.Motion == CargoMotion.Docked)
            {
                hinted = true;
                Speak(current);
            }
        }

        public void Repeat()
        {
            if (!level.CanTeach || IsInConversation()) return;
            greeted = true;
            later = false;
            Speak(Current);
        }

        private void Speak(LowerShiftCue cue, bool subtitles = true)
        {
            ClearCaption();
            if (!subtitles) return;
            captionCue = cue;
            taughtLines |= 1 << (int)cue;
            subtitleAnchor = InBriefingArea(level.ShiftPlayer) ? workerVoicePoint : null;
            string line = Line(cue);
            string keys = cue switch
            {
                LowerShiftCue.Welcome or LowerShiftCue.Inspect or LowerShiftCue.Catalogue or LowerShiftCue.Stamp or LowerShiftCue.Latch
                    => ControlBindings.Name(ControlBindings.KeyFor(ControlBindings.Action.Take, Key.E)),
                LowerShiftCue.Route => ControlBindings.Name(ControlBindings.KeyFor(ControlBindings.Action.StationPrevious, Key.LeftArrow)) +
                    " / " + ControlBindings.Name(ControlBindings.KeyFor(ControlBindings.Action.StationNext, Key.RightArrow)),
                _ => null,
            };
            if (keys != null) line += "  [" + keys + "]";
            if (cue == LowerShiftCue.Welcome) line += "  [" + ControlBindings.Name(ControlBindings.Back) +
                UiLanguage.Text(" — потом]", " — later]");
            float duration = DialogueSpeech.ReadingSeconds(line);
            captionUntil = Clock + duration;
            caption = DialogueSpeech.ShowSubtitle(UiLanguage.Text("Старый рабочий", "Old worker"), line, duration);
        }

        public static string Line(LowerShiftCue cue) => cue switch
        {
            LowerShiftCue.Welcome => UiLanguage.Text("Первый раз здесь? Ударь в колокол. Тогда подадут клетку.", "First shift? Ring the bell. They'll send the cage."),
            LowerShiftCue.Inspect => UiLanguage.Text("На приёмке открой заслонку. Скажи тому у книги две приметы.", "At intake, open the shutter. Tell whoever's at the book two things you see."),
            LowerShiftCue.Incoming => UiLanguage.Text("Сбоку подают гружёную клетку. Смотровая заслонка откроется, когда она встанет у окна.", "A loaded cage is coming in from the side. You can open the shutter once it stops at the window."),
            LowerShiftCue.LastFreight => UiLanguage.Text("Последний груз смены принят. Как пустая уйдёт за поворот, можешь идти к койкам.", "That's the last load of the shift. Once the empty takes the turn, you can head to the bunks."),
            LowerShiftCue.Catalogue => UiLanguage.Text("Найди его по приметам. Назови номер на загоне.", "Find those marks in the book. Call out the pen number."),
            LowerShiftCue.Route => UiLanguage.Text("Назвали номер? Переведи рукоять туда. Жди, пока захлопнется упор.", "Got the number? Move the lever there. Wait for the stop to catch."),
            LowerShiftCue.Stamp => UiLanguage.Text("Впиши вид и загон. Теперь ставь печать.", "Enter the species and the pen. Now stamp it."),
            LowerShiftCue.Accepted => UiLanguage.Text("Приняли. Пустая уйдёт в тоннель. За следующей смотри на приёмку.", "Accepted. The empty goes down the tunnel. Watch intake for the next cage."),
            LowerShiftCue.NightInspect => UiLanguage.Text("Сначала посмотри, что прислали.", "First, look at what they sent."),
            LowerShiftCue.Rest => UiLanguage.Text("Дневная закончилась. Койки по пути к лифту.", "Day shift's over. The bunks are on the way to the lift."),
            LowerShiftCue.Latch => UiLanguage.Text("Оставь клетку на приёмке. Сервисная защёлка рядом с окошком.", "Leave the cage at intake. The service latch is by the window."),
            _ => string.Empty,
        };

        private void LateUpdate()
        {
            if (!hadSession) return;
            // Sample the seated gesture at the same eight poses per second as the other farm characters.
            double time = Math.Floor(Clock * 8) / 8;
            float age = (float)(time-gestureAt);
            bool reacting = story.Active != ShiftIncident.None;
            float point = gestureAt > 0 && age >= .25f && age < 2.1f ? Mathf.Sin(Mathf.PI * (age-.25f)/1.85f) : 0f;
            float tap = gesture == LowerShiftCue.Welcome && age >= 0 && age < .55f ?
                Mathf.Abs(Mathf.Sin(age * Mathf.PI * 4)) : 0;
            if (workerHead) workerHead.localRotation = headRest * Quaternion.Euler(reacting ? -9 : -8*point, reacting ? 18 : 12*point, 0);
            if (workerHand) workerHand.localRotation = handRest * Quaternion.Euler(reacting ? -12 : -28*point - 9*tap, 0, 7*point);
        }

        private void ClearCaption()
        {
            caption?.Dispose();
            caption = null;
            subtitleAnchor = null;
        }

        private void OnDisable()
        {
            if (localSession == this) localSession = null;
            EndPresentation();
            ClearCaption();
            Cue?.Invoke(LowerShiftCue.Stop);
            if (workerHand) workerHand.localRotation = handRest;
            if (workerHead) workerHead.localRotation = headRest;
        }
    }
}
