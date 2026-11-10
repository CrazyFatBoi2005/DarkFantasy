using System;
using System.IO;
using DarkFantasy.Items;
using DarkFantasy.Skeleton;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using Object=UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static class ArtifactLabSetup
    {
        public const string ScenePath="Assets/Game/Scenes/Tests/ArtifactLab.unity";
        private const string Folder="Assets/Game/Art/Artifacts";
        [MenuItem("Dark Fantasy/Artifacts/Build Lab")]
        public static void BuildForBatch()
        {
            if(Application.isPlaying)throw new InvalidOperationException("Artifact lab cannot be rebuilt during Play.");
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            if(!File.Exists(SkeletonAssemblyLabSetup.ScenePath))SkeletonAssemblyLabSetup.Build();
            if(!File.Exists(ScenePath) && !AssetDatabase.CopyAsset(SkeletonAssemblyLabSetup.ScenePath,ScenePath))throw new InvalidOperationException("Could not copy skeleton laboratory.");
            var scene=EditorSceneManager.OpenScene(ScenePath);
            foreach(var root in scene.GetRootGameObjects())if(root.name.StartsWith("Artifact sample ")||root.name=="Artifact samples")Object.DestroyImmediate(root);
            var authority=Object.FindAnyObjectByType<SkeletonWorld>();
            if(authority&&!authority.GetComponent<ArtifactNetworkProbe>())authority.gameObject.AddComponent<ArtifactNetworkProbe>();
            ulong targetId=1;
            foreach(var body in Object.FindObjectsByType<SkeletonBody>(FindObjectsSortMode.None))
            {
                var target=body.GetComponent<ArtifactTarget>()??body.gameObject.AddComponent<ArtifactTarget>();
                var so=new SerializedObject(target);so.FindProperty("offlineId").ulongValue=targetId++;so.FindProperty("team").intValue=1;so.ApplyModifiedPropertiesWithoutUndo();
                var input=body.GetComponent<ArtifactInput>()??body.gameObject.AddComponent<ArtifactInput>();
                // Lab-only binding, kept visible and rebindable; R remains skeleton interaction/inspection.
                input.SelfUseKey=Key.F;
                var hands=body.GetComponent<ItemHands>();
                if(hands){var handSettings=new SerializedObject(hands);handSettings.FindProperty("startingItem").objectReferenceValue=null;handSettings.ApplyModifiedPropertiesWithoutUndo();}
            }
            var material=AssetDatabase.LoadAssetAtPath<Material>(Folder+"/Ash.mat");
            if(!material){material=new Material(Shader.Find("Universal Render Pipeline/Lit")??Shader.Find("Standard"));AssetDatabase.CreateAsset(material,Folder+"/Ash.mat");}
            material.color=new Color32(133,134,126,255);EditorUtility.SetDirty(material);
            var disassemble=LoadOrCreate<DisassembleSkeletonEffect>("Disassemble.asset");
            var impulse=LoadOrCreate<ArtifactImpulseEffect>("Impulse.asset");
            var projectileObject=GameObject.CreatePrimitive(PrimitiveType.Sphere);projectileObject.name="Artifact projectile";projectileObject.transform.localScale=Vector3.one*.1f;
            Object.DestroyImmediate(projectileObject.GetComponent<Collider>());projectileObject.GetComponent<Renderer>().sharedMaterial=material;
            projectileObject.AddComponent<NetworkObject>();projectileObject.AddComponent<ArtifactProjectile>();
            var projectilePrefab=PrefabUtility.SaveAsPrefabAsset(projectileObject,Folder+"/Projectile.prefab");Object.DestroyImmediate(projectileObject);
            var jobObject=new GameObject("Artifact effect job");jobObject.AddComponent<NetworkObject>();jobObject.AddComponent<ArtifactEffectJob>();
            var jobPrefab=PrefabUtility.SaveAsPrefabAsset(jobObject,Folder+"/EffectJob.prefab");Object.DestroyImmediate(jobObject);
            var baseObject=GameObject.CreatePrimitive(PrimitiveType.Cube);baseObject.name="Artifact base";baseObject.transform.localScale=new Vector3(.18f,.35f,.18f);
            baseObject.GetComponent<Renderer>().sharedMaterial=material;baseObject.AddComponent<Rigidbody>().mass=.5f;
            baseObject.AddComponent<HeldItem>();baseObject.AddComponent<NetworkObject>();baseObject.AddComponent<NetworkArtifactCarry>();
            baseObject.AddComponent<ArtifactDeliverySettings>();baseObject.AddComponent<NetworkArtifact>();baseObject.AddComponent<ArtifactPresentation>();
            var basePrefab=PrefabUtility.SaveAsPrefabAsset(baseObject,Folder+"/ArtifactBase.prefab");Object.DestroyImmediate(baseObject);
            var catalog=LoadOrCreate<NetworkPrefabsList>("NetworkPrefabs.asset");
            var list=new SerializedObject(catalog);var entries=list.FindProperty("List");if(entries!=null){entries.ClearArray();list.ApplyModifiedPropertiesWithoutUndo();}
            // Use dedicated catalog so existing game network registrations remain intact.
            catalog.Add(new NetworkPrefab{Prefab=jobPrefab});catalog.Add(new NetworkPrefab{Prefab=basePrefab});catalog.Add(new NetworkPrefab{Prefab=projectilePrefab});EditorUtility.SetDirty(catalog);
            var manager=Object.FindAnyObjectByType<NetworkManager>();
            if(manager&&!manager.GetComponent<ArtifactLabControls>())manager.gameObject.AddComponent<ArtifactLabControls>();
            if(manager)
            {
                // The standalone fixture uses only this catalog; the editor's auto-default list also contains these prefabs.
                manager.NetworkConfig.Prefabs.NetworkPrefabsLists.Clear();
                manager.NetworkConfig.Prefabs.NetworkPrefabsLists.Add(catalog);
                EditorUtility.SetDirty(manager);
            }
            string[] labels={"Reusable","Single use","Rechargeable","Split self","Area","Projectile","Preparation","Channel","Periodic","Event"};
            var group=new GameObject("Artifact samples");
            for(int i=0;i<labels.Length;i++)
            {
                var definition=LoadOrCreate<ArtifactDefinition>("Sample"+i+".asset");
                var d=new SerializedObject(definition);d.FindProperty("definitionId").stringValue="lab.artifact."+i;
                d.FindProperty("allowSelfUse").boolValue=true;d.FindProperty("overrideSelfProfile").boolValue=i==3;
                d.FindProperty("overrideSelfEffects").boolValue=i==3;d.FindProperty("overrideSelfCost").boolValue=i==3;
                d.FindProperty("separateCharges").boolValue=i==3;d.FindProperty("separateCooldown").boolValue=i==3;
                d.FindProperty("exhaustion").enumValueIndex=i==1?(int)ArtifactExhaustion.Remove:(int)ArtifactExhaustion.KeepEmpty;
                for(int j=0;j<2;j++)
                {
                    var profile=d.FindProperty(j==0?"primary":"self");profile.FindPropertyRelative("enabled").boolValue=true;
                    profile.FindPropertyRelative("unlimited").boolValue=i==0||i>=4;profile.FindPropertyRelative("capacity").intValue=i==1?1:5;
                    profile.FindPropertyRelative("cost").intValue=j==1&&i==3?2:1;profile.FindPropertyRelative("cooldownSeconds").floatValue=j==1&&i==3?4:1;
                    profile.FindPropertyRelative("rechargeable").boolValue=i==2;profile.FindPropertyRelative("rechargeSeconds").floatValue=i==2?3:0;
                    profile.FindPropertyRelative("activation").enumValueIndex=i==6?(int)ArtifactActivationKind.Preparation:i==7?(int)ArtifactActivationKind.Channel:i==9?(int)ArtifactActivationKind.Event:(int)ArtifactActivationKind.Press;
                    profile.FindPropertyRelative("preparationSeconds").floatValue=1;profile.FindPropertyRelative("channelInterval").floatValue=.5f;
                    profile.FindPropertyRelative("channelMaximumSeconds").floatValue=5;profile.FindPropertyRelative("channelTickCost").intValue=1;
                    var effects=profile.FindPropertyRelative("effects");effects.arraySize=1;effects.GetArrayElementAtIndex(0).objectReferenceValue=i==7||i==8?impulse:disassemble;
                }
                d.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(definition);
                var item=(GameObject)PrefabUtility.InstantiatePrefab(basePrefab,scene);item.name="Artifact sample "+i+" - "+labels[i];item.transform.SetParent(group.transform);item.transform.position=new Vector3(-4+(i%5)*1.4f,.8f,3+(i/5)*1.5f);
                item.GetComponent<NetworkArtifact>().Configure(definition);
                var held=new SerializedObject(item.GetComponent<HeldItem>());held.FindProperty("displayName").stringValue=labels[i]+" [LAB]";held.ApplyModifiedPropertiesWithoutUndo();
                var config=new SerializedObject(item.GetComponent<ArtifactDeliverySettings>());config.FindProperty("delivery").enumValueIndex=i==5?(int)ArtifactDeliveryKind.Projectile:0;
                config.FindProperty("effectJobPrefab").objectReferenceValue=jobPrefab.GetComponent<ArtifactEffectJob>();
                config.FindProperty("projectile").objectReferenceValue=projectilePrefab.GetComponent<ArtifactProjectile>();
                config.FindProperty("repetitions").intValue=i==8?3:1;config.FindProperty("repeatInterval").floatValue=.75f;config.FindProperty("delaySeconds").floatValue=i==8?.5f:0;
                var targeting=config.FindProperty("targeting");targeting.FindPropertyRelative("mode").enumValueIndex=i==4?(int)ArtifactTargetMode.AreaAtPoint:(int)ArtifactTargetMode.Aim;
                targeting.FindPropertyRelative("range").floatValue=8;targeting.FindPropertyRelative("radius").floatValue=3;
                targeting.FindPropertyRelative("requiresTarget").boolValue=i!=5;targeting.FindPropertyRelative("capability").stringValue=i==7||i==8?"":"disassemble";
                config.ApplyModifiedPropertiesWithoutUndo();
            }
            for(int i=0;i<3;i++)
            {
                var target=GameObject.CreatePrimitive(PrimitiveType.Cube);target.name="Artifact sample physics target "+i;target.transform.SetParent(group.transform);target.transform.position=new Vector3(-1+i,1,7);target.AddComponent<Rigidbody>();target.AddComponent<NetworkObject>();
                var transformSync=target.AddComponent<Unity.Netcode.Components.NetworkTransform>();
                transformSync.AuthorityMode=Unity.Netcode.Components.NetworkTransform.AuthorityModes.Server;
                target.AddComponent<Unity.Netcode.Components.NetworkRigidbody>();
                var t=target.AddComponent<ArtifactTarget>();var so=new SerializedObject(t);so.FindProperty("offlineId").ulongValue=(ulong)(100+i);so.FindProperty("isCreature").boolValue=false;so.ApplyModifiedPropertiesWithoutUndo();target.GetComponent<Renderer>().sharedMaterial=material;
            }
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene,ScenePath);AssetDatabase.SaveAssets();
            Debug.Log("[DarkFantasy] Artifact lab saved: 10 definitions, one artifact base, one projectile, 3 physics targets; F self-use, LMB use. Test settings only; no Play started.");
        }
        public static void BuildPlayer()
        {
            BuildForBatch();
            var settings=new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            var microphone=settings.FindProperty("microphoneUsageDescription");
            string previous=microphone.stringValue;
            try
            {
                if(string.IsNullOrEmpty(previous)){microphone.stringValue="Optional voice features; artifact tests do not record audio.";settings.ApplyModifiedPropertiesWithoutUndo();}
                var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{ScenePath},locationPathName="/tmp/ArtifactLab.app",target=BuildTarget.StandaloneOSX,options=BuildOptions.Development});
                if(report.summary.result!=UnityEditor.Build.Reporting.BuildResult.Succeeded)throw new InvalidOperationException("Artifact player build failed: "+report.summary.result);
            }
            finally{settings.Update();settings.FindProperty("microphoneUsageDescription").stringValue=previous;settings.ApplyModifiedPropertiesWithoutUndo();}
        }
        private static T LoadOrCreate<T>(string file) where T:ScriptableObject
        {var value=AssetDatabase.LoadAssetAtPath<T>(Folder+"/"+file);if(!value){value=ScriptableObject.CreateInstance<T>();AssetDatabase.CreateAsset(value,Folder+"/"+file);}return value;}
    }
}
