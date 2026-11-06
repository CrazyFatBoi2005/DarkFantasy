using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace UHPA.Playground.Editor
{
    public static class LabPlatformSceneSetup
    {
        public const string ScenePath="Assets/UHPAPlayground/Scenes/PlatformLocomotionLab.unity";
        [MenuItem("UHPA/Playground/Open Platform Locomotion Lab")]
        public static void Open()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play first.");
            for(int i=0;i<SceneManager.sceneCount;i++)
                if(SceneManager.GetSceneAt(i).isDirty)throw new InvalidOperationException("Save every modified loaded scene before opening the platform lab.");
            if(System.IO.File.Exists(ScenePath)){EditorSceneManager.OpenScene(ScenePath);return;}
            var matrix=AssetDatabase.LoadAssetAtPath<DamageRiskMatrix>(LabFixtureBuilder.MatrixPath);
            if(matrix==null)throw new InvalidOperationException("Build lab fixtures first.");
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            const string gaitPath="Assets/UHPAPlayground/Data/Profiles/HealthyGait-candidate.asset";
            var gait=AssetDatabase.LoadAssetAtPath<UHPA.Locomotion.HumanoidGaitProfile>(gaitPath);
            if(gait==null){gait=ScriptableObject.CreateInstance<UHPA.Locomotion.HumanoidGaitProfile>();AssetDatabase.CreateAsset(gait,gaitPath);}
            var root=new GameObject("UHPA Healthy Lab");root.AddComponent<LabOwnedObject>().Initialize("uhpa.platform-lab.v1");var demo=root.AddComponent<LabHealthyDemo>();demo.Configure(matrix,new Vector3(0,.01f,0),gait);
            var platform=new GameObject("Rigid diagnostic platform — horizontal + yaw");platform.transform.SetParent(root.transform);platform.AddComponent<LabSurfaceIdentity>().Initialize("uhpa.platform-lab.plate");demo.ConfigurePlatform(platform.transform);
            var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);floor.name="Flat diagnostic floor";floor.transform.SetParent(platform.transform);floor.transform.position=Vector3.down*.25f;floor.transform.localScale=new Vector3(24,.5f,24);
            const string materialPath="Assets/UHPAPlayground/Data/HealthyLabFloor.mat";
            var material=AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if(material==null){material=new Material(Shader.Find("Universal Render Pipeline/Lit"));material.SetColor("_BaseColor",new Color(.22f,.25f,.3f));AssetDatabase.CreateAsset(material,materialPath);}
            floor.GetComponent<Renderer>().sharedMaterial=material;
            const string gridPath="Assets/UHPAPlayground/Data/HealthyLabGrid.mat";
            var grid=AssetDatabase.LoadAssetAtPath<Material>(gridPath);
            if(grid==null){grid=new Material(Shader.Find("Universal Render Pipeline/Unlit"));grid.SetColor("_BaseColor",new Color(.28f,.32f,.38f));AssetDatabase.CreateAsset(grid,gridPath);}
            for(int i=-10;i<=10;i++)for(int axis=0;axis<2;axis++)
            {var line=GameObject.CreatePrimitive(PrimitiveType.Cube);line.name="Floor reference line";line.transform.SetParent(platform.transform);line.transform.position=axis==0?new Vector3(i,.012f,0):new Vector3(0,.012f,i);line.transform.localScale=axis==0?new Vector3(.04f,.003f,22):new Vector3(22,.003f,.04f);UnityEngine.Object.DestroyImmediate(line.GetComponent<Collider>());var lineRenderer=line.GetComponent<Renderer>();lineRenderer.sharedMaterial=grid;lineRenderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;lineRenderer.receiveShadows=false;}
            // Fixed world references make carrier motion visible; they are outside the contact slab.
            for(int i=0;i<4;i++){var pillar=GameObject.CreatePrimitive(PrimitiveType.Cube);pillar.name="World reference pillar";pillar.transform.SetParent(root.transform);pillar.transform.position=new Vector3(i%2==0?-13:13,2,i<2?-8:8);pillar.transform.localScale=new Vector3(1,4,1);UnityEngine.Object.DestroyImmediate(pillar.GetComponent<Collider>());pillar.GetComponent<Renderer>().sharedMaterial=material;}
            var light=new GameObject("Healthy lab key").AddComponent<Light>();light.type=LightType.Directional;light.intensity=1.5f;light.transform.rotation=Quaternion.Euler(45,-25,0);
            var camera=new GameObject("Main Camera").AddComponent<Camera>();camera.tag="MainCamera";camera.transform.position=new Vector3(-4,3,-6);camera.transform.LookAt(Vector3.up);
            RenderSettings.ambientLight=new Color(.4f,.4f,.45f);
            if(!AssetDatabase.IsValidFolder("Assets/UHPAPlayground/Scenes"))AssetDatabase.CreateFolder("Assets/UHPAPlayground","Scenes");
            EditorSceneManager.SaveScene(scene,ScenePath);
        }
    }
}
