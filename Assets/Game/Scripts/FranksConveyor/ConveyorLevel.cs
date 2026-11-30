using Bindings = DarkFantasy.UI.ControlBindings;
using UnityEngine;
using UnityEngine.InputSystem;
using DarkFantasy.Rendering;
using DarkFantasy.Locomotion;
using DarkFantasy.Dialogue;
using DarkFantasy.UI;

namespace DarkFantasy.FranksConveyor
{
    public enum ConveyorPhase { Arrival, DayDelivery, Rest, NightDelivery, Escape, Chase, Hub, Complete }
    public sealed partial class ConveyorLevel : MonoBehaviour
    {
        [Header("Scene references")]
        [SerializeField] private ConveyorSorting sorting;
        [SerializeField] private FarmSheepRound sheepRound;
        [SerializeField] private Transform player;
        [SerializeField] private Transform carryAnchor;
        [SerializeField] private Transform hubSpawn;
        [SerializeField] private Transform ritualSpot;
        [SerializeField] private GameObject frontDoor;
        [SerializeField] private GameObject key;
        [SerializeField] private GameObject frank;
        [SerializeField] private GameObject surfaceGreeting;
        [SerializeField] private Light windowLight;
        [SerializeField] private Fire windowFire;
        [SerializeField] private Transform frankWakePoint;
        [SerializeField] private BoxCollider houseInterior;
        [SerializeField] private Light sun;
        [SerializeField] private Material daySky;
        [SerializeField] private Material nightSky;
        [SerializeField] private GameObject ingredient;
        [SerializeField] private AudioClip bell;
        [SerializeField] private Material normalSheepMaterial;
        [Header("Playtest tuning")]
        [SerializeField, Range(.01f,1)] private float noiseLimit=.15f;
        [SerializeField, Min(.1f)] private float loudSeconds=.65f;
        [SerializeField, Min(.1f)] private float chaseSpeed=3.4f;
        [SerializeField] private float houseFloorOffset;
        [SerializeField] private Collider chaseExteriorGround;
        private ConveyorPhase phase;
        private bool fed,pumped,brushed,hasKey,doorOpen;
        private GameObject sheep;
        private ConveyorPlayerInteraction interactor;
        private AudioSource audioSource;
        private string message="Frank: feed, water, wool. Finish in the yard, then head down to intake.";
        private float messageUntil=20, loudTime, micLevel;
        private AudioClip mic;
        private string micDevice;
        private float[] samples=new float[128];
        private BarnQuoits quoits;
        private GUIStyle body;
        public ConveyorPhase Phase => phase;
        internal bool CanPlayArrivalIntro => !LowerPreviewActive && phase == ConveyorPhase.Arrival && (!sheepRound || !sheepRound.Briefed);
        public bool HasKey => hasKey;
        internal float MicrophoneLevel => micLevel;
        internal float MicrophoneThreshold => noiseLimit;
        public bool MicrophoneActive => mic != null;
        public bool ShowsMicrophoneHint(Transform actor) => isActiveAndEnabled && player == actor
            && player && IsQuietZone(player.position);
        private bool IsQuietZone(Vector3 position) => (phase == ConveyorPhase.Escape || phase == ConveyorPhase.Chase)
            && (houseInterior ? InsideHouse(position) : position.z >= 0 && position.z <= 19 && Mathf.Abs(position.x) < 12);
        public void Configure(ConveyorSorting conveyor,Transform actor,Transform held,Transform hub,Transform ritual,GameObject door,GameObject keyObject,GameObject owner,Light warning,Light daylight,Material skyDay,Material skyNight,GameObject jar,AudioClip signal)
        {sorting=conveyor;player=actor;carryAnchor=held;hubSpawn=hub;ritualSpot=ritual;frontDoor=door;key=keyObject;frank=owner;windowLight=warning;sun=daylight;daySky=skyDay;nightSky=skyNight;ingredient=jar;bell=signal;}
        void Start()
        {
            RememberDaylight();
            CacheStations();
            LoadThreadReturnSupports();
            PrepareHunt();
            PrepareFarmAudio();
            BindInteractor(player);
            quoits=FindAnyObjectByType<BarnQuoits>();
            audioSource=gameObject.AddComponent<AudioSource>();audioSource.spatialBlend=0;
            DarkFantasy.Audio.GameAudioSettings.RouteSfx(audioSource);
            sorting.Completed+=BatchComplete;
            sorting.ManifestReleased += OnPaperManifestReleased;
            if(windowFire)windowFire.Extinguish();
            if(windowLight!=null)windowLight.enabled=false;
            if(ingredient!=null)ingredient.SetActive(false);
            RenderSettings.skybox=daySky;
            if (!sheepRound) StartCheckpoints();
        }
        public void SetSessionPlayer(Transform actor)
        {
            player = actor;
            BindInteractor(actor);
            PlayArrivalAudio();
            // The lobby parks the authored preview player and its camera.
            if (carryAnchor && interactor && interactor.ViewCamera)
                carryAnchor.SetParent(interactor.ViewCamera.transform, false);
            StartCheckpoints();
        }
        private void BindInteractor(Transform actor)
        {
            if (!actor) return;
            BindFarmSteps(actor);
            interactor = actor.GetComponent<ConveyorPlayerInteraction>();
            if (interactor) interactor.Level = this;
        }
        public bool SurfaceIntakeInProgress => !LowerPreviewActive && sheepRound && !YardReady && phase == ConveyorPhase.Arrival;
        public bool CanUseSurfaceLift => !SurfaceIntakeInProgress;
        private bool YardReady => LowerPreviewActive || (sheepRound ? sheepRound.Ready : fed && pumped && brushed);

