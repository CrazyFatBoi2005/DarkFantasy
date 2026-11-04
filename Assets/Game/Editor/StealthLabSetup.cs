using System;
using System.Linq;
using DarkFantasy.Stealth;
using DarkFantasy.Equipment;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTools
{
    public static class StealthLabSetup
    {
        public const string ScenePath = "Assets/Game/Scenes/Tests/StealthLab.unity";
        [MenuItem("Dark Fantasy/Stealth/Build Stealth Lab")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play before building the lab.");
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null) { Debug.Log("[DarkFantasy] Stealth lab already exists; preserved."); return; }
            var previous = SceneManager.GetActiveScene();
            var source = EditorSceneManager.OpenPreviewScene("Assets/Game/Scenes/Tests/DarkFantasy_Test.unity");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(scene);
                var roots = source.GetRootGameObjects();
                var playerSource = roots.First(r => r.name == "Player");
                var npcSource = roots.First(r => r.name == "Stone_Target_Zombie");
                var player = UnityEngine.Object.Instantiate(playerSource);
                SceneManager.MoveGameObjectToScene(player, scene);
                player.name = "Player"; player.transform.SetPositionAndRotation(new Vector3(0,.02f,-5), Quaternion.identity);
                foreach (var behaviour in player.GetComponents<MonoBehaviour>())
                    if (behaviour.GetType().Name.StartsWith("ItemInspection")
                        || behaviour.GetType().Name == "QuestSheetViewer") behaviour.enabled = false;
                foreach (var held in player.GetComponentsInChildren<DarkFantasy.Items.HeldItem>(true))
                    UnityEngine.Object.DestroyImmediate(held.gameObject);
                var playerHands = player.GetComponent<DarkFantasy.Items.ItemHands>();
                playerHands.enabled = true;
                var playerHandSettings = new SerializedObject(playerHands);
                playerHandSettings.FindProperty("startingItem").objectReferenceValue = null;
                playerHandSettings.ApplyModifiedPropertiesWithoutUndo();
                var target = player.GetComponent<StealthTarget>();
                if (target == null) target = player.AddComponent<StealthTarget>();
                var characteristics = player.GetComponent<PlayerCharacteristics>();
                if (characteristics == null) characteristics = player.AddComponent<PlayerCharacteristics>();
                var strongman = AssetDatabase.LoadAssetAtPath<ClassDefinition>("Assets/Game/Data/ItemMechanicsLab/Strongman.asset");
                var rogue = AssetDatabase.LoadAssetAtPath<ClassDefinition>("Assets/Game/Data/ItemMechanicsLab/Rogue.asset");
                SetModifier(strongman,-2); SetModifier(rogue,2);
                var equipmentSettings = new SerializedObject(characteristics.Equipment);
                equipmentSettings.FindProperty("initialClass").objectReferenceValue = null;
                equipmentSettings.FindProperty("initialItems").arraySize = 0;
                equipmentSettings.ApplyModifiedPropertiesWithoutUndo();
                characteristics.SetClass(null);
                var controls = new GameObject("Stealth laboratory").AddComponent<StealthLabControls>();
                var settings = new SerializedObject(controls);
                settings.FindProperty("player").objectReferenceValue = target;
                settings.FindProperty("characteristics").objectReferenceValue = characteristics;
                settings.FindProperty("strongman").objectReferenceValue = strongman;
                settings.FindProperty("rogue").objectReferenceValue = rogue;
                settings.ApplyModifiedPropertiesWithoutUndo();
                for (int i = 0; i < 2; i++)
                {
                    var npc = UnityEngine.Object.Instantiate(npcSource);
                    SceneManager.MoveGameObjectToScene(npc,scene);
                    npc.name = i == 0 ? "Страж" : "Внимательный страж";
                    npc.transform.SetPositionAndRotation(i == 0 ? new Vector3(0,.02f,4) : new Vector3(7,.02f,0),
                        Quaternion.Euler(0,i == 0 ? 180 : 270,0));
                    foreach (var camera in npc.GetComponentsInChildren<Camera>(true)) UnityEngine.Object.DestroyImmediate(camera.gameObject);
                    foreach (var held in npc.GetComponentsInChildren<DarkFantasy.Items.HeldItem>(true)) UnityEngine.Object.DestroyImmediate(held.gameObject);
                    var animator = npc.GetComponentInChildren<Animator>();
                    var head = animator.GetBoneTransform(HumanBodyBones.Head);
                    var vision = npc.AddComponent<NpcVision>(); vision.ConfigureNeutralHead(head);
                    var visionSettings = new SerializedObject(vision); visionSettings.FindProperty("attention").intValue = i * 3; visionSettings.ApplyModifiedPropertiesWithoutUndo();
                    var debug = npc.AddComponent<StealthDebugView>();
                    var debugSettings = new SerializedObject(debug); debugSettings.FindProperty("panelIndex").intValue = i; debugSettings.ApplyModifiedPropertiesWithoutUndo();
                    var sweep = npc.AddComponent<StealthHeadSweep>(); var sweepSettings = new SerializedObject(sweep);
                    sweepSettings.FindProperty("head").objectReferenceValue = head; sweepSettings.ApplyModifiedPropertiesWithoutUndo();
                }
                var mannequinSource = roots.FirstOrDefault(r => r.name == "Patrol_Zombie_90deg");
                if (mannequinSource != null)
                {
                    var mannequin = UnityEngine.Object.Instantiate(mannequinSource);
                    SceneManager.MoveGameObjectToScene(mannequin, scene);
                    mannequin.name = "Stealth_Gait_Mannequin";
                    mannequin.transform.position = new Vector3(-6,.02f,-4);
                    var patrolSettings = new SerializedObject(mannequin.GetComponent<DarkFantasy.Locomotion.PlatformPatrol>());
                    patrolSettings.FindProperty("pointA").vector3Value = new Vector3(-6,.02f,-4);
                    patrolSettings.FindProperty("pointB").vector3Value = new Vector3(-6,.02f,4);
                    patrolSettings.ApplyModifiedPropertiesWithoutUndo();
                    var throwing = mannequin.GetComponent<DarkFantasy.Items.MannequinThrowDemo>();
                    if (throwing != null) throwing.enabled = false;
                    var handSettings = new SerializedObject(mannequin.GetComponent<DarkFantasy.Items.ItemHands>());
                    handSettings.FindProperty("startingItem").objectReferenceValue = null;
                    handSettings.ApplyModifiedPropertiesWithoutUndo();
                    foreach (var held in mannequin.GetComponentsInChildren<DarkFantasy.Items.HeldItem>(true))
                        UnityEngine.Object.DestroyImmediate(held.gameObject);
                }
                string[] propNames = { "Practice_Stone_1", "Heavy_Practice_Crate" };
                for (int i=0;i<propNames.Length;i++)
                {
                    var original = roots.FirstOrDefault(r=>r.name==propNames[i]);
                    if(original==null) continue;
                    var prop = UnityEngine.Object.Instantiate(original);
                    SceneManager.MoveGameObjectToScene(prop,scene);
                    prop.name = "Stealth_" + propNames[i];
                    prop.transform.position = new Vector3(i==0?-.65f:.7f,.18f,-4.2f);
                }
                var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Materials/HeavyPracticeCrate.mat");
                Box("Ground",new Vector3(0,-.15f,0),new Vector3(26,.3f,26),material);
                var capsule = player.GetComponent<CharacterController>();
                float gap = Mathf.Max(capsule.height*.6f,capsule.radius*2f)+.10f;
                Box("Crawl tunnel roof",new Vector3(-3,gap+.12f,-3.8f),new Vector3(1.8f,.24f,3.5f),material);
                for(int side=-1;side<=1;side+=2)
                    Box("Crawl tunnel side " + side,new Vector3(-3+side*.87f,gap*.5f,-3.8f),
                        new Vector3(.12f,gap,3.5f),material);
                Box("Full cover",new Vector3(-1,1.2f,-1),new Vector3(3,2.4f,.4f),material);
                Box("Partial cover",new Vector3(3,.4f,-2),new Vector3(2,.8f,.4f),material);
                Box("Second full cover",new Vector3(4,1.2f,2.5f),new Vector3(.4f,2.4f,3),material);
                var light = new GameObject("Sun").AddComponent<Light>(); light.type = LightType.Directional; light.intensity = 1.2f;
                light.transform.rotation = Quaternion.Euler(45,-25,0);
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = new Color(.55f,.6f,.65f);
                EditorSceneManager.SaveScene(scene,ScenePath);
                AssetDatabase.SaveAssets();
                Debug.Log("[DarkFantasy] Stealth lab: 1 player, 2 head-driven observers, 3 cover objects; class modifiers -2/+2.");
            }
            finally
            {
                SceneManager.SetActiveScene(previous);
                EditorSceneManager.CloseScene(scene,true);
                EditorSceneManager.ClosePreviewScene(source);
            }
        }
        [MenuItem("Dark Fantasy/Stealth/Open Stealth Lab")]
        public static void Open()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build(); EditorSceneManager.OpenScene(ScenePath);
        }
        private static void SetModifier(ClassDefinition definition, int value)
        {
            if (definition == null) throw new InvalidOperationException("Missing class definition.");
            var settings = new SerializedObject(definition);
            settings.FindProperty("stealthModifier").intValue = value; settings.ApplyModifiedPropertiesWithoutUndo();
        }
        private static void Box(string name,Vector3 position,Vector3 size,Material material)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube); box.name = name;
            box.transform.position = position; box.transform.localScale = size;
            if (material != null) box.GetComponent<Renderer>().sharedMaterial = material;
        }
    }
}
