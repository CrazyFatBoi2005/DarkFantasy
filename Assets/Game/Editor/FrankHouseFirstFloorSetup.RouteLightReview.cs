using System;
using System.IO;
using System.Linq;
using DarkFantasy.FranksConveyor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static partial class FrankHouseFirstFloorSetup
    {
        [MenuItem("Dark Fantasy/Review/Capture Frank House Route Light A-B")]
        public static void CaptureRouteLight()
        {
            const string copy = "Assets/Game/Scenes/Tests/FrankHouseRouteLightTemporary.unity";
            var original = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || !original.IsValid() || File.Exists(copy))
                throw new InvalidOperationException("Stop Play Mode and check for an existing house route review.");
            var visible = Array.Empty<GameObject>();
            var scene = default(Scene);
            try
            {
                if (!AssetDatabase.CopyAsset(ScenePath,copy)) throw new InvalidOperationException("Cannot duplicate saved house.");
                scene = EditorSceneManager.OpenScene(copy,OpenSceneMode.Additive);
                SceneManager.SetActiveScene(scene);
                visible = original.GetRootGameObjects().Where(g=>g.activeSelf).ToArray();
                foreach (var g in visible) g.SetActive(false);
                var root = scene.GetRootGameObjects().Single(g=>g.name=="Frank's house | three-floor greybox").transform;
                var sun = scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Light>())
                    .Single(l=>l.name=="Review light"&&l.type==LightType.Directional);
                var voxels = Group(root,"Route light | furniture proxies");
                var oak = AssetDatabase.LoadAssetAtPath<Material>(ExteriorArt+"HouseOak64.mat");
                var iron = AssetDatabase.LoadAssetAtPath<Material>(ExteriorArt+"HouseIron64.mat");

                // Keep all props and door positions identical in both lighting passes.
                float benchX=EntryDoorX-1.86f;
                Detail(voxels,"F04 Bench seat",new Vector3(benchX,.44f,BaseZ-.24f),new Vector3(1.21f,.07f,.35f),oak);
                foreach (float x in new[] {benchX-.46f,benchX+.46f})
                    Detail(voxels,"F04 Bench foot",new Vector3(x,.20f,BaseZ-.24f),new Vector3(.095f,.40f,.29f),oak);
                Detail(voxels,"F16 Hook rail",new Vector3(2.57f,1.44f,-4.16f),new Vector3(.055f,.18f,.62f),oak);
                for (int i=0;i<3;i++)
                    Detail(voxels,"F16 Hook",new Vector3(2.63f,1.44f,-4.36f+.20f*i),new Vector3(.085f,.06f,.026f),iron);
                Detail(voxels,"F08 Key shelf",new Vector3(-2.13f,Upper+.61f,4.63f),new Vector3(.53f,.053f,.32f),oak);
                var marker = root.Find("Second floor/Key marker | placeholder");
                marker.localPosition = new Vector3(-2.13f,.77f,4.60f);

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
                camera.nearClipPlane=.035f;
                camera.fieldOfView=63f;
                camera.farClipPlane=65f;
                try
                {
                    Draw("before");
                    var fill = new Color(.16f,.173f,.205f);
                    RenderSettings.ambientMode=AmbientMode.Flat;
                    RenderSettings.ambientLight=fill;
                    var sh=new SphericalHarmonicsL2();
                    sh.AddAmbientLight(fill.linear);
                    RenderSettings.ambientProbe=sh;
                    sun.intensity=.36f;
                    sun.color=new Color(.69f,.77f,.92f);
                    Fixture("Porch | door and threshold",new Vector3(EntryDoorX-.88f,1.91f,BaseZ-.37f),
                        new Vector3(EntryDoorX-.16f,.22f,BaseZ-.92f),3.24f,9.2f,77f);
                    Fixture("Hall | yard handle and return",new Vector3(4.63f,1.91f,4.16f),
                        new Vector3(4.13f,1.21f,YardZ-.16f),1.48f,1.15f,63f);
                    Fixture("Stair | bottom treads",new Vector3(-1.13f,1.9f,-3.34f),
                        new Vector3(-.63f,.63f,-4.05f),2.13f,2.6f,65f);
                    Fixture("Stair | upper landing",new Vector3(3.04f,Upper+1.63f,-4.63f),
                        new Vector3(1.82f,Upper-.16f,-4.04f),2.95f,4.05f,75f);
                    Fixture("Vestibule | key shelf",new Vector3(-2.73f,Upper+1.55f,4.72f),
                        new Vector3(-2.15f,Upper+.64f,4.58f),1.34f,1.35f,62f);
                    Draw("after");
                    Debug.Log("[DarkFantasy] Captured 5 matched house route views; working scene and shared render assets unchanged.");
                }
                finally { Object.DestroyImmediate(camera.gameObject); }

                void Fixture(string name, Vector3 at, Vector3 aim, float range, float intensity, float angle)
                {
                    Detail(voxels,name+" | backplate",at+new Vector3(0,.055f,0),new Vector3(.105f,.15f,.105f),iron);
                    var light=Group(voxels,name).gameObject.AddComponent<Light>();
                    light.transform.localPosition=at;
                    light.transform.rotation=Quaternion.LookRotation(PlanPoint(aim)-PlanPoint(at));
                    light.type=LightType.Spot;
                    light.range=range;
                    light.intensity=intensity;
                    light.spotAngle=angle;
                    light.innerSpotAngle=angle*.66f;
                    light.color=new Color(1f,.73f,.47f);
                    light.shadows=LightShadows.None;
                }
                void Draw(string state)
                {
                    View("01-porch",new Vector3(5.68f,1.62f,-8.24f),new Vector3(EntryDoorX,1.15f,BaseZ-.3f));
                    View("02-hall",new Vector3(4.06f,1.60f,-4.28f),new Vector3(4.05f,1.29f,.23f));
                    View("03-hearth",new Vector3(7.92f,1.33f,-.08f),new Vector3(6.20f,.63f,-2.05f));
                    View("04-stair",new Vector3(-3.30f,1.62f,-4.06f),new Vector3(.86f,2.39f,-4.03f));
                    View("05-key",new Vector3(-2.10f,Upper+1.53f,2.23f),new Vector3(-2.19f,Upper+.95f,4.48f));
                    void View(string id, Vector3 pos, Vector3 aim)
                    {
                        Capture(camera,"route-light-"+id+"-"+state,pos,Quaternion.LookRotation(PlanPoint(aim-pos)),false);
                    }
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