        internal bool AllowsStationHint(FarmAction action)
        {
            if (rollbackPending || PartyFailurePlaying) return false;
            return action switch
            {
                FarmAction.StartDelivery => phase == ConveyorPhase.Arrival && YardReady,
                FarmAction.Operator => (phase == ConveyorPhase.DayDelivery || phase == ConveyorPhase.NightDelivery)
                    && sorting && sorting.Active,
                FarmAction.Rest => phase == ConveyorPhase.Rest,
                _ => false,
            };
        }

        void OnDestroy()
        {
            ResetNightCapture();
            ClearNightRavenSpeech();
            abandonmentReport?.Dispose();
            uiOverlay?.Dispose();
            if (sorting)
            {
                sorting.Completed -= BatchComplete;
                sorting.ManifestReleased -= OnPaperManifestReleased;
            }
            if (huntNoise) huntNoise.Confirmed -= OnHuntNoise;
            DarkFantasy.Items.StoneImpactAudio.WorldImpact -= OnStoneNoise;
            StopMic();
        }
        void Say(string value,float duration=8){message=value;messageUntil=Time.time+duration;}
        void Ring()
        {
            PlayShiftBell();
            if (sheepRound) sheepRound.RingShiftBell();
        }
        void BatchComplete()
        {
            if(phase==ConveyorPhase.DayDelivery){phase=ConveyorPhase.Rest;Say(UiLanguage.Text("Фрэнк: сообразительные. Ночную поставку примете сами. Пока идите к койкам.", "Frank: smarter than I thought. Handle the night delivery yourselves. Go to the rest room."),14);}
        }
        public void Interact(FarmAction action) => Interact(action, null);
        private void Interact(FarmAction action, ConveyorPlayerInteraction actor)
        {
            if (TryLowerPanelAction(action, actor) || TryLowerStationAction(action, actor)) return;
            switch(action)
            {
                case FarmAction.Feed: fed=true;Say("Feed distributed. The sheep are eating.");break;
                case FarmAction.Pump: pumped=true;Say("Troughs filled. The pump is working.");break;
                case FarmAction.Brush: brushed=true;Say("Wool brushed. Your first job is done.");break;
                case FarmAction.StartDelivery:
                    RequestStation(StationCommand.Bell, 0, actor); break;
                case FarmAction.Operator:
                    if (TryPanelLabel(FarmAction.Operator, out var dockHelp)) Say(dockHelp);
                    break;
                case FarmAction.Clerk:
                    if (!HasPaperManifest) RequestStation(StationCommand.Submit, 0, actor);
                    else TryOpenPaperDesk(actor);
                    break;
                case FarmAction.ManifestHandoff:
                    HandOffPaperManifest(actor);
                    break;
                case FarmAction.Rest: RequestStation(StationCommand.Rest, 0, actor); break;
                case FarmAction.Release: RequestStation(StationCommand.Release, 0, actor); break;
                case FarmAction.Key:
                    if(phase!=ConveyorPhase.Escape&&phase!=ConveyorPhase.Chase){Say("Frank's key. Remember this spot by the bedroom.");break;}
                    hasKey=true;key.SetActive(false);Say("Front door key taken.");break;
                case FarmAction.Exit:
                    if(!hasKey){Say("Locked. The key hangs by Frank's bedroom.");break;}
                    SetFrontDoorOpen(true);doorOpen=true;Say("Open. Run back along the path to the portal.");break;
                case FarmAction.Portal: EnterHuntPortal(player); break;
                case FarmAction.Ritual:
                    if(phase!=ConveyorPhase.Hub)break;
                    PlayRitualAudio();
                    sheepCarrier=null;sheep.transform.SetParent(null);sheep.transform.SetPositionAndRotation(ritualSpot.position,Quaternion.identity);sheep.GetComponent<DarkFantasy.Tests.SheepWanderAgent>()?.SetEyes(normalSheepMaterial);ingredient.SetActive(true);phase=ConveyorPhase.Complete;Say("The sheep is free. The skinwalker in the jar is the first ingredient.",60);break;
                case FarmAction.Lore:Say("You promised to stop when our daughter was born. You promised, Frank. I cannot do this anymore. I am taking our little girl with me. You will never see us again.",25);break;
                case FarmAction.Game:if(quoits!=null){quoits.Toss();Say(quoits.Status);}break;
            }
        }
        internal Transform LocalManifestActor => player;

