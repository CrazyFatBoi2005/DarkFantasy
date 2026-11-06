using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace UHPA.Playground.Editor
{
    public static class LabJointAirSceneSetup
    {
        public const string ScenePath="Assets/UHPAPlayground/Scenes/JointAirClearanceLab.unity";
        [MenuItem("UHPA/Playground/Open Joint Air Clearance Lab")]
        public static void Open()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Stop Play first.");for(int i=0;i<SceneManager.sceneCount;i++)if(SceneManager.GetSceneAt(i).isDirty)throw new InvalidOperationException("Save modified scenes before opening the lab.");
            if(System.IO.File.Exists(ScenePath)){EditorSceneManager.OpenScene(ScenePath);return;}
            var matrix=AssetDatabase.LoadAssetAtPath<DamageRiskMatrix>("Assets/UHPAPlayground/Data/Scenarios/DamageRiskMatrix.asset");if(matrix==null)throw new InvalidOperationException("Build lab fixtures first.");
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);var root=new GameObject("UHPA Joint Air Lab");root.AddComponent<LabOwnedObject>().Initialize("uhpa.joint-air-lab.v1");var demo=root.AddComponent<LabJointAirDemo>();
            var camera=new GameObject("Main Camera").AddComponent<Camera>();camera.tag="MainCamera";camera.transform.position=new Vector3(-3,3,-4);camera.transform.LookAt(Vector3.up*2);camera.backgroundColor=new Color(.08f,.1f,.14f);camera.clearFlags=CameraClearFlags.SolidColor;demo.Configure(matrix,camera);
            var light=new GameObject("Key light").AddComponent<Light>();light.type=LightType.Directional;light.intensity=1.5f;light.transform.rotation=Quaternion.Euler(45,-30,0);RenderSettings.ambientLight=new Color(.5f,.5f,.55f);
            var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);floor.name="Strict floor below air clinic";floor.layer=31;floor.transform.position=Vector3.down*.25f;floor.transform.localScale=new Vector3(6,.5f,6);var material=AssetDatabase.LoadAssetAtPath<Material>("Assets/UHPAPlayground/Data/HealthyLabFloor.mat");if(material!=null)floor.GetComponent<Renderer>().sharedMaterial=material;
            EditorSceneManager.SaveScene(scene,ScenePath);Debug.Log("[DarkFantasy] UHPA joint-air lab ready: 3 fixtures, strict floor, owned calibration bodies.");
        }
    }
}
