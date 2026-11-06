using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace UHPA.Playground.Editor
{
    public static class LabSurfaceSceneSetup
    {
        public const string ScenePath="Assets/UHPAPlayground/Scenes/SurfaceContactLab.unity";
        [MenuItem("UHPA/Playground/Open Surface Contact Lab")]
        public static void Open()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Stop Play first.");
            for(int i=0;i<SceneManager.sceneCount;i++)if(SceneManager.GetSceneAt(i).isDirty)throw new InvalidOperationException("Save every modified loaded scene first.");
            if(System.IO.File.Exists(ScenePath)){EditorSceneManager.OpenScene(ScenePath);EnsureVisualReferences();return;}
            var matrix=AssetDatabase.LoadAssetAtPath<DamageRiskMatrix>(LabFixtureBuilder.MatrixPath);if(matrix==null)throw new InvalidOperationException("Build lab fixtures first.");
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);var root=new GameObject("UHPA Surface Contact Lab");root.AddComponent<LabOwnedObject>().Initialize("uhpa.surface-lab.v1");root.AddComponent<LabSurfacePoseDemo>().Configure(matrix);
            var light=new GameObject("Surface lab key").AddComponent<Light>();light.type=LightType.Directional;light.intensity=1.5f;light.transform.rotation=Quaternion.Euler(45,-25,0);
            var camera=new GameObject("Main Camera").AddComponent<Camera>();camera.tag="MainCamera";camera.transform.position=new Vector3(-4,3,-6);camera.transform.LookAt(Vector3.up);RenderSettings.ambientLight=new Color(.4f,.4f,.45f);
            EditorSceneManager.SaveScene(scene,ScenePath);EnsureVisualReferences();
        }
        private static void EnsureVisualReferences()
        {
            var scene=SceneManager.GetActiveScene();if(scene.path!=ScenePath)throw new InvalidOperationException("Open the owned surface scene first.");
            var owner=GameObject.Find("UHPA Surface Contact Lab");if(owner==null||owner.transform.Find("Visual references without colliders")!=null)return;
            var refs=new GameObject("Visual references without colliders");refs.transform.SetParent(owner.transform);
            var wall=AssetDatabase.LoadAssetAtPath<Material>("Assets/UHPAPlayground/Data/HealthyLabFloor.mat");var line=AssetDatabase.LoadAssetAtPath<Material>("Assets/UHPAPlayground/Data/HealthyLabGrid.mat");
            void Shape(string label,Vector3 point,Vector3 size,Material mat)
            {var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=label;go.transform.SetParent(refs.transform);go.transform.position=point;go.transform.localScale=size;UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());go.GetComponent<Renderer>().sharedMaterial=mat;}
            Shape("World reference wall",new Vector3(0,2,4),new Vector3(10,4,.1f),wall);
            for(int i=-5;i<=5;i++)Shape("Vertical reference",new Vector3(i,2,3.94f),new Vector3(.025f,4,.01f),line);
            for(int i=0;i<=8;i++)Shape("Horizontal reference",new Vector3(0,i*.5f,3.94f),new Vector3(10,.025f,.01f),line);
            EditorSceneManager.SaveScene(scene,ScenePath);
        }
    }
}