        private void TryOpenPaperDesk(ConveyorPlayerInteraction actor)
        {
            if (CanReclaimPaperManifest)
            {
                StampPaperManifest(actor);
                return;
            }
            if (!CanFillPaperManifest)
            {
                Say(CargoState.Index == 7
                    ? UiLanguage.Text("Проверьте сервисную задвижку у окна осмотра.", "Check the service latch at the inspection window.")
                    : UiLanguage.Text("Для этой клетки лист сейчас недоступен.", "The manifest is unavailable for this cage."));
                return;
            }
            if (CargoState.ManifestStage != PaperManifestStage.Draft)
            {
                Say(UiLanguage.Text("Лист уже проштампован. Отнесите его в окошко рабочего.",
                    "The paper is sealed. Bring it to the worker’s window."));
                return;
            }
            if (!actor || !actor.Focus || !actor.Focus.TryGetComponent<LowerManifestDesk>(out var desk)) return;
            desk.TryOpen(this, actor);
        }

        internal bool InPaperDeskFocus(ConveyorPlayerInteraction actor)
        {
            if (!stations.TryGetValue(FarmAction.Clerk, out var desks)) return false;
            foreach (var candidate in desks)
                if (candidate && candidate.TryGetComponent<LowerManifestDesk>(out var desk) && desk.OwnsOnlyFocus(actor)) return true;
            return false;
        }

        private void ApplyNightLighting()
        {
            nightLighting = true;
            sun.intensity = .24f;
            sun.color = new Color(.48f, .59f, .8f);
            sun.transform.rotation = Quaternion.Euler(30.14f, 196.16f, 0);
            RenderSettings.ambientSkyColor = new Color(.12f, .16f, .23f);
            RenderSettings.ambientEquatorColor = new Color(.08f, .1f, .14f);
            RenderSettings.skybox = nightSky;
        }

