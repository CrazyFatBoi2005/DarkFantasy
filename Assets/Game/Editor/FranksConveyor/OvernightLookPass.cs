using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using DarkFantasy.Rendering;
namespace DarkFantasy.EditorTools
{
    public static class OvernightLookPass
    {
        const string Art="Assets/Game/Art/OvernightVisual";
        const string Root="FranksConveyor | Visual experiments";
        [MenuItem("Dark Fantasy/Franks Conveyor/Install Visual Experiments")]
        public static void Install()
        {
            var scene=SceneManager.GetActiveScene();
            if(scene.path!=FranksConveyorBuilder.ScenePath||EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Idle FranksConveyor required");
            var existing=scene.GetRootGameObjects().FirstOrDefault(x=>x.name==Root);
            if(existing){if(existing.GetComponent<FranksConveyorVisualStudy>()){BuildBackdrop(existing.transform);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);Selection.activeGameObject=existing;return;}UnityEngine.Object.DestroyImmediate(existing);}
            var look=UnityEngine.Object.FindAnyObjectByType<FranksConveyorLook>();
            var sun=UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None).FirstOrDefault(l=>l.enabled&&l.type==LightType.Directional);
            if(!look||!sun)throw new InvalidOperationException("Existing look and sun required");
            var root=new GameObject(Root);Undo.RegisterCreatedObjectUndo(root,"Visual experiment controls");
            var fog=UnityEngine.Object.FindObjectsByType<FogController>(FindObjectsSortMode.None).FirstOrDefault(f=>f.enabled&&f.gameObject.scene==scene);
            if(!fog){fog=root.AddComponent<FogController>();fog.Background=new FogState(0,new Color(.36f,.355f,.39f),18,125,.6f);}
            var lamp=BuildLantern(root.transform);
            BuildBackdrop(root.transform);
            var study=root.AddComponent<FranksConveyorVisualStudy>();study.study=FranksConveyorVisualStudy.Study.Original;
            study.Configure(look,sun,fog,new[]{lamp});
            EditorUtility.SetDirty(study);EditorUtility.SetDirty(fog);EditorSceneManager.MarkSceneDirty(scene);AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(scene);
            Selection.activeGameObject=root;
        }
        static Light BuildLantern(Transform parent)
        {
            var root=new GameObject("Porch lantern | visual study");root.transform.SetParent(parent);root.transform.position=new Vector3(2.45f,2.25f,-3.7f);root.transform.localScale=Vector3.one*1.3f;
            var source=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Art/LightSources/RingLantern/RingLantern_Fitting.prefab");
            if(source)
            {
                foreach(var mf in source.GetComponentsInChildren<MeshFilter>(true))
                {
                    var renderer=mf.GetComponent<MeshRenderer>();if(!mf.sharedMesh||!renderer)continue;
                    var g=new GameObject(mf.name);g.transform.SetParent(root.transform,false);
                    var matrix=source.transform.worldToLocalMatrix*mf.transform.localToWorldMatrix;
                    g.transform.localPosition=matrix.GetColumn(3);g.transform.localRotation=matrix.rotation;g.transform.localScale=matrix.lossyScale;
                    g.AddComponent<MeshFilter>().sharedMesh=mf.sharedMesh;var mr=g.AddComponent<MeshRenderer>();mr.sharedMaterials=renderer.sharedMaterials;mr.shadowCastingMode=ShadowCastingMode.Off;
                }
            }
            var go=new GameObject("Warm porch pool | independent of Frank awake signal");go.transform.SetParent(parent);go.transform.position=new Vector3(2.45f,2.1f,-3.8f);
            var light=go.AddComponent<Light>();light.type=LightType.Point;light.color=new Color(1,.57f,.25f);light.range=7;light.intensity=0;light.shadows=LightShadows.None;
            return light;
        }
        static void BuildBackdrop(Transform parent)
        {
            // Once installed, its placement belongs to the scene artist. Never reset parallel scene edits.
            if(parent.Find("Distant castle and long bridge | 2D backdrop"))return;
            string path=Art+"/DistantCastleBridge.png";
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);if(!importer)throw new InvalidOperationException("Castle sprite not imported");
            importer.textureType=TextureImporterType.Default;importer.alphaIsTransparency=true;importer.mipmapEnabled=true;importer.wrapMode=TextureWrapMode.Clamp;importer.filterMode=FilterMode.Bilinear;importer.maxTextureSize=2048;importer.SaveAndReimport();
            var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            var material=AssetDatabase.LoadAssetAtPath<Material>(Art+"/DistantCastle.mat");
            if(!material){material=new Material(Shader.Find("Universal Render Pipeline/Unlit"));AssetDatabase.CreateAsset(material,Art+"/DistantCastle.mat");}
            material.SetTexture("_BaseMap",texture);material.SetColor("_BaseColor",Color.white);material.SetFloat("_AlphaClip",1);material.SetFloat("_Cutoff",.08f);material.SetFloat("_Cull",0);material.EnableKeyword("_ALPHATEST_ON");material.renderQueue=2450;EditorUtility.SetDirty(material);
            // Replace only the eight oversized, non-playable legacy background rocks.
            // Physical cliff buttresses and river boundaries remain intact.
            foreach(var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
                if(t.name=="Rock_Medium_2"&&t.parent&&t.parent.name=="01 | Cliff and forest approach"&&t.position.x>120)
                    foreach(var renderer in t.GetComponentsInChildren<Renderer>())renderer.enabled=false;
            const string backdropName="Distant castle and long bridge | 2D backdrop";
            var old=parent.Find(backdropName);if(old)UnityEngine.Object.DestroyImmediate(old.gameObject);
            var go=GameObject.CreatePrimitive(PrimitiveType.Quad);go.name=backdropName;go.transform.SetParent(parent);UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.position=new Vector3(170,18,-92);go.transform.rotation=Quaternion.Euler(0,90,0);go.transform.localScale=new Vector3(215,215f*texture.height/texture.width,1);
            // Extend only the rock foundation below the waterline; the castle/bridge upper UVs retain their proportions.
            string meshPath=Art+"/DistantCastleFoundation.asset";
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if(!mesh){mesh=new Mesh{name="Castle backdrop with submerged foundation"};AssetDatabase.CreateAsset(mesh,meshPath);}
            float bottom=(-80f-go.transform.position.y)/go.transform.localScale.y;
            mesh.Clear();mesh.vertices=new[]{new Vector3(-.5f,bottom,0),new Vector3(.5f,bottom,0),new Vector3(-.5f,-.25f,0),new Vector3(.5f,-.25f,0),new Vector3(-.5f,.5f,0),new Vector3(.5f,.5f,0)};
            mesh.uv=new[]{new Vector2(0,0),new Vector2(1,0),new Vector2(0,.25f),new Vector2(1,.25f),new Vector2(0,1),new Vector2(1,1)};
            mesh.triangles=new[]{0,2,1,1,2,3,2,4,3,3,4,5};mesh.RecalculateNormals();mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);go.GetComponent<MeshFilter>().sharedMesh=mesh;
            var r=go.GetComponent<MeshRenderer>();r.sharedMaterial=material;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
            if(Camera.main&&Camera.main.farClipPlane<450){Undo.RecordObject(Camera.main,"Distant background visibility");Camera.main.farClipPlane=450;}
        }
        [MenuItem("Dark Fantasy/Franks Conveyor/Capture Visual Experiments")]
        public static void Capture()
        {
            var study=UnityEngine.Object.FindAnyObjectByType<FranksConveyorVisualStudy>();if(!study)throw new InvalidOperationException("Install studies first");
            var mode=study.study;var time=study.timeOfDay;
            try
            {
                foreach(var variant in new[]{FranksConveyorVisualStudy.Study.Original,FranksConveyorVisualStudy.Study.AshenOvercast,FranksConveyorVisualStudy.Study.LavenderMist,FranksConveyorVisualStudy.Study.DeepStorm})
                {study.study=variant;study.timeOfDay=FranksConveyorVisualStudy.TimeOfDay.Day;study.Apply();OvernightVisualReview.CaptureStage("look-"+variant);}
                study.study=FranksConveyorVisualStudy.Study.AshenOvercast;study.timeOfDay=FranksConveyorVisualStudy.TimeOfDay.Night;study.Apply();OvernightVisualReview.CaptureStage("look-night");
            }
            finally{study.study=mode;study.timeOfDay=time;study.Apply();}
        }
    }
}
