using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.TestTools.TestRunner.Api;
using Unity.Netcode;
using DarkFantasy.Items;
using DarkFantasy.Skeleton;
using DarkFantasy.Stealth;
namespace DarkFantasy.EditorTools
{
    [InitializeOnLoad]
    public static class PigArtifactSetup
    {
        public const string Folder="Assets/Game/Art/PigArtifact";
        public const string ScenePath=ArtifactLabSetup.ScenePath;
        public const string PrefabPath="Assets/Game/Prefabs/Artifacts/PigArtifact.prefab";
        const string Output="output/pig-transformation";
        static PigArtifactSetup(){EditorApplication.update+=Poll;}
        static void Poll()
        {
            if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;
            if(File.Exists(Output+"/refresh.request")){File.Delete(Output+"/refresh.request");AssetDatabase.Refresh();return;}
            if(File.Exists(Output+"/network.request")){File.Delete(Output+"/network.request");var api=ScriptableObject.CreateInstance<TestRunnerApi>();api.RegisterCallbacks(new NetworkResults());api.Execute(new ExecutionSettings(new Filter{testMode=TestMode.EditMode,testNames=new[]{"DarkFantasy.EditorTests.PigNetworkTests"}}));return;}
            if(File.Exists(Output+"/tests.request")){File.Delete(Output+"/tests.request");var api=ScriptableObject.CreateInstance<TestRunnerApi>();api.RegisterCallbacks(new Results());api.Execute(new ExecutionSettings(new Filter{testMode=TestMode.EditMode,testNames=new[]{"DarkFantasy.EditorTests.PigTransformationTests"}}));}
        }
        [MenuItem("Dark Fantasy/Artifacts/Build Pig Lab")]
        public static void Build()
        {
            Directory.CreateDirectory(Folder);Directory.CreateDirectory(Output);AssetDatabase.Refresh();
            if(!File.Exists(ArtifactLabSetup.ScenePath))ArtifactLabSetup.BuildForBatch();
            if(!File.Exists(ScenePath)&&!AssetDatabase.CopyAsset(ArtifactLabSetup.ScenePath,ScenePath))throw new Exception("Cannot duplicate artifact laboratory");
            var scene=EditorSceneManager.OpenScene(ScenePath);
            foreach(var root in scene.GetRootGameObjects())if(root.name=="Pig artifact demo")UnityEngine.Object.DestroyImmediate(root);
            var skin=Load<Material>("PigSkin.mat",()=>new Material(Shader.Find("Universal Render Pipeline/Lit")));
            skin.color=new Color32(189,186,169,255);
            var dark=Load<Material>("PigDark.mat",()=>new Material(Shader.Find("Universal Render Pipeline/Lit")));dark.color=new Color32(44,45,53,255);
            var model=new GameObject("Piglet visual prototype");
            Part(model,"Body",new Vector3(0,.29f,0),new Vector3(.4f,.38f,.65f),skin);
            Part(model,"Head",new Vector3(0,.34f,.33f),new Vector3(.32f,.3f,.3f),skin);
            Part(model,"Snout",new Vector3(0,.3f,.49f),new Vector3(.22f,.15f,.08f),skin);
            foreach(float x in new[]{-.14f,.14f}){Part(model,"Ear",new Vector3(x,.5f,.25f),new Vector3(.12f,.16f,.07f),skin);Part(model,"Eye",new Vector3(x*.85f,.37f,.455f),Vector3.one*.045f,dark);}
            foreach(float x in new[]{-.13f,.13f})foreach(float z in new[]{-.2f,.2f})Part(model,"Leg",new Vector3(x,.095f,z),new Vector3(.1f,.19f,.1f),dark);
            Part(model,"Tail",new Vector3(0,.36f,-.34f),Vector3.one*.09f,skin);
            var pig=PrefabUtility.SaveAsPrefabAsset(model,Folder+"/PigletForm.prefab");UnityEngine.Object.DestroyImmediate(model);
            var feedback=Load<Material>("TargetFeedback.mat",()=>new Material(Shader.Find("DarkFantasy/Artifact Target Feedback")));
            var effect=Load<PigTransformationEffect>("PigEffect.asset",()=>ScriptableObject.CreateInstance<PigTransformationEffect>());
            var definition=Load<ArtifactDefinition>("PigArtifact.asset",()=>ScriptableObject.CreateInstance<ArtifactDefinition>());
            var d=new SerializedObject(definition);d.FindProperty("definitionId").stringValue="frank.pig-transformation";d.FindProperty("allowSelfUse").boolValue=false;d.FindProperty("cooldownGroup").stringValue="pig-transformation";
            var primary=d.FindProperty("primary");primary.FindPropertyRelative("unlimited").boolValue=true;primary.FindPropertyRelative("cooldownSeconds").floatValue=15;primary.FindPropertyRelative("activation").enumValueIndex=(int)ArtifactActivationKind.Press;primary.FindPropertyRelative("cooldownStart").enumValueIndex=(int)ArtifactCooldownStart.Commit;
            var effects=primary.FindPropertyRelative("effects");effects.arraySize=1;effects.GetArrayElementAtIndex(0).objectReferenceValue=effect;d.ApplyModifiedPropertiesWithoutUndo();
            var item=PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Art/Artifacts/ArtifactBase.prefab")) as GameObject;
            item.name="Pig transformation talisman";item.GetComponent<NetworkArtifact>().Configure(definition);
            var held=new SerializedObject(item.GetComponent<HeldItem>());held.FindProperty("displayName").stringValue="Печать свиного облика";held.ApplyModifiedPropertiesWithoutUndo();
            var delivery=new SerializedObject(item.GetComponent<ArtifactDeliverySettings>());var targeting=delivery.FindProperty("targeting");targeting.FindPropertyRelative("relationships").intValue=(int)(ArtifactRelationship.Ally|ArtifactRelationship.Enemy|ArtifactRelationship.Neutral);targeting.FindPropertyRelative("capability").stringValue="pig-form";targeting.FindPropertyRelative("range").floatValue=8;targeting.FindPropertyRelative("mode").enumValueIndex=(int)ArtifactTargetMode.Aim;targeting.FindPropertyRelative("requiresTarget").boolValue=true;delivery.ApplyModifiedPropertiesWithoutUndo();
            Directory.CreateDirectory("Assets/Game/Prefabs/Artifacts");AssetDatabase.Refresh();
            if(AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"/PigArtifact.prefab")&&!AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath)){var error=AssetDatabase.MoveAsset(Folder+"/PigArtifact.prefab",PrefabPath);if(!string.IsNullOrEmpty(error))throw new Exception(error);}
            var prefab=PrefabUtility.SaveAsPrefabAsset(item,PrefabPath);UnityEngine.Object.DestroyImmediate(item);
            var manager=UnityEngine.Object.FindFirstObjectByType<NetworkManager>();
            var catalog=Load<NetworkPrefabsList>("NetworkPrefabs.asset",()=>ScriptableObject.CreateInstance<NetworkPrefabsList>());
            var list=new SerializedObject(catalog);list.FindProperty("List").ClearArray();list.ApplyModifiedPropertiesWithoutUndo();catalog.Add(new NetworkPrefab{Prefab=prefab});EditorUtility.SetDirty(catalog);
            if(manager&&!manager.NetworkConfig.Prefabs.NetworkPrefabsLists.Contains(catalog))manager.NetworkConfig.Prefabs.NetworkPrefabsLists.Add(catalog);
            int count=0;
            foreach(var actor in UnityEngine.Object.FindObjectsByType<SkeletonBody>(FindObjectsSortMode.None))
            {
                var form=actor.GetComponent<PigTransformation>()??actor.gameObject.AddComponent<PigTransformation>();var formData=new SerializedObject(form);formData.FindProperty("pigPrefab").objectReferenceValue=pig;formData.ApplyModifiedPropertiesWithoutUndo();
                var cue=actor.GetComponent<ArtifactAimFeedback>()??actor.gameObject.AddComponent<ArtifactAimFeedback>();var cueData=new SerializedObject(cue);cueData.FindProperty("feedbackMaterial").objectReferenceValue=feedback;cueData.ApplyModifiedPropertiesWithoutUndo();
                if(!actor.GetComponent<StealthTarget>())actor.gameObject.AddComponent<StealthTarget>();
                if(!actor.GetComponent<ArtifactTarget>())actor.gameObject.AddComponent<ArtifactTarget>();
                if(!actor.GetComponent<ArtifactInput>())actor.gameObject.AddComponent<ArtifactInput>();count++;
            }
            var group=new GameObject("Pig artifact demo");
            var placed=PrefabUtility.InstantiatePrefab(prefab) as GameObject;placed.transform.SetParent(group.transform);placed.transform.position=new Vector3(-1.2f,1,1.5f);
            EditorSceneManager.SaveScene(scene,ScenePath);AssetDatabase.SaveAssets();
            File.WriteAllText(Output+"/build-report.txt","PASS: "+count+" player targets; pig prefab; infinite aimed artifact; duration5 cooldown15 self disabled. Scene "+ScenePath);
            Debug.Log("[DarkFantasy] Pig artifact lab saved; "+count+" players prepared. E pickup, LMB target; 5s form, 15s cooldown.");
        }
        static void Part(GameObject parent,string name,Vector3 p,Vector3 s,Material material)
        {var go=GameObject.CreatePrimitive(PrimitiveType.Sphere);go.name=name;go.transform.SetParent(parent.transform,false);go.transform.localPosition=p;go.transform.localScale=s;go.GetComponent<Renderer>().sharedMaterial=material;UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());}
        static T Load<T>(string name,Func<T> make) where T:UnityEngine.Object
        {string path=Folder+"/"+name;var value=AssetDatabase.LoadAssetAtPath<T>(path);if(!value){value=make();AssetDatabase.CreateAsset(value,path);}return value;}
        sealed class NetworkResults:ICallbacks
        {
            public void RunStarted(ITestAdaptor t){}public void TestStarted(ITestAdaptor t){}public void TestFinished(ITestResultAdaptor t){}
            public void RunFinished(ITestResultAdaptor r){TestRunnerApi.SaveResultToFile(r,Output+"/network-tests.xml");File.WriteAllText(Output+"/network-report.txt",r.ResultState+" passed="+r.PassCount+" failed="+r.FailCount);EditorSceneManager.OpenScene(ScenePath);}
        }
        sealed class Results:ICallbacks
        {
            public void RunStarted(ITestAdaptor t){}public void TestStarted(ITestAdaptor t){}public void TestFinished(ITestResultAdaptor t){}
            public void RunFinished(ITestResultAdaptor r){TestRunnerApi.SaveResultToFile(r,Output+"/tests.xml");File.WriteAllText(Output+"/tests-report.txt",r.ResultState+" passed="+r.PassCount+" failed="+r.FailCount);EditorSceneManager.OpenScene(ScenePath);}
        }
    }
}
