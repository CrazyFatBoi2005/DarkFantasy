using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkFantasy.Locomotion;
using DarkFantasy.Wardrobe;
using DarkFantasy.WardrobeDemo;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    /// <summary>Builds a real weighted upper-body shell against the existing shared bind skeleton.</summary>
    public static class SkinnedWardrobeDemoSetup
    {
        public const string Folder = "Assets/Game/Art/WardrobeDemo/Shirt";
        public const string ItemPath = Folder + "/TestShirt.asset";
        public const string PrefabPath = Folder + "/TestShirt.prefab";
        public const string MeshPath = Folder + "/TestShirtMesh.asset";
        public const string ScenePath = "Assets/Game/Scenes/Tests/SkinnedWardrobeDemo.unity";

        [MenuItem("Dark Fantasy/Wardrobe/Build Skinned Shirt Demo")]
        public static void BuildDemo()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play before rebuilding the shirt.");
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildBatch();
        }

        public static void BuildBatch()
        {
            BuildShirtAssets(); BuildScene(); ValidateSavedDemo();
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null) RenderPreview();
            else Debug.Log("Skinned shirt assets and scene validated; preview requires a graphics device.");
        }

        public static void BuildShirtAssets()
        {
            Directory.CreateDirectory(Folder); AssetDatabase.Refresh();
            bool native = GloomSproutSetup.Available;
            var source = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(native
                ? GloomSproutSetup.BasePath : "Assets/Game/Art/Models/zombie-rigged.fbx"));
            try
            {
                var sourceSkin = source.GetComponentInChildren<SkinnedMeshRenderer>(true);
                if (!native) MeshyZombieSetup.ApplyVisual(sourceSkin);
                var animator = source.GetComponent<Animator>();
                var shirtMesh = CreateShirtMesh(sourceSkin, animator, out int[] palette);
                var savedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
                if (savedMesh == null) { savedMesh = shirtMesh; AssetDatabase.CreateAsset(savedMesh,MeshPath); }
                else { EditorUtility.CopySerialized(shirtMesh,savedMesh); Object.DestroyImmediate(shirtMesh); }
                var material = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/TestShirt.mat");
                if (material == null)
                {
                    material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                    AssetDatabase.CreateAsset(material,Folder + "/TestShirt.mat");
                }
                material.name = "Test shirt blue cloth";
                material.SetColor("_BaseColor",new Color(.08f,.46f,.60f)); material.SetFloat("_Smoothness",0f);
                EditorUtility.SetDirty(material);
                var root = new GameObject("TestShirt");
                try
                {
                    var child = new GameObject("Weighted shirt mesh"); child.transform.SetParent(root.transform,false);
                    // Mesh coordinates and bindposes come from this renderer, including the FBX unit conversion.
                    child.transform.localPosition = sourceSkin.transform.localPosition;
                    child.transform.localRotation = sourceSkin.transform.localRotation;
                    child.transform.localScale = sourceSkin.transform.localScale;
                    var renderer = child.AddComponent<SkinnedMeshRenderer>();
                    renderer.sharedMesh = savedMesh; renderer.sharedMaterial = material;
                    renderer.localBounds = sourceSkin.localBounds; renderer.updateWhenOffscreen = true;
                    var binding = child.AddComponent<SkinnedWardrobeBinding>(); binding.Renderer = renderer;
                    binding.BoneNames = palette.Select(i=>sourceSkin.bones[i].name).ToArray();
                    binding.RootBoneName = sourceSkin.rootBone != null ? sourceSkin.rootBone.name : sourceSkin.bones[0].name;
                    PrefabUtility.SaveAsPrefabAsset(root,PrefabPath);
                }
                finally { Object.DestroyImmediate(root); }
                var item = AssetDatabase.LoadAssetAtPath<WardrobeItem>(ItemPath);
                if (item == null) { item = ScriptableObject.CreateInstance<WardrobeItem>(); AssetDatabase.CreateAsset(item,ItemPath); }
                item.name="TestShirt";item.SlotId="torso";item.AttachmentMode=WardrobeAttachmentMode.Skinned;
                item.Prefab=AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
                item.LocalPosition=Vector3.zero;item.LocalEulerAngles=Vector3.zero;item.LocalScale=Vector3.one;
                EditorUtility.SetDirty(item);EditorUtility.SetDirty(savedMesh);AssetDatabase.SaveAssets();
            }
            finally { Object.DestroyImmediate(source); }
        }

        private static Mesh CreateShirtMesh(SkinnedMeshRenderer source, Animator animator, out int[] palette)
        {
            var mesh=source.sharedMesh; var vertices=mesh.vertices;var normals=mesh.normals;var uv=mesh.uv;var sourceWeights=mesh.boneWeights;
            float hipHeight=animator.GetBoneTransform(HumanBodyBones.Hips).position.y;
            var upperBody=new HashSet<Transform>();
            foreach(var slot in new[]{HumanBodyBones.Hips,HumanBodyBones.Spine,HumanBodyBones.Chest,HumanBodyBones.UpperChest,
                HumanBodyBones.LeftShoulder,HumanBodyBones.RightShoulder,HumanBodyBones.LeftUpperArm,HumanBodyBones.RightUpperArm,
                HumanBodyBones.LeftLowerArm,HumanBodyBones.RightLowerArm})
            {
                var bone=ProceduralBenchSetup.FindBone(animator,slot);
                if(bone!=null)upperBody.Add(bone);
            }
            var allowed=new HashSet<int>();
            for(int i=0;i<source.bones.Length;i++)
            {
                if(upperBody.Contains(source.bones[i])) allowed.Add(i);
            }
            bool Accepted(int index)
            {
                var w=sourceWeights[index];
                float sum=(allowed.Contains(w.boneIndex0)?w.weight0:0)+(allowed.Contains(w.boneIndex1)?w.weight1:0)
                    +(allowed.Contains(w.boneIndex2)?w.weight2:0)+(allowed.Contains(w.boneIndex3)?w.weight3:0);
                return sum>.999f && source.transform.TransformPoint(vertices[index]).y>hipHeight+.025f;
            }
            var map=new Dictionary<int,int>();var output=new List<Vector3>();var outputUv=new List<Vector2>();var outputWeights=new List<BoneWeight>();
            var triangles=new List<int>();
            int Add(int index)
            {
                if(map.TryGetValue(index,out int found))return found;
                int next=output.Count;map[index]=next;
                // A small world-space gap avoids z-fighting with the temporary body, independent of imported x100 bones.
                Vector3 offset=source.transform.InverseTransformVector(source.transform.TransformDirection(normals[index]).normalized*.025f);
                output.Add(vertices[index]+offset);outputUv.Add(uv.Length==vertices.Length?uv[index]:Vector2.zero);outputWeights.Add(sourceWeights[index]);return next;
            }
            var indices=mesh.triangles;
            for(int i=0;i<indices.Length;i+=3)
                if(Accepted(indices[i]) && Accepted(indices[i+1]) && Accepted(indices[i+2]))
                {triangles.Add(Add(indices[i]));triangles.Add(Add(indices[i+1]));triangles.Add(Add(indices[i+2]));}
            if(output.Count<100)throw new InvalidOperationException("Not enough upper-body surface to make a weighted shirt.");
            var shirt=new Mesh{name="TestShirtMesh"};shirt.SetVertices(output);shirt.SetUVs(0,outputUv);shirt.boneWeights=outputWeights.ToArray();
            var used=new SortedSet<int>();
            foreach(var w in outputWeights) { if(w.weight0>0)used.Add(w.boneIndex0);if(w.weight1>0)used.Add(w.boneIndex1);if(w.weight2>0)used.Add(w.boneIndex2);if(w.weight3>0)used.Add(w.boneIndex3); }
            palette=used.ToArray();var remap=palette.Select((old,index)=>(old,index)).ToDictionary(p=>p.old,p=>p.index);
            var packed=outputWeights.ToArray();
            for(int i=0;i<packed.Length;i++) { var w=packed[i];w.boneIndex0=w.weight0>0?remap[w.boneIndex0]:0;w.boneIndex1=w.weight1>0?remap[w.boneIndex1]:0;w.boneIndex2=w.weight2>0?remap[w.boneIndex2]:0;w.boneIndex3=w.weight3>0?remap[w.boneIndex3]:0;packed[i]=w; }
            shirt.boneWeights=packed;shirt.bindposes=palette.Select(i=>mesh.bindposes[i]).ToArray();shirt.SetTriangles(triangles,0);shirt.RecalculateNormals();shirt.RecalculateBounds();
            return shirt;
        }

        private static void BuildScene()
        {
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            var player=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/NetPlayer.prefab"));
            player.name="Skinned Wardrobe Player";player.transform.SetPositionAndRotation(new Vector3(0,.02f,0),Quaternion.identity);
            foreach(var camera in player.GetComponentsInChildren<Camera>(true))camera.enabled=false;
            foreach(var listener in player.GetComponentsInChildren<AudioListener>(true))listener.enabled=false;
            foreach(var light in player.GetComponentsInChildren<Light>(true))light.enabled=false;
            var headHide=player.GetComponent<HeadSelfHide>();if(headHide!=null)headHide.enabled=false;
            var eye=player.GetComponentInChildren<PlayerHeadCamera>(true);if(eye!=null)eye.enabled=false;
            var wardrobe=player.GetComponent<CharacterWardrobe>() ?? player.AddComponent<CharacterWardrobe>();
            wardrobe.ModelRoot=player.GetComponentInChildren<Animator>(true).transform;
            var item=AssetDatabase.LoadAssetAtPath<WardrobeItem>(ItemPath);
            if(!wardrobe.Equip(item))throw new InvalidOperationException(wardrobe.LastError);
            var controls=new GameObject("Shirt demo controls").AddComponent<SkinnedWardrobeDemoController>();
            controls.Player=player;controls.Wardrobe=wardrobe;controls.Shirt=item;
            var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);floor.name="Shirt demo floor";floor.transform.position=new Vector3(0,-.1f,0);floor.transform.localScale=new Vector3(8,.2f,8);
            var lightObject=new GameObject("Shirt demo light");var key=lightObject.AddComponent<Light>();key.type=LightType.Directional;key.intensity=1.4f;lightObject.transform.rotation=Quaternion.Euler(40,-25,0);
            var cameraObject=new GameObject("Shirt demo camera");var cameraComponent=cameraObject.AddComponent<Camera>();cameraComponent.tag="MainCamera";
            cameraComponent.orthographic=true;cameraComponent.orthographicSize=1.6f;cameraObject.transform.position=new Vector3(2.1f,1.6f,4f);cameraObject.transform.LookAt(new Vector3(0,.95f,0));
            cameraComponent.clearFlags=CameraClearFlags.SolidColor;cameraComponent.backgroundColor=new Color(.08f,.09f,.10f);
            RenderSettings.ambientLight=new Color(.5f,.5f,.5f);
            EditorSceneManager.SaveScene(scene,ScenePath);AssetDatabase.SaveAssets();
        }

        public static void ValidateSavedDemo()
        {
            EditorSceneManager.OpenScene(ScenePath);
            var wardrobe=Object.FindAnyObjectByType<CharacterWardrobe>();
            var shirt=wardrobe.GetEquippedInstance("torso");
            if(shirt==null)throw new InvalidOperationException("Saved shirt reference was lost.");
            var renderer=shirt.GetComponentInChildren<SkinnedMeshRenderer>();
            var animator=wardrobe.ModelRoot.GetComponent<Animator>();
            if(renderer.bones.Length!=renderer.sharedMesh.bindposes.Length || renderer.bones.Any(b=>b==null || !b.IsChildOf(animator.transform)))
                throw new InvalidOperationException("Shirt is not bound to the base skeleton.");
            var names=renderer.bones.Select(b=>b.name).ToArray();var weights=renderer.sharedMesh.boneWeights;
            foreach(var w in weights)
                foreach(var pair in new[]{(w.boneIndex0,w.weight0),(w.boneIndex1,w.weight1),(w.boneIndex2,w.weight2),(w.boneIndex3,w.weight3)})
                    if(pair.Item2>.0001f && (names[pair.Item1].Contains("Head") || names[pair.Item1].Contains("Neck") || names[pair.Item1].Contains("Leg") || names[pair.Item1].Contains("Foot")))
                        throw new InvalidOperationException("Shirt contains a forbidden skull/leg weight.");
            Directory.CreateDirectory("output/skinned-wardrobe");
            File.WriteAllText("output/skinned-wardrobe/asset-validation.txt",$"Shared bones: {renderer.bones.Length}\nVertices: {renderer.sharedMesh.vertexCount}\nTriangles: {renderer.sharedMesh.triangles.Length/3}\nNo skull/leg influences: true\n");
        }

        public static void RenderPreview()
        {
            var camera=GameObject.Find("Shirt demo camera").GetComponent<Camera>();
            var target=new RenderTexture(900,1000,24);var previous=RenderTexture.active;var image=new Texture2D(900,1000,TextureFormat.RGB24,false);
            try {camera.targetTexture=target;camera.Render();RenderTexture.active=target;image.ReadPixels(new Rect(0,0,900,1000),0,0);image.Apply();Directory.CreateDirectory("output/skinned-wardrobe");File.WriteAllBytes("output/skinned-wardrobe/preview.png",image.EncodeToPNG());}
            finally {camera.targetTexture=null;RenderTexture.active=previous;Object.DestroyImmediate(image);Object.DestroyImmediate(target);}
        }
    }
}
