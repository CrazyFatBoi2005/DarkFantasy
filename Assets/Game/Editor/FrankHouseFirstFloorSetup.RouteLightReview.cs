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
                var installed = root.Find(MountedLightingName);
                if (installed)
                {
                    Object.DestroyImmediate(installed.gameObject);
                    root.Find("Second floor/Key marker | placeholder").gameObject.SetActive(true);
                    sun.intensity = 1.5f;
                    sun.shadowStrength = 1f;
                    SetHouseAmbient(new Color(.38f,.39f,.42f),1f);
                }
                // Keep the doors in identical positions throughout the comparison.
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
                    Draw("before");
                    var porchFire=InstallHouseLighting(root,sun);
                    Draw("after");
                    if (!porchFire.HasMaterial || !porchFire.IsLit)
                        throw new InvalidOperationException("The shared lantern flame did not start.");
                    const string flameFrames="output/frank-route-light/lantern";
                    Directory.CreateDirectory(flameFrames);
                    var porchEye=new Vector3(4.08f,1.69f,-6.39f);
                    var porchAim=new Vector3(EntryDoorX-1.18f,2.02f,BaseZ-.37f);
                    for (int i=0;i<24;i++)
                    {
                        porchFire.DrawMaterial.SetFloat("_StartedAt",Time.realtimeSinceStartup-i/12f);
                        RenderAt(porchEye,porchAim,$"{flameFrames}/{i:000}.png");
                    }
                    RenderAt(new Vector3(1.42f,2.05f,BaseZ-1.27f),porchAim,Evidence+"route-lantern-mount-side.png");
                    Debug.Log($"[DarkFantasy] Captured eight house lighting pairs with player renderer index {index}, {columns}×{lines}, PixelPresent dither {dither.x} / {dither.y}, palette {source.PaletteStrength}.");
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
                    Object.DestroyImmediate(camera.gameObject);
                }

                void Draw(string state)
                {
                    View("01-porch",new Vector3(5.68f,1.62f,-8.24f),new Vector3(EntryDoorX,1.15f,BaseZ-.3f));
                    View("02-hall",new Vector3(4.06f,1.60f,-4.28f),new Vector3(4.05f,1.29f,.23f));
                    View("03-hearth",new Vector3(7.92f,1.33f,-.08f),new Vector3(6.20f,.63f,-2.05f));
                    View("04-stair",new Vector3(-3.30f,1.62f,-4.06f),new Vector3(.86f,2.39f,-4.03f));
                    View("05-key",new Vector3(-2.10f,Upper+1.53f,2.23f),new Vector3(-2.19f,Upper+.95f,4.48f));
                    View("06-living",new Vector3(-5.98f,1.58f,-.66f),new Vector3(Left+.07f,1.32f,-2.98f));
                    View("07-cellar",new Vector3(4.62f,Lower+1.6f,-2.18f),new Vector3(4.32f,Lower+1.05f,BaseZ+.15f));
                    View("08-workshop",new Vector3(6.17f,Lower+1.55f,-.38f),new Vector3(7.62f,Lower+1.50f,1.60f));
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
