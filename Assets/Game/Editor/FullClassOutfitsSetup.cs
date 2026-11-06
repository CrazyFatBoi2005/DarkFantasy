using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using DarkFantasy.Wardrobe;
using DarkFantasy.Equipment;
using Object = UnityEngine.Object;
namespace DarkFantasy.EditorTools
{
    public static class FullClassOutfitsSetup
    {
        [Serializable] public class Weight
        {
            public int boneIndex0, boneIndex1, boneIndex2, boneIndex3;
            public float weight0, weight1, weight2, weight3;
            public BoneWeight ToBoneWeight()=>new BoneWeight{boneIndex0=boneIndex0,boneIndex1=boneIndex1,boneIndex2=boneIndex2,boneIndex3=boneIndex3,weight0=weight0,weight1=weight1,weight2=weight2,weight3=weight3};
        }
        [Serializable] public class Part { public string id, slot, texture, bone; public Vector3[] vertices; public int[] triangles; public Vector2[] uv; public Weight[] weights; }
        public const string Folder = "Assets/Game/Art/ClassAccessories/FullOutfits";
        public const string ScenePath = "Assets/Game/Scenes/Tests/FullClassOutfits.unity";
        const string Input = "output/class-accessories-batch/full-outfits/import";
        static Mesh SaveMesh(string path, Mesh mesh)
        {
            var old=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(old==null){AssetDatabase.CreateAsset(mesh,path);return mesh;}
            EditorUtility.CopySerialized(mesh,old);Object.DestroyImmediate(mesh);return old;
        }
        static Material MaterialFor(Part part)
        {
            string texPath=Folder+"/"+part.id+".png";File.Copy(part.texture,texPath,true);AssetDatabase.ImportAsset(texPath,ImportAssetOptions.ForceSynchronousImport);
            var importer=(TextureImporter)AssetImporter.GetAtPath(texPath);importer.filterMode=FilterMode.Point;importer.mipmapEnabled=false;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.SaveAndReimport();
            var path=Folder+"/"+part.id+".mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(mat==null){mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(mat,path);}
            mat.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));mat.SetColor("_BaseColor",Color.white);mat.SetFloat("_Smoothness",0);mat.SetFloat("_Cull",2);EditorUtility.SetDirty(mat);return mat;
        }
        static WardrobeItem MakeItem(Transform model, string id, string slot, string[] partIds)
        {
            var skin=model.GetComponentInChildren<SkinnedMeshRenderer>();var baked=new Mesh();skin.BakeMesh(baked);
            var points=baked.vertices.Select(v=>skin.transform.TransformPoint(v)).ToArray();var weights=skin.sharedMesh.boneWeights;Object.DestroyImmediate(baked);
            var go=new GameObject(id);
            foreach(var partId in partIds)
            {
                var part=JsonUtility.FromJson<Part>(File.ReadAllText(Input+"/"+partId+".json"));
                var mesh=new Mesh{name=part.id+"_Fitted"};mesh.vertices=part.vertices.Select(v=>model.InverseTransformPoint(v)).ToArray();mesh.triangles=part.triangles;mesh.uv=part.uv;
                bool glove=slot.EndsWith("hand");var bone=model.GetComponentsInChildren<Transform>().First(t=>t.name==part.bone);
                Transform[] bones=glove?skin.bones:new[]{bone};var bw=new BoneWeight[mesh.vertexCount];
                for(int i=0;i<bw.Length;i++)
                {
                    if(!glove){bw[i]=new BoneWeight{boneIndex0=0,weight0=1};continue;}
                    if(part.weights!=null&&part.weights.Length==bw.Length){bw[i]=part.weights[i].ToBoneWeight();continue;}
                    int nearest=0;float distance=float.PositiveInfinity;for(int j=0;j<points.Length;j++){float d=(points[j]-part.vertices[i]).sqrMagnitude;if(d<distance){nearest=j;distance=d;}}
                    bw[i]=weights[nearest];
                }
                mesh.boneWeights=bw;mesh.bindposes=bones.Select(b=>b.worldToLocalMatrix*model.localToWorldMatrix).ToArray();mesh.RecalculateNormals();mesh.RecalculateBounds();mesh=SaveMesh(Folder+"/"+part.id+"_Fitted.asset",mesh);
                var node=new GameObject(part.id);node.transform.SetParent(go.transform,false);var renderer=node.AddComponent<SkinnedMeshRenderer>();renderer.bones=bones;renderer.rootBone=bone;renderer.sharedMesh=mesh;renderer.sharedMaterial=MaterialFor(part);renderer.updateWhenOffscreen=true;renderer.localBounds=mesh.bounds;
                var binding=node.AddComponent<SkinnedWardrobeBinding>();binding.Renderer=renderer;binding.BoneNames=bones.Select(b=>b.name).ToArray();binding.RootBoneName=bone.name;
            }
            var prefab=PrefabUtility.SaveAsPrefabAsset(go,Folder+"/"+id+".prefab");Object.DestroyImmediate(go);
            string itemPath=Folder+"/"+id+".asset";var item=AssetDatabase.LoadAssetAtPath<WardrobeItem>(itemPath);if(item==null){item=ScriptableObject.CreateInstance<WardrobeItem>();AssetDatabase.CreateAsset(item,itemPath);}
            item.SlotId=slot;item.Prefab=prefab;item.AttachmentMode=WardrobeAttachmentMode.Skinned;item.LocalPosition=Vector3.zero;item.LocalEulerAngles=Vector3.zero;item.LocalScale=Vector3.one;
            var so=new SerializedObject(item);so.FindProperty("itemType").enumValueIndex=(int)(slot.EndsWith("hand")?EquipmentType.Gloves:slot.EndsWith("foot")?EquipmentType.Footwear:slot=="waist"?EquipmentType.Belt:slot=="head"?EquipmentType.Headwear:slot=="neck"?EquipmentType.Neckwear:slot=="shoulders"?EquipmentType.Shoulderwear:EquipmentType.Garment);so.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(item);return item;
        }
        static void Sockets(Animator animator)
        {
            string[] names={"head","waist","left-foot","right-foot","left-hand","right-hand","shoulders","neck"};
            HumanBodyBones[] ids={HumanBodyBones.Head,HumanBodyBones.Hips,HumanBodyBones.LeftFoot,HumanBodyBones.RightFoot,HumanBodyBones.LeftHand,HumanBodyBones.RightHand,HumanBodyBones.Chest,HumanBodyBones.Neck};
            var metrics=DarkFantasy.Locomotion.RigMetrics.Measure(animator,animator.GetComponentInChildren<SkinnedMeshRenderer>());
            for(int i=0;i<names.Length;i++){var bone=animator.GetBoneTransform(ids[i])??animator.GetBoneTransform(HumanBodyBones.Spine);var go=new GameObject("Wardrobe_"+names[i]);go.transform.SetParent(bone,false);var scale=bone.lossyScale;go.transform.localScale=new Vector3(1/scale.x,1/scale.y,1/scale.z);if(names[i]=="head")go.transform.position=bone.position+Vector3.up*metrics.HeadSize;go.AddComponent<WardrobeSocket>().SlotId=names[i];}
        }
        [MenuItem("Dark Fantasy/Wardrobe/Build Four Full Class Outfits")]
        public static void Build()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop play before building wardrobe preview.");
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            var existingScene=UnityEngine.SceneManagement.SceneManager.GetSceneByPath(ScenePath);
            if(existingScene.isLoaded){if(existingScene.isDirty)throw new InvalidOperationException("Full outfit scene has unsaved changes.");EditorSceneManager.CloseScene(existingScene,true);}
            var previous=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
            UnityEngine.SceneManagement.SceneManager.SetActiveScene(scene);
            string[] names={"Силач","Маг","Ловкач","Костоправ"};
            string[][] ids={new[]{"S01","S02","S06_L","S06_R","SBoot_L","SBoot_R"},new[]{"M02","M03","M05_L","M05_R","M06_L","M06_R"},new[]{"R01","R02","R04","R06_L","R06_R","R07_L","R07_R"},new[]{"K03","K06_L","K06_R"}};
            var actors=new Transform[4];
            for(int c=0;c<4;c++)
            {
                var actor=new GameObject(names[c]);actors[c]=actor.transform;
                var model=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(GloomSproutSetup.BasePath),scene);model.transform.SetParent(actor.transform,false);
                var animator=model.GetComponent<Animator>();animator.enabled=false;Sockets(animator);var w=actor.AddComponent<CharacterWardrobe>();w.ModelRoot=model.transform;
                foreach(var id in ids[c]){var part=JsonUtility.FromJson<Part>(File.ReadAllText(Input+"/"+id+".json"));var item=MakeItem(model.transform,id,part.slot,new[]{id});if(!w.Equip(item))throw new Exception(w.LastError);}
                var existing=new List<string>();
                if(c==0)existing.Add("Assets/Game/Art/ClassAccessories/Items/StrongmanBelt.asset");
                if(c==1)existing.Add("Assets/Game/Art/ClassAccessories/Items/MageHat.asset");
                if(c==3){if(!w.Equip(MakeItem(model.transform,"K01_K02_Collar","neck",new[]{"K01","K02"})))throw new Exception(w.LastError);existing.AddRange(new[]{"Assets/Game/Art/ClassAccessories/Kostoprav/Items/KostopravBelt.asset","Assets/Game/Art/ClassAccessories/Kostoprav/Items/KostopravBootLeft.asset","Assets/Game/Art/ClassAccessories/Kostoprav/Items/KostopravBootRight.asset"});}
                foreach(string path in existing)if(!w.Equip(AssetDatabase.LoadAssetAtPath<WardrobeItem>(path)))throw new Exception(w.LastError);
                if(w.GetEquippedItems().Count!=7)throw new Exception(names[c]+" needs 7 items");
                actor.transform.position=new Vector3((1.5f-c)*1.6f,0,0);
            }
            var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);floor.name="Wardrobe floor";floor.transform.position=new Vector3(0,-.055f,0);floor.transform.localScale=new Vector3(7,.08f,2);floor.GetComponent<Renderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>(ClassAccessoriesDemoSetup.ItemsFolder+"/FittingFloor.mat");
            foreach(var x in new[]{new Vector3(-3,4,4),new Vector3(3,2,-3)}){var light=new GameObject("Wardrobe light").AddComponent<Light>();light.type=LightType.Directional;light.intensity=x.z>0?1.2f:.65f;light.transform.position=x;light.transform.LookAt(Vector3.up);}
            RenderSettings.ambientLight=new Color(.4f,.4f,.4f);
            var cam=new GameObject("Wardrobe camera").AddComponent<Camera>();cam.tag="MainCamera";cam.orthographic=true;cam.orthographicSize=2.4f;cam.nearClipPlane=.01f;cam.farClipPlane=50;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.07f,.08f,.1f);cam.transform.position=new Vector3(0,1.3f,8);cam.transform.LookAt(new Vector3(0,.9f,0));
            var panel=new GameObject("Class wardrobe controls").AddComponent<DarkFantasy.WardrobeDemo.FullClassOutfitsPreview>();panel.Configure(actors,cam);
            foreach(var actor in actors)
            {
                float sole=float.PositiveInfinity;
                foreach(var renderer in actor.GetComponentsInChildren<Renderer>())
                {
                    if(renderer is SkinnedMeshRenderer skin)
                    {
                        var baked=new Mesh();skin.BakeMesh(baked);
                        foreach(var v in baked.vertices)sole=Mathf.Min(sole,skin.transform.TransformPoint(v).y);
                        Object.DestroyImmediate(baked);
                    }
                    else sole=Mathf.Min(sole,renderer.bounds.min.y);
                }
                actor.position+=Vector3.up*(floor.GetComponent<Renderer>().bounds.max.y-sole);
            }
            foreach(var root in scene.GetRootGameObjects())foreach(var t in root.GetComponentsInChildren<Transform>(true))t.gameObject.layer=31;
            cam.cullingMask=1<<31;
            AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(scene,ScenePath);UnityEngine.SceneManagement.SceneManager.SetActiveScene(previous);
            Debug.Log("[DarkFantasy] Four full class outfits, seven wardrobe items each. Teeth untouched.");
        }
        public static void CaptureAll()
        {
            string output="output/class-accessories-batch/full-outfits/review";Directory.CreateDirectory(output);
            var scene=UnityEngine.SceneManagement.SceneManager.GetSceneByPath(ScenePath);
            var panel=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<DarkFantasy.WardrobeDemo.FullClassOutfitsPreview>()).First();
            var camera=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Camera>()).First();
            var roots=scene.GetRootGameObjects().Where(r=>r.GetComponent<CharacterWardrobe>()!=null).OrderByDescending(r=>r.transform.position.x).ToArray();
            string[] names={"strongman","mage","rogue","kostoprav"};
            for(int i=0;i<4;i++)
            {
                panel.Show(i);var rotation=roots[i].transform.rotation;
                try
                {
                    foreach(var angle in new[]{0,90,180}){roots[i].transform.rotation=Quaternion.Euler(0,angle,0)*rotation;Capture(camera,output+"/"+names[i]+"-"+angle+".png",900,1100);}
                    roots[i].transform.rotation=rotation;
                    foreach(var part in new[]{"left-hand","right-hand","left-foot","right-foot"})
                    {
                        var wardrobe=roots[i].GetComponent<CharacterWardrobe>();
                        var instance=wardrobe.GetEquippedInstance(part);
                        if(instance==null)continue;
                        var renderers=instance.GetComponentsInChildren<Renderer>();
                        if(renderers.Length==0)continue;
                        var bounds=renderers[0].bounds;foreach(var r in renderers.Skip(1))bounds.Encapsulate(r.bounds);
                        camera.orthographicSize=Mathf.Max(.2f,bounds.size.y*.7f,bounds.size.x*.6f);camera.transform.position=bounds.center+new Vector3(0,.15f,3);camera.transform.LookAt(bounds.center);
                        Capture(camera,output+"/"+names[i]+"-"+part+".png",1000,650);
                        if(part.EndsWith("hand"))
                        {
                            camera.transform.position=bounds.center+new Vector3(0,.15f,-3);camera.transform.LookAt(bounds.center);
                            Capture(camera,output+"/"+names[i]+"-"+part+"-back.png",1000,650);
                        }
                    }
                }
                finally{roots[i].transform.rotation=rotation;}
            }
            panel.Show(-1);camera.orthographicSize=1.5f;Capture(camera,output+"/all-four.png",2200,900);panel.Show(-1);
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        }
        static void Capture(Camera camera,string path,int width,int height)
        {
            // Editor skinning can retain a previous GPU pose after mesh replacement or sampling.
            var skins=camera.gameObject.scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<SkinnedMeshRenderer>()).Where(r=>r.enabled).ToArray();
            var snapshots=new List<GameObject>();var bakedMeshes=new List<Mesh>();
            var effects=new List<UnityEngine.Rendering.Universal.ScriptableRendererFeature>();
            RenderTexture rt=null;Texture2D image=null;
            var old=RenderTexture.active;var target=camera.targetTexture;
            try
            {
                foreach(var skin in skins)
                {
                    var baked=new Mesh();bakedMeshes.Add(baked);skin.BakeMesh(baked);
                    var snapshot=new GameObject("Wardrobe render snapshot");snapshots.Add(snapshot);
                    snapshot.layer=skin.gameObject.layer;snapshot.transform.SetParent(skin.transform,false);
                    snapshot.AddComponent<MeshFilter>().sharedMesh=baked;snapshot.AddComponent<MeshRenderer>().sharedMaterials=skin.sharedMaterials;skin.enabled=false;
                }
                var asset=UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
                if(asset!=null)
                {
                    var pipeline=new SerializedObject(asset);var list=pipeline.FindProperty("m_RendererDataList");
                    if(list!=null)for(int i=0;i<list.arraySize;i++)
                    {
                        var data=list.GetArrayElementAtIndex(i).objectReferenceValue as UnityEngine.Rendering.Universal.ScriptableRendererData;
                        if(data==null)continue;
                        foreach(var feature in data.rendererFeatures)
                            if(feature!=null&&feature.isActive&&(feature.name.Contains("ASCII")||feature.name.Contains("Unknown")||feature.name.Contains("Fog"))){effects.Add(feature);feature.SetActive(false);}
                    }
                }
                rt=new RenderTexture(width,height,24);image=new Texture2D(width,height,TextureFormat.RGB24,false);
                camera.targetTexture=rt;camera.Render();camera.Render();RenderTexture.active=rt;image.ReadPixels(new Rect(0,0,width,height),0,0);image.Apply();File.WriteAllBytes(path,image.EncodeToPNG());
            }
            finally
            {
                foreach(var effect in effects)if(effect!=null)effect.SetActive(true);
                camera.targetTexture=target;RenderTexture.active=old;
                if(image!=null)Object.DestroyImmediate(image);if(rt!=null)Object.DestroyImmediate(rt);
                foreach(var skin in skins)if(skin!=null)skin.enabled=true;
                foreach(var snapshot in snapshots)if(snapshot!=null)Object.DestroyImmediate(snapshot);
                foreach(var mesh in bakedMeshes)if(mesh!=null)Object.DestroyImmediate(mesh);
            }
        }
    }
}
