using UHPA.Animation;
using UHPA.Gait;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DarkFantasy.Locomotion
{
    [DefaultExecutionOrder(50)]
    public sealed class WatcherGaitLab : MonoBehaviour
    {
        [Header("Scene")]
        [SerializeField] private UHPACharacter character;
        [SerializeField] private WatcherFloatingSkull skull;
        [SerializeField] private Camera view;
        [SerializeField] private WatcherGaitProfile profile;
        [Header("Ground contact")]
        [SerializeField] private LayerMask groundMask = ~0;
        [SerializeField, Min(.1f)] private float probeHeight = .65f;
        [SerializeField, Min(.2f)] private float probeDistance = 1.8f;
        [Header("Playback")]
        [SerializeField, Range(0,2.5f)] private float speed=1;
        [SerializeField, Range(.1f,1.5f)] private float playback=1;
        [SerializeField, Range(1.5f,5)] private float radius=2.5f;
        [SerializeField] private bool paused;
        [Header("Preview camera")]
        [SerializeField] private bool firstPerson;
        [SerializeField, Range(45,100)] private float firstPersonFov=70;
        [SerializeField, Range(.02f,.2f)] private float stairHeightResponse=.16f;
        private float lookPitch,lookYaw,originalFov,cameraHeight,cameraHeightVelocity;
        private bool cameraHeightReady;
        [SerializeField, Range(.05f,.4f)] private float eyeHeightResponse=.18f;
        private int originalCameraMask,headLayer=-1;
        private Transform[] headParts;
        private int[] headLayers;
        public bool FirstPerson => firstPerson;
        public void SetFirstPerson(bool value) {firstPerson=value;lookPitch=lookYaw=0;cameraHeightReady=false;}
        [Header("Live character controls")]
        [SerializeField] private WatcherGaitStyle style=WatcherGaitStyle.Default;
        private WatcherStyleMotionSource motion;
        private WatcherGroundProbe terrainProbe;
        private GameObject course;
        private int terrainMode;
        private float routeDistance, rootHeight, heightVelocity,turnElapsed=-1;
        private int routeDirection=1;
        [SerializeField, Range(.3f,2)] private float turnaroundSeconds=.8f;
        public void SetTerrain(int mode)
        {
            terrainMode=Mathf.Clamp(mode,0,2); routeDistance=0;rootHeight=0;heightVelocity=0;routeDirection=1;turnElapsed=-1;
            if(course) {course.SetActive(false);Destroy(course);}
            if(terrainMode==0)return;
            cameraAngle=90;
            course=new GameObject("Watcher temporary terrain course");
            if(terrainMode==1)
            {
                var ramp=GameObject.CreatePrimitive(PrimitiveType.Cube);
                ramp.name="15 degree slope";ramp.transform.SetParent(course.transform);
                ramp.transform.localScale=new Vector3(3,.2f,6);
                ramp.transform.rotation=Quaternion.Euler(-15,0,0);
                ramp.transform.position=new Vector3(0,.7f,0);
            }
            else for(int i=0;i<6;i++)
            {
                var step=GameObject.CreatePrimitive(PrimitiveType.Cube);
                step.name="Step "+(i+1);step.transform.SetParent(course.transform);
                float h=(i+1)*.15f;
                step.transform.localScale=new Vector3(3,h,.55f);
                step.transform.position=new Vector3(0,h*.5f,-1.65f+(i+.5f)*.55f);
            }
            if(terrainMode==2)
            {
                var landing=GameObject.CreatePrimitive(PrimitiveType.Cube);
                landing.name="Upper landing";landing.transform.SetParent(course.transform);
                landing.transform.localScale=new Vector3(3,.9f,2);
                landing.transform.position=new Vector3(0,.45f,2.65f);
            }
            Physics.SyncTransforms();
        }
        private void OnDestroy()
        {
            if(course)Destroy(course);
            if(headParts!=null)for(int i=0;i<headParts.Length;i++)if(headParts[i])headParts[i].gameObject.layer=headLayers[i];
            if(view){view.cullingMask=originalCameraMask;view.fieldOfView=originalFov;}
        }

        private float angle, cameraAngle=25;
        private bool dirty=true;
        private Vector2 scroll;
        private string feedback="Изменения — черновик. Сохраните перед выходом из Play.";
        public float Phase => motion!=null?motion.Phase:0;
        public int Evaluations => character!=null?character.Diagnostics.EvaluationCount:0;
        public WatcherGaitStyle CurrentStyle => style;
        public void Configure(UHPACharacter body,WatcherFloatingSkull head,Camera camera,WatcherGaitProfile source)
        {character=body;skull=head;view=camera;profile=source;LoadProfile();}
        public void SetStyle(WatcherGaitStyle value) {style=WatcherGaitStyle.Sanitize(value);dirty=true;}
        public void LoadProfile() {SetStyle(profile?profile.Style:WatcherGaitStyle.Default);feedback="Загружен сохранённый профиль";}
        public void SaveProfile()
        {
            if(!profile)return;
#if UNITY_EDITOR
            UnityEditor.Undo.RecordObject(profile,"Save Watcher gait");
#endif
            profile.SetStyle(style);
#if UNITY_EDITOR
            UnityEditor.EditorUtility.SetDirty(profile);
            UnityEditor.AssetDatabase.SaveAssets();
#endif
            feedback="Сохранено. Настройки останутся после Stop.";
        }
        private void OnValidate() {style=WatcherGaitStyle.Sanitize(style);dirty=true;}
        private void Start()
        {
            if(!character || character.Graph==null) {Debug.LogError("[DarkFantasy] Motion lab has no live UHPA graph.",this);enabled=false;return;}
            LoadProfile();
            originalFov=view.fieldOfView;originalCameraMask=view.cullingMask;
            headLayer=LayerMask.NameToLayer("OwnerSkull");
            if(skull.SkullRenderer && headLayer>=0)
            {
                headParts=skull.SkullRenderer.GetComponentsInChildren<Transform>(true);headLayers=new int[headParts.Length];
                for(int i=0;i<headParts.Length;i++){headLayers[i]=headParts[i].gameObject.layer;headParts[i].gameObject.layer=headLayer;}
            }
            skull.ResetMotion();
            character.AutomaticUpdate=false;character.Graph.SetManualUpdate(true);
            motion=new WatcherStyleMotionSource(character.RigData,style);
            terrainProbe=new WatcherGroundProbe(character.transform,groundMask,2.5f,5);
            motion.GroundProbe=new WatcherGroundProbe(character.transform,groundMask,probeHeight,probeDistance);character.SetMotionSource(motion);
            Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
        }
        private void LateUpdate()
        {
            if(motion==null || character.Graph==null)return;
            if(dirty) {motion.SetStyle(style);skull.SetMotion(style.headLag,style.headTravel);dirty=false;}
            float remaining=paused?0:Mathf.Min(Time.deltaTime,.1f)*playback;
            do {float dt=Mathf.Min(remaining,1f/60);Step(dt);remaining-=dt;} while(remaining>0);
            var focus=character.transform.position+Vector3.up*.85f;
            view.rect=new Rect(.34f,0,.66f,1);
            view.cullingMask=firstPerson && headLayer>=0?originalCameraMask&~(1<<headLayer):originalCameraMask;
            view.fieldOfView=firstPerson?firstPersonFov:originalFov;
            if(firstPerson)
            {
                var mouse=Mouse.current;
                if(mouse!=null && mouse.rightButton.isPressed && mouse.position.ReadValue().x>Screen.width*.34f)
                {
                    var delta=mouse.delta.ReadValue();lookYaw=Mathf.Clamp(lookYaw+delta.x*.15f,-100,100);
                    lookPitch=Mathf.Clamp(lookPitch-delta.y*.15f,-70,80);
                }
                var eye=skull.SkullRenderer?skull.SkullRenderer.bounds.center:character.transform.position+Vector3.up*1.65f;
                if(!cameraHeightReady){cameraHeight=eye.y;cameraHeightVelocity=0;cameraHeightReady=true;}
                else if(!paused && Time.deltaTime>0)cameraHeight=Mathf.SmoothDamp(cameraHeight,eye.y,ref cameraHeightVelocity,
                    eyeHeightResponse,Mathf.Infinity,Time.deltaTime*playback);
                eye.y=cameraHeight;
                view.transform.position=eye+character.transform.forward*.06f;
                view.transform.rotation=character.transform.rotation*Quaternion.Euler(lookPitch,lookYaw,0);
            }
            else
            {
                view.transform.position=focus+character.transform.rotation*Quaternion.Euler(8,cameraAngle,0)*Vector3.forward*3.6f;
                view.transform.LookAt(focus);
            }
        }
        private void Step(float dt)
        {
            angle=Mathf.Repeat(angle+speed/Mathf.Max(1.5f,radius)*dt,Mathf.PI*2);
            Vector3 root=new Vector3(Mathf.Sin(angle)*radius,0,Mathf.Cos(angle)*radius);
            Vector3 tangent=new Vector3(Mathf.Cos(angle),0,-Mathf.Sin(angle));
            float yaw=speed/radius;
            Vector3 normal=Vector3.up;
            Vector3 velocity=tangent*speed;
            if(terrainMode!=0)
            {
                float heading=routeDirection>0?0:180;
                float routeSpeed=speed;
                if(turnElapsed>=0)
                {
                    turnElapsed+=dt;routeSpeed=0;
                    heading+=Mathf.SmoothStep(0,180,Mathf.Clamp01(turnElapsed/turnaroundSeconds));
                    if(turnElapsed>=turnaroundSeconds){routeDirection=-routeDirection;turnElapsed=-1;}
                }
                else
                {
                    routeDistance+=routeDirection*speed*dt;
                    if(routeDistance>=5.4f || routeDistance<0){routeDistance=Mathf.Clamp(routeDistance,0,5.4f);turnElapsed=0;routeSpeed=0;}
                }
                float direction=routeDirection;
                float z=-2.7f+routeDistance;
                var turn=Quaternion.Euler(0,heading,0);
                yaw=dt>0?Mathf.DeltaAngle(character.transform.eulerAngles.y,heading)*Mathf.Deg2Rad/dt:0;
                var hit=terrainProbe.Sample(new Vector3(0,0,z));
                float target=hit.Valid!=0?hit.Point.y:0;
                if(dt>0)rootHeight=Mathf.SmoothDamp(rootHeight,target,ref heightVelocity,stairHeightResponse,Mathf.Infinity,dt);
                root=new Vector3(0,rootHeight,z);tangent=turn*Vector3.forward;
                velocity=Vector3.forward*(direction*routeSpeed)+Vector3.up*heightVelocity;
                normal=hit.Valid!=0?(Vector3)hit.Normal:Vector3.up;
            }
            character.transform.SetPositionAndRotation(root,Quaternion.LookRotation(tangent));
            motion.SetInput(new UHPAGaitInput {
                RootPosition=root,RootRotation=character.transform.rotation,ActualVelocity=velocity,
                YawRate=yaw,GroundPoint=root,GroundNormal=normal,
                SupportRotation=quaternion.identity,SupportDeltaRotation=quaternion.identity,
                HasGroundedSample=1,Grounded=1,Running=(byte)(speed>1.6f?1:0)});
            character.Tick(dt);character.Graph.Evaluate(dt);
            skull.EvaluateMotion(dt);
        }
        private void OnGUI()
        {
            float scale=Mathf.Max(.5f,Mathf.Min(Screen.width/1100f,Screen.height/820f));
            var old=GUI.matrix;GUI.matrix=Matrix4x4.Scale(Vector3.one*scale);
            float height=Screen.height/scale;
            var oldColor=GUI.color;GUI.color=new Color(.09f,.115f,.10f);
            GUI.DrawTexture(new Rect(0,0,Screen.width*.34f/scale,height),Texture2D.whiteTexture);
            GUI.color=oldColor;
            GUILayout.BeginArea(new Rect(12,12,Screen.width*.34f/scale-24,height-24),GUI.skin.box);
            GUILayout.Label("WATCHER / МАСТЕРСКАЯ ПОХОДКИ");
            GUILayout.Label("Play → меняйте ползунки или Inspector");
            GUILayout.BeginHorizontal();
            if(GUILayout.Button(paused?"Продолжить":"Пауза"))paused=!paused;
            if(GUILayout.Button("Спереди")){SetFirstPerson(false);cameraAngle=0;}
            if(GUILayout.Button("Сбоку")){SetFirstPerson(false);cameraAngle=90;}
            if(GUILayout.Button("¾")){SetFirstPerson(false);cameraAngle=25;}
            GUILayout.EndHorizontal();
            if(GUILayout.Button(firstPerson?"От первого лица ✓":"От первого лица"))SetFirstPerson(!firstPerson);
            if(firstPerson)GUILayout.Label("Зажми ПКМ над сценой, чтобы осмотреться");
            GUILayout.BeginHorizontal();
            if(GUILayout.Button("Ровный пол"))SetTerrain(0);
            if(GUILayout.Button("Уклон 15°"))SetTerrain(1);
            if(GUILayout.Button("Ступени 15 см"))SetTerrain(2);
            GUILayout.EndHorizontal();
            speed=Slider("Скорость, м/с",speed,0,2.5f);
            playback=Slider("Время / замедление",playback,.1f,1.5f);
            scroll=GUILayout.BeginScrollView(scroll);
            bool changed=GUI.changed;GUI.changed=false;
            style.stride=Slider("Длина шага",style.stride,.65f,1.25f);
            style.lift=Slider("Подъём стопы",style.lift,.015f,.18f);
            style.contact=Slider("Время на опоре",style.contact,.5f,.8f);
            style.heelRollEnd=Slider("Длительность переката пятки",style.heelRollEnd,.01f,.4f);
            style.toeRollStart=Slider("Начало подъёма носка",style.toeRollStart,.5f,.99f);
            style.kneeExtensionSpeed=Slider("Скорость распрямления колена, °/с",style.kneeExtensionSpeed,120,720);
            style.bob=Slider("Пружинистость корпуса",style.bob,0,.06f);
            style.sway=Slider("Перенос веса",style.sway,0,.4f);
            style.twist=Slider("Разворот таза, °",style.twist,0,12);
            style.lean=Slider("Наклон вперёд, °",style.lean,0,15);
            style.arms=Slider("Размах рук, °",style.arms,0,45);
            style.elbow=Slider("Сгиб локтя, °",style.elbow,5,65);
            style.asymmetry=Slider("Асимметрия рук",style.asymmetry,-.3f,.3f);
            style.shoulderTilt=Slider("Перекос плеч, °",style.shoulderTilt,-8,8);
            style.headLag=Slider("Инерция головы, с",style.headLag,.04f,.4f);
            style.headTravel=Slider("Отставание головы, м",style.headTravel,0,.15f);
            if(GUI.changed)dirty=true;
            GUI.changed|=changed;
            GUILayout.EndScrollView();
            if(GUILayout.Button("СОХРАНИТЬ ПРОФИЛЬ ДЛЯ ИГРЫ",GUILayout.Height(32)))SaveProfile();
            if(GUILayout.Button("Вернуть сохранённое"))LoadProfile();
            GUILayout.Label(feedback);
            GUILayout.Label("Пустые руки · тест поверхности · UHPA + профиль");
            GUILayout.EndArea();GUI.matrix=old;
        }
        private static float Slider(string title,float value,float min,float max)
        {
            GUILayout.Label(title+"   "+value.ToString("0.000"));
            return GUILayout.HorizontalSlider(value,min,max);
        }
    }
}
