using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using DarkFantasy.Rendering;

namespace DarkFantasy.EditorTools
{
    public static partial class FranksFarmArchitecture
    {
        const string AtmosphereRoot="Assets/Game/Art/FranksFarmAtmosphere";
        public static void ApplySleepingFarm()
        {
            var scene=SceneManager.GetActiveScene();
            if(scene.path!=ScenePath||EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Open FranksFarm outside Play.");
            Directory.CreateDirectory("output/franks-farm-v4");
            EditorSceneManager.SaveScene(scene,AssetDatabase.GenerateUniqueAssetPath("Assets/Game/Scenes/Backups/FranksFarm_before_night_atmosphere.unity"),true);
            var all=SceneObjects(scene).ToArray();
            foreach(var light in all.Select(g=>g.GetComponent<Light>()).Where(l=>l!=null))
            {
                if(light.transform.root.name=="Player")continue;
                if(light.type==LightType.Directional){light.intensity=.24f;light.color=new Color(.57f,.66f,.75f);continue;}
                var root=light.transform.root.name;
                if(root.StartsWith("Interior"))
                {
                    light.enabled=light.name.Contains("ember");light.intensity=.28f;light.range=2.3f;
                }
                else{light.intensity=.55f;light.range=4.5f;light.color=new Color(.82f,.47f,.21f);}
            }
            RenderSettings.ambientMode=AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=new Color(.065f,.082f,.105f);
            RenderSettings.ambientEquatorColor=new Color(.025f,.032f,.043f);
            RenderSettings.ambientGroundColor=new Color(.012f,.014f,.019f);
            RenderSettings.reflectionIntensity=.12f;
            RenderSettings.fog=true;RenderSettings.fogMode=FogMode.ExponentialSquared;RenderSettings.fogDensity=.033f;
            RenderSettings.fogColor=new Color(.075f,.09f,.105f);
            string texturePath=AtmosphereRoot+"/rogland_moonlit_night_2k.hdr";
            AssetDatabase.ImportAsset(texturePath,ImportAssetOptions.ForceSynchronousImport);
            var ti=(TextureImporter)AssetImporter.GetAtPath(texturePath);ti.textureShape=TextureImporterShape.Texture2D;ti.mipmapEnabled=true;ti.maxTextureSize=2048;ti.isReadable=true;ti.SaveAndReimport();
            var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            var sky=AssetDatabase.LoadAssetAtPath<Material>(AtmosphereRoot+"/FarmNightSky.mat");
            if(sky==null){sky=new Material(Shader.Find("Skybox/Panoramic"));AssetDatabase.CreateAsset(sky,AtmosphereRoot+"/FarmNightSky.mat");}
            sky.SetTexture("_MainTex",tex);sky.SetFloat("_Exposure",.12f);sky.SetColor("_Tint",new Color(.36f,.43f,.53f));sky.SetFloat("_Rotation",110);
            RenderSettings.skybox=sky;EditorUtility.SetDirty(sky);
            foreach(var camera in all.Select(g=>g.GetComponent<Camera>()).Where(c=>c!=null))
            {camera.clearFlags=CameraClearFlags.Skybox;camera.backgroundColor=RenderSettings.fogColor;}
            ConfigureFarmMist(scene);
            var pixels=tex.GetPixels();int best=0;float peak=0;
            for(int i=0;i<pixels.Length;i++){float e=pixels[i].maxColorComponent;if(e>peak){peak=e;best=i;}}
            File.WriteAllText("output/franks-farm-v4/sky-info.txt","Moon peak UV "+(best%tex.width/(float)tex.width)+","+(best/tex.width/(float)tex.height)+" peak="+peak);
            LoadArchitectureMaterials();
            if(!scene.GetRootGameObjects().Any(g=>g.name=="Atmosphere | Abandoned exterior details"))
            {
                Group("Atmosphere | Abandoned exterior details");
                var dead=Material("Blackened climbing roots",null,new Color(.075f,.065f,.045f));
                // Branching dry creepers break up broad, clean walls at a readable silhouette scale.
                foreach(float x in new[]{-10.5f,5.2f,19.5f})
                {
                    Vector3 p=new Vector3(x,.35f,-.54f);
                    for(int i=0;i<6;i++)
                    {
                        Vector3 q=p+new Vector3(i%2==0?.35f:-.2f,.7f,0);Beam("Dry climbing vine",p,q,.075f,dead);
                        if(i%2==0)Beam("Dead vine branch",q,q+new Vector3(-.7f,.42f,-.02f),.045f,dead);
                        p=q;
                    }
                }
                // A small, uneven service shelter makes the facade feel inhabited over time.
                foreach(float x in new[]{-19.5f,-13.2f})Box("Weathered service awning post",new Vector3(x,1.25f,-1.5f),new Vector3(.17f,2.5f,.17f),wood);
                for(int i=0;i<12;i++)
                {
                    var plank=Box("Uneven awning plank",new Vector3(-19.5f+i*.56f,2.65f+(i%3)*.035f,.55f),new Vector3(.53f,.10f,4.3f-(i%4)*.15f),wood,false);
                    plank.transform.rotation=Quaternion.Euler(-9,0,0);
                }
                Beam("Awning front brace",new Vector3(-19.6f,2.5f,-1.5f),new Vector3(-13,2.5f,-1.5f),.16f,wood);
                Prop("Barrel",new Vector3(-18,0,-.2f),1.1f,0,true);Prop("FarmCrate_Empty",new Vector3(-16.5f,0,1),.65f,8,true);
                for(int i=0;i<7;i++)
                {
                    var board=Box("Stacked repair plank",new Vector3(10.5f+i*.10f,.85f,-1.2f+i*.15f),new Vector3(.21f,1.8f,.07f),wood,false);board.transform.rotation=Quaternion.Euler(-15,0,8);
                }
                PersistMeshes();
            }
            if(!scene.GetRootGameObjects().Any(g=>g.name=="Atmosphere | Traces of a sleeping household"))
            {
                Group("Atmosphere | Traces of a sleeping household");
                Prop("Cabinet",new Vector3(-10.8f,.54f,19),2.1f,90,true);
                Prop("Bookcase_2",new Vector3(-10.8f,.54f,13),2.2f,90,true);
                Prop("Chest_Wood",new Vector3(-10.3f,4.34f,10),.75f,0,true);
                Prop("Bag",new Vector3(20,.54f,22),.65f,30,true);
                Prop("Bag",new Vector3(19,.54f,22.6f),.55f,-20,true);
                Prop("Peg_Rack",new Vector3(-3.25f,2.1f,3),.45f,-90);
                Prop("Bucket_Wooden_1",new Vector3(-11,.54f,6.7f),.5f,0,true);
                Prop("Mug",new Vector3(-7.9f,1.54f,12),.17f,12);
                Prop("Book_Stack_1",new Vector3(-6.6f,1.54f,12.8f),.22f,18);
                Prop("Cauldron",new Vector3(-20.6f,.95f,18),.55f,0);
                for(int i=0;i<3;i++)Prop("Chandelier",new Vector3(0,3.45f,4+i*7),.6f,i*12);
                Prop("Banner_1_Cloth",new Vector3(-10.8f,5.1f,.4f),1.4f,0);
                Prop("Vase_Rubble_Medium",new Vector3(-10.2f,.54f,3),.3f,0);
                PersistMeshes();
            }
            // Remove the unused suspended bars from early dressing passes.
            foreach(var bar in SceneObjects(scene).Where(g=>g.name=="Hide drying crossbar").ToArray())UnityEngine.Object.DestroyImmediate(bar);
            AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
            ValidateFarmV3();
            File.WriteAllText("output/franks-farm-v4/complete.txt","Night sky, sleeping lights, fog and exterior details saved.");
            Debug.Log("[FarmV4] Night atmosphere saved; interior lamps off, ember only; panorama and dedicated depth mist enabled.");
        }
        static void ConfigureFarmMist(Scene scene)
        {
            const string rendererPath=AtmosphereRoot+"/FarmReadableRenderer.asset";
            var data=AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
            if(data==null)
            {
                var source=AssetDatabase.LoadAssetAtPath<UniversalRendererData>(ReadableRendererSetup.RendererPath);
                data=UnityEngine.Object.Instantiate(source);data.name="Farm readable renderer";data.rendererFeatures.Clear();AssetDatabase.CreateAsset(data,rendererPath);
                foreach(var feature in source.rendererFeatures)
                {
                    var copy=UnityEngine.Object.Instantiate(feature);copy.name=feature.name;AssetDatabase.AddObjectToAsset(copy,data);data.rendererFeatures.Add(copy);
                    if(copy is FullScreenPassRendererFeature pass && copy.name==FogSetup.FeatureName)
                    {
                        var mat=new Material(Shader.Find("Hidden/DarkFantasy/FarmMist"));mat.name="Farm exterior mist";
                        AssetDatabase.AddObjectToAsset(mat,data);pass.passMaterial=mat;pass.SetActive(true);EditorUtility.SetDirty(pass);
                    }
                }
                data.SetDirty();EditorUtility.SetDirty(data);
            }
            var camera=SceneObjects(scene).Select(g=>g.GetComponent<ReadableRendererPreview>()).First(c=>c!=null);
            var so=new SerializedObject(camera);var pipeline=(UniversalRenderPipelineAsset)so.FindProperty("pipeline").objectReferenceValue;
            var rp=new SerializedObject(pipeline);var list=rp.FindProperty("m_RendererDataList");int slot=-1;
            for(int i=0;i<list.arraySize;i++)if(list.GetArrayElementAtIndex(i).objectReferenceValue==data)slot=i;
            if(slot<0){slot=list.arraySize++;list.GetArrayElementAtIndex(slot).objectReferenceValue=data;rp.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(pipeline);}
            so.FindProperty("readableIndex").intValue=slot;so.ApplyModifiedPropertiesWithoutUndo();camera.GetComponent<Camera>().GetUniversalAdditionalCameraData().SetRenderer(slot);
            var fog=SceneObjects(scene).Select(g=>g.GetComponent<FogController>()).FirstOrDefault(c=>c!=null);
            if(fog==null)fog=new GameObject("Farm exterior mist controller").AddComponent<FogController>();
            fog.Background=new FogState(.91f,new Color(.14f,.17f,.18f),7,52,1);
            // This scene uses its depth-aware exterior pass; avoid double fog on Lit materials.
            RenderSettings.fog=false;
        }
    }
}