        private void SetFrontDoorOpen(bool open)
        {
            var hinge = frontDoor.GetComponentInParent<DoorInteract>();
            if (hinge) hinge.SetOpen(open);
            else frontDoor.SetActive(!open);
        }

        public static bool NoiseExceeded(float amplitude,float threshold,float duration,float required)
        {return amplitude>threshold&&duration>=required;}
        void Update()
        {
            if (sheepRound) sheepRound.SyncShift(this);
            if (rollbackPending && PartyFailureCutscene.Clock(skeletonWorld && skeletonWorld.Online) >= rollbackAt)
                FinishPartyRollback();
            if (rollbackPending || PartyFailurePlaying) return;
            TickFarmAmbience();
            TickNightCapture();
            TickNightRaven();
            if(player==null || !player.gameObject.activeInHierarchy)return;
            CheckCheckpointProgress();
            var kb=Keyboard.current;
            bool inputBlocked=DarkFantasy.EventFocus.PlayerActionLocks.Blocks(player) || !DarkFantasy.Skeleton.SkeletonBody.AllowsBodyInput(player);
            var focus=interactor!=null?interactor.Focus:null;
            if(kb!=null&&!inputBlocked&&focus!=null&&sorting.Active)
            {
                ReadStationInput(focus, kb);
            }
            bool quiet=IsQuietZone(player.position);
            if(kb!=null&&!inputBlocked&&quiet&&kb[Bindings.KeyFor(Bindings.Action.Microphone, Key.P)].wasPressedThisFrame)ToggleMic();
            micLevel=0;
            if(mic!=null){int position=Microphone.GetPosition(micDevice)-samples.Length;if(position>=0&&mic.GetData(samples,position)){float sum=0;foreach(float sample in samples)sum+=sample*sample;micLevel=Mathf.Sqrt(sum/samples.Length)*8;}}
            if(kb!=null&&!inputBlocked&&kb.vKey.isPressed)micLevel=1;
            loudTime=quiet&&Time.time>=ignoreChaseUntil&&micLevel>noiseLimit?loudTime+Time.deltaTime:0;
            MainHuntTick();
            if (phase == ConveyorPhase.Hub) TrackRescuedSheep();
            if (sheepRound) sheepRound.PublishHunt(this);
            if(player.position.y< -38 && LegacyWaterReturnApplies()){Teleport(new Vector3(0,-25.8f,94));Say("You climbed out of the water using the service ladder.");}
        }
        private bool InsideHouse(Vector3 point)
        {
            var local=houseInterior.transform.InverseTransformPoint(point)-houseInterior.center;
            var half=houseInterior.size*.5f;
            return Mathf.Abs(local.x)<half.x && Mathf.Abs(local.y)<half.y && Mathf.Abs(local.z)<half.z;
        }
        void ToggleMic()
        {
            if (mic != null)
            {
                StopMic(); Say("Microphone off.");
                UiAudio.Play(UiCue.Adjust, .18f);
                return;
            }
            if (Microphone.devices.Length == 0)
            {
                Say("No microphone found.");
                UiAudio.Play(UiCue.Denied, .22f);
                return;
            }
            micDevice = Microphone.devices[0];
            mic = Microphone.Start(micDevice, true, 1, 16000);
            if (mic == null)
            {
                Say("Could not start the microphone.");
                UiAudio.Play(UiCue.Denied, .22f);
                return;
            }
            Say($"Microphone on. {Bindings.Name(Bindings.KeyFor(Bindings.Action.Microphone, Key.P))} — turn off.");
            UiAudio.Play(UiCue.Adjust, .18f);
        }
        void StopMic(){if(mic!=null){Microphone.End(micDevice);mic=null;}}
        public void Teleport(Vector3 position)
        {
            var cc=player.GetComponent<CharacterController>();bool enabled=cc!=null&&cc.enabled;if(enabled)cc.enabled=false;
            player.position=position;if(enabled)cc.enabled=true;player.GetComponent<PlayerBodyMover>()?.ResetMotionAfterRecovery();
        }
        private void OnGUI()
        {
            if (!PartyFailurePlaying && LocalNightCaptureMiniScene) DrawNightBlackout();
        }

