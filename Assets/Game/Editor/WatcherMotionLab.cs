using System;
using System.IO;
using DarkFantasy.Locomotion;
using UHPA.Anatomy;
using UHPA.Animation;
using UHPA.Baked;
using UHPA.Gait;
using UHPA.Locomotion;
using Unity.Mathematics;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    // File mailbox only: the browser cannot submit C# or arbitrary editor commands.
    [InitializeOnLoad]
    public static class WatcherMotionLab
    {
        public const string ProfilePath="Assets/Game/Art/Watcher/WatcherGait.asset";
        private const string Folder="Library/WatcherMotionLab";
        [Serializable] private sealed class Request
        {
            public long revision;
            public string action;
            public WatcherGaitStyle style=WatcherGaitStyle.Default;
            public float speed=1, playback=1, azimuth=25, elevation=8, zoom=3.3f;
            public bool paused;
        }
        [Serializable] private sealed class Status
        {
            public bool active;
            public long revision, savedRevision;
            public string message;
            public WatcherGaitStyle style, savedStyle;
            public float phase;
            public int evaluations, invalidInputs;
        }
        private static Scene scene;
        private static GameObject model;
        private static Camera camera;
        private static Light key, fill;
        private static RenderTexture target;
        private static Texture2D pixels;
        private static Material surface, floorMaterial;
        private static UHPAAnimationGraph graph;
        private static UHPARigData rig;
        private static WatcherStyleMotionSource motion;
        private static WatcherFloatingSkull skull;
        private static Transform floor;
        private static Request request=new Request();
        private static long revision=-1, savedRevision=-1;
        private static double lastTime, nextPoll, nextRender;
        private static string message="Готов к настройке";
        private static bool running;

        static WatcherMotionLab()
        {
            if(File.Exists(Folder+"/saved-revision.txt"))
                long.TryParse(File.ReadAllText(Folder+"/saved-revision.txt"),out savedRevision);
            EditorApplication.update+=Update;
            AssemblyReloadEvents.beforeAssemblyReload+=Close;
            EditorApplication.quitting+=Close;
            EditorApplication.playModeStateChanged+=_=>Close();
        }

        [MenuItem("Dark Fantasy/Watcher/Open Motion Lab")]
        public static void Open()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode before opening Motion Lab.");
            Close();
            Directory.CreateDirectory(Folder);
            try
            {
                scene=EditorSceneManager.NewPreviewScene();
                model=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Art/Watcher/WatcherPlayer.fbx"));
                model.name="Watcher — motion preview";
                SceneManager.MoveGameObjectToScene(model,scene);
                model.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
                var animator=model.GetComponent<Animator>();
                var anatomy=AssetDatabase.LoadAssetAtPath<RigDefinition>("Assets/Game/Art/Watcher/WatcherAnatomy.asset");
                if(!RigBinder.TryBind(model.transform,anatomy,out var binding,out var report))
                    throw new InvalidOperationException("Preview binding failed: "+report);
                rig=UHPARigDataRegistry.Acquire(HumanoidMeasurements.Capture(binding));
                animator.avatar=null; animator.enabled=true; animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
                graph=new UHPAAnimationGraph(animator,binding,rig);graph.SetManualUpdate(true);graph.Play();
                request.style=LoadProfile().Style;
                motion=new WatcherStyleMotionSource(rig,request.style);
                var cranium=model.transform.Find("Watcher_Floating_Skull");
                skull=model.AddComponent<WatcherFloatingSkull>();
                skull.Configure(anatomy,binding[BoneRole.Head],cranium,cranium.Find("Watcher_Jaw"));
                surface=new Material(Shader.Find("Universal Render Pipeline/Lit"));
                var original=AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/Watcher/Watcher_Matte.mat");
                var tex=original.HasProperty("_BaseMap")?original.GetTexture("_BaseMap"):original.mainTexture;
                surface.SetTexture("_BaseMap",tex);surface.SetColor("_BaseColor",Color.white);
                surface.SetFloat("_Smoothness",.12f);
                foreach(var renderer in model.GetComponentsInChildren<Renderer>())renderer.sharedMaterial=surface;
                var floorObject=GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                SceneManager.MoveGameObjectToScene(floorObject,scene);floor=floorObject.transform;
                floor.localScale=new Vector3(3.8f,.035f,3.8f);
                floorMaterial=new Material(Shader.Find("Universal Render Pipeline/Lit"));
                floorMaterial.SetColor("_BaseColor",new Color(.19f,.21f,.19f));
                floorMaterial.SetFloat("_Smoothness",.08f);
                floorObject.GetComponent<Renderer>().sharedMaterial=floorMaterial;
                Object.DestroyImmediate(floorObject.GetComponent<Collider>());
                camera=Make("Studio camera").AddComponent<Camera>();camera.scene=scene;
                camera.enabled=false;camera.clearFlags=CameraClearFlags.SolidColor;
                camera.backgroundColor=new Color(.055f,.067f,.065f);camera.fieldOfView=37;
                camera.nearClipPlane=.05f;camera.farClipPlane=200;
                camera.gameObject.AddComponent<UniversalAdditionalCameraData>().SetRenderer(1);
                key=Make("Studio key").AddComponent<Light>();key.type=LightType.Directional;key.intensity=2.1f;
                key.color=new Color(1,.92f,.8f);key.transform.rotation=Quaternion.Euler(45,-30,0);
                fill=Make("Studio fill").AddComponent<Light>();fill.type=LightType.Directional;fill.intensity=1f;
                fill.color=new Color(.65f,.78f,1);fill.transform.rotation=Quaternion.Euler(30,140,0);
                target=new RenderTexture(768,768,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
                target.Create();pixels=new Texture2D(768,768,TextureFormat.RGB24,false);
                running=true;lastTime=EditorApplication.timeSinceStartup;message="Студийный свет · тот же риг и код, что в игре";
                Tick(0);
                WriteStatus();
                Debug.Log("[DarkFantasy] Watcher Motion Lab ready: isolated model, shared UHPA character profile.");
            }
            catch { Close();throw; }
        }

        private static GameObject Make(string name)
        {
            var go=new GameObject(name);SceneManager.MoveGameObjectToScene(go,scene);return go;
        }
        public static WatcherGaitProfile LoadProfile()
        {
            var profile=AssetDatabase.LoadAssetAtPath<WatcherGaitProfile>(ProfilePath);
            if(!profile) {profile=ScriptableObject.CreateInstance<WatcherGaitProfile>();AssetDatabase.CreateAsset(profile,ProfilePath);AssetDatabase.SaveAssets();}
            return profile;
        }
        private static void Update()
        {
            double now=EditorApplication.timeSinceStartup;
            try
            {
                if(now>=nextPoll)
                {
                    nextPoll=now+.06;
                    if(File.Exists(Folder+"/save.json"))
                    {
                        var save=JsonUtility.FromJson<Request>(File.ReadAllText(Folder+"/save.json"));
                        if(save!=null && save.revision!=savedRevision)
                        {
                            var profile=LoadProfile();Undo.RecordObject(profile,"Save Watcher gait");
                            profile.SetStyle(save.style);EditorUtility.SetDirty(profile);AssetDatabase.SaveAssets();
                            savedRevision=save.revision;Atomic(Folder+"/saved-revision.txt",System.Text.Encoding.UTF8.GetBytes(savedRevision.ToString()));message="Профиль сохранён для игры";WriteStatus();
                        }
                    }
                    if(File.Exists(Folder+"/request.json"))
                    {
                        var next=JsonUtility.FromJson<Request>(File.ReadAllText(Folder+"/request.json"));
                        if(next!=null && next.revision!=revision)
                        {
                            revision=next.revision;
                            if(next.action=="start") {request=next;Open();request=next;request.style=WatcherGaitStyle.Sanitize(request.style);motion.SetStyle(request.style);}
                            else if(next.action=="stop") {Close();return;}
                            else
                            {
                                request=next;request.style=WatcherGaitStyle.Sanitize(request.style);
                                motion?.SetStyle(request.style);
                                if(next.action=="save")
                                {
                                    var profile=LoadProfile();Undo.RecordObject(profile,"Save Watcher gait");
                                    profile.SetStyle(request.style);EditorUtility.SetDirty(profile);AssetDatabase.SaveAssets();
                                    savedRevision=revision;message="Профиль сохранён для игры";
                                }
                            }
                            WriteStatus();
                        }
                    }
                }
                if(!running)return;
                float elapsed=Mathf.Min(.1f,(float)(now-lastTime));lastTime=now;
                if(!request.paused)
                {
                    float remaining=elapsed*Mathf.Clamp(request.playback,.1f,1.5f);
                    while(remaining>0) {float dt=Mathf.Min(remaining,1f/60);Tick(dt);remaining-=dt;}
                }
                if(now<nextRender)return;
                nextRender=now+1.0/15;
                Render();
                WriteStatus();
            }
            catch(Exception ex) {message=ex.Message;Close();Debug.LogException(ex);}
        }
        private static void Tick(float dt)
        {
            float speed=Finite(request.speed,0,2.5f,1);
            model.transform.position+=Vector3.forward*(speed*dt);
            var root=model.transform.position;
            motion.SetInput(new UHPAGaitInput {
                RootPosition=root,RootRotation=quaternion.identity,
                ActualVelocity=new float3(0,0,speed),GroundPoint=new float3(root.x,0,root.z),
                GroundNormal=new float3(0,1,0),SupportRotation=quaternion.identity,SupportDeltaRotation=quaternion.identity,
                HasGroundedSample=1,Grounded=1,Running=(byte)(speed>1.6f?1:0)
            });
            var pose=new UHPAPoseInput();motion.Fill(ref pose,dt);
            graph.SetInput(pose);graph.Evaluate(dt);
            skull.SetMotion(request.style.headLag,request.style.headTravel);skull.EvaluateMotion(dt);
        }
        private static float Finite(float v,float min,float max,float fallback)
            =>float.IsNaN(v)||float.IsInfinity(v)?fallback:Mathf.Clamp(v,min,max);
        private static void Render()
        {
            var look=model.transform.position+Vector3.up*.85f;
            float azimuth=Finite(request.azimuth,-180,180,25), elevation=Finite(request.elevation,-10,45,8);
            camera.transform.position=look+Quaternion.Euler(elevation,azimuth,0)*Vector3.forward*Finite(request.zoom,2,5,3.3f);
            camera.transform.LookAt(look);
            floor.position=new Vector3(model.transform.position.x,-.045f,model.transform.position.z);
            UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest {destination=target});
            var old=RenderTexture.active;
            try {RenderTexture.active=target;pixels.ReadPixels(new Rect(0,0,768,768),0,0);pixels.Apply();}
            finally {RenderTexture.active=old;}
            Atomic(Folder+"/frame.jpg",pixels.EncodeToJPG(85));
        }
        private static void WriteStatus()
        {
            Directory.CreateDirectory(Folder);
            var saved=AssetDatabase.LoadAssetAtPath<WatcherGaitProfile>(ProfilePath);
            var state=new Status {active=running,revision=revision,savedRevision=savedRevision,message=message,
                style=request.style,savedStyle=saved?saved.Style:WatcherGaitStyle.Default,
                phase=motion!=null?motion.Phase:0,evaluations=graph!=null?graph.Diagnostics.EvaluationCount:0,
                invalidInputs=graph!=null?graph.Diagnostics.NonFiniteInputCount:0};
            Atomic(Folder+"/status.json",System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(state)));
        }
        private static void Atomic(string path,byte[] bytes)
        {
            File.WriteAllBytes(path+".tmp",bytes);
            if(File.Exists(path))File.Replace(path+".tmp",path,null);
            else File.Move(path+".tmp",path);
        }
        [MenuItem("Dark Fantasy/Watcher/Close Motion Lab")]
        public static void Close()
        {
            running=false;
            graph?.Dispose();graph=null;
            if(rig!=null) {UHPARigDataRegistry.Release(rig);rig=null;}
            motion=null;
            if(scene.IsValid())EditorSceneManager.ClosePreviewScene(scene);
            if(target) {target.Release();Object.DestroyImmediate(target);}
            if(pixels)Object.DestroyImmediate(pixels);
            if(surface)Object.DestroyImmediate(surface);
            if(floorMaterial)Object.DestroyImmediate(floorMaterial);
            scene=default;
            WriteStatus();
        }
    }
}
