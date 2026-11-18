using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace DarkFantasy.EditorTools
{
    public static partial class FrankHousePrefabIntegration
    {
        static Dictionary<Transform,string> mainObjects;
        static Dictionary<string,UnityEngine.Object> mainLevelReferences;
        public static void SnapshotMainScene()
        {
            RequireSaved(FarmScene);
            var scene=SceneManager.GetActiveScene();
            mainObjects=new Dictionary<Transform,string>();
            var level=UnityEngine.Object.FindAnyObjectByType<DarkFantasy.FranksConveyor.ConveyorLevel>();
            var settings=new SerializedObject(level);
            mainLevelReferences=new Dictionary<string,UnityEngine.Object>();
            foreach(string name in new[]{"sorting","player","carryAnchor","hubSpawn","ritualSpot","frank","surfaceGreeting","sun","daySky","nightSky","ingredient","bell","normalSheepMaterial","chaseExteriorGround"})
                mainLevelReferences[name]=settings.FindProperty(name).objectReferenceValue;
            var actor=((GameObject)mainLevelReferences["frank"]).transform;
            foreach(var t in scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)))
            {
                bool frank=t==actor||t.IsChildOf(actor);
                bool legacy=t.root.name=="02 | Compact house shell"||t.root.name=="03 | Rooms and story props";
                for(var p=t;p!=null;p=p.parent)
                {
                    if(p.name=="Corridor | closed side doors"||p.name=="Porch lantern | visual study"||p.name=="Warm porch pool | independent of Frank awake signal"||p.name=="Front door | locked at night"||p.name=="House entrance | hinge"||p.name=="Frank awake window")legacy=true;
                    if(p.parent && p.parent.name=="01 | Raised house - main entrance and domestic props" &&
                        (p.name.Contains("Porch")||p.name.Contains("porch")||p.name=="Forged lantern suspension"))legacy=true;
                    if(p.name.StartsWith("Porch iron") && p.root.name=="House approach | studio dressing")legacy=true;
                }
                if(t.name=="House threshold | Frank enters last")legacy=true;
                if(legacy&&!frank)continue;
                mainObjects[t]=MainFingerprint(t);
            }
        }
        static string MainFingerprint(Transform t)
        {
            var mesh=t.GetComponent<MeshFilter>();var collider=t.GetComponent<Collider>();
            string geometry=mesh && t.name!="Relief | Continuous authoritative terrain" && !t.GetComponent<DarkFantasy.Rendering.AnimatedBillboard>()
                ? AssetDatabase.GetAssetPath(mesh.sharedMesh) : "";
            string collision=collider ? collider.enabled+"/"+collider.isTrigger : "";
            return t.position.ToString("F4")+"|"+t.rotation.ToString("F4")+"|"+t.lossyScale.ToString("F4")+"|"+t.gameObject.activeSelf+"|"+geometry+"|"+collision;
        }
        public static string VerifyMainScenePreserved()
        {
            if(mainObjects==null)throw new InvalidOperationException("Capture the current main scene before integration.");
            var changed=mainObjects.Where(pair=>!pair.Key || MainFingerprint(pair.Key)!=pair.Value).Select(pair=>pair.Key?pair.Key.name:"deleted main object").ToArray();
            var settings=new SerializedObject(UnityEngine.Object.FindAnyObjectByType<DarkFantasy.FranksConveyor.ConveyorLevel>());
            foreach(var pair in mainLevelReferences)
                if(settings.FindProperty(pair.Key).objectReferenceValue!=pair.Value)throw new Exception("Main scenario reference changed: "+pair.Key);
            if(changed.Length>0)throw new Exception("Unrelated main objects changed: "+string.Join(", ",changed.Take(25)));
            string report="PASS: "+mainObjects.Count+" non-replaced main transforms, mesh paths and collider flags unchanged; "+mainLevelReferences.Count+" existing scenario references retained.";
            Directory.CreateDirectory("docs/testing/frank-house-prefab");File.WriteAllText("docs/testing/frank-house-prefab/main-preservation.txt",report);
            return report;
        }
    }
}