        private DarkFantasy.UI.UiOverlaySurface uiOverlay;
        void LateUpdate()
        {
            if (PartyFailurePlaying || LocalNightCaptureMiniScene || DarkFantasy.UI.WindowRouter.HasOpenWindows
                || DarkFantasy.Map.PlayerMapView.Blocks(player))
            {
                uiOverlay?.Hide();
                return;
            }
            var safe=Screen.safeArea;
            float scale=DarkFantasy.UI.GameplayHudView.ResolveScale(safe), width=safe.width/scale;
            uiOverlay ??= new DarkFantasy.UI.UiOverlaySurface("Farm status",35);
            uiOverlay.Begin(scale,new Vector2(safe.x,Screen.height-safe.yMax));
            try
            {
                float objectiveY = ((phase == ConveyorPhase.Arrival && !sheepRound) || Escaping) ? 65f : 18f;
                if (Time.time < messageUntil && message == CheckpointReturnNotice)
                    uiOverlay.Label("status-0",new Rect(18,objectiveY,Mathf.Min(560,width-36),100),message);
                if (sheepRound && (!sheepRound.IsSpawned || !YardReady && phase == ConveyorPhase.Arrival)) return;
                // The farm overlay draws above the pixel-world dialogue; resume it as soon as the local session closes.
                if(player && player.TryGetComponent<WorkerDialogueInteractor>(out var dialogue) && dialogue.IsTalking) return;

                if(phase==ConveyorPhase.Arrival && !sheepRound)uiOverlay.Label("status-1",new Rect(18,18,300,40),"Feed "+(fed?"✓":"—")+"   Water "+(pumped?"✓":"—")+"   Wool "+(brushed?"✓":"—"));
                if (Time.time < messageUntil && message != CheckpointReturnNotice && (!sheepRound || LowerPreviewActive || phase != ConveyorPhase.Arrival))
                    uiOverlay.Label("status-2",new Rect(18,objectiveY,Mathf.Min(560,width-36),100),message);
                else if (Time.time >= messageUntil || message != CheckpointReturnNotice)
                {
                    var objective = CurrentObjective();
                    if (objective != null)
                        uiOverlay.Label("status-3",new Rect(18,objectiveY,Mathf.Min(560,width-36),86),objective);
                }
                if (Escaping && player && player.TryGetComponent<DarkFantasy.Skeleton.SkeletonBody>(out var injury) &&
                    !injury.AshDead && injury.Health < 100f)
                    uiOverlay.Label("status-4",new Rect(18,18,180,36), $"Health · {Mathf.CeilToInt(injury.Health)}");

                var focus=interactor!=null?interactor.Focus:null;
                if(focus!=null&&focus.Action==FarmAction.Game&&quoits!=null)uiOverlay.Label("status-5",new Rect(width-420,90,400,110),quoits.Status);
                if(focus!=null&&focus.Action==FarmAction.Clerk&&sorting.Active&&!HasPaperManifest)
                {
                    string submit = Bindings.Name(Bindings.KeyFor(Bindings.Action.Take, Key.E));
                    string side = Bindings.Name(Bindings.KeyFor(Bindings.Action.StationPrevious, Key.LeftArrow)) + " " +
                        Bindings.Name(Bindings.KeyFor(Bindings.Action.StationNext, Key.RightArrow));
                    string inputs = UiLanguage.Text($"{Bindings.MenuNavigation} вид   {side} загон   {submit} — печать",
                        $"{Bindings.MenuNavigation} species   {side} pen   {submit} — stamp");
                    uiOverlay.Label("status-6", new Rect(width-390,90,370,150), sorting.Manifest + "\n" + inputs);
                }
            }
            finally { uiOverlay.End(); }
        }
        private string CurrentObjective()
        {
            if (NightExtractionObjective(player) is { } extraction) return extraction;
            if (NightLadderObjective() is { } ladderObjective) return ladderObjective;
            switch (phase)
            {
                case ConveyorPhase.Arrival when LowerPreviewActive:
                    return UiLanguage.Text("Пройдите от нижней остановки к приёмному колоколу.", "Follow the lower passage to the intake bell.");
                case ConveyorPhase.Arrival when YardReady:
                    return UiLanguage.Text("В конце двора спуститесь на лифте и пройдите к приёмному колоколу.", "Take the lift at the far end of the yard, then follow the lower passage to the delivery bell.");
                case ConveyorPhase.DayDelivery:
                case ConveyorPhase.NightDelivery:
                    var cargo = sorting.Snapshot;
                    if (cargo.Motion == CargoMotion.Departing)
                        return UiLanguage.Text("Пустая клетка уезжает в выходной тоннель.", "The empty cage is leaving through the exit tunnel.");
                    if (cargo.Motion == CargoMotion.Feeding)
                        return UiLanguage.Text("Новая клетка на подаче. Встретьте её у окна приёмки.", "A new cage is arriving. Meet it at the intake window.");
                    if (cargo.Motion == CargoMotion.Unloading)
                        return UiLanguage.Text("Створка открыта. Дождитесь, пока животное зайдёт в загон.", "The gate is open. Wait for the animal to enter the pen.");
                    if (cargo.Motion == CargoMotion.Moving)
                        return UiLanguage.Text("Клетка едет. Дождитесь упора перед подачей накладной.", "The cage is moving. Wait for the stop before filing.");
                    if (cargo.AtInspection && cargo.InspectedAt <= 0)
                        return UiLanguage.Text("Откройте смотровую заслонку в будке и передайте приметы напарнику у каталога.", "Open the booth shutter and call out the animal’s features to your partner at the field guide.");
                    if (cargo.Index == 7)
                        return cargo.AtInspection
                            ? UiLanguage.Text("Отведите сервисную защёлку у окна и возьмите овцу.", "Pull the service latch at the window and take the sheep.")
                            : UiLanguage.Text("Верните клетку к окну приёмки для осмотра.", "Bring the cage back to the intake window for inspection.");
                    if (!HasPaperManifest)
                        return UiLanguage.Text("Сверьте вид и номер загона в каталоге. Подведите клетку к нужному доку и сдайте накладную.", "Match the species and pen in the field guide. Move the cage to that dock and file the manifest.");
                    if (cargo.ManifestStage == PaperManifestStage.Stamped)
                    {
                        if (CanReclaimPaperManifest)
                            return UiLanguage.Text("Заберите готовую накладную со стола и отнесите в окошко рабочего.", "Collect the sealed manifest at the table and bring it to the worker’s window.");
                        if (cargo.AtInspection)
                            return UiLanguage.Text("Подведите клетку к доку, затем передайте лист через окошко рабочего.", "Move the cage to a dock, then hand the paper through the worker’s window.");
                        return UiLanguage.Text("Передайте накладную через окошко рабочего.", "Hand the stamped manifest through the worker’s window.");
                    }
                    return UiLanguage.Text("Сверьтесь с каталогом. Подведите клетку к нужному доку, заполните и проштампуйте лист на столе.", "Check the field guide. Move the cage to a dock, then fill and stamp the paper at the table.");
                case ConveyorPhase.Rest:
                    return UiLanguage.Text("По дороге к лифту найдите койку в комнате отдыха.", "Find the bunk in the rest room on the way back to the lift.");
                case ConveyorPhase.Escape:
                    return hasKey ? UiLanguage.Text("Откройте входную дверь и отнесите овцу к порталу.", "Unlock the front door and carry the sheep to the portal.")
                        : UiLanguage.Text("Поднимитесь на лифте. Ключ от входной двери у спальни Фрэнка.", "Take the lift upstairs. The front door key is by Frank's bedroom.");
                case ConveyorPhase.Chase:
                    return "Carry the sheep back to the arrival portal.";
                case ConveyorPhase.Hub:
                    return "Approach the circle and activate the ritual seal.";
                default:
                    return null;
            }
        }

    }
}
