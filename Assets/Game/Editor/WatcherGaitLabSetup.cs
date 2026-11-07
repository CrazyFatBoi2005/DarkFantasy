using DarkFantasy.Locomotion;
using UHPA.Animation;
using UHPA.Anatomy;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace DarkFantasy.EditorTools
{
    public static class WatcherGaitLabSetup
    {
        public const string ScenePath="Assets/Game/Scenes/Tests/WatcherGaitLab.unity";
        [MenuItem("Dark Fantasy/Watcher/Open Gait Scene")]
        public static void Open()
        {
            if(EditorApplication.isPlaying) {Debug.LogWarning("Stop Play Mode to open the gait scene.");return;}
            WatcherMotionLab.Close();
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            if(AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath)) {EditorSceneManager.OpenScene(ScenePath);return;}
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var floorMat=Material("WatcherLabFloor",new Color(.17f,.19f,.18f));
            var bodyMat=Material("WatcherLabBody",Color.white);
            var original=AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/Watcher/Watcher_Matte.mat");
            bodyMat.SetTexture("_BaseMap",original.HasProperty("_BaseMap")?original.GetTexture("_BaseMap"):original.mainTexture);
            EditorUtility.SetDirty(bodyMat);
            var floor=GameObject.CreatePrimitive(PrimitiveType.Plane);floor.name="Studio floor";
            floor.transform.localScale=Vector3.one*3;floor.GetComponent<Renderer>().sharedMaterial=floorMat;
            var model=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Art/Watcher/WatcherPlayer.fbx"));
            model.name="Watcher";model.SetActive(false);
            var anatomy=AssetDatabase.LoadAssetAtPath<RigDefinition>("Assets/Game/Art/Watcher/WatcherAnatomy.asset");
            var animator=model.GetComponent<Animator>();
            RigBinder.TryBind(model.transform,anatomy,out var binding,out _);
            var head=model.AddComponent<WatcherFloatingSkull>();var skull=model.transform.Find("Watcher_Floating_Skull");
            head.Configure(anatomy,binding[BoneRole.Head],skull,skull.Find("Watcher_Jaw"));
            // The lab clock owns the head too, so pause and slow motion affect every part consistently.
            head.enabled=false;
            foreach(var r in model.GetComponentsInChildren<Renderer>())r.sharedMaterial=bodyMat;
            var character=model.AddComponent<UHPACharacter>();character.Initialize(anatomy);
            model.SetActive(true);
            var cam=new GameObject("Studio camera").AddComponent<Camera>();cam.tag="MainCamera";
            cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.065f,.08f,.075f);
            cam.fieldOfView=38;cam.nearClipPlane=.05f;cam.farClipPlane=100;
            cam.transform.position=new Vector3(2,1.4f,4);cam.transform.LookAt(Vector3.up*.9f);
            cam.gameObject.AddComponent<UniversalAdditionalCameraData>().SetRenderer(1);
            cam.gameObject.AddComponent<AudioListener>();
            Light("Key",new Vector3(45,-30,0),new Color(1,.92f,.8f),2);
            Light("Fill",new Vector3(25,140,0),new Color(.7f,.8f,1),.8f);
            RenderSettings.ambientLight=new Color(.2f,.22f,.23f);
            var controller=new GameObject("НАСТРОЙКА ПОХОДКИ").AddComponent<WatcherGaitLab>();
            controller.Configure(character,head,cam,WatcherMotionLab.LoadProfile());
            EditorSceneManager.SaveScene(scene,ScenePath);AssetDatabase.SaveAssets();Selection.activeGameObject=controller.gameObject;
            Debug.Log("[DarkFantasy] WatcherGaitLab created: live controls, shared gait profile, isolated scene.");
        }
        private static Material Material(string name,Color color)
        {
            string path="Assets/Game/Art/Watcher/"+name+".mat";
            var m=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!m) {m=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(m,path);}
            m.SetColor("_BaseColor",color);m.SetFloat("_Smoothness",.08f);EditorUtility.SetDirty(m);return m;
        }
        private static void Light(string name,Vector3 rotation,Color color,float intensity)
        {
            var l=new GameObject(name).AddComponent<Light>();l.type=LightType.Directional;l.color=color;l.intensity=intensity;
            l.transform.rotation=Quaternion.Euler(rotation);
        }
    }

    [CustomEditor(typeof(WatcherGaitLab))]
    public sealed class WatcherGaitLabInspector : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            EditorGUILayout.HelpBox("В Play Mode изменения видны сразу. Сохраните профиль до Stop, чтобы перенести значения в игру.",MessageType.Info);
            var lab=(WatcherGaitLab)target;
            if(GUILayout.Button("Сохранить профиль для игры"))lab.SaveProfile();
            if(GUILayout.Button("Вернуть сохранённое")) {Undo.RecordObject(lab,"Load gait profile");lab.LoadProfile();EditorUtility.SetDirty(lab);}
        }
    }
}
