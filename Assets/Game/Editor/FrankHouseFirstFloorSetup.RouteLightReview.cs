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
        public static void CaptureRouteLight()
        {
            const string copy = "Assets/Game/Scenes/Tests/FrankHouseRouteLightTemporary.unity";
            var original = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || !original.IsValid() || File.Exists(copy))
                throw new InvalidOperationException("Stop Play Mode and check for an existing house route review.");
            var visible = Array.Empty<GameObject>();
            var scene = default(Scene);
            try
            {
                if (!AssetDatabase.CopyAsset(ScenePath,copy)) throw new InvalidOperationException("Cannot duplicate saved house.");
                scene = EditorSceneManager.OpenScene(copy,OpenSceneMode.Additive);
                SceneManager.SetActiveScene(scene);
                visible = original.GetRootGameObjects().Where(g=>g.activeSelf).ToArray();
                foreach (var g in visible) g.SetActive(false);
                var root = scene.GetRootGameObjects().Single(g=>g.name=="Frank's house | three-floor greybox").transform;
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
                var flameGlass = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                flameGlass.SetColor("_BaseColor",new Color(.93f,.57f,.24f));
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
                    Fixture("Porch | oil lantern",new Vector3(EntryDoorX-.88f,1.91f,BaseZ-.37f),
                        new Vector3(EntryDoorX-.95f,2.11f,BaseZ-.09f),
                        new Vector3(EntryDoorX-.16f,.22f,BaseZ-.92f),3.24f,9.2f,77f);
                    Fixture("Yard exit | wall lantern",new Vector3(4.89f,1.91f,4.23f),
                        new Vector3(5.105f,2.11f,4.23f),new Vector3(4.13f,1.21f,YardZ-.16f),1.64f,1.40f,65f);
                    Fixture("Bottom stair | wall lantern",new Vector3(-1.13f,1.9f,-3.34f),
                        new Vector3(-1.13f,2.10f,-3.265f),new Vector3(-.63f,.63f,-4.05f),2.13f,2.6f,65f);
                    Fixture("Upper landing | wall lantern",new Vector3(3.04f,Upper+1.63f,-4.63f),
                        new Vector3(3.04f,Upper+1.83f,-4.79f),new Vector3(1.43f,Upper-.45f,-4.02f),3.35f,4.35f,74f);
                    Fixture("Key shelf | wall lantern",new Vector3(-2.73f,Upper+1.55f,4.72f),
                        new Vector3(-2.73f,Upper+1.75f,4.79f),new Vector3(-2.15f,Upper+.64f,4.58f),1.34f,1.35f,62f);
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
                    Object.DestroyImmediate(flameGlass);
                    Object.DestroyImmediate(camera.gameObject);
                }

                void Fixture(string name, Vector3 at, Vector3 mount, Vector3 aim, float range, float intensity, float angle)
                {
                    var fixture=Group(voxels,name);
                    fixture.localPosition=at;
                    foreach (float y in new[] {-.056f,.123f})
                        Detail(fixture,"Lantern cap",new Vector3(0,y,0),new Vector3(.18f,.031f,.18f),iron);
                    foreach (float x in new[] {-.071f,.071f})
                    foreach (float z in new[] {-.071f,.071f})
                        Detail(fixture,"Corner post",new Vector3(x,.038f,z),new Vector3(.019f,.16f,.019f),iron);
                    var bracket=mount-at-new Vector3(0,.139f,0);
                    Detail(fixture,"Wall bracket",new Vector3(0,.139f,0)+bracket*.5f,
                        new Vector3(.030f,.030f,bracket.magnitude),iron).localRotation=Quaternion.LookRotation(bracket);
                    var lit=Group(fixture,"Visible flame and throw").gameObject;
                    lit.SetActive(false);
                    lanterns.Add(lit);
                    Detail(lit.transform,"Amber flame core",new Vector3(0,.014f,0),new Vector3(.051f,.073f,.050f),flameGlass);
                    var flame=Group(lit.transform,"Candle flame");
                    flame.localPosition=new Vector3(0,.016f,0);
                    flame.localScale=new Vector3(1.65f,1.65f,1f);
                    var fire=flame.gameObject.AddComponent<Fire>();
                    var fireSettings=new SerializedObject(fire);
                    fireSettings.FindProperty("profile").objectReferenceValue=AssetDatabase.LoadAssetAtPath<AnimatedBillboardProfile>(
                        "Assets/Game/Art/LightSources/Fire/CandleFireProfile.asset");
                    fireSettings.ApplyModifiedPropertiesWithoutUndo();
                    var light=Group(lit.transform,"Lantern spot").gameObject.AddComponent<Light>();
                    light.transform.rotation=Quaternion.LookRotation(PlanPoint(aim)-PlanPoint(at));
                    light.type=LightType.Spot;
                    light.range=range;
                    light.intensity=intensity;
                    light.spotAngle=angle;
                    light.innerSpotAngle=angle*.66f;
                    light.color=new Color(1f,.73f,.47f);
                    light.shadows=LightShadows.None;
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
                        camera.transform.SetPositionAndRotation(PlanPoint(pos),Quaternion.LookRotation(PlanPoint(aim-pos)));
                        camera.Render();
                        var file=Evidence+"route-light-"+id+"-"+state+".png";
                        presenter.SetVector("_WorldDither",dither);
                        Graphics.Blit(target,display,presenter);
                        Save(file);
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
