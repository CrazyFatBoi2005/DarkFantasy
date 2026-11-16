using System;
using System.Linq;
using UHPA.Anatomy;
using UHPA.Animation;
using UHPA.Gait;
using Unity.Mathematics;
using UnityEngine.InputSystem;
using UHPA.Body;
using UHPA.Contacts;
using UHPA.Contacts.Batched;
using UnityEngine.SceneManagement;
using UHPA.Locomotion;
using UHPA.Transitions;
using UnityEngine;
namespace UHPA.Playground
{
    /// <summary>Isolated healthy gait viewer. Every actor/component/camera it creates is disposable; source fixtures are never edited.</summary>
    public sealed class LabHealthyDemo : MonoBehaviour
    {
        [SerializeField] private DamageRiskMatrix fixtures;
        [SerializeField] private HumanoidGaitProfile gait;
        [SerializeField] private Vector3 spawn=new Vector3(0,.01f,-3);
        [SerializeField] private bool useSurfaceQueries;
        [SerializeField] private Transform supportPlatform;
        [SerializeField] private bool drivePlatform=true;
        [SerializeField] private bool slopeClinic;
        [SerializeField] private float maxSurfaceTilt,maxSurfaceHeight;
        [Header("Phase A pipeline")]
        [SerializeField] private bool newPipeline = true;
        [SerializeField] private UHPAGaitProfile gaitCycleProfile;
        [SerializeField, Tooltip("Walking speed as a fraction of leg reach per second.")] private float walkSpeedFraction = .6f;
        [SerializeField, Tooltip("Running speed as a fraction of leg reach per second.")] private float runSpeedFraction = 1.4f;
        [SerializeField, Range(.02f, .5f), Tooltip("New pipeline walking speed as a Froude number v^2/(g*L); human walking is about 0.15-0.3.")] private float walkFroude = .2f;
        [SerializeField, Range(.5f, 3f), Tooltip("New pipeline running speed as a Froude number; a light human jog is about 0.6-1.2.")] private float runFroude = .8f;
        // The old driver was tuned at 0.6 L/s (Froude ~0.01-0.03, a shuffle); the new gait is judged at human-like speeds.
        private float RouteSpeed(bool running) => activeNew
            ? Mathf.Sqrt((running ? runFroude : walkFroude) * 9.81f * legReach)
            : legReach * (running ? runSpeedFraction : walkSpeedFraction);
        [SerializeField] private float turnDegreesPerSecond = 90;
        [SerializeField, Tooltip("Degrees per mouse pixel; mouse delta is already integrated over the frame.")] private float mouseTurnSensitivity = .15f;
        private bool activeNew;
        private UHPACharacter character;
        private UHPAGaitMotionSource gaitSource;
        private float legReach;
        public bool ManualStepping { get; set; }
        public UHPACharacter Character => character;
        public UHPAGaitMotionSource GaitSource => gaitSource;
        public void SelectPipeline(bool useNew) => newPipeline = useNew;
        public void ConfigureGaitCycle(UHPAGaitProfile profile) => gaitCycleProfile = profile;
        private SurfaceContactPolicy activeSurface;
        private bool activeSlope;
        private int slopeIndex=3;
        private static readonly float[] slopes={-8,-5,5,8};
        private Transform activePlatform;
        private bool activeSupport,activeDrive;
        private int platformMode=3,activePlatformMode;
        private Pose originalPlatform;
        private bool hasOriginalPlatformPose;
        private LabPhysicsSupportQuery supportQuery;
        private SupportAnchor rootSupport;
        private UHPASurfaceQueryBatch surfaceBatch;
        private int surfaceOwner;
        private PhysicsSupportFrameResolver surfaceFrames;
        private Pose groundPose;
        private CharacterController capsule;
        public SupportTransport LastTransport {get;private set;}
        public Pose PlatformPose => activePlatform==null?default:new Pose(activePlatform.position,activePlatform.rotation);
        public void ConfigurePlatform(Transform platform,bool drive=true){useSurfaceQueries=true;supportPlatform=platform;drivePlatform=drive;slopeClinic=false;}
        public void ConfigureSurfacePolicy(SurfaceContactPolicy policy){if(!policy.IsValid)throw new ArgumentException("Invalid surface policy.");maxSurfaceTilt=policy.MaxNormalTiltDegrees;maxSurfaceHeight=policy.MaxHeightFraction;}
        public void ConfigureSlopeClinic(Transform platform){ConfigurePlatform(platform,true);slopeClinic=true;ConfigureSurfacePolicy(new SurfaceContactPolicy(15,.2f));}
        public void SelectSlope(int index){slopeIndex=Mathf.Clamp(index,0,slopes.Length-1);}
        public void SelectPlatformMode(int mode){platformMode=Mathf.Clamp(mode,0,3);}
        private int bodyIndex,routeIndex,activeBody,activeRoute,frame;
        private readonly string[] routes={"Покой","Ходьба","Остановка","Бег","Назад","Боком","Поворот","Свободное управление"};
        private GameObject actor,views;
        private HumanoidLocomotionDriver driver;
        private RigBinding rig;
        private LabCharacterMotor motor;
        private Camera first,observer,previousCamera;
        private bool previousCameraEnabled,complete,record;
        private LabStableViewAnchor anchor;
        private LabDualViewCapture capture;
        private float elapsed,captureClock,eyeHeight,eyeForward,visibleHeight;
        private string status="Выбери тело и маршрут. Затем нажми «Начать».";
        public int ActiveRoute => activeRoute;
        public bool Running => (driver!=null||character!=null)&&!complete;
        public bool Complete => complete;
        public string LastFailure {get;private set;}
        public bool BothFeetInSwing => activeNew ? gaitSource!=null&&gaitSource.Output.LeftFoot.Planted==0&&gaitSource.Output.RightFoot.Planted==0 : driver!=null&&!driver.LeftFoot.Planted&&!driver.RightFoot.Planted;
        public int StepCount => activeNew ? (gaitSource==null?0:gaitSource.Output.LeftStepCount+gaitSource.Output.RightStepCount) : driver==null?0:driver.TotalSteps;
        public LocomotionResult LastResult {get;private set;}
        public float InitialPlacementRelativeHipChange {get;private set;}
        public Transform Actor => actor==null?null:actor.transform;
        public RigBinding Rig => rig;
        public Pose ViewPose => first==null?default:new Pose(first.transform.position,first.transform.rotation);
        public void Configure(DamageRiskMatrix source, Vector3? origin=null, HumanoidGaitProfile tuning=null) { fixtures=source;if(origin.HasValue)spawn=origin.Value;if(tuning!=null)gait=tuning; }
        public void Select(int body,int route,bool recording=false) { bodyIndex=body;routeIndex=route;record=recording; }
        public void StartRun()
        {
            StopRun();InitialPlacementRelativeHipChange=0;LastResult=default;
            if(!Application.isPlaying||fixtures==null) return;
            try
            {
                bodyIndex=Mathf.Clamp(bodyIndex,0,fixtures.Fixtures.Count-1);routeIndex=Mathf.Clamp(routeIndex,0,routes.Length-1);
                activeBody=bodyIndex;activeRoute=routeIndex;activeNew=newPipeline;
                activeSupport=useSurfaceQueries;activePlatform=supportPlatform;activeDrive=drivePlatform;activePlatformMode=platformMode;activeSlope=slopeClinic;
                activeSurface=activeSupport?new SurfaceContactPolicy(maxSurfaceTilt,maxSurfaceHeight):SurfaceContactPolicy.Flat;
                if(activeSlope&&(!activeSupport||!activeDrive))throw new InvalidOperationException("Slope clinic requires an owned query platform.");
                if(activeSupport&&activePlatform==null)throw new InvalidOperationException("Platform support is missing.");
                if(activeSupport)
                {
                    originalPlatform=new Pose(activePlatform.position,activePlatform.rotation);hasOriginalPlatformPose=true;
                    if(activeSlope)activePlatform.rotation=originalPlatform.rotation*Quaternion.Euler(slopes[slopeIndex],0,0);
                }
                var fixture=fixtures.Fixtures[activeBody];
                actor=Instantiate(fixture.Prefab,spawn,Quaternion.identity);actor.name="UHPA Healthy disposable actor";
                foreach(var animator in actor.GetComponentsInChildren<Animator>(true)) animator.enabled=false;
                RigValidationReport validation;
                if(!RigBinder.TryBind(actor.transform.Find("Visual"),fixture.Profile,out rig,out validation)) throw new InvalidOperationException("Fixture binding failed.");
                if(activeSupport)
                {
                    supportQuery=new LabPhysicsSupportQuery(actor.transform);UnityEngine.Physics.SyncTransforms();
                    var contact=ProbeRoot();groundPose=contact.ContactPose;
                    var limits=new SupportMotionLimits(fixtures.Limits.RelativeRootJump*rig.Height,5,activeSurface.MaxNormalTiltDegrees,Vector3.up);
                    if(!SupportAnchor.TryCapture(contact.Hit.Frame,contact.ContactPose,contact.Hit.Normal,limits,out rootSupport,out var failure))throw new InvalidOperationException("Initial root support: "+failure);
                }
                legReach=HumanoidMeasurements.Capture(rig).MinimumLegReach;
                if(activeNew)
                {
                    // Bind only after the definition is installed; AddComponent on an active object binds too early.
                    var visual=rig.Root.gameObject;
                    visual.SetActive(false);
                    character=visual.AddComponent<UHPACharacter>();
                    character.Initialize(fixture.Profile);
                    character.AutomaticUpdate=false;
                    visual.SetActive(true);
                    if(character.Graph==null)throw new InvalidOperationException("UHPA graph binding failed.");
                    character.Graph.SetManualUpdate(ManualStepping);
                    gaitSource=new UHPAGaitMotionSource(character.RigData,gaitCycleProfile==null?UHPAGaitSettings.Default:gaitCycleProfile.Capture());
                    character.SetMotionSource(gaitSource);
                }
                else driver=new HumanoidLocomotionDriver(rig,gait==null?GaitSettings.Neutral:gait.Capture(),Input(Vector3.zero,0),fixtures.Limits.Capture(),supportQuery,null,activeSupport?(SurfaceContactPolicy?)activeSurface:null);
                if(!activeNew&&activeSupport&&activeSurface.AllowsIndependentPlanes)
                {
                    // Place a newly created actor in its verified support pose before any view is shown.
                    // This spawn placement is recorded separately from subsequent simulation-frame jumps.
                    var initialHip=rig[BoneRole.Hips].position;
                    LastResult=driver.Step(Input(Vector3.zero,0),.02f);
                    InitialPlacementRelativeHipChange=Vector3.Distance(initialHip,rig[BoneRole.Hips].position)/rig.Height;
                    if(LastResult.Failed)throw new InvalidOperationException("Initial surface pose: "+LastResult.Reason);
                }
                capsule=actor.AddComponent<CharacterController>();capsule.enabled=false;
                capsule.height=rig.Height*1.1f;capsule.radius=rig.Height*.15f;capsule.center=Vector3.up*capsule.height*.5f;
                capsule.skinWidth=rig.Height*.005f;capsule.minMoveDistance=0;capsule.stepOffset=rig.Height*.1f;capsule.enabled=true;
                motor=actor.AddComponent<LabCharacterMotor>();
                if(activeNew&&activeSupport)
                {
                    surfaceFrames=new PhysicsSupportFrameResolver(SurfaceOwner);
                    surfaceBatch=new UHPASurfaceQueryBatch(actor.scene.GetPhysicsScene(),2,resolver:surfaceFrames);
                    surfaceOwner=surfaceBatch.RegisterOwner(actor.GetComponentsInChildren<Collider>(true));
                }
                Bounds rendered;UHPA.Diagnostics.RigGeometry.TryMeasureWorldBounds(actor.transform,out rendered);visibleHeight=Mathf.Max(rig.Height,rendered.size.y);
                var head=fixture.Profile.Bones.First(b=>b.Role==BoneRole.Head);
                var center=rig[BoneRole.Head].TransformPoint(head.PhysicsCenter);
                float radius=head.PhysicsRadius*rig[BoneRole.Head].lossyScale.x;
                eyeHeight=Mathf.Max(rig.Height*.88f,center.y-spawn.y+radius*.1f);
                eyeForward=Mathf.Max(0,center.z-spawn.z)+radius*1.05f;
                views=new GameObject("UHPA Healthy independent views");
                first=new GameObject("UHPA stable first person").AddComponent<Camera>();first.transform.SetParent(views.transform);
                observer=new GameObject("UHPA gait observer").AddComponent<Camera>();observer.transform.SetParent(views.transform);
                first.depth=11;observer.depth=10;first.fieldOfView=75;observer.fieldOfView=55;
                foreach(var camera in new[]{first,observer}) {camera.nearClipPlane=rig.Height*.01f;camera.farClipPlane=100;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.05f,.06f,.08f);}
                previousCamera=Camera.main;if(previousCamera!=null){previousCameraEnabled=previousCamera.enabled;previousCamera.enabled=false;}
                anchor=views.AddComponent<LabStableViewAnchor>();
                elapsed=captureClock=0;frame=0;complete=false;LastFailure=null;
                if(record){capture=views.AddComponent<LabDualViewCapture>();capture.Begin(first,observer,"output/uhpa/captures/healthy-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+"-"+fixture.Name+"-"+routeIndex);}
                status=activeRoute==2?"1 с покоя → короткий шаг → остановка посреди переноса стопы.":"1 с покоя → 4 с маршрута → 3 с остановки. Камера независима от костей головы.";
                if(activeNew) FeedGait(default,0);
                RefreshViews(0);
            }
            catch(Exception e){StopRun();LastFailure=e.Message;status="Ошибка: "+e.Message;}
        }
        private HumanoidMotionInput Input(Vector3 velocity,float yaw,SupportTransport transport=default) => new HumanoidMotionInput(new Pose(rig.Root.position,rig.Root.rotation),velocity,yaw,activeSupport?groundPose:new Pose(new Vector3(spawn.x,0,spawn.z),Quaternion.identity),Vector3.up,new BodyState(LimbAvailability.All,HandMask.None,0),activeRoute==3,transport);
        public void Tick(float dt)
        {
            if(!Running||dt==0) return;
            if(float.IsNaN(dt)||float.IsInfinity(dt)||dt<0)throw new ArgumentOutOfRangeException(nameof(dt));
            elapsed+=dt;bool moving=elapsed>=1&&elapsed<(activeRoute==2?1.37f:5f);
            var direction=activeRoute==4?Vector3.back:activeRoute==5?Vector3.right:Vector3.forward;
            var desired=moving&&activeRoute!=0&&activeRoute!=6?direction*RouteSpeed(activeRoute==3):Vector3.zero;
            float yaw=moving&&activeRoute==6?45:0;
            if(activeSupport){TickSupported(desired,yaw,dt);return;}
            bool running=activeRoute==3;
            if(activeRoute==7)
            {
                var command=FreeCommand(dt,out running);
                desired=command.DesiredVelocity;yaw=command.YawRate;
            }
            var motion=motor.Step(new LabMotionCommand(desired,yaw),dt);
            if(activeNew) FeedGait(motion,dt,running);
            else LastResult=driver.Step(Input(motion.Velocity,motion.YawRate),dt);
            if(LastResult.Failed){LastFailure=LastResult.Reason;complete=true;status="Остановлено: "+LastFailure;capture?.Stop();}
            else if(activeRoute!=7&&elapsed>=8){complete=true;status="Завершено. Шагов: "+StepCount+". Оцени естественность движения вручную.";capture?.Stop();}
        }
        private LabMotionCommand FreeCommand(float dt,out bool running)
        {
            running=false;
            var keyboard=Keyboard.current;
            if(keyboard==null)return new LabMotionCommand(Vector3.zero,0);
            running=keyboard.leftShiftKey.isPressed||keyboard.rightShiftKey.isPressed;
            float x=(keyboard.dKey.isPressed?1:0)-(keyboard.aKey.isPressed?1:0);
            float z=(keyboard.wKey.isPressed?1:0)-(keyboard.sKey.isPressed?1:0);
            float yaw=((keyboard.eKey.isPressed?1:0)-(keyboard.qKey.isPressed?1:0))*turnDegreesPerSecond;
            if(Mouse.current!=null&&dt>0)yaw+=Mouse.current.delta.ReadValue().x*mouseTurnSensitivity/dt;
            if(keyboard.spaceKey.isPressed)return new LabMotionCommand(Vector3.zero,0);
            var direction=Vector3.ClampMagnitude(new Vector3(x,0,z),1);
            return new LabMotionCommand(actor.transform.rotation*direction*RouteSpeed(running),yaw);
        }
        private void FeedGait(in LabMotionSample motion,float dt,bool running=false)
        {
            var input=new UHPAGaitInput
            {
                RootPosition=rig.Root.position,RootRotation=rig.Root.rotation,
                ActualVelocity=motion.Velocity,YawRate=math.radians(motion.YawRate),
                GroundPoint=motion.GroundPoint,GroundNormal=motion.GroundNormal.sqrMagnitude>.5f?(float3)motion.GroundNormal:new float3(0,1,0),
                Running=(byte)(running?1:0),HasGroundedSample=1,Grounded=(byte)(motion.Grounded?1:0),
                SupportRotation=quaternion.identity,SupportDeltaRotation=quaternion.identity,DeltaTime=dt
            };
            if(activeSupport)
            {
                UnityEngine.Physics.SyncTransforms();
                surfaceBatch.Clear();
                var state=gaitSource.State;
                int left=surfaceBatch.Add(surfaceOwner,FootProbe(state.LeftFoot,true,state.Initialized!=0));
                int right=surfaceBatch.Add(surfaceOwner,FootProbe(state.RightFoot,false,state.Initialized!=0));
                surfaceBatch.Schedule();
                surfaceBatch.Complete();
                var l=surfaceBatch.GetResult(left);
                var r=surfaceBatch.GetResult(right);
                if(!l.Succeeded||!r.Succeeded)throw new InvalidOperationException("Foot surface: "+l.Failure+" / "+r.Failure);
                if(l.Hit.Frame.Id!=r.Hit.Frame.Id||l.Hit.Frame.Revision!=r.Hit.Frame.Revision)
                    throw new InvalidOperationException("Terrain lab requires one rigid support for both feet.");
                input.LeftGroundHit=new UHPAGroundHit {Point=l.Hit.Point,Normal=l.Hit.Normal,Valid=1};
                input.RightGroundHit=new UHPAGroundHit {Point=r.Hit.Point,Normal=r.Hit.Normal,Valid=1};
                var support=l.Hit.Frame;
                input.GroundPoint=groundPose.position;
                input.GroundNormal=groundPose.rotation*Vector3.up;
                input.SupportId=support.Id;input.SupportRevision=support.Revision;
                input.SupportPosition=support.Pose.position;input.SupportRotation=support.Pose.rotation;
                input.HasSupportTransport=(byte)(LastTransport.HasData?1:0);
                input.SupportDeltaPosition=LastTransport.Delta.position;input.SupportDeltaRotation=LastTransport.Delta.rotation;
                input.SupportVelocity=LastTransport.Velocity;input.SupportYawRate=math.radians(LastTransport.YawRate);
                input.Grounded=1;
            }
            gaitSource.SetInput(input);
            character.Tick(dt);
            if(ManualStepping)character.Graph.Evaluate(dt);
        }
        private static Transform SurfaceOwner(Collider collider)
        {
            var marker=collider.GetComponentInParent<LabSurfaceIdentity>();
            return marker!=null?marker.transform:collider.transform;
        }
        private SupportProbeRequest FootProbe(in UHPAFootGaitState foot,bool left,bool initialized)
        {
            var limb=left?character.RigData.Body.LeftLeg:character.RigData.Body.RightLeg;
            Vector3 point;
            if(!initialized)point=rig.Root.position+rig.Root.rotation*(Vector3)limb.ContactReference;
            else
            {
                // State belongs to the previous sample; query the transported material point.
                point=(Vector3)(foot.Planted!=0?foot.ContactPosition:foot.LandingTarget);
                point=LastTransport.Delta.position+LastTransport.Delta.rotation*point;
            }
            float h=rig.Height;
            return new SupportProbeRequest(point+Vector3.up*h*.5f,point,rig.Root.rotation,
                Vector3.zero,Vector3.up,h*.5f,h*.6f,0,h*1.2f,activeSurface.MaxNormalTiltDegrees);
        }
        public void BeginCapture(string path)
        {
            if(!Running)throw new InvalidOperationException("Start a run before recording.");
            if(capture==null)capture=views.AddComponent<LabDualViewCapture>();
            capture.Begin(first,observer,path);
        }
        public void CaptureFrame(int index,float seconds) => capture.Capture(index,seconds);
        private SupportProbeResult ProbeRoot()
        {
            var p=actor.transform.position;float h=rig.Height;
            var request=new SupportProbeRequest(p+Vector3.up*h*.5f,p,new Pose(Vector3.zero,actor.transform.rotation).rotation,Vector3.zero,Vector3.up,h*.5f,h*.6f,0,h*1.2f,activeSurface.MaxNormalTiltDegrees);
            var result=supportQuery.Probe(request);
            if(!result.Succeeded)throw new InvalidOperationException("Root surface: "+result.Failure);
            return result;
        }
        private void TickSupported(Vector3 desired,float yaw,float dt)
        {
            var oldRoot=new Pose(actor.transform.position,actor.transform.rotation);
            var oldVisual=new Pose(rig.Root.position,rig.Root.rotation);
            var oldPlatform=PlatformPose;var oldGround=groundPose;LastTransport=default;
            try
            {
                if(activePlatform==null)throw new InvalidOperationException("Platform was removed.");
                if(activeDrive&&!activeSlope)
                {
                    float travel=activePlatformMode==1||activePlatformMode==3?rig.Height*.1f*Mathf.Sin(elapsed*Mathf.PI/6):0;
                    float angle=activePlatformMode==2||activePlatformMode==3?20*Mathf.Sin(elapsed*Mathf.PI/12):0;
                    activePlatform.SetPositionAndRotation(originalPlatform.position+originalPlatform.rotation*Vector3.right*travel,originalPlatform.rotation*Quaternion.Euler(0,angle,0));
                }
                UnityEngine.Physics.SyncTransforms();
                var resolved=rootSupport.Resolve(supportQuery,dt);
                if(!resolved.Succeeded)throw new InvalidOperationException("Root carry: "+resolved.Failure);
                var mapping=new SupportTransport(resolved.SupportDelta,Vector3.zero,0);
                var target=mapping.Apply(oldRoot);
                capsule.Move(target.position-oldRoot.position);
                actor.transform.rotation=target.rotation;
                if(Vector3.Distance(actor.transform.position,target.position)>rig.Height*.001f)throw new InvalidOperationException("Controller carry was blocked.");
                var carriedVisual=new Pose(rig.Root.position,rig.Root.rotation);
                float carrierYaw=Vector3.SignedAngle(oldVisual.rotation*Vector3.forward,carriedVisual.rotation*Vector3.forward,Vector3.up)/dt;
                LastTransport=new SupportTransport(resolved.SupportDelta,(carriedVisual.position-oldVisual.position)/dt,carrierYaw);
                motor.Step(new LabMotionCommand(actor.transform.rotation*desired,yaw),dt);
                var contact=ProbeRoot();groundPose=contact.ContactPose;
                if(!rootSupport.TryRebind(contact.Hit.Frame,contact.ContactPose,contact.Hit.Normal,out var failure))throw new InvalidOperationException("Root replant: "+failure);
                float actualYaw=Vector3.SignedAngle(oldVisual.rotation*Vector3.forward,rig.Root.rotation*Vector3.forward,Vector3.up)/dt;
                if(activeNew)
                    FeedGait(new LabMotionSample(rig.Root.position,(rig.Root.position-oldVisual.position)/dt,Vector3.zero,true,null,groundPose.position,groundPose.rotation*Vector3.up,actualYaw),dt,activeRoute==3);
                else LastResult=driver.Step(Input((rig.Root.position-oldVisual.position)/dt,actualYaw,LastTransport),dt);
                if(LastResult.Failed)throw new InvalidOperationException(LastResult.Reason);
                anchor.ApplyTransport(LastTransport);
                if(elapsed>=8){complete=true;status="Завершено на платформе. Шагов: "+StepCount;capture?.Stop();}
            }
            catch(Exception e)
            {
                capsule.enabled=false;actor.transform.SetPositionAndRotation(oldRoot.position,oldRoot.rotation);capsule.enabled=true;motor.ResetMotion();
                if(activeDrive&&activePlatform!=null)activePlatform.SetPositionAndRotation(oldPlatform.position,oldPlatform.rotation);
                UnityEngine.Physics.SyncTransforms();groundPose=oldGround;LastTransport=default;LastFailure=e.Message;complete=true;status="Остановлено: "+LastFailure;capture?.Stop();
            }
        }
        private void FixedUpdate(){if(!ManualStepping&&!activeNew)Tick(Time.fixedDeltaTime);}
        private void Update(){if(!ManualStepping&&activeNew)Tick(Time.deltaTime);}
        private void LateUpdate()
        {
            if(actor==null) return;RefreshViews(Time.deltaTime);
            if(!ManualStepping&&capture!=null&&capture.Running){captureClock+=Time.deltaTime;if(captureClock>=.1f){captureClock%=.1f;capture.Capture(frame++,elapsed);}}
        }
        public void RefreshViews(float dt)
        {
            if(actor==null)return;
            float reserved=Mathf.Min(.45f,(activeSupport?295f:315f)/Mathf.Max(1,Screen.height));
            observer.rect=new Rect(0,0,.5f,1-reserved);first.rect=new Rect(.5f,0,.5f,1-reserved);
            var ground=new Vector3(actor.transform.position.x,activeSupport?groundPose.position.y:0,actor.transform.position.z);
            var pose=anchor.Evaluate(new LabBodyViewState(ground,actor.transform.rotation,TransitionMode.Normal,eyeHeight/.88f,eyeForward),dt);
            first.transform.SetPositionAndRotation(pose.position,pose.rotation);
            var focus=ground+Vector3.up*visibleHeight*.5f;
            observer.transform.position=focus+new Vector3(-1,.45f,1.6f)*visibleHeight;
            observer.transform.LookAt(focus);
        }
        public void StopRun()
        {
            capture?.Stop();driver?.Dispose();driver=null;
            if(character!=null)character.enabled=false;
            character=null;gaitSource=null;
            surfaceBatch?.Dispose();surfaceBatch=null;surfaceFrames?.Dispose();surfaceFrames=null;
            supportQuery?.Dispose();supportQuery=null;rootSupport=null;
            if(hasOriginalPlatformPose&&activeSupport&&activeDrive&&activePlatform!=null)activePlatform.SetPositionAndRotation(originalPlatform.position,originalPlatform.rotation);
            activeSupport=activeSlope=hasOriginalPlatformPose=false;activePlatform=null;capsule=null;LastTransport=default;
            if(previousCamera!=null) previousCamera.enabled=previousCameraEnabled;
            if(actor!=null) {actor.SetActive(false);Destroy(actor);}if(views!=null){views.SetActive(false);Destroy(views);}
            actor=views=null;rig=null;motor=null;capture=null;anchor=null;first=observer=previousCamera=null;
        }
        private void OnDisable(){StopRun();}
        private void OnGUI()
        {
            GUILayout.BeginArea(new Rect(12,8,Screen.width-24,useSurfaceQueries?285:305),GUI.skin.box);
            GUILayout.Label(slopeClinic?"UHPA · НЕПРЕРЫВНЫЙ СКЛОН · статическая площадка, исходные модели сохранены":"UHPA · ЗДОРОВОЕ ПЕРЕДВИЖЕНИЕ · лаборатория, исходные модели сохранены");
            if(fixtures!=null) bodyIndex=GUILayout.Toolbar(bodyIndex,fixtures.Fixtures.Select(f=>f.Name).ToArray());
            newPipeline=GUILayout.Toolbar(newPipeline?1:0,new[]{"Конвейер: старый","Конвейер: новый"})==1;
            if(!useSurfaceQueries)
            {
                routeIndex=GUILayout.Toolbar(routeIndex,routes);
            }
            else routeIndex=GUILayout.Toolbar(Mathf.Min(routeIndex,6),routes.Take(7).ToArray());if(slopeClinic)slopeIndex=GUILayout.Toolbar(slopeIndex,new[]{"−8°","−5°","+5°","+8°"});else if(useSurfaceQueries)platformMode=GUILayout.Toolbar(platformMode,new[]{"Платформа стоит","Перенос","Поворот","Перенос + поворот"});record=GUILayout.Toggle(record,"Записывать оба вида в PNG (10 кадров/с, замедляет просмотр)");
            GUILayout.BeginHorizontal();if(GUILayout.Button("Начать / повторить"))StartRun();if(GUILayout.Button("Убрать тестовое тело"))StopRun();GUILayout.EndHorizontal();
            GUILayout.Label(status);GUILayout.Label("Слева: наблюдатель · справа: взгляд персонажа · шагов "+StepCount+" · время "+elapsed.ToString("F1")+" с");
            GUILayout.Label("Ошибка длины "+LastResult.MaxSegmentError.ToString("F5")+" · контакта "+LastResult.MaxContactError.ToString("F5")+" · опоры "+LastResult.MaxSupportPenetration.ToString("F5")+" (доли длины/роста)");
            if(!useSurfaceQueries)
            {
                if(routeIndex==7)GUILayout.Label("WASD — движение по направлению персонажа/первого вида · Shift — бег · Q/E или мышь X — поворот · Space — стоп");
                if(gaitSource!=null)
                {
                    var state=gaitSource.State;var output=gaitSource.Output;
                    string mode=output.Mode==UHPAGaitMode.Run?"бег":output.Mode==UHPAGaitMode.Walk?"ходьба":"покой";
                    GUILayout.Label("Режим: "+mode+" · Fr "+state.Froude.ToString("F3")+" · stride "+state.Stride.ToString("F3")+" м · cadence "+state.Frequency.ToString("F2")+" Гц · шаги L/R "+output.LeftStepCount+"/"+output.RightStepCount);
                    GUILayout.Label("NonFiniteInputCount: "+character.Diagnostics.NonFiniteInputCount+" · gait "+output.NonFiniteInputCount+" · resets "+output.ResetCount);
                }
            }
            GUILayout.EndArea();
        }
    }
}
