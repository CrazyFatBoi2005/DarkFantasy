using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using DarkFantasy.Rendering;

namespace DarkFantasy.EditorTools
{
    public static class FranksConveyorLookPass
    {
        const string RootName="FranksConveyor | Look";
        const string Folder="Assets/Game/Art/FranksConveyorLook";
        [MenuItem("Dark Fantasy/Franks Conveyor/Apply Scene Look")]
        public static void Apply()
        {
            var scene=SceneManager.GetActiveScene();
            if(scene.path!=FranksConveyorBuilder.ScenePath || scene.isDirty || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Need saved FranksConveyor in Edit Mode.");
            var roots=scene.GetRootGameObjects();
            var canvases=roots.SelectMany(r=>r.GetComponentsInChildren<ReadablePixelCanvas>(true)).ToArray();
            var canvas=canvases.FirstOrDefault(c=>c.GetComponent<Camera>() && c.GetComponent<Camera>().CompareTag("MainCamera"));
            if(!canvas && canvases.Length==1)canvas=canvases[0];
            if(!canvas)throw new InvalidOperationException("Actual player ReadablePixelCanvas not uniquely identified.");
            var cameraData=canvas.GetComponent<UniversalAdditionalCameraData>();
            if(!cameraData)throw new InvalidOperationException("Actual player needs existing URP camera data.");
            int mask=cameraData.volumeLayerMask.value;
            if(mask==0)throw new InvalidOperationException("Player volume mask is empty.");
            if(!AssetDatabase.IsValidFolder(Folder))AssetDatabase.CreateFolder("Assets/Game/Art","FranksConveyorLook");
            string backup=AssetDatabase.GenerateUniqueAssetPath(Folder+"/Before_scene_look.unity");
            if(!EditorSceneManager.SaveScene(scene,backup,true))throw new InvalidOperationException("Scene backup failed.");
            var root=roots.FirstOrDefault(r=>r.name==RootName);
            if(!root){root=new GameObject(RootName);Undo.RegisterCreatedObjectUndo(root,"Scene look controls");}
            var controller=root.GetComponent<FranksConveyorLook>();
            // Repeated apply reuses the bound volume/profile; never creates a second stack layer.
            var bound=root.GetComponent<Volume>();
            var volume=bound?bound:roots.SelectMany(r=>r.GetComponentsInChildren<Volume>(true))
                .Where(v=>v.isGlobal&&v.enabled&&v.gameObject.activeInHierarchy&&v.weight>0&&(mask&(1<<v.gameObject.layer))!=0).OrderByDescending(v=>v.priority).FirstOrDefault();
            if(!volume)volume=Undo.AddComponent<Volume>(root);
            string profilePath=Folder+"/FranksConveyorSceneLook.asset";
            var profile=AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
            if(!profile)
            {
                profile=ScriptableObject.CreateInstance<VolumeProfile>();profile.name="FranksConveyor scene look";
                AssetDatabase.CreateAsset(profile,profilePath);
                if(volume.sharedProfile)
                    foreach(var component in volume.sharedProfile.components)
                    {
                        if(!component)continue;
                        var copy=UnityEngine.Object.Instantiate(component);copy.name=component.name;profile.components.Add(copy);AssetDatabase.AddObjectToAsset(copy,profile);
                    }
                EditorUtility.SetDirty(profile);
            }
            // An empty PPv2 PostProcessProfile is deliberately not used by this URP volume.
            Undo.RecordObject(volume,"Scene look profile");volume.sharedProfile=profile;volume.isGlobal=true;
            Undo.RecordObject(cameraData,"Enable scene postprocessing");cameraData.renderPostProcessing=true;
            // Reuse a layer already visible to the actual camera instead of broadening its volume mask.
            if((mask&(1<<volume.gameObject.layer))==0)
            {
                int layer=Enumerable.Range(0,32).FirstOrDefault(i=>(mask&(1<<i))!=0);
                if(mask==0)throw new InvalidOperationException("Player volume mask is empty; choose an intended volume layer first.");
                Undo.RecordObject(volume.gameObject,"Scene volume layer");volume.gameObject.layer=layer;
            }
            if(!controller)controller=Undo.AddComponent<FranksConveyorLook>(root);
            Undo.RecordObject(controller,"Bind scene look");Undo.RecordObject(canvas,"Scene palette strength");
            controller.Configure(canvas,volume);controller.Apply();
            PrefabUtility.RecordPrefabInstancePropertyModifications(canvas);
            PrefabUtility.RecordPrefabInstancePropertyModifications(cameraData);
            EditorUtility.SetDirty(controller);EditorUtility.SetDirty(canvas);EditorUtility.SetDirty(volume);
            AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
            Selection.activeGameObject=root;
            Debug.Log("Scene look applied. Palette "+controller.paletteStrength+", bloom "+controller.bloomIntensity+", vignette "+controller.vignetteIntensity+". Exposure unchanged. Backup: "+backup);
        }
    }
}
