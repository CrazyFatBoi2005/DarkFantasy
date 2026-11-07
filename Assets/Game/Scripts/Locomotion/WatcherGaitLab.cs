using UHPA.Animation;
using UHPA.Gait;
using Unity.Mathematics;
using UnityEngine;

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
        [Header("Live character controls")]
        [SerializeField] private WatcherGaitStyle style=WatcherGaitStyle.Default;
        private WatcherStyleMotionSource motion;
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
            skull.ResetMotion();
            character.AutomaticUpdate=false;character.Graph.SetManualUpdate(true);
            motion=new WatcherStyleMotionSource(character.RigData,style);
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
            view.transform.position=focus+character.transform.rotation*Quaternion.Euler(8,cameraAngle,0)*Vector3.forward*3.6f;
            view.transform.LookAt(focus);
        }
        private void Step(float dt)
        {
            angle=Mathf.Repeat(angle+speed/Mathf.Max(1.5f,radius)*dt,Mathf.PI*2);
            Vector3 root=new Vector3(Mathf.Sin(angle)*radius,0,Mathf.Cos(angle)*radius);
            Vector3 tangent=new Vector3(Mathf.Cos(angle),0,-Mathf.Sin(angle));
            character.transform.SetPositionAndRotation(root,Quaternion.LookRotation(tangent));
            motion.SetInput(new UHPAGaitInput {
                RootPosition=root,RootRotation=character.transform.rotation,ActualVelocity=tangent*speed,
                YawRate=speed/radius,GroundPoint=root,GroundNormal=new float3(0,1,0),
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
            if(GUILayout.Button("Спереди"))cameraAngle=0;
            if(GUILayout.Button("Сбоку"))cameraAngle=90;
            if(GUILayout.Button("¾"))cameraAngle=25;
            GUILayout.EndHorizontal();
            speed=Slider("Скорость, м/с",speed,0,2.5f);
            playback=Slider("Время / замедление",playback,.1f,1.5f);
            scroll=GUILayout.BeginScrollView(scroll);
            bool changed=GUI.changed;GUI.changed=false;
            style.stride=Slider("Длина шага",style.stride,.65f,1.25f);
            style.lift=Slider("Подъём стопы",style.lift,.015f,.18f);
            style.contact=Slider("Время на опоре",style.contact,.5f,.8f);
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
            GUILayout.Label("Пустые руки · ровный пол · UHPA + профиль");
            GUILayout.EndArea();GUI.matrix=old;
        }
        private static float Slider(string title,float value,float min,float max)
        {
            GUILayout.Label(title+"   "+value.ToString("0.000"));
            return GUILayout.HorizontalSlider(value,min,max);
        }
    }
}
