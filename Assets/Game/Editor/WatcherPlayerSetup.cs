using System;
using System.Linq;
using System.Collections.Generic;
using DarkFantasy.Locomotion;
using DarkFantasy.Wardrobe;
using UHPA.Anatomy;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static class WatcherPlayerSetup
    {
        const string Folder="Assets/Game/Art/Watcher/", Profile=Folder+"WatcherAnatomy.asset";
        [MenuItem("Dark Fantasy/Characters/Install Watcher in ReadablePixelLab")]
        public static void Install()
        {
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(Application.isPlaying || scene.path!="Assets/Game/Scenes/Tests/ReadablePixelLab.unity") throw new InvalidOperationException("Open ReadablePixelLab in Edit mode.");
            var host=GameObject.Find("Player");
            if(host.GetComponentInChildren<WatcherFloatingSkull>())return;
            var old=host.GetComponentInChildren<Animator>();
            var go=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"WatcherPlayer.fbx"),host.transform);
            go.name="Watcher";go.transform.localPosition=Vector3.zero;go.transform.localRotation=old.transform.localRotation;
            var animator=go.GetComponent<Animator>();animator.applyRootMotion=false;animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            var skin=go.GetComponentInChildren<SkinnedMeshRenderer>();skin.updateWhenOffscreen=true;
            foreach(var r in go.GetComponentsInChildren<Renderer>())r.sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>(Folder+"Watcher_Matte.mat");
            var skull=go.transform.Find("Watcher_Floating_Skull");var jaw=skull.Find("Watcher_Jaw");
            var profile=BindAnatomy(animator);
            var floatHead=go.AddComponent<WatcherFloatingSkull>();floatHead.Configure(profile,animator.GetBoneTransform(HumanBodyBones.Head),skull,jaw);

            // Preserve a complete, disabled fallback. Keep the live host identity: other
            // scene components already reference its controller, camera and inventory.
            go.transform.SetParent(null,true);
            var archive=Object.Instantiate(host);archive.name="Player - GloomSprout (archived)";archive.SetActive(false);
            go.transform.SetParent(host.transform,true);
            var map=GloomSproutSetup.MapHumanoid(old,animator,old.GetComponentInChildren<SkinnedMeshRenderer>(),skin);
            // Also retain helpers and any non-humanoid references authored by name.
            var byName=go.GetComponentsInChildren<Transform>().ToDictionary(t=>t.name);
            foreach(var t in old.GetComponentsInChildren<Transform>(true))
                if(!map.ContainsKey(t)&&byName.TryGetValue(t.name,out var other)){map[t]=other;map[t.gameObject]=other.gameObject;}
            if(PrefabUtility.IsPartOfPrefabInstance(old.gameObject))
                PrefabUtility.UnpackPrefabInstance(PrefabUtility.GetOutermostPrefabInstanceRoot(old.gameObject),PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
            foreach(var t in old.GetComponentsInChildren<Transform>(true).Where(t=>t.name=="ItemSocket_R" || t.GetComponent<WardrobeSocket>()).ToArray())
                GloomSproutSetup.TransferSocket(t,map);
            GloomSproutSetup.RemapReferences(host,map);
            Object.DestroyImmediate(old.gameObject);
            var metrics=RigMetrics.Measure(animator,skin);
            if(!metrics.IsValid || metrics.HeadSize<=0)throw new InvalidOperationException("Invalid Watcher dimensions: "+metrics.Height+" / "+metrics.HeadSize);
            animator.transform.localPosition+=Vector3.up*metrics.RootToSole;
            var rig=new SerializedObject(host.GetComponent<ProceduralRig>());
            foreach(var pair in new[]{("walkingClip","Walking"),("runningClip","Running")})
                rig.FindProperty(pair.Item1).objectReferenceValue=AssetDatabase.LoadAllAssetsAtPath(Folder+"Motion/"+pair.Item2+".fbx").OfType<AnimationClip>().First(c=>c.name==pair.Item2);
            ProceduralBenchSetup.MergeMissingSprings(rig,animator);rig.ApplyModifiedPropertiesWithoutUndo();
            GloomSproutSetup.EnsureGrip(host,animator,metrics);GloomSproutSetup.EnsureWardrobe(host,animator,metrics);
            ToothSetup.ConfigurePlayer(host,true);
            foreach(var t in animator.GetComponentsInChildren<Transform>(true).Where(t=>t.name.StartsWith("ToothSockets_") || t.name=="Wardrobe_head").ToArray())
                t.SetParent(t.name.EndsWith("Lower")?jaw:skull,true);
            var cc=host.GetComponent<CharacterController>();cc.height=metrics.Height;cc.center=new Vector3(0,metrics.Height*.5f-cc.skinWidth,0);
            RagdollBuilder.Build(host,animator,metrics);
            // First-person camera excludes these meshes only; spectator/scene cameras see the skull.
            int layer=LayerMask.NameToLayer("OwnerSkull");
            if(layer<0)throw new InvalidOperationException("Missing OwnerSkull layer.");
            foreach(var t in skull.GetComponentsInChildren<Transform>(true))t.gameObject.layer=layer;
            host.GetComponentInChildren<Camera>().cullingMask&=~(1<<layer);
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
            Debug.Log($"[DarkFantasy] Watcher active; {profile.Bones.Count} UHPA roles, {skin.bones.Length} skin joints, height {metrics.Height:F2}m. GloomSprout archived.");
        }
        static RigDefinition BindAnatomy(Animator animator)
        {
            var profile=AssetDatabase.LoadAssetAtPath<RigDefinition>(Profile);
            if(!profile){profile=ScriptableObject.CreateInstance<RigDefinition>();AssetDatabase.CreateAsset(profile,Profile);}
            var bones=new List<BoneDefinition>();
            foreach(BoneRole role in Enum.GetValues(typeof(BoneRole))){
                if(!Enum.TryParse(role.ToString(),out HumanBodyBones slot))continue;
                var t=animator.GetBoneTransform(slot);if(!t)continue;
                bones.Add(new BoneDefinition(role,AnimationUtility.CalculateTransformPath(t,animator.transform),t.localPosition,t.localRotation));
            }
            profile.Configure(bones,AssetDatabase.GetAssetDependencyHash(Folder+"WatcherPlayer.fbx").ToString(),"Watcher humanoid avatar");
            if(!RigBinder.TryBind(animator.transform,profile,out _,out _))throw new InvalidOperationException("UHPA could not bind Watcher.");
            EditorUtility.SetDirty(profile);return profile;
        }
    }
}
