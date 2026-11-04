using System;
using System.IO;
using DarkFantasy.Checks;
using DarkFantasy.Equipment;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTools
{
    public static class ImmersiveDiceCheckSetup
    {
        public const string ScenePath = "Assets/Game/Scenes/Tests/ImmersiveDiceCheckLab.unity";
        [MenuItem("Dark Fantasy/Checks/Build Dice Check Lab")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play before building the lab.");
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
            { Debug.Log("[DarkFantasy] Dice check lab preserved: 0 scenes changed."); return; }
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            var previous = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(scene);
                var camera = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
                camera.tag = "MainCamera"; camera.transform.position = new Vector3(0, 1.6f, -4);
                camera.GetComponent<Camera>().backgroundColor = new Color(.045f, .055f, .06f);
                camera.GetComponent<Camera>().clearFlags = CameraClearFlags.SolidColor;
                var light = new GameObject("Moon", typeof(Light)); light.GetComponent<Light>().type = LightType.Directional;
                light.transform.rotation = Quaternion.Euler(35, -25, 0);
                var floor = GameObject.CreatePrimitive(PrimitiveType.Plane); floor.name = "Lab Floor";
                floor.transform.localScale = Vector3.one * 2;
                var subject = GameObject.CreatePrimitive(PrimitiveType.Cube); subject.name = "Focus Marker";
                subject.transform.position = new Vector3(0, 1, 3); subject.transform.localScale = new Vector3(.7f, 2, .7f);
                var player = new GameObject("Local Check Subject", typeof(PlayerEquipment), typeof(PlayerCharacteristics), typeof(ImmersiveDiceCheck), typeof(DiceCheckDemo));
                var playerClass = AssetDatabase.LoadAssetAtPath<ClassDefinition>("Assets/Game/Data/ItemMechanicsLab/Mage.asset");
                if (playerClass != null) player.GetComponent<PlayerCharacteristics>().SetClass(playerClass);
                // EquipmentState is runtime state; persist the existing class reference on PlayerEquipment.
                var equipment = new SerializedObject(player.GetComponent<PlayerEquipment>());
                var classProperty = equipment.FindProperty("initialClass");
                if (classProperty != null) { classProperty.objectReferenceValue = playerClass; equipment.ApplyModifiedPropertiesWithoutUndo(); }
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
                if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
            }
            AssetDatabase.SaveAssets(); Debug.Log("[DarkFantasy] Dice check lab created: 1 scene, 1 reusable presenter, 1 local demo.");
        }
        [MenuItem("Dark Fantasy/Checks/Open Dice Check Lab")]
        public static void Open()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            Build();
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(ScenePath);
        }
    }
}
