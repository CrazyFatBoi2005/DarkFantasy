using System;
using System.IO;
using System.Linq;
using DarkFantasy.FranksConveyor;
using DarkFantasy.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static partial class FrankHouseFirstFloorSetup
    {
        [MenuItem("Dark Fantasy/Review/Capture Frank House Route Light A-B")]
        public static void CaptureRouteLight() => CaptureRouteLight(ScenePath);

        static void CaptureRouteLight(string sourceScenePath)
        {
            const string copy = "Assets/Game/Scenes/Tests/FrankHouseRouteLightTemporary.unity";
            var original = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || !original.IsValid() || File.Exists(copy))
                throw new InvalidOperationException("Stop Play Mode and check for an existing house route review.");
            var visible = Array.Empty<GameObject>();
            var scene = default(Scene);
            try
            {
                if (!AssetDatabase.CopyAsset(sourceScenePath,copy)) throw new InvalidOperationException("Cannot duplicate saved house.");
                scene = EditorSceneManager.OpenScene(copy,OpenSceneMode.Additive);
                SceneManager.SetActiveScene(scene);
                visible = original.GetRootGameObjects().Where(g=>g.activeSelf).ToArray();
                foreach (var g in visible) g.SetActive(false);
                var root = scene.GetRootGameObjects().Single(g=>g.name=="Frank's house | three-floor greybox").transform;
                if (!root.Find("Stair corner | stone stove and chimney/Hearth | fire and grate"))
                    throw new InvalidOperationException("The saved house is missing the reviewed hearth; open the current house revision before capturing.");
                var sun = scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Light>())
                    .Single(l=>l.name=="Review light"&&l.type==LightType.Directional);
                var voxels = Group(root,"Route light | furniture proxies");
                var oak = AssetDatabase.LoadAssetAtPath<Material>(ExteriorArt+"HouseOak64.mat");
                var iron = AssetDatabase.LoadAssetAtPath<Material>(ExteriorArt+"HouseIron64.mat");

                // Keep all props and door positions identical in both lighting passes.
                float benchX=EntryDoorX-1.86f;
                Detail(voxels,"F04 Bench seat",new Vector3(benchX,.44f,BaseZ-.24f),new Vector3(1.21f,.07f,.35f),oak);
                foreach (float x in new[] {benchX-.46f,benchX+.46f})
                    Detail(voxels,"F04 Bench foot",new Vector3(x,.20f,BaseZ-.24f),new Vector3(.095f,.40f,.29f),oak);
                Detail(voxels,"F16 Hook rail",new Vector3(2.57f,1.44f,-4.16f),new Vector3(.055f,.18f,.62f),oak);
                for (int i=0;i<3;i++)
                    Detail(voxels,"F16 Hook",new Vector3(2.63f,1.44f,-4.36f+.20f*i),new Vector3(.085f,.06f,.026f),iron);
                Detail(voxels,"F08 Key shelf",new Vector3(-2.13f,Upper+.61f,4.63f),new Vector3(.53f,.053f,.32f),oak);
                root.Find("Second floor/Key marker | placeholder").gameObject.SetActive(false);
                var brass = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                brass.SetColor("_BaseColor",new Color(.52f,.37f,.16f));
                var key = Group(voxels,"G01 | non-emissive key proxy");
                key.localPosition = new Vector3(-2.20f,Upper+.663f,4.56f);
                for (int i=0;i<8;i++)
                {
                    float angle=i*45;
                    var turn=Quaternion.Euler(0,0,angle);
                    Detail(key,"Key bow",turn*new Vector3(-.033f,0,0),new Vector3(.011f,.030f,.014f),brass).localRotation=turn;
                }
                Detail(key,"Key shaft",new Vector3(.091f,0,0),new Vector3(.126f,.014f,.020f),brass);
                Detail(key,"Key bit",new Vector3(.147f,-.014f,0),new Vector3(.031f,.032f,.023f),brass);

                foreach (var door in root.GetComponentsInChildren<DoorInteract>())
                {
                    var p = root.InverseTransformPoint(door.transform.position);
                    if (door.name=="Entry wall | door" ||
                        (door.name=="East rooms and basement entrance | door" && p.z<0) ||
                        (door.name=="Key vestibule and north reserve | door" && p.x<0))
                    {
                        var yaw = new SerializedObject(door).FindProperty("openEuler").vector3Value;
                        door.transform.localRotation *= Quaternion.Euler(yaw);
                    }
                }

                var camera = new GameObject("Route review camera").AddComponent<Camera>();
                var player = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/Player.prefab");
                var source = player.GetComponentInChildren<ReadablePixelCanvas>(true);
                var cameraSource = source.GetComponent<Camera>();
                camera.CopyFrom(cameraSource);
                camera.enabled = false;
                camera.allowMSAA = false;
                camera.allowDynamicResolution = false;
                var cameraSettings = new SerializedObject(source.GetComponent<ReadableRendererPreview>());
                var canvas = new SerializedObject(source);
                var pipeline = cameraSettings.FindProperty("pipeline").objectReferenceValue;
                int index = cameraSettings.FindProperty("readableIndex").intValue;
                if (GraphicsSettings.currentRenderPipeline!=pipeline || !pipeline || index<0 ||
                    !cameraSettings.FindProperty("readable").boolValue || canvas.FindProperty("disableDithering").boolValue)
                    throw new InvalidOperationException("Capture requires the same readable renderer and enabled dither as the player.");
                var rendererList = new SerializedObject(pipeline).FindProperty("m_RendererDataList");
                if (index>=rendererList.arraySize ||
                    AssetDatabase.GetAssetPath(rendererList.GetArrayElementAtIndex(index).objectReferenceValue)
                    !="Assets/Game/Rendering/Readable/Readable_Renderer.asset")
                    throw new InvalidOperationException("The player renderer index does not resolve to Readable_Renderer.");
                var data = camera.GetUniversalAdditionalCameraData();
                data.SetRenderer(index);
                var sourceData = cameraSource.GetUniversalAdditionalCameraData();
                data.renderPostProcessing = sourceData.renderPostProcessing;
                data.volumeLayerMask = sourceData.volumeLayerMask;
                data.volumeTrigger = camera.transform;
                int lines = canvas.FindProperty("lines").intValue;
                int columns = Mathf.RoundToInt(lines*16f/9f);
                var target = RenderTexture.GetTemporary(columns,lines,24,RenderTextureFormat.ARGBHalf);
                target.filterMode = FilterMode.Point;
                camera.targetTexture = target;
                var display = RenderTexture.GetTemporary(columns*2,lines*2,0,RenderTextureFormat.ARGB32);
                var output = new Texture2D(display.width,display.height,TextureFormat.RGB24,false);
                var presenter = new Material((Shader)canvas.FindProperty("presentation").objectReferenceValue);
                float strength=canvas.FindProperty("ditherStrength").floatValue;
                var dither=new Vector4(strength>0 ? strength : .85f,canvas.FindProperty("ditherSteps").intValue,0,0);
                var previous = RenderTexture.active;
                var lanterns = new System.Collections.Generic.List<GameObject>();
                bool checkedDither = false;
                void WorldGrade(ScriptableRenderContext context, Camera active)
                {
                    if (active!=camera) return;
                    Shader.SetGlobalFloat("_DFWorldPixelGrain",canvas.FindProperty("grain").floatValue);
                    Shader.SetGlobalFloat("_DFWallStudyPalette",source.PaletteStrength);
                    Shader.SetGlobalFloat("_DFWarmLightPreservation",source.WarmLightPreservation);
                }
                RenderPipelineManager.beginCameraRendering+=WorldGrade;
                try
                {
                    const float porchLanternX = EntryDoorX-1.18f;
                    var porchFire=Fixture("Porch | forged bracket lantern",new Vector3(porchLanternX,1.91f,BaseZ-.37f),
                        new Vector3(porchLanternX,2.11f,BaseZ-.09f),2.68f,2.0f);
                    Fixture("Yard exit | wall lantern",new Vector3(4.89f,1.91f,4.23f),
                        new Vector3(5.105f,2.11f,4.23f),1.42f,.34f);
                    Fixture("Bottom stair | wall lantern",new Vector3(-1.13f,1.9f,-3.34f),
                        new Vector3(-1.13f,2.10f,-3.265f),1.90f,.72f);
                    Fixture("Upper landing | wall lantern",new Vector3(3.04f,Upper+1.63f,-4.63f),
                        new Vector3(3.04f,Upper+1.83f,-4.79f),2.26f,.95f);
                    Fixture("Key shelf | candle in holder",new Vector3(-2.32f,Upper+.85f,4.65f),
                        null,.78f,.22f);
                    Draw("before");
                    var fill = new Color(.16f,.173f,.205f);
                    RenderSettings.ambientMode=AmbientMode.Flat;
                    RenderSettings.ambientLight=fill;
                    var sh=new SphericalHarmonicsL2();
                    sh.AddAmbientLight(fill.linear);
                    RenderSettings.ambientProbe=sh;
                    sun.intensity=.36f;
                    sun.color=new Color(.69f,.77f,.92f);
                    foreach (var lantern in lanterns) lantern.SetActive(true);
                    Draw("after");
                    if (!porchFire.HasMaterial || !porchFire.IsLit)
                        throw new InvalidOperationException("The shared lantern flame did not start.");
                    const string flameFrames="output/frank-route-light/lantern";
                    Directory.CreateDirectory(flameFrames);
                    var porchEye=new Vector3(4.08f,1.69f,-6.39f);
                    var porchAim=new Vector3(porchLanternX,2.02f,BaseZ-.37f);
                    for (int i=0;i<24;i++)
                    {
                        porchFire.DrawMaterial.SetFloat("_StartedAt",Time.realtimeSinceStartup-i/12f);
                        RenderAt(porchEye,porchAim,$"{flameFrames}/{i:000}.png");
                    }
                    RenderAt(new Vector3(1.42f,2.05f,BaseZ-1.27f),porchAim,Evidence+"route-lantern-mount-side.png");
                    Debug.Log($"[DarkFantasy] Captured five house route pairs with player renderer index {index}, {columns}×{lines}, PixelPresent dither {dither.x} / {dither.y}, palette {source.PaletteStrength}.");
                }
                finally
                {
                    RenderPipelineManager.beginCameraRendering-=WorldGrade;
                    Shader.SetGlobalFloat("_DFWorldPixelGrain",0);
                    Shader.SetGlobalFloat("_DFWallStudyPalette",0);
                    Shader.SetGlobalFloat("_DFWarmLightPreservation",0);
                    RenderTexture.active=previous;
                    camera.targetTexture=null;
                    RenderTexture.ReleaseTemporary(target);
                    RenderTexture.ReleaseTemporary(display);
                    Object.DestroyImmediate(output);
                    Object.DestroyImmediate(presenter);
                    Object.DestroyImmediate(brass);
                    Object.DestroyImmediate(camera.gameObject);
                }

                Fire Fixture(string name, Vector3 at, Vector3? mount, float range, float intensity)
                {
                    string kind=mount.HasValue ? "RingLantern" : "Candle";
                    var prop=AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Game/Art/LightSources/{kind}/{kind}_Fitting.prefab");
                    var authoredFire=prop.GetComponentInChildren<Fire>(true);
                    var wick=prop.transform.InverseTransformPoint(authoredFire.transform.position);
                    var fixture=Group(voxels,name);
                    var outward=Vector3.zero;
                    bool exterior=at.z<BaseZ;
                    if (mount.HasValue)
                    {
                        var projection=Vector3.ProjectOnPlane(at-mount.Value,Vector3.up);
                        outward=projection.normalized;
                        at+=outward*Mathf.Max(0,(exterior ? .32f : .19f)-projection.magnitude);
                    }
                    fixture.localPosition=at;
                    float crown=0;
                    // Use only the original rendered parts; mounted props never inherit carry or network behaviour.
                    foreach (var part in prop.GetComponentsInChildren<MeshFilter>(true))
                    {
                        if (!part.sharedMesh || !part.TryGetComponent<MeshRenderer>(out var renderer)) continue;
                        if (mount.HasValue && part.name=="RingHandle") continue;
                        var pose=prop.transform.worldToLocalMatrix*part.transform.localToWorldMatrix;
                        var bounds=part.sharedMesh.bounds;
                        for (int i=0;i<8;i++)
                            crown=Mathf.Max(crown,pose.MultiplyPoint3x4(bounds.center+Vector3.Scale(bounds.extents,
                                new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1))).y-wick.y);
                        var model=Group(fixture,part.name);
                        model.localPosition=(Vector3)pose.GetColumn(3)-wick;
                        model.localRotation=pose.rotation;
                        model.localScale=pose.lossyScale;
                        model.gameObject.AddComponent<MeshFilter>().sharedMesh=part.sharedMesh;
                        model.gameObject.AddComponent<MeshRenderer>().sharedMaterials=renderer.sharedMaterials;
                    }
                    if (mount.HasValue)
                    {
                        var wall=mount.Value-at;
                        wall.y=0;
                        float projection=wall.magnitude;
                        float armY=crown+.104f, drop=exterior ? .45f : .34f;
                        Vector3 At(float depth,float y)=>wall+outward*depth+Vector3.up*y;
                        var pose=Quaternion.LookRotation(outward);
                        Detail(fixture,"Vertical mounting strap",At(.018f,armY-drop*.39f),
                            new Vector3(.091f,drop+.13f,.038f),iron).localRotation=pose;
                        foreach (float y in new[] {armY+.043f,armY-drop+.036f})
                            Detail(fixture,"Forged wall bolt",At(.043f,y),new Vector3(.040f,.041f,.022f),iron).localRotation=pose;
                        Rod("Load bearing arm",At(.02f,armY),At(projection+.025f,armY),.038f);
                        Rod("Short hanger from top cap",At(projection,crown-.009f),At(projection,armY),.044f);
                        Detail(fixture,"Canopy hanger collar",At(projection,crown+.024f),new Vector3(.072f,.043f,.072f),iron);

                        var brace=new[] {At(.024f,armY-drop+.043f),At(projection*.30f,armY-drop*.76f),
                            At(projection*.60f,armY-drop*.52f),At(projection*.79f,armY-drop*.26f),At(projection*.83f,armY)};
                        for (int i=1;i<brace.Length;i++) Rod("Curved structural brace",brace[i-1],brace[i],.027f);
                        if (exterior)
                        {
                            var points=new[] {At(.035f,armY-.048f),At(.10f,armY-.062f),At(.128f,armY-.101f),
                                At(.122f,armY-.142f),At(.093f,armY-.164f),At(.058f,armY-.155f),At(.049f,armY-.128f),
                                At(.067f,armY-.108f),At(.086f,armY-.117f)};
                            for (int i=1;i<points.Length;i++) Rod("Forged scroll",points[i-1],points[i],.023f);
                        }
                        void Rod(string label,Vector3 a,Vector3 b,float width) =>
                            Detail(fixture,label,(a+b)*.5f,new Vector3(width,width,(b-a).magnitude+.009f),iron)
                                .localRotation=Quaternion.LookRotation(b-a);
                    }
                    var lit=Group(fixture,"Visible flame and throw").gameObject;
                    lit.SetActive(false);
                    lanterns.Add(lit);
                    var flame=Group(lit.transform,"Wick flame");
                    flame.localScale=(prop.transform.worldToLocalMatrix*authoredFire.transform.localToWorldMatrix).lossyScale;
                    var fire=flame.gameObject.AddComponent<Fire>();
                    var light=Group(lit.transform,"Short point light from wick").gameObject.AddComponent<Light>();
                    light.type=LightType.Point;
                    light.shadows=LightShadows.None;
                    var fireSettings=new SerializedObject(fire);
                    fireSettings.FindProperty("profile").objectReferenceValue=authoredFire.Profile;
                    fireSettings.FindProperty("sourceLight").objectReferenceValue=light;
                    fireSettings.FindProperty("lightIntensity").floatValue=intensity;
                    fireSettings.FindProperty("lightRange").floatValue=range;
                    fireSettings.ApplyModifiedPropertiesWithoutUndo();
                    return fire;
                }
                void Draw(string state)
                {
                    View("01-porch",new Vector3(5.68f,1.62f,-8.24f),new Vector3(EntryDoorX,1.15f,BaseZ-.3f));
                    View("02-hall",new Vector3(4.06f,1.60f,-4.28f),new Vector3(4.05f,1.29f,.23f));
                    View("03-hearth",new Vector3(7.92f,1.33f,-.08f),new Vector3(6.20f,.63f,-2.05f));
                    View("04-stair",new Vector3(-3.30f,1.62f,-4.06f),new Vector3(.86f,2.39f,-4.03f));
                    View("05-key",new Vector3(-2.10f,Upper+1.53f,2.23f),new Vector3(-2.19f,Upper+.95f,4.48f));
                    void View(string id, Vector3 pos, Vector3 aim)
                    {
                        RenderAt(pos,aim,Evidence+"route-light-"+id+"-"+state+".png");
                        if (!checkedDither && state=="after" && id=="03-hearth")
                        {
                            var enabled=output.EncodeToPNG();
                            presenter.SetVector("_WorldDither",Vector4.zero);
                            Graphics.Blit(target,display,presenter);
                            ReadDisplay();
                            if (enabled.SequenceEqual(output.EncodeToPNG()))
                                throw new InvalidOperationException("The real presentation shader did not change pixels when dither was enabled.");
                            checkedDither=true;
                        }
                    }
                }
                void RenderAt(Vector3 pos,Vector3 aim,string path)
                {
                    camera.transform.SetPositionAndRotation(PlanPoint(pos),Quaternion.LookRotation(PlanPoint(aim-pos)));
                    camera.Render();
                    presenter.SetVector("_WorldDither",dither);
                    Graphics.Blit(target,display,presenter);
                    Save(path);
                }
                void ReadDisplay()
                {
                    RenderTexture.active=display;
                    output.ReadPixels(new Rect(0,0,output.width,output.height),0,0);
                    output.Apply(false);
                }
                void Save(string path)
                {
                    ReadDisplay();
                    File.WriteAllBytes(path,output.EncodeToPNG());
                }
            }
            finally
            {
                if (original.IsValid()) SceneManager.SetActiveScene(original);
                if (scene.IsValid()) EditorSceneManager.CloseScene(scene,true);
                foreach (var g in visible) if (g) g.SetActive(true);
                if (File.Exists(copy)) AssetDatabase.DeleteAsset(copy);
            }
        }
    }
}
