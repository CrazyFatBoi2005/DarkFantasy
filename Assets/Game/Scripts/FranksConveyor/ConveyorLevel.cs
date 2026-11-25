using Bindings = DarkFantasy.UI.ControlBindings;
using UnityEngine;
using UnityEngine.InputSystem;
using DarkFantasy.Rendering;
using DarkFantasy.Locomotion;
using DarkFantasy.Dialogue;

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
        private GUIStyle title,body,microphoneLabel;
        public ConveyorPhase Phase => phase;
        public bool HasKey => hasKey;
        public bool MicrophoneActive => mic != null;
        public bool ShowsMicrophoneHint(Transform actor) => isActiveAndEnabled && player == actor
            && player && IsQuietZone(player.position);
        private bool IsQuietZone(Vector3 position) => (phase == ConveyorPhase.Escape || phase == ConveyorPhase.Chase)
            && (houseInterior ? InsideHouse(position) : position.z >= 0 && position.z <= 19 && Mathf.Abs(position.x) < 12);
        public void Configure(ConveyorSorting conveyor,Transform actor,Transform held,Transform hub,Transform ritual,GameObject door,GameObject keyObject,GameObject owner,Light warning,Light daylight,Material skyDay,Material skyNight,GameObject jar,AudioClip signal)
        {sorting=conveyor;player=actor;carryAnchor=held;hubSpawn=hub;ritualSpot=ritual;frontDoor=door;key=keyObject;frank=owner;windowLight=warning;sun=daylight;daySky=skyDay;nightSky=skyNight;ingredient=jar;bell=signal;}
        void Start()
        {
            LoadThreadReturnSupports();
            PrepareHunt();
            interactor=player.GetComponent<ConveyorPlayerInteraction>();quoits=FindAnyObjectByType<BarnQuoits>();
            audioSource=gameObject.AddComponent<AudioSource>();audioSource.spatialBlend=0;
            sorting.Completed+=BatchComplete;
            if(windowFire)windowFire.Extinguish();
            if(windowLight!=null)windowLight.enabled=false;
            if(ingredient!=null)ingredient.SetActive(false);
            RenderSettings.skybox=daySky;
            if (!sheepRound) StartCheckpoints();
        }
        public void SetSessionPlayer(Transform actor)
        {
            player = actor;
            interactor = actor.GetComponent<ConveyorPlayerInteraction>();
            // The lobby parks the authored preview player and its camera.
            if (carryAnchor && interactor && interactor.ViewCamera)
                carryAnchor.SetParent(interactor.ViewCamera.transform, false);
            StartCheckpoints();
        }
        public bool SurfaceIntakeInProgress => sheepRound && !sheepRound.Ready && phase == ConveyorPhase.Arrival;
        public bool CanUseSurfaceLift => !SurfaceIntakeInProgress;
        private bool YardReady => sheepRound ? sheepRound.Ready : fed && pumped && brushed;
        void OnDestroy(){if(sorting!=null)sorting.Completed-=BatchComplete;if(huntNoise)huntNoise.Confirmed-=OnHuntNoise;DarkFantasy.Items.StoneImpactAudio.WorldImpact-=OnStoneNoise;StopMic();}
        void Say(string value,float duration=8){message=value;messageUntil=Time.time+duration;}
        void Ring(){if(bell!=null)audioSource.PlayOneShot(bell,.55f);}
        void BatchComplete()
        {
            if(phase==ConveyorPhase.DayDelivery){phase=ConveyorPhase.Rest;Say("Frank: smarter than I thought. Handle the night delivery yourselves. Go to the rest room.",14);}
        }
        public void Interact(FarmAction action)
        {
            switch(action)
            {
                case FarmAction.Feed: fed=true;Say("Feed distributed. The sheep are eating.");break;
                case FarmAction.Pump: pumped=true;Say("Troughs filled. The pump is working.");break;
                case FarmAction.Brush: brushed=true;Say("Wool brushed. Your first job is done.");break;
                case FarmAction.StartDelivery:
                    if(phase!=ConveyorPhase.Arrival){Say("The delivery has started. Check your stations.");break;}
                    if(!YardReady){Say(sheepRound ? "Finish inspecting the flock in the yard first." : "Finish the three yard chores first: feed, pump, brush.");break;}
                    phase=ConveyorPhase.DayDelivery;sorting.StartBatch();Ring();Say("The bell marks a new delivery. Five animals. Read the instructions at your stations.",12);break;
                case FarmAction.Inspect:
                    Say(phase == ConveyorPhase.NightDelivery && sorting.Active && sorting.Index == 7
                        ? sorting.Features + " Return the cage to the first dock and open the service latch by the inspection desk."
                        : sorting.Features, 12);
                    break;
                case FarmAction.Catalogue:Say("Catalogue: beak + bear paws → 1; feathers + rooster comb → 2; antennae + shell → 3; dog muzzle + flicker → 4; eight legs → 5.",20);break;
                case FarmAction.Operator:Say("Controls: ← / → move the cage between docks. Listen to the navigator.");break;
                case FarmAction.Clerk:
                    if(phase==ConveyorPhase.NightDelivery&&sorting.Index==7){Say(sorting.SplitStations ? "The manifest for this cargo was rejected. Check the inspection." : "This is the sheep you need. Open the service latch by the inspection desk.");break;}
                    if(sorting.Submit())Say("Manifest accepted. Pen open. Next cargo.");
                    else Say("Stamp rejected. Check the species, pen number and platform position. You can correct the manifest.");break;
                case FarmAction.Rest:
                    if(phase!=ConveyorPhase.Rest){Say("Skeletons do not sleep. But lying down is still nice.");break;}
                    phase=ConveyorPhase.NightDelivery;
                    ApplyNightLighting();
                    SetFrontDoorOpen(false);if(surfaceGreeting)surfaceGreeting.SetActive(false);frank.SetActive(false);sorting.StartBatch(5,8);Ring();Say("The bell. Night delivery. Look for a sheep with human eyes.",12);break;
                case FarmAction.Release:
                    if(phase!=ConveyorPhase.NightDelivery||sorting.Index!=7){Say("The service latch releases the sheep you need. Use a manifest for normal cargo.");break;}
                    if (sorting.Dock != 0 || !sorting.Docked)
                    {
                        Say("Move the cage to the first dock by the inspection room and wait for it to stop.");
                        break;
                    }
                    var rescued = sorting.TakeCurrent();
                    if (!rescued)
                    {
                        Say("There is no cargo at the service latch.");
                        break;
                    }
                    sheep = rescued;
                    AttachRescuedSheep(player);
                    phase=ConveyorPhase.Escape;Say("We have the sheep. Upstairs, through the house, to the forest portal. The front door is locked.",12);break;
                case FarmAction.Key:
                    if(phase!=ConveyorPhase.Escape&&phase!=ConveyorPhase.Chase){Say("Frank's key. Remember this spot by the bedroom.");break;}
                    hasKey=true;key.SetActive(false);Say("Front door key taken.");break;
                case FarmAction.Exit:
                    if(!hasKey){Say("Locked. The key hangs by Frank's bedroom.");break;}
                    SetFrontDoorOpen(true);doorOpen=true;Say("Open. Run back along the path to the portal.");break;
                case FarmAction.Portal: EnterHuntPortal(player); break;
                case FarmAction.Ritual:
                    if(phase!=ConveyorPhase.Hub)break;
                    sheepCarrier=null;sheep.transform.SetParent(null);sheep.transform.SetPositionAndRotation(ritualSpot.position,Quaternion.identity);sheep.GetComponent<DarkFantasy.Tests.SheepWanderAgent>()?.SetEyes(normalSheepMaterial);ingredient.SetActive(true);phase=ConveyorPhase.Complete;Say("The sheep is free. The skinwalker in the jar is the first ingredient.",60);break;
                case FarmAction.Lore:Say("You promised to stop when our daughter was born. You promised, Frank. I cannot do this anymore. I am taking our little girl with me. You will never see us again.",25);break;
                case FarmAction.Game:if(quoits!=null){quoits.Toss();Say(quoits.Status);}break;
            }
        }
        private void ApplyNightLighting()
        {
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
            if (rollbackPending && PartyFailureCutscene.Clock(skeletonWorld && skeletonWorld.Online) >= rollbackAt)
                FinishPartyRollback();
            if (rollbackPending || PartyFailurePlaying) return;
            if(player==null || !player.gameObject.activeInHierarchy)return;
            CheckCheckpointProgress();
            var kb=Keyboard.current;
            bool inputBlocked=DarkFantasy.EventFocus.PlayerActionLocks.Blocks(player) || !DarkFantasy.Skeleton.SkeletonBody.AllowsBodyInput(player);
            var focus=interactor!=null?interactor.Focus:null;
            if(kb!=null&&!inputBlocked&&focus!=null&&sorting.Active)
            {
                if(focus.Action==FarmAction.Operator){if(kb.leftArrowKey.wasPressedThisFrame)sorting.MoveDock(-1);if(kb.rightArrowKey.wasPressedThisFrame)sorting.MoveDock(1);}
                if(focus.Action==FarmAction.Clerk){if(kb.upArrowKey.wasPressedThisFrame)sorting.Species(1);if(kb.downArrowKey.wasPressedThisFrame)sorting.Species(-1);if(kb.rightArrowKey.wasPressedThisFrame)sorting.Pen(1);if(kb.leftArrowKey.wasPressedThisFrame)sorting.Pen(-1);}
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
            if(mic!=null){StopMic();Say("Microphone off.");return;}
            if(Microphone.devices.Length==0){Say("No microphone found.");return;}
            micDevice=Microphone.devices[0];mic=Microphone.Start(micDevice,true,1,16000);Say($"Microphone on. {Bindings.Name(Bindings.KeyFor(Bindings.Action.Microphone, Key.P))} — turn off.");
        }
        void StopMic(){if(mic!=null){Microphone.End(micDevice);mic=null;}}
        public void Teleport(Vector3 position)
        {
            var cc=player.GetComponent<CharacterController>();bool enabled=cc!=null&&cc.enabled;if(enabled)cc.enabled=false;
            player.position=position;if(enabled)cc.enabled=true;player.GetComponent<PlayerBodyMover>()?.ResetMotionAfterRecovery();
        }
        void OnGUI()
        {
            if (PartyFailurePlaying || DarkFantasy.UI.WindowRouter.HasOpenWindows || DarkFantasy.Map.PlayerMapView.Blocks(player)) return;
            var safe=Screen.safeArea;
            float scale=DarkFantasy.UI.GameplayHudView.ResolveScale(safe), width=safe.width/scale;
            var matrix=GUI.matrix;
            GUI.matrix=Matrix4x4.TRS(new Vector3(safe.x,Screen.height-safe.yMax,0),Quaternion.identity,Vector3.one*scale);
            try
            {
                if (Time.time < messageUntil && message == CheckpointReturnNotice)
                    GUI.Box(new Rect(18,116,Mathf.Min(560,width-36),100),message,body ?? GUI.skin.box);
                if (sheepRound && (!sheepRound.IsSpawned || !sheepRound.Ready && phase == ConveyorPhase.Arrival)) return;
                // The farm overlay draws above the pixel-world dialogue; resume it as soon as the local session closes.
                if(player && player.TryGetComponent<WorkerDialogueInteractor>(out var dialogue) && dialogue.IsTalking) return;
                if(body==null){body=new GUIStyle(GUI.skin.box){fontSize=14,wordWrap=true,alignment=TextAnchor.UpperLeft,padding=new RectOffset(10,10,8,8)};title=new GUIStyle(body){fontSize=14};}
                GUI.Box(new Rect(18,18,300,44),"FRANK'S CONVEYOR · "+PhaseLabel(),title);
                if(phase==ConveyorPhase.Arrival && !sheepRound)GUI.Box(new Rect(18,68,300,40),"Feed "+(fed?"✓":"—")+"   Water "+(pumped?"✓":"—")+"   Wool "+(brushed?"✓":"—"),body);
                if (Time.time < messageUntil && message != CheckpointReturnNotice && (!sheepRound || phase != ConveyorPhase.Arrival))
                    GUI.Box(new Rect(18,116,Mathf.Min(560,width-36),100),message,body);
                else if (Time.time >= messageUntil || message != CheckpointReturnNotice)
                {
                    var objective = CurrentObjective();
                    if (objective != null)
                        GUI.Box(new Rect(18,116,Mathf.Min(560,width-36),86),objective,body);
                }
                if (Escaping && player && player.TryGetComponent<DarkFantasy.Skeleton.SkeletonBody>(out var injury) &&
                    !injury.AshDead && injury.Health < 100f)
                    GUI.Box(new Rect(18,68,180,36), $"Health · {Mathf.CeilToInt(injury.Health)}", body);

                var focus=interactor!=null?interactor.Focus:null;
                if(focus!=null&&focus.Action==FarmAction.Game&&quoits!=null)GUI.Box(new Rect(width-420,90,400,110),quoits.Status,body);
                if(focus!=null&&focus.Action==FarmAction.Clerk&&sorting.Active)
                {
                    string submit = Bindings.Name(Bindings.KeyFor(Bindings.Action.Take, Key.E));
                    GUI.Box(new Rect(width-390,90,370,150),sorting.Manifest+$"\n↑↓ species   ←→ pen   {submit} — submit manifest",body);
                }
                if (ShowsMicrophoneHint(player)) DrawMicrophoneMeter(width, safe.height / scale);
            }
            finally { GUI.matrix=matrix; }
        }
        private void DrawMicrophoneMeter(float width, float height)
        {
            var theme = DarkFantasy.UI.AshenUi.Bone;
            var muted = DarkFantasy.UI.AshenUi.Muted;
            var limit = DarkFantasy.UI.AshenUi.Ember;
            var border = DarkFantasy.UI.AshenUi.Rule;
            var signal = micLevel > noiseLimit ? DarkFantasy.UI.AshenUi.Rust : theme;
            float heightOfTrack = Mathf.Clamp(height * .29f, 62f, 154f);
            var track = new Rect(width - 36f, (height - heightOfTrack) * .5f, 12f, heightOfTrack);
            GUI.DrawTexture(new Rect(track.x - 3f, track.y - 26f, 18f, track.height + 30f), Texture2D.whiteTexture,
                ScaleMode.StretchToFill, true, 0f, new Color(.025f,.025f,.03f,.82f), 0f, 0f);
            FillMicrophoneRect(new Rect(track.x, track.y, 1, track.height), border);
            FillMicrophoneRect(new Rect(track.xMax - 1, track.y, 1, track.height), border);
            float fill = track.height * Mathf.Clamp01(micLevel);
            FillMicrophoneRect(new Rect(track.x + 3, track.yMax - fill, 6, fill), signal);
            FillMicrophoneRect(new Rect(track.x - 3, track.yMax - track.height * Mathf.Clamp01(noiseLimit), 18, 1), limit);

            float x = track.center.x, y = track.y - 18;
            Color icon = MicrophoneActive ? theme : muted;
            FillMicrophoneRect(new Rect(x - 2, y, 4, 8), icon);
            FillMicrophoneRect(new Rect(x - 5, y + 5, 1, 5), icon);
            FillMicrophoneRect(new Rect(x + 4, y + 5, 1, 5), icon);
            FillMicrophoneRect(new Rect(x - 4, y + 10, 8, 1), icon);
            FillMicrophoneRect(new Rect(x, y + 11, 1, 3), icon);
            FillMicrophoneRect(new Rect(x - 3, y + 14, 7, 1), icon);
            if (!MicrophoneActive)
                for (int i = 0; i < 10; i++) FillMicrophoneRect(new Rect(x - 5 + i, y + 10 - i, 2, 1), limit);

            microphoneLabel ??= new GUIStyle(GUI.skin.label)
                { font = DarkFantasy.UI.MenuUi.Font, fontSize = 12, alignment = TextAnchor.MiddleRight };
            microphoneLabel.normal.textColor = MicrophoneActive ? theme : muted;
            string key = Bindings.Name(Bindings.KeyFor(Bindings.Action.Microphone, Key.P));
            GUI.Label(new Rect(track.xMax - 110f, track.y - 48f, 110f, 20f), "KEEP QUIET", microphoneLabel);
            GUI.Label(new Rect(track.xMax - 110f, track.yMax + 5f, 110f, 20f),
                key + (MicrophoneActive ? " · MIC ON" : " · MIC OFF"), microphoneLabel);
        }

        private static void FillMicrophoneRect(Rect rect, Color color)
        {
            var previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }
        private string CurrentObjective()
        {
            switch (phase)
            {
                case ConveyorPhase.Arrival when YardReady:
                    return "Take the lift at the far end of the yard, then follow the lower passage to the delivery bell.";
                case ConveyorPhase.DayDelivery:
                case ConveyorPhase.NightDelivery:
                    return "Take the ramp to inspect the cargo. Select a dock, then submit the manifest at the work deck.";
                case ConveyorPhase.Rest:
                    return "Find the bunk in the rest room on the way back to the lift.";
                case ConveyorPhase.Escape:
                    return hasKey ? "Unlock the front door and carry the sheep to the portal."
                        : "Take the lift upstairs. The front door key is by Frank's bedroom.";
                case ConveyorPhase.Chase:
                    return "Carry the sheep back to the arrival portal.";
                case ConveyorPhase.Hub:
                    return "Approach the circle and activate the ritual seal.";
                default:
                    return null;
            }
        }

        string PhaseLabel(){switch(phase){case ConveyorPhase.Arrival:return sheepRound ? "flock checked" : "day chores";case ConveyorPhase.DayDelivery:return "first delivery";case ConveyorPhase.Rest:return "rest room";case ConveyorPhase.NightDelivery:return "night shift";case ConveyorPhase.Escape:return "quiet escape";case ConveyorPhase.Chase:return "CHASE";case ConveyorPhase.Hub:return "castle";default:return "ingredient secured";}}
    }
}
