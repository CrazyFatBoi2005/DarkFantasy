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
        [SerializeField, Min(.1f)] private float chaseSpeed=2.3f;
        [SerializeField] private float houseFloorOffset;
        [SerializeField] private Collider chaseExteriorGround;
        private ConveyorPhase phase;
        private bool fed,pumped,brushed,hasKey,doorOpen;
        private GameObject sheep;
        private ConveyorPlayerInteraction interactor;
        private AudioSource audioSource;
        private string message="Фрэнк: корм, вода, шерсть. Закончите во дворе — спускайтесь на приёмку.";
        private float messageUntil=20, loudTime, micLevel;
        private AudioClip mic;
        private string micDevice;
        private float[] samples=new float[128];
        private BarnQuoits quoits;
        private GUIStyle title,body;
        public ConveyorPhase Phase => phase;
        public bool HasKey => hasKey;
        public void Configure(ConveyorSorting conveyor,Transform actor,Transform held,Transform hub,Transform ritual,GameObject door,GameObject keyObject,GameObject owner,Light warning,Light daylight,Material skyDay,Material skyNight,GameObject jar,AudioClip signal)
        {sorting=conveyor;player=actor;carryAnchor=held;hubSpawn=hub;ritualSpot=ritual;frontDoor=door;key=keyObject;frank=owner;windowLight=warning;sun=daylight;daySky=skyDay;nightSky=skyNight;ingredient=jar;bell=signal;}
        void Start()
        {
            LoadThreadReturnSupports();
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
        void OnDestroy(){if(sorting!=null)sorting.Completed-=BatchComplete;StopMic();}
        void Say(string value,float duration=8){message=value;messageUntil=Time.time+duration;}
        void Ring(){if(bell!=null)audioSource.PlayOneShot(bell,.55f);}
        void BatchComplete()
        {
            if(phase==ConveyorPhase.DayDelivery){phase=ConveyorPhase.Rest;Say("Фрэнк: чуть умнее, чем я думал. Ночную поставку примете сами. Идите в комнату отдыха.",14);}
        }
        public void Interact(FarmAction action)
        {
            switch(action)
            {
                case FarmAction.Feed: fed=true;Say("Корм разложен. Овцы заняты едой.");break;
                case FarmAction.Pump: pumped=true;Say("Поилки наполнены. Насос работает.");break;
                case FarmAction.Brush: brushed=true;Say("Шерсть вычесана. Первая работа закончена.");break;
                case FarmAction.StartDelivery:
                    if(phase!=ConveyorPhase.Arrival){Say("Поставка уже началась. Проверьте рабочие места.");break;}
                    if(!YardReady){Say(sheepRound ? "Сначала закончите осмотр стада во дворе." : "Сначала три поручения во дворе: корм, насос, щётка.");break;}
                    phase=ConveyorPhase.DayDelivery;sorting.StartBatch();Ring();Say("Колокол — новая поставка. Пять животных. Читайте инструкции на рабочих местах.",12);break;
                case FarmAction.Inspect:
                    Say(phase == ConveyorPhase.NightDelivery && sorting.Active && sorting.Index == 7
                        ? sorting.Features + " Верните клетку к первому доку и откройте защёлку у смотровой."
                        : sorting.Features, 12);
                    break;
                case FarmAction.Catalogue:Say("Каталог: клюв + медвежьи лапы → 1; перья + петушиный гребень → 2; усики + панцирь → 3; собачья морда + мерцание → 4; восемь ног → 5.",20);break;
                case FarmAction.Operator:Say("Управление: ← / → перемещают клетку по докам. Слушайте навигатора.");break;
                case FarmAction.Clerk:
                    if(phase==ConveyorPhase.NightDelivery&&sorting.Index==7){Say(sorting.SplitStations ? "Для этого груза лист не принят. Сверьтесь с осмотром." : "Это нужная овца. Откройте сервисную защёлку у осмотра.");break;}
                    if(sorting.Submit())Say("Лист принят. Загон открыт. Следующий груз.");
                    else Say("Печать не принята. Проверьте вид, номер загона и положение платформы. Лист можно исправить.");break;
                case FarmAction.Rest:
                    if(phase!=ConveyorPhase.Rest){Say("Скелеты не спят. Но полежать всё равно приятно.");break;}
                    phase=ConveyorPhase.NightDelivery;sun.intensity=.24f;sun.color=new Color(.48f,.59f,.8f);sun.transform.rotation=Quaternion.Euler(30.14f,196.16f,0);
                    RenderSettings.ambientSkyColor=new Color(.12f,.16f,.23f);RenderSettings.ambientEquatorColor=new Color(.08f,.10f,.14f);RenderSettings.skybox=nightSky;
                    SetFrontDoorOpen(false);if(surfaceGreeting)surfaceGreeting.SetActive(false);frank.SetActive(false);sorting.StartBatch(5,8);Ring();Say("Колокол. Ночная поставка. Среди животных ищите овцу с человеческими глазами.",12);break;
                case FarmAction.Release:
                    if(phase!=ConveyorPhase.NightDelivery||sorting.Index!=7){Say("Сервисная защёлка: для освобождения нужной овцы. Обычный груз оформляйте через лист.");break;}
                    if (sorting.Dock != 0 || !sorting.Docked)
                    {
                        Say("Подведите клетку к первому доку у смотровой и дождитесь остановки.");
                        break;
                    }
                    var rescued = sorting.TakeCurrent();
                    if (!rescued)
                    {
                        Say("У сервисной защёлки нет груза.");
                        break;
                    }
                    sheep = rescued;
                    sheep.transform.SetParent(carryAnchor, false);
                    sheep.transform.SetLocalPositionAndRotation(new Vector3(.7f,-1.4f,2.2f), Quaternion.Euler(0,90,0));
                    phase=ConveyorPhase.Escape;Say("Овца у нас. Наверх, через дом, к лесному порталу. На входной двери замок.",12);break;
                case FarmAction.Key:
                    if(phase!=ConveyorPhase.Escape&&phase!=ConveyorPhase.Chase){Say("Ключ Фрэнка. Запомните место у спальни.");break;}
                    hasKey=true;key.SetActive(false);Say("Ключ от передней двери взят.");break;
                case FarmAction.Exit:
                    if(!hasKey){Say("Заперто. Ключ висит у спальни Фрэнка.");break;}
                    SetFrontDoorOpen(true);doorOpen=true;Say("Открыто. Бегите по знакомой тропе к порталу.");break;
                case FarmAction.Portal:
                    if(sheep==null){Say("Заказ: живая овца с человеческими глазами. Вернитесь с ней к этому порталу.",12);break;}
                    phase=ConveyorPhase.Hub;Teleport(hubSpawn.position);player.rotation=hubSpawn.rotation;var look=player.GetComponent<PlayerBodyMover>();look.BeginRecoveryLook(hubSpawn.rotation);look.EndRecoveryLook();StopMic();frank.SetActive(false);sun.intensity=.35f;Say("Дома. Положите овцу в круг и завершите ритуал.");break;
                case FarmAction.Ritual:
                    if(phase!=ConveyorPhase.Hub)break;
                    sheep.transform.SetParent(null);sheep.transform.SetPositionAndRotation(ritualSpot.position,Quaternion.identity);sheep.GetComponent<DarkFantasy.Tests.SheepWanderAgent>()?.SetEyes(normalSheepMaterial);ingredient.SetActive(true);phase=ConveyorPhase.Complete;Say("Овца свободна. Скинволкер в банке — первый ингредиент.",60);break;
                case FarmAction.Lore:Say("Ты обещал перестать заниматься этим, когда у нас родится дочь. Ты обещал, Фрэнк. Я не могу так больше, я забираю малышку с собой и ты нас больше не увидишь.",25);break;
                case FarmAction.Game:if(quoits!=null){quoits.Toss();Say(quoits.Status);}break;
            }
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
            bool quiet=(phase==ConveyorPhase.Escape||phase==ConveyorPhase.Chase) && (houseInterior ? InsideHouse(player.position) : player.position.z>=0&&player.position.z<=19&&Mathf.Abs(player.position.x)<12);
            if(kb!=null&&!inputBlocked&&quiet&&kb.mKey.wasPressedThisFrame)ToggleMic();
            micLevel=0;
            if(mic!=null){int position=Microphone.GetPosition(micDevice)-samples.Length;if(position>=0&&mic.GetData(samples,position)){float sum=0;foreach(float sample in samples)sum+=sample*sample;micLevel=Mathf.Sqrt(sum/samples.Length)*8;}}
            if(kb!=null&&!inputBlocked&&kb.vKey.isPressed)micLevel=1;
            loudTime=quiet&&Time.time>=ignoreChaseUntil&&micLevel>noiseLimit?loudTime+Time.deltaTime:0;
            if(phase==ConveyorPhase.Escape&&Time.time>=ignoreChaseUntil&&(NoiseExceeded(micLevel,noiseLimit,loudTime,loudSeconds)||(doorOpen&&player.position.z< -8)))WakeFrank();
            if(phase==ConveyorPhase.Chase)
            {
                var pursuit = ClosestLivingCheckpointMember(frank.transform.position);
                Vector3 target = pursuit ? pursuit.position : player.position;
                if(frank.transform.position.z>1)target=new Vector3(0,.5f,frank.transform.position.z>10?9:-2);
                target.y=frank.transform.position.y;
                var delta=target-frank.transform.position;if(delta.sqrMagnitude>.01f){frank.transform.rotation=Quaternion.LookRotation(delta);frank.transform.position=Vector3.MoveTowards(frank.transform.position,target,chaseSpeed*Time.deltaTime);}
                if(chaseExteriorGround && (frank.transform.position.z<0 || frank.transform.position.z>19))
                {
                    var p=frank.transform.position;
                    if(chaseExteriorGround.Raycast(new Ray(new Vector3(p.x,houseFloorOffset+4,p.z),Vector3.down),out var ground,30))
                        frank.transform.position=new Vector3(p.x,ground.point.y+.5f,p.z);
                }
                foreach(var member in partyCheckpoint.Members)
                {
                    if(!member || Vector3.Distance(frank.transform.position,member.position)>=1.5f)continue;
                    if(HandleFrankCatch(member))return;
                }
            }
            if(player.position.y< -38 && LegacyWaterReturnApplies()){Teleport(new Vector3(0,-25.8f,94));Say("Вы выбрались из воды по служебной лестнице.");}
        }
        void WakeFrank(){phase=ConveyorPhase.Chase;frank.SetActive(true);frank.transform.position=frankWakePoint ? frankWakePoint.position : new Vector3(0,.5f+houseFloorOffset,15);if(windowFire)windowFire.Ignite();windowLight.enabled=true;Say("В окне свет. Фрэнк проснулся. БЕГИТЕ!",8);}
        private bool InsideHouse(Vector3 point)
        {
            var local=houseInterior.transform.InverseTransformPoint(point)-houseInterior.center;
            var half=houseInterior.size*.5f;
            return Mathf.Abs(local.x)<half.x && Mathf.Abs(local.y)<half.y && Mathf.Abs(local.z)<half.z;
        }
        void ToggleMic()
        {
            if(mic!=null){StopMic();Say("Микрофон выключен. V — тест шума.");return;}
            if(Microphone.devices.Length==0){Say("Микрофон не найден. V — тест шума.");return;}
            micDevice=Microphone.devices[0];mic=Microphone.Start(micDevice,true,1,16000);Say("Микрофон включён. M — выключить.");
        }
        void StopMic(){if(mic!=null){Microphone.End(micDevice);mic=null;}}
        public void Teleport(Vector3 position)
        {
            var cc=player.GetComponent<CharacterController>();bool enabled=cc!=null&&cc.enabled;if(enabled)cc.enabled=false;
            player.position=position;if(enabled)cc.enabled=true;player.GetComponent<PlayerBodyMover>()?.ResetMotionAfterRecovery();
        }
        void OnGUI()
        {
            if (PartyFailurePlaying || DarkFantasy.UI.WindowRouter.HasOpenWindows) return;
            if (Time.time < messageUntil && message == CheckpointReturnNotice)
                GUI.Box(new Rect(18,140,Mathf.Min(650,Screen.width-36),112),message,body ?? GUI.skin.box);
            if (sheepRound && (!sheepRound.IsSpawned || !sheepRound.Ready && phase == ConveyorPhase.Arrival)) return;
            // The farm overlay draws above the pixel-world dialogue; resume it as soon as the local session closes.
            if(player && player.TryGetComponent<WorkerDialogueInteractor>(out var dialogue) && dialogue.IsTalking) return;
            if(body==null){body=new GUIStyle(GUI.skin.box){fontSize=17,wordWrap=true,alignment=TextAnchor.UpperLeft,padding=new RectOffset(14,14,12,12)};title=new GUIStyle(body){fontSize=20};}
            GUI.Box(new Rect(18,18,420,58),"КОНВЕЕР ФРЭНКА · "+PhaseLabel(),title);
            if(phase==ConveyorPhase.Arrival && !sheepRound)GUI.Box(new Rect(18,82,420,48),"Корм "+(fed?"✓":"—")+"   Вода "+(pumped?"✓":"—")+"   Шерсть "+(brushed?"✓":"—"),body);
            if (Time.time < messageUntil && message != CheckpointReturnNotice && (!sheepRound || phase != ConveyorPhase.Arrival))
                GUI.Box(new Rect(18,140,Mathf.Min(650,Screen.width-36),112),message,body);
            else if (Time.time >= messageUntil || message != CheckpointReturnNotice)
            {
                var objective = CurrentObjective();
                if (objective != null)
                    GUI.Box(new Rect(18,140,Mathf.Min(650,Screen.width-36),86),objective,body);
            }
            var focus=interactor!=null?interactor.Focus:null;
            if(focus!=null&&focus.Action==FarmAction.Game&&quoits!=null)GUI.Box(new Rect(Screen.width-420,90,400,110),quoits.Status,body);
            if(focus!=null&&focus.Action==FarmAction.Clerk&&sorting.Active)GUI.Box(new Rect(Screen.width-390,90,370,150),sorting.Manifest+"\n↑↓ вид   ←→ загон   E — подать лист",body);
            if((phase==ConveyorPhase.Escape||phase==ConveyorPhase.Chase)&&player!=null&&player.position.z>=0&&player.position.z<=19)
            {GUI.Box(new Rect(Screen.width-210,20,190,125),"ТИШЕ\nM — микрофон "+(mic!=null?"ВКЛ":"ВЫКЛ")+"\nV — тест шума",body);GUI.color=micLevel>noiseLimit?Color.red:Color.white;GUI.Box(new Rect(Screen.width-196,110,160*Mathf.Clamp01(micLevel),12),"");GUI.color=Color.yellow;GUI.DrawTexture(new Rect(Screen.width-196+160*noiseLimit,106,3,20),Texture2D.whiteTexture);GUI.color=Color.white;}
        }
        private string CurrentObjective()
        {
            switch (phase)
            {
                case ConveyorPhase.Arrival when YardReady:
                    return "Лифт у дальнего края двора. Внизу идите по шахте к посту «Поставка».";
                case ConveyorPhase.DayDelivery:
                case ConveyorPhase.NightDelivery:
                    return "Смотровая наверху по пандусу. Осмотрите груз, выберите док и подайте лист на рабочей площадке.";
                case ConveyorPhase.Rest:
                    return "Найдите койку в комнате отдыха по пути обратно к лифту.";
                case ConveyorPhase.Escape:
                    return hasKey ? "Откройте переднюю дверь дома и несите овцу к порталу."
                        : "Поднимитесь на лифте. Ключ от передней двери висит у спальни Фрэнка.";
                case ConveyorPhase.Chase:
                    return "Несите овцу к порталу, где началась вылазка.";
                case ConveyorPhase.Hub:
                    return "Подойдите к кругу и активируйте ритуальную печать.";
                default:
                    return null;
            }
        }

        string PhaseLabel(){switch(phase){case ConveyorPhase.Arrival:return sheepRound ? "осмотр стада завершён" : "дневные поручения";case ConveyorPhase.DayDelivery:return "первая поставка";case ConveyorPhase.Rest:return "комната отдыха";case ConveyorPhase.NightDelivery:return "ночная смена";case ConveyorPhase.Escape:return "кража и тишина";case ConveyorPhase.Chase:return "ПОГОНЯ";case ConveyorPhase.Hub:return "замок";default:return "ингредиент получен";}}
    }
}
