using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTools
{
    public static partial class FranksFarmArchitecture
    {
        public static void AddWindowMoonlight()
        {
            var scene=SceneManager.GetActiveScene();
            if(scene.path!=ScenePath||EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Open FranksFarm outside Play.");
            Directory.CreateDirectory("output/franks-farm-moonlight");
            EditorSceneManager.SaveScene(scene,AssetDatabase.GenerateUniqueAssetPath("Assets/Game/Scenes/Backups/FranksFarm_before_window_moonlight.unity"),true);
            const string name="Lighting | Sleeping house window moonlight";
            var old=scene.GetRootGameObjects().FirstOrDefault(g=>g.name==name);if(old!=null)UnityEngine.Object.DestroyImmediate(old);
            var root=new GameObject(name).transform;
            string path=AtmosphereRoot+"/WindowMoonCookie.png";
            // A soft aperture and mullion cross shape the light without adding emissive windows.
            var texture=new Texture2D(64,64,TextureFormat.RGBA32,false,true);
            for(int y=0;y<64;y++)for(int x=0;x<64;x++)
            {
                float u=(x+.5f)/64f,v=(y+.5f)/64f;
                float edge=Mathf.Min(Mathf.Min(u,1-u),Mathf.Min(v,1-v));
                float frame=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.09f,.16f,edge));
                float bar=Mathf.Min(Mathf.Abs(u-.5f),Mathf.Abs(v-.55f));
                float value=frame*Mathf.Lerp(.16f,1,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.018f,.04f,bar)));
                texture.SetPixel(x,y,new Color(value,value,value,value));
            }
            texture.Apply();File.WriteAllBytes(path,texture.EncodeToPNG());UnityEngine.Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);importer.sRGBTexture=false;importer.wrapMode=TextureWrapMode.Clamp;importer.mipmapEnabled=false;importer.SaveAndReimport();
            var cookie=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            Action<string,Vector3,Vector3,float,float> spot=(label,position,target,intensity,range)=>
            {
                var light=new GameObject(label).AddComponent<Light>();light.transform.SetParent(root);light.transform.position=position;
                light.transform.rotation=Quaternion.LookRotation(target-position);light.type=LightType.Spot;
                light.color=new Color(.66f,.76f,.89f);light.intensity=intensity*3f;light.range=range;
                light.spotAngle=92;light.innerSpotAngle=65;light.cookie=cookie;light.shadows=LightShadows.Soft;
                light.shadowBias=.025f;light.shadowNormalBias=.08f;
            };
            spot("Kitchen west window moon",new Vector3(-21.65f,2.95f,9),new Vector3(-16,.8f,11),2.1f,10);
            spot("Kitchen rear west moon",new Vector3(-21.65f,2.95f,17),new Vector3(-16.5f,1,18.7f),1.8f,9);
            spot("Parlour front window moon",new Vector3(-8,2.95f,.35f),new Vector3(-6,.9f,5),1.5f,9);
            spot("Stair room front moon",new Vector3(8,2.95f,.35f),new Vector3(6,1.2f,5),1.7f,9);
            spot("Tools front window moon",new Vector3(17,2.95f,.35f),new Vector3(17,.9f,6),1.4f,9);
            spot("Nursery west window moon",new Vector3(-11.65f,6.65f,6),new Vector3(-7,4.7f,8),1.7f,8);
            spot("Gallery west window moon",new Vector3(-11.65f,6.65f,18),new Vector3(-6.8f,4.7f,18.5f),1.6f,9);
            // Weak short-range bounce keeps furniture edges visible between the direct pools.
            foreach(var p in new[]{new Vector3(-19,1.9f,12),new Vector3(-7,1.8f,3),new Vector3(7,1.9f,3),new Vector3(-9,5.6f,6),new Vector3(-9,5.8f,18)})
            {
                var light=new GameObject("Soft window bounce").AddComponent<Light>();light.transform.SetParent(root);light.transform.position=p;
                light.type=LightType.Point;light.color=new Color(.54f,.65f,.8f);light.intensity=.48f;light.range=5;
                light.shadows=LightShadows.None;
            }
            FranksFarmPaletteAudit.Audit();
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
            File.WriteAllText("output/franks-farm-moonlight/complete.txt","7 window moon spots, 5 weak bounce lights. Palette/ambient/lamps unchanged.\n");
            Debug.Log("[FarmMoonlight] Window pools added; practical lamps remain off, Ashen Night verified.");
        }
    }
}
