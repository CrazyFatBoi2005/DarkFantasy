using System;
using System.IO;
using DarkFantasy.Wardrobe;
using DarkFantasy.WardrobeDemo;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    /// <summary>Disposable fitting stands and rigid props; no changes to gameplay prefabs or scenes.</summary>
    public static class WardrobeDemoSetup
    {
        public const string Folder = "Assets/Game/Art/WardrobeDemo";
        public const string ScenePath = "Assets/Game/Scenes/Tests/WardrobeDemo.unity";
        private static readonly string[] Slots = { "head", "left-hand", "right-hand", "left-foot", "right-foot", "waist" };

        [MenuItem("Dark Fantasy/Wardrobe/Build Demo")]
        public static void BuildDemo()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play before building the wardrobe demo.");
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build();
        }

        public static void BuildBatch()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play before building the wardrobe demo.");
            Build();
            ValidateSavedDemo();
            RenderPreview();
        }

        public static void ValidateSavedDemo()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath);
            int wardrobes = 0;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var wardrobe in root.GetComponentsInChildren<CharacterWardrobe>(true))
                {
                    wardrobes++;
                    foreach (var slot in Slots)
                    {
                        var instance = wardrobe.GetEquippedInstance(slot);
                        if (instance == null) throw new InvalidOperationException("Saved demo lost equipment in " + slot);
                        if (instance.GetComponentsInChildren<Collider>(true).Length != 0)
                            throw new InvalidOperationException("Demo accessories must not add physics colliders.");
                    }
                }
            if (wardrobes != 2) throw new InvalidOperationException("Expected two independent wardrobe demo bases.");
            if (GameObject.Find("Generic Wardrobe Stand").GetComponentInChildren<Animator>(true) != null)
                throw new InvalidOperationException("Generic stand must demonstrate manual anchors without an Animator.");
            var panel = Object.FindAnyObjectByType<WardrobeDemoController>();
            if (panel == null || panel.DefaultItems == null || panel.DefaultItems.Length != 6 || panel.AlternateHat == null)
                throw new InvalidOperationException("Demo controls have incomplete equipment references.");
            Debug.Log("Wardrobe demo validation passed after scene reload: 2 bases, 12 equipped items, 7 item definitions, no colliders.");
        }

        private static void Build()
        {
            Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
            var rust = Material("Rust", new Color(.55f,.22f,.10f));
            var steel = Material("Steel", new Color(.38f,.45f,.49f));
            var leather = Material("Leather", new Color(.24f,.13f,.07f));
            var gold = Material("Brass", new Color(.8f,.54f,.12f));
            var mannequinMaterial = Material("Mannequin", new Color(.28f,.36f,.31f));
            var floorMaterial = Material("Floor", new Color(.11f,.13f,.14f));
            var items = new WardrobeItem[Slots.Length];
            items[0] = MakeItem("PotHat", Slots[0], steel, 0);
            items[1] = MakeItem("LeftGlove", Slots[1], rust, 1);
            items[2] = MakeItem("RightGlove", Slots[2], rust, 1);
            items[3] = MakeItem("LeftBoot", Slots[3], leather, 2);
            items[4] = MakeItem("RightBoot", Slots[4], leather, 2);
            items[5] = MakeItem("BeltCharm", Slots[5], gold, 3);
            var alternateHat = MakeItem("Crown", Slots[0], gold, 4);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var zombieWardrobe = BuildZombie(items);
            var genericWardrobe = BuildMannequin(items, mannequinMaterial);
            var panel = new GameObject("Wardrobe Demo Controls").AddComponent<WardrobeDemoController>();
            panel.ZombieWardrobe = zombieWardrobe; panel.GenericWardrobe = genericWardrobe;
            panel.DefaultItems = items; panel.AlternateHat = alternateHat;
            Part("Floor", null, PrimitiveType.Cube, new Vector3(0,-.065f,0), new Vector3(4.5f,.1f,3), floorMaterial);
            var light = new GameObject("Wardrobe Demo Light").AddComponent<Light>();
            light.type = LightType.Directional; light.intensity = 1.5f;
            light.transform.rotation = Quaternion.Euler(40,-30,0);
            var camera = new GameObject("Wardrobe Demo Camera").AddComponent<Camera>();
            camera.tag = "MainCamera"; camera.orthographic = true; camera.orthographicSize = 1.35f;
            camera.transform.position = new Vector3(2.7f,1.8f,5f);
            camera.transform.LookAt(new Vector3(0,.95f,0));
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.06f,.07f,.085f);
            camera.nearClipPlane = .01f; camera.farClipPlane = 25f;
            RenderSettings.ambientLight = new Color(.42f,.42f,.42f);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("Wardrobe demo built: two independent bases, six equipped slots, seven reusable item definitions. " + ScenePath);
        }

        private static CharacterWardrobe BuildZombie(WardrobeItem[] items)
        {
            var actor = new GameObject("Zombie Wardrobe Stand");
            actor.transform.position = new Vector3(-.82f,0,0);
            var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Art/Models/zombie-rigged.fbx");
            if (modelAsset == null) throw new InvalidOperationException("Temporary zombie stand model is missing.");
            var model = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset);
            model.transform.SetParent(actor.transform,false);
            model.transform.localPosition = new Vector3(0,.926415f,0);
            var animator = model.GetComponent<Animator>();
            if (animator == null || !animator.isHuman) throw new InvalidOperationException("Temporary stand needs its original humanoid avatar.");
            var skin = model.GetComponentInChildren<SkinnedMeshRenderer>(true);
            MeshyZombieSetup.ApplyVisual(skin);
            Anchor(model.transform, animator.GetBoneTransform(HumanBodyBones.Head), "head", new Vector3(0,.68f,0));
            Anchor(model.transform, animator.GetBoneTransform(HumanBodyBones.LeftHand), "left-hand", new Vector3(-.025f,-.035f,0));
            Anchor(model.transform, animator.GetBoneTransform(HumanBodyBones.RightHand), "right-hand", new Vector3(.025f,-.035f,0));
            Anchor(model.transform, animator.GetBoneTransform(HumanBodyBones.LeftFoot), "left-foot", Vector3.zero);
            Anchor(model.transform, animator.GetBoneTransform(HumanBodyBones.RightFoot), "right-foot", Vector3.zero);
            Anchor(model.transform, animator.GetBoneTransform(HumanBodyBones.Hips), "waist", new Vector3(0,.14f,.15f));
            var wardrobe = actor.AddComponent<CharacterWardrobe>(); wardrobe.ModelRoot = model.transform;
            foreach (var item in items) if (!wardrobe.Equip(item)) throw new InvalidOperationException("Could not equip zombie " + item.name);
            Label(actor.transform,"Точки на скелете",new Vector3(0,2.15f,0));
            return wardrobe;
        }

        private static CharacterWardrobe BuildMannequin(WardrobeItem[] items, Material material)
        {
            var actor = new GameObject("Generic Wardrobe Stand"); actor.transform.position = new Vector3(.82f,0,0);
            var model = new GameObject("Manual anchor mannequin"); model.transform.SetParent(actor.transform,false);
            Part("Torso",model.transform,PrimitiveType.Cube,new Vector3(0,.92f,0),new Vector3(.35f,.55f,.24f),material);
            Part("Head",model.transform,PrimitiveType.Sphere,new Vector3(0,1.42f,0),Vector3.one*.37f,material);
            Part("Left arm",model.transform,PrimitiveType.Cube,new Vector3(-.32f,.95f,0),new Vector3(.15f,.5f,.15f),material);
            Part("Right arm",model.transform,PrimitiveType.Cube,new Vector3(.32f,.95f,0),new Vector3(.15f,.5f,.15f),material);
            Part("Left leg",model.transform,PrimitiveType.Cube,new Vector3(-.11f,.34f,0),new Vector3(.13f,.56f,.14f),material);
            Part("Right leg",model.transform,PrimitiveType.Cube,new Vector3(.11f,.34f,0),new Vector3(.13f,.56f,.14f),material);
            Anchor(model.transform,model.transform,"head",new Vector3(0,1.61f,0));
            Anchor(model.transform,model.transform,"left-hand",new Vector3(-.32f,.67f,0));
            Anchor(model.transform,model.transform,"right-hand",new Vector3(.32f,.67f,0));
            Anchor(model.transform,model.transform,"left-foot",new Vector3(-.11f,.07f,0));
            Anchor(model.transform,model.transform,"right-foot",new Vector3(.11f,.07f,0));
            Anchor(model.transform,model.transform,"waist",new Vector3(0,.77f,.14f));
            var wardrobe = actor.AddComponent<CharacterWardrobe>(); wardrobe.ModelRoot = model.transform;
            foreach (var item in items) if (!wardrobe.Equip(item)) throw new InvalidOperationException("Could not equip mannequin " + item.name);
            Label(actor.transform,"Ручные точки",new Vector3(0,2.15f,0));
            return wardrobe;
        }

        private static void Anchor(Transform model, Transform parent, string id, Vector3 modelSpaceOffset)
        {
            if (parent == null) throw new InvalidOperationException("Missing demo anchor bone for " + id);
            var go = new GameObject("WardrobeSocket_" + id); go.transform.SetParent(parent,false);
            go.transform.position = parent.position + model.TransformVector(modelSpaceOffset);
            go.transform.rotation = model.rotation;
            // Compensate the authored skeleton's rest units once, while retaining later head-scale hiding.
            var scale = parent.lossyScale; var modelScale = model.lossyScale;
            go.transform.localScale = new Vector3(modelScale.x/scale.x,modelScale.y/scale.y,modelScale.z/scale.z);
            go.AddComponent<WardrobeSocket>().SlotId = id;
        }

        private static WardrobeItem MakeItem(string name, string slot, Material material, int shape)
        {
            var root = new GameObject(name);
            if (shape == 0)
            {
                Part("Pot",root.transform,PrimitiveType.Cylinder,new Vector3(0,.095f,0),new Vector3(.45f,.095f,.45f),material);
                Part("Brim",root.transform,PrimitiveType.Cylinder,new Vector3(0,.005f,0),new Vector3(.54f,.012f,.54f),material);
                Part("Handle",root.transform,PrimitiveType.Cube,new Vector3(.27f,.10f,0),new Vector3(.14f,.045f,.07f),material);
            }
            else if (shape == 1)
            {
                Part("Cuff",root.transform,PrimitiveType.Cube,Vector3.zero,new Vector3(.13f,.12f,.15f),material);
                Part("Knuckle plate",root.transform,PrimitiveType.Cube,new Vector3(0,0,.075f),new Vector3(.15f,.07f,.035f),material);
            }
            else if (shape == 2)
            {
                Part("Boot",root.transform,PrimitiveType.Cube,new Vector3(0,-.01f,.035f),new Vector3(.18f,.13f,.29f),material);
                Part("Toe cap",root.transform,PrimitiveType.Cube,new Vector3(0,-.015f,.16f),new Vector3(.19f,.10f,.07f),material);
            }
            else if (shape == 3)
            {
                Part("Pendant",root.transform,PrimitiveType.Cube,new Vector3(0,-.055f,.03f),new Vector3(.11f,.13f,.035f),material);
                Part("Loop",root.transform,PrimitiveType.Cube,new Vector3(0,.025f,.015f),new Vector3(.035f,.06f,.025f),material);
            }
            else
            {
                Part("Crown band",root.transform,PrimitiveType.Cylinder,new Vector3(0,.035f,0),new Vector3(.46f,.035f,.46f),material);
                for(int i=0;i<6;i++)
                {
                    float angle=i*Mathf.PI/3f;
                    Part("Point "+i,root.transform,PrimitiveType.Cube,new Vector3(Mathf.Cos(angle)*.20f,.12f,Mathf.Sin(angle)*.20f),new Vector3(.055f,.13f,.055f),material);
                }
            }
            string path=Folder+"/"+name+".prefab";
            var prefab=PrefabUtility.SaveAsPrefabAsset(root,path); Object.DestroyImmediate(root);
            string itemPath=Folder+"/"+name+".asset";
            var item=AssetDatabase.LoadAssetAtPath<WardrobeItem>(itemPath);
            if(item==null) { item=ScriptableObject.CreateInstance<WardrobeItem>(); AssetDatabase.CreateAsset(item,itemPath); }
            item.SlotId=slot;item.Prefab=prefab;item.LocalPosition=Vector3.zero;item.LocalEulerAngles=Vector3.zero;item.LocalScale=Vector3.one;
            EditorUtility.SetDirty(item);return item;
        }

        private static Material Material(string name,Color color)
        {
            string path=Folder+"/"+name+".mat";
            var material=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(material==null) { material=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(material,path); }
            material.color=color; material.SetColor("_BaseColor",color); material.SetFloat("_Smoothness",.05f);EditorUtility.SetDirty(material);return material;
        }

        private static GameObject Part(string name,Transform parent,PrimitiveType type,Vector3 position,Vector3 scale,Material material)
        {
            var go=GameObject.CreatePrimitive(type);go.name=name;go.transform.SetParent(parent,false);go.transform.localPosition=position;go.transform.localScale=scale;
            var collider=go.GetComponent<Collider>();if(collider!=null)Object.DestroyImmediate(collider);
            go.GetComponent<Renderer>().sharedMaterial=material;return go;
        }

        private static void Label(Transform parent,string title,Vector3 position)
        {
            var go=new GameObject(title);go.transform.SetParent(parent,false);go.transform.localPosition=position;go.transform.localRotation=Quaternion.Euler(0,180,0);
            var text=go.AddComponent<TextMesh>();text.text=title;text.anchor=TextAnchor.MiddleCenter;text.alignment=TextAlignment.Center;text.characterSize=.022f;text.fontSize=48;text.color=Color.white;
        }

        private static void RenderPreview()
        {
            var camera=GameObject.Find("Wardrobe Demo Camera").GetComponent<Camera>();
            var previous=RenderTexture.active;var target=new RenderTexture(1200,900,24);var image=new Texture2D(1200,900,TextureFormat.RGB24,false);
            try
            {
                camera.targetTexture=target;camera.Render();RenderTexture.active=target;
                image.ReadPixels(new Rect(0,0,1200,900),0,0);image.Apply();
                Directory.CreateDirectory("output/wardrobe-demo");File.WriteAllBytes("output/wardrobe-demo/preview.png",image.EncodeToPNG());
            }
            finally {camera.targetTexture=null;RenderTexture.active=previous;Object.DestroyImmediate(image);Object.DestroyImmediate(target);}
        }
    }
}
