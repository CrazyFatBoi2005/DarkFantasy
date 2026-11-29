using System;
using System.IO;
using System.Linq;
using DarkFantasy.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static partial class CastleHubAuthoring
    {
        public static void BuildAndCaptureBatch() { Build(); CaptureReview(); }
        [MenuItem("Dark Fantasy/Castle Hub/Open Hub")]
        public static void OpenHub()
        { if(Application.isBatchMode||EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())EditorSceneManager.OpenScene(ScenePath); }
        [MenuItem("Dark Fantasy/Castle Hub/Capture Review")]
        public static void CaptureReview()
        {
            Directory.CreateDirectory(Output);
            if(UnityEngine.SceneManagement.SceneManager.GetActiveScene().path!=ScenePath)
            {
                RequireSavedScenes("switching to the hub for review capture");
                EditorSceneManager.OpenScene(ScenePath);
            }
            var player=GameObject.Find("Player | shared offline review");bool active=player&&player.activeSelf;
            var hinge=GameObject.Find("Lantern store door | shared DoorInteract");var doorRotation=hinge?hinge.transform.localRotation:Quaternion.identity;
            var camera=new GameObject("Native hub review camera").AddComponent<Camera>();camera.enabled=false;camera.fieldOfView=68;camera.nearClipPlane=.05f;camera.farClipPlane=100;
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=RenderSettings.fogColor;
            var lampSource=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Art/LightSources/RingLantern/RingLantern_Fitting.prefab");
            var lamp=Object.Instantiate(lampSource,camera.transform);lamp.name="Shared carried lantern for review";lamp.transform.localPosition=new Vector3(.3f,-.55f,.48f);lamp.transform.localRotation=Quaternion.identity;
            float previousGrain=Shader.GetGlobalFloat("_DFWorldPixelGrain");
            float previousPalette=Shader.GetGlobalFloat("_DFPaletteStrength");
            float previousWarmth=Shader.GetGlobalFloat("_DFWarmLightPreservation");
            try
            {
                if(player)player.SetActive(false);
                if(hinge)hinge.transform.localRotation=Quaternion.Euler(0,-100,0);
                camera.fieldOfView=72;
                Capture(camera,"main",new Vector3(0,1.8f,-10.7f),new Vector3(-2.8f,3.5f,11.7f));
                camera.fieldOfView=68;
                Capture(camera,"reverse",new Vector3(0,1.8f,9.2f),new Vector3(0,3.3f,-11.8f));
                camera.fieldOfView=78;
                Capture(camera,"lower",new Vector3(15.65f,-2.15f,7.0f),new Vector3(15.65f,-2.0f,11.5f));
                camera.fieldOfView=68;
                Capture(camera,"lantern-heap",new Vector3(13.7f,-2.1f,10.2f),new Vector3(13.7f,-1.7f,14.5f));
                camera.fieldOfView=74;
                Capture(camera,"gates",new Vector3(0,1.8f,-6.3f),new Vector3(0,3.6f,-12));
                camera.fieldOfView=66;
                Capture(camera,"carpet",new Vector3(.6f,1.7f,-7.9f),new Vector3(0,.05f,-3.2f));
                camera.fieldOfView=60;
                Capture(camera,"guardians",new Vector3(0,1.8f,3.0f),new Vector3(0,2.75f,11.3f));
                camera.fieldOfView=66;
                Capture(camera,"column",new Vector3(2.5f,1.8f,-3.0f),new Vector3(6.45f,3f,0));
                camera.fieldOfView=60;
                Capture(camera,"mail-door",new Vector3(17.7f,-2.08f,7.8f),new Vector3(17.7f,-2.02f,11.13f));
                File.WriteAllText(Output+"/capture-info.txt","Native Unity Camera.Render: raw1280x720 and Readable renderer398x224 with shared PlayerRenderSettings values. EditMode, not Play footage. Shared player and store door pose restored after capture. No scene lighting/global palette modifications saved.");
                File.WriteAllText(Output+"/status.txt","captured");
                Debug.Log("[DarkFantasy] Castle hub native views captured.");
            }
            finally
            {
                if(player)player.SetActive(active);if(hinge)hinge.transform.localRotation=doorRotation;Object.DestroyImmediate(lamp);Object.DestroyImmediate(camera.gameObject);
                Shader.SetGlobalFloat("_DFWorldPixelGrain",previousGrain);Shader.SetGlobalFloat("_DFPaletteStrength",previousPalette);Shader.SetGlobalFloat("_DFWarmLightPreservation",previousWarmth);
            }
        }
        static void Capture(Camera camera,string name,Vector3 position,Vector3 target)
        {
            camera.transform.position=position;camera.transform.LookAt(target);
            Shader.SetGlobalFloat("_DFWorldPixelGrain",0);Shader.SetGlobalFloat("_DFPaletteStrength",0);Shader.SetGlobalFloat("_DFWarmLightPreservation",0);
            MagicalSignR4Review.Render(camera,Output+"/"+name+"-raw.png",1280,720,false);
            var settings=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/PlayerRenderSettings.prefab").GetComponent<ReadableRenderSettings>();
            Shader.SetGlobalFloat("_DFWorldPixelGrain",settings.Grain);Shader.SetGlobalFloat("_DFPaletteStrength",settings.PaletteStrength);Shader.SetGlobalFloat("_DFWarmLightPreservation",settings.WarmLightPreservation);
            MagicalSignR4Review.Render(camera,Output+"/"+name+"-224.png",398,224,true);
        }
    }
}
