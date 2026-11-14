using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEditor.TestTools.TestRunner.Api;

namespace DarkFantasy.EditorTools
{
    [InitializeOnLoad]
    public static class FrankWalkReviewBuilder
    {
        public const string ScenePath = "Assets/Game/Scenes/Tests/FrankWalkReview.unity";
        public const string AssetRoot = "Assets/Game/Art/Models/FrankWalkReview";
        public const string StaticAssetRoot = "Assets/Game/Art/Models/FrankReview";
        public const string PrefabPath = "Assets/Game/Prefabs/Frank_Walk_Review.prefab";
        public static string Output => Path.Combine(Path.GetDirectoryName(Application.dataPath), "output/frank-walk-review");
        private static double next;
        private static string message = "Frank walk review connected";
        private const int Layer = 31;
        private static bool recording;
        private const string TestsPendingKey = "DarkFantasy.FrankWalk.TestsPending";
        private const string AutoPlayKey = "DarkFantasy.FrankWalk.AutoPlayAfterTests";
        private const string PlayAfterKey = "DarkFantasy.FrankWalk.PlayAfter";
        private static readonly List<Sample> samples = new List<Sample>();
        private static float[] previousPose;
        private static readonly List<string> playErrors = new List<string>();
        private static TestRunnerApi testApi;
        [Serializable] private sealed class State { public string utc, message; public bool playing, compiling; public string[] scenes; }
        [Serializable] private sealed class BoneInfo { public string name, parent, human; public Vector3 position, localPosition; public Quaternion rotation, localRotation; }
        [Serializable] private sealed class ModelInfo { public string path; public bool human; public Vector3 scale; public BoneInfo[] bones; }
        [Serializable] private sealed class ClipInfo { public string path, name; public bool human; public float length; public Vector3 velocity; }
        [Serializable] private sealed class Inventory { public ModelInfo[] models; public ClipInfo[] clips; }
        [Serializable] private sealed class Sample { public float elapsed, distance, minimumY, maximumY, rendererMinimumY, poseChange; public Vector3 position, rendererScale; }
        [Serializable] private sealed class PlayReport { public string utc, scene; public bool passed; public Sample[] samples; public string[] errors; }
        [Serializable] private sealed class Dependencies { public string[] assets; }
        static FrankWalkReviewBuilder()
        {
            EditorApplication.update += Tick;
            Application.logMessageReceived += (text,trace,type) => { if (recording && (type==LogType.Error || type==LogType.Exception)) playErrors.Add(text); };
            if(SessionState.GetBool(TestsPendingKey,false)) RegisterTestCallbacks();
        }
        private static void Tick()
        {
            if (EditorApplication.timeSinceStartup < next) return;
            next = EditorApplication.timeSinceStartup + .5;
            Directory.CreateDirectory(Output);
            string request = Path.Combine(Output, "request.txt");
            if(File.Exists(request) && EditorApplication.isPlaying) EditorApplication.isPlaying=false;
            if (!EditorApplication.isCompiling && !EditorApplication.isUpdating && File.Exists(request))
            {
                string command = File.ReadAllText(request).Trim();
                if(command=="play" && EditorApplication.timeSinceStartup<SessionState.GetFloat(PlayAfterKey,0f)) return;
                File.Delete(request);
                try
                {
                    if (command == "inspect") Inspect();
                    else if (command == "stop") EditorApplication.isPlaying = false;
                    else if (command == "refresh") AssetDatabase.Refresh();
                    else if (command == "build") BuildScene();
                    else if (command == "play") PlayReview();
                    else if (command == "tests") RunTests();
                    else if (command == "complete") CompleteReview();
                    else throw new InvalidOperationException("Unknown Frank walk command: " + command);
                }
                catch (Exception e) { message = e.ToString(); Debug.LogException(e); }
            }
            if (recording && EditorApplication.isPlaying && !EditorApplication.isPaused) RecordPlay();
            File.WriteAllText(Path.Combine(Output,"state.json"), JsonUtility.ToJson(new State {
                utc=DateTime.UtcNow.ToString("o"), message=message, playing=EditorApplication.isPlaying, compiling=EditorApplication.isCompiling,
                scenes=Enumerable.Range(0,SceneManager.sceneCount).Select(i=>SceneManager.GetSceneAt(i).path+" dirty="+SceneManager.GetSceneAt(i).isDirty).ToArray() },true));
        }
        private static void Assign(UnityEngine.Object target, string property, UnityEngine.Object value)
        {
            var so=new SerializedObject(target);so.FindProperty(property).objectReferenceValue=value;so.ApplyModifiedPropertiesWithoutUndo();
        }
        [MenuItem("Dark Fantasy/Frank/Walking/0 Build And Validate Walk Review")]
        public static void CompleteReview()
        {
            BuildScene(); SessionState.SetBool(AutoPlayKey,true); RunTests();
        }
        private static void SetLayer(GameObject root)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer=Layer;
        }
        private static Bounds VisualBounds(GameObject root)
        {
            var renderers=root.GetComponentsInChildren<Renderer>(true);
            if(renderers.Length==0) throw new InvalidOperationException("Frank model has no renderers");
            var bounds=renderers[0].bounds;
            foreach(var renderer in renderers.Skip(1)) bounds.Encapsulate(renderer.bounds);
            return bounds;
        }
        private static Material Matte(string name,Color color)
        {
            string path=AssetRoot+"/"+name+".mat";
            var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat) { mat=new Material(Shader.Find("DarkFantasy/Readable/Matte Study"));AssetDatabase.CreateAsset(mat,path); }
            mat.SetColor("_BaseColor",color);mat.SetFloat("_MetalResponse",0);EditorUtility.SetDirty(mat);return mat;
        }
        private static GameObject Box(string name,Vector3 position,Vector3 size,Material material)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;go.layer=Layer;
            go.transform.position=position;go.transform.localScale=size;go.GetComponent<Renderer>().sharedMaterial=material;return go;
        }
        private static int ReadableRendererIndex()
        {
            var pipeline=GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (!pipeline) throw new InvalidOperationException("The active pipeline must be URP");
            var array=new SerializedObject(pipeline).FindProperty("m_RendererDataList");
            for(int i=0;i<array.arraySize;i++)
                if(array.GetArrayElementAtIndex(i).objectReferenceValue && array.GetArrayElementAtIndex(i).objectReferenceValue.name.Contains("Readable")) return i;
            throw new InvalidOperationException("The game's Readable renderer is unavailable");
        }
        [MenuItem("Dark Fantasy/Frank/Walking/1 Build Walk Review Scene")]
        public static void BuildScene()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode before building the walk review");
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            string modelPath=AssetRoot+"/Frank_Test_Walk.glb";
            var importer=AssetImporter.GetAtPath(modelPath);
            var importSettings=new SerializedObject(importer);
            var animationMethod=importSettings.FindProperty("importSettings.animationMethod");
            if(animationMethod==null) throw new InvalidOperationException("glTF importer animation setting unavailable");
            // The editor importer defaults to Mecanim, unlike the runtime import settings.
            if(animationMethod.intValue!=1)
            {
                animationMethod.intValue=1;importSettings.ApplyModifiedPropertiesWithoutUndo();importer.SaveAndReimport();
            }
            else AssetDatabase.ImportAsset(modelPath,ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);
            var model=AssetDatabase.LoadAssetAtPath<GameObject>(AssetRoot+"/Frank_Test_Walk.glb");
            var clip=AssetDatabase.LoadAllAssetsAtPath(AssetRoot+"/Frank_Test_Walk.glb").OfType<AnimationClip>().FirstOrDefault(c=>!c.name.StartsWith("__preview__"));
            var material=AssetDatabase.LoadAssetAtPath<Material>(StaticAssetRoot+"/Frank_Matte_0.mat");
            if(!model || !clip || !clip.legacy || !material) throw new InvalidOperationException("Frank rigged GLB, legacy walking clip and approved project material required");
            string clipPath=AssetRoot+"/Frank_Test_Walk_8fps.anim";
            var editableClip=AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            if(editableClip) EditorUtility.CopySerialized(clip,editableClip);
            else { editableClip=UnityEngine.Object.Instantiate(clip);editableClip.hideFlags=HideFlags.None;AssetDatabase.CreateAsset(editableClip,clipPath); }
            clip=editableClip;clip.name="Frank_Test_Walk_8fps";clip.frameRate=DarkFantasy.FrankWalkPreview.AnimationPoseFps;clip.wrapMode=WrapMode.Loop;
            var clipSettings=AnimationUtility.GetAnimationClipSettings(clip);clipSettings.loopTime=true;AnimationUtility.SetAnimationClipSettings(clip,clipSettings);EditorUtility.SetDirty(clip);
            // A failed earlier build can leave our generated, unsaved scratch scene.
            for(int i=SceneManager.sceneCount-1;i>=0;i--)
            {
                var scratch=SceneManager.GetSceneAt(i);
                if(!string.IsNullOrEmpty(scratch.path)) continue;
                var roots=scratch.GetRootGameObjects();
                if(roots.Any(g=>g.name=="Frank_Walking_Test") && roots.Any(g=>g.name=="Frank_Walk_Camera")) EditorSceneManager.CloseScene(scratch,true);
            }
            var existing=SceneManager.GetSceneByPath(ScenePath);
            if(existing.IsValid() && existing.isLoaded && existing.isDirty)
                throw new InvalidOperationException("The existing walk scene has unsaved edits; save or revert them before rebuilding");
            // Unity cannot close its last loaded scene. Create the replacement first.
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);SceneManager.SetActiveScene(scene);
            if(existing.IsValid() && existing.isLoaded && !EditorSceneManager.CloseScene(existing,true))
                throw new InvalidOperationException("Could not close the previous walk review scene");
            var actor=new GameObject("Frank_Walking_Test");
            var visual=(GameObject)PrefabUtility.InstantiatePrefab(model,actor.transform);visual.name="Frank_Animated_Visual";
            foreach(var skin in visual.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                skin.sharedMaterials=Enumerable.Repeat(material,skin.sharedMaterials.Length).ToArray();skin.updateWhenOffscreen=true;
            }
            var bounds=VisualBounds(visual);visual.transform.localScale*=2.2f/bounds.size.y;
            bounds=VisualBounds(visual);visual.transform.position-=new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);
            var animation=visual.GetComponentInChildren<Animation>();
            if(!animation) throw new InvalidOperationException("The imported walk model has no Animation component");
            animation.playAutomatically=false;animation.cullingType=AnimationCullingType.AlwaysAnimate;
            var preview=actor.AddComponent<DarkFantasy.FrankWalkPreview>();Assign(preview,"modelAnimation",animation);Assign(preview,"walkingClip",clip);
            var movementSettings=new SerializedObject(preview);movementSettings.FindProperty("walkingSpeed").floatValue=.9f;movementSettings.ApplyModifiedPropertiesWithoutUndo();
            SetLayer(actor);PrefabUtility.SaveAsPrefabAsset(actor,PrefabPath);
            actor.transform.SetPositionAndRotation(DarkFantasy.FrankWalkPreview.RoutePosition(0,3.2f,.9f),DarkFantasy.FrankWalkPreview.RouteRotation(0,3.2f,.9f));
            var ground=Matte("Walk_Ground",new Color(.21f,.19f,.155f));var wood=Matte("Walk_Wood",new Color(.24f,.20f,.15f));var route=Matte("Walk_Route",new Color(.29f,.265f,.21f));
            Box("Ground",new Vector3(0,-.055f,0),new Vector3(15,.1f,15),ground);
            for(int i=0;i<48;i++)
            {
                float angle=i*Mathf.PI*2/48;var mark=Box("Route_"+i,new Vector3(Mathf.Sin(angle)*3.2f,-.002f,Mathf.Cos(angle)*3.2f),new Vector3(.055f,.005f,.19f),route);
                mark.transform.rotation=Quaternion.Euler(0,angle*Mathf.Rad2Deg,0);
            }
            for(int side=0;side<4;side++)
            {
                var fence=new GameObject("Fence_"+side);fence.layer=Layer;
                for(int p=-3;p<=3;p++) Box("Post",new Vector3(p*1.7f,.52f,6),new Vector3(.13f,1.04f,.13f),wood).transform.SetParent(fence.transform,true);
                foreach(float y in new[]{.35f,.79f}) Box("Rail",new Vector3(0,y,6),new Vector3(10.5f,.09f,.09f),wood).transform.SetParent(fence.transform,true);
                fence.transform.rotation=Quaternion.Euler(0,side*90,0);
            }
            var camera=new GameObject("Frank_Walk_Camera").AddComponent<Camera>();camera.tag="MainCamera";camera.depth=100;
            camera.cullingMask=1<<Layer;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.10f,.12f,.14f);
            camera.fieldOfView=44;camera.nearClipPlane=.03f;camera.farClipPlane=40;camera.allowMSAA=false;
            camera.GetUniversalAdditionalCameraData().SetRenderer(ReadableRendererIndex());camera.GetUniversalAdditionalCameraData().renderPostProcessing=false;
            camera.gameObject.AddComponent<AudioListener>();var orbit=camera.gameObject.AddComponent<DarkFantasy.FrankWalkLabCamera>();Assign(orbit,"target",actor.transform);
            camera.transform.position=new Vector3(4.55f,3.9f,7.24f);camera.transform.LookAt(new Vector3(0,1.12f,0));
            var key=new GameObject("Moon_Key").AddComponent<Light>();key.type=LightType.Directional;key.intensity=1.25f;key.color=new Color(.82f,.88f,1);key.cullingMask=1<<Layer;key.transform.rotation=Quaternion.Euler(48,-35,0);
            foreach(Vector3 p in new[]{new Vector3(3,2.3f,4),new Vector3(-3,2.3f,-4),new Vector3(-4,2.3f,3),new Vector3(4,2.3f,-3)})
            {
                var fill=new GameObject("Walk_Soft_Fill").AddComponent<Light>();fill.type=LightType.Point;fill.intensity=18;fill.range=9;fill.color=new Color(.91f,.86f,.75f);fill.cullingMask=1<<Layer;fill.transform.position=p;
            }
            RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.15f,.17f,.20f);RenderSettings.fog=false;
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));if(!EditorSceneManager.SaveScene(scene,ScenePath)) throw new InvalidOperationException("The Frank walk scene could not be saved");AssetDatabase.SaveAssets();Selection.activeGameObject=actor;
            var dependencies=AssetDatabase.GetDependencies(new[]{ScenePath,PrefabPath,StaticAssetRoot+"/Frank.glb","Assets/Game/Rendering/Readable/Readable_Renderer.asset"},true)
                .Concat(new[]{"Assets/Game/Rendering/Readable/ReadableLighting.hlsl","Assets/Game/Rendering/Readable/ReadablePsx.hlsl"}).Where(p=>p.StartsWith("Assets/",StringComparison.Ordinal)).Distinct().OrderBy(p=>p).ToArray();
            File.WriteAllText(Path.Combine(Output,"unity-dependencies.json"),JsonUtility.ToJson(new Dependencies{assets=dependencies},true));
            message="Frank walk prefab and separate native Unity scene built";
            Debug.Log("[DarkFantasy] Frank walk review: 1 actor, 23 test bones, 4142 triangles; separate scene saved.");
        }
        [MenuItem("Dark Fantasy/Frank/Walking/2 Open And Play Walk Review")]
        public static void PlayReview()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Already in Play Mode");
            for(int i=0;i<SceneManager.sceneCount;i++)
                if(SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("Save or close unsaved scene edits before opening the walk scene");
            EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
            EditorApplication.ExecuteMenuItem("Window/General/Game");
            samples.Clear();playErrors.Clear();previousPose=null;recording=true;EditorApplication.isPlaying=true;
            message="Starting native Play Mode walking validation";
        }
        private static void Capture(Camera camera,string name,int width,int height)
        {
            var target=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32){filterMode=FilterMode.Point,antiAliasing=1};target.Create();
            var previous=RenderTexture.active;Texture2D image=null;
            try
            {
                UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=target});
                RenderTexture.active=target;image=new Texture2D(width,height,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,width,height),0,0);image.Apply();
                File.WriteAllBytes(Path.Combine(Output,name+".png"),image.EncodeToPNG());
            }
            finally { RenderTexture.active=previous;if(image)UnityEngine.Object.DestroyImmediate(image);target.Release();UnityEngine.Object.DestroyImmediate(target); }
        }
        private static void RecordPlay()
        {
            var actor=UnityEngine.Object.FindAnyObjectByType<DarkFantasy.FrankWalkPreview>();
            if(!actor || actor.Elapsed < 1f+samples.Count*2.15f) return;
            var skin=actor.GetComponentInChildren<SkinnedMeshRenderer>();var baked=new Mesh();skin.BakeMesh(baked);
            var vertices=baked.vertices;float min=float.PositiveInfinity,max=float.NegativeInfinity,change=0;
            var pose=new float[vertices.Length*3];
            for(int i=0;i<vertices.Length;i++)
            {
                float y=BakedVertexWorldPosition(skin,vertices[i]).y;min=Mathf.Min(min,y);max=Mathf.Max(max,y);
                pose[i*3]=vertices[i].x;pose[i*3+1]=vertices[i].y;pose[i*3+2]=vertices[i].z;
                if(previousPose!=null) change=Mathf.Max(change,Vector3.Distance(vertices[i],new Vector3(previousPose[i*3],previousPose[i*3+1],previousPose[i*3+2])));
            }
            previousPose=pose;UnityEngine.Object.DestroyImmediate(baked);
            samples.Add(new Sample {elapsed=actor.Elapsed,distance=actor.DistanceTravelled,position=actor.transform.position,minimumY=min,maximumY=max,rendererMinimumY=skin.bounds.min.y,rendererScale=skin.transform.lossyScale,poseChange=change});
            var camera=UnityEngine.Object.FindAnyObjectByType<DarkFantasy.FrankWalkLabCamera>().GetComponent<Camera>();
            Capture(camera,"play-walk-"+samples.Count,960,540);
            if(samples.Count==1 || samples.Count==4)
            {
                var savedPosition=camera.transform.position;var savedRotation=camera.transform.rotation;
                var focus=actor.transform.position+Vector3.up*1.1f;
                try
                {
                    camera.transform.position=focus+actor.transform.forward*3.6f;camera.transform.LookAt(focus);
                    Capture(camera,"play-front-"+samples.Count,720,720);
                    camera.transform.position=focus+actor.transform.right*3.6f;camera.transform.LookAt(focus);
                    Capture(camera,"play-side-"+samples.Count,720,720);
                }
                finally { camera.transform.SetPositionAndRotation(savedPosition,savedRotation); }
            }
            if(samples.Count<5) return;
            Capture(camera,"play-walk-224",512,224);
            // Samples can land on the same held phase of the looping 8 Hz clip.
            // Require repeated deformation across the run.
            bool passed=playErrors.Count==0 && samples.All(s=>!float.IsNaN(s.minimumY)&&s.minimumY>=-.035f&&s.rendererMinimumY>=-.035f) && samples.Skip(1).Count(s=>s.poseChange>.01f)>=3
                && Vector3.Distance(samples[0].position,samples[samples.Count-1].position)>1f;
            File.WriteAllText(Path.Combine(Output,"play-validation.json"),JsonUtility.ToJson(new PlayReport{utc=DateTime.UtcNow.ToString("o"),scene=ScenePath,passed=passed,samples=samples.ToArray(),errors=playErrors.ToArray()},true));
            recording=false;message=passed?"Native Play Mode walk validation passed":"Native Play Mode review requires inspection";
            Debug.Log("[DarkFantasy] Frank walk: "+message+", "+samples.Count+" moving skinned-mesh samples.");
        }
        public static Vector3 BakedVertexWorldPosition(SkinnedMeshRenderer skin,Vector3 vertex)
        {
            // BakeMesh retains the parent scale on this imported skin. Applying lossyScale
            // again falsely placed the soles 17.5 cm below the rendered character.
            return skin.transform.position+skin.transform.rotation*vertex;
        }
        private static void RegisterTestCallbacks()
        {
            testApi=ScriptableObject.CreateInstance<TestRunnerApi>();testApi.hideFlags=HideFlags.HideAndDontSave;testApi.RegisterCallbacks(new Results());
        }
        private sealed class Results : ICallbacks
        {
            public void RunStarted(ITestAdaptor v){}
            public void TestStarted(ITestAdaptor v){}
            public void TestFinished(ITestResultAdaptor v){}
            public void RunFinished(ITestResultAdaptor v)
            {
                TestRunnerApi.SaveResultToFile(v,Path.Combine(Output,"editmode-tests.xml"));message="Frank walk native tests: "+v.ResultState;
                SessionState.SetBool(TestsPendingKey,false);
                bool autoPlay=SessionState.GetBool(AutoPlayKey,false);SessionState.SetBool(AutoPlayKey,false);
                if(autoPlay && v.TestStatus==TestStatus.Passed)
                {
                    // RunFinished precedes the test runner's scene-restore tasks.
                    SessionState.SetFloat(PlayAfterKey,(float)EditorApplication.timeSinceStartup+5f);
                    File.WriteAllText(Path.Combine(Output,"request.txt"),"play");
                }
            }
        }
        [MenuItem("Dark Fantasy/Frank/Walking/3 Run Walk Asset Checks")]
        public static void RunTests()
        {
            SessionState.SetBool(TestsPendingKey,true);if(!testApi) RegisterTestCallbacks();
            testApi.Execute(new ExecutionSettings(new Filter{testMode=TestMode.EditMode,groupNames=new[]{"^DarkFantasy.EditorTests.FrankWalkPreviewTests"}}));
        }
        private static void Inspect()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Inspect in Edit Mode");
            var models = new List<ModelInfo>();
            foreach (string path in new[] {"Assets/Game/Art/Models/zombie-rigged.fbx", "Assets/Game/Art/Models/MeshyZombie/MeshyZombie.asset", "Assets/Game/Art/Watcher/WatcherPlayer.fbx"})
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!asset) continue;
                var root = UnityEngine.Object.Instantiate(asset);
                try
                {
                    var animator = root.GetComponentInChildren<Animator>();
                    var bones = root.GetComponentsInChildren<Transform>().Select(t => {
                        string human = "";
                        if (animator && animator.isHuman)
                            for (int i=0;i<(int)HumanBodyBones.LastBone;i++) if (animator.GetBoneTransform((HumanBodyBones)i)==t) human=HumanTrait.BoneName[i];
                        return new BoneInfo { name=t.name,parent=t.parent?t.parent.name:"",human=human,position=root.transform.InverseTransformPoint(t.position),rotation=Quaternion.Inverse(root.transform.rotation)*t.rotation,localPosition=t.localPosition,localRotation=t.localRotation };
                    }).ToArray();
                    models.Add(new ModelInfo {path=path,human=animator&&animator.isHuman,scale=root.transform.localScale,bones=bones});
                }
                finally { UnityEngine.Object.DestroyImmediate(root); }
            }
            var clips = new List<ClipInfo>();
            foreach (string path in new[] {"Assets/Game/Art/Watcher/Motion/Walking.fbx", "Assets/Game/Art/Animations/MeshyZombie/Separated/Walking.fbx"})
                foreach (var clip in AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(c=>!c.name.StartsWith("__preview__")))
                    clips.Add(new ClipInfo {path=path,name=clip.name,human=clip.isHumanMotion,length=clip.length,velocity=clip.averageSpeed});
            File.WriteAllText(Path.Combine(Output,"inventory.json"),JsonUtility.ToJson(new Inventory {models=models.ToArray(),clips=clips.ToArray()},true));
            message="Inspected existing rigs and native walking clips";
        }
    }
}
