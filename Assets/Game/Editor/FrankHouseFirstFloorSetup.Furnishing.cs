using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.ProBuilder;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static partial class FrankHouseFirstFloorSetup
    {
        public const string InteriorArt = DoorDirectory + "/HouseInteriorR1/";
        public const string FurnishingName = "House | furnished rooms R1";

        [MenuItem("Dark Fantasy/House/Apply furnished interior R1")]
        public static void ApplyFurnishedInterior()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Stop Play Mode before furnishing the house.");
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.path != ScenePath || scene.isDirty)
                throw new InvalidOperationException("Open the saved Frank house scene before applying this pass.");
            if (AssetDatabase.LoadAssetAtPath<GameObject>(FrankHousePrefabIntegration.PrefabPath))
                throw new InvalidOperationException("Edit the shared FrankHouse prefab; regenerating furniture would erase the authored layout.");
            var house = scene.GetRootGameObjects().Single(g=>g.name=="Frank's house | three-floor greybox").transform;
            PrepareFurniturePrefabs();
            RetextureRooms(house);
            var old = house.Find(FurnishingName);
            if (old) Object.DestroyImmediate(old.gameObject);
            var rooms = Group(house,FurnishingName);
            FurnishGround(rooms); FurnishUpper(rooms); FurnishCellar(rooms);
            foreach (var g in rooms.GetComponentsInChildren<Transform>()) g.gameObject.isStatic=true;
            // Replace only abstract furniture markers; the key and concealed discovery retain their roles.
            foreach (string path in new[] {"Second floor/Letter marker | placeholder","Basement/Workshop marker | placeholder",
                "Basement/Animal meat store marker | placeholder"})
            {
                var marker=house.Find(path); if (marker) marker.gameObject.SetActive(false);
            }
            ValidateFurnishedInterior();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("House scene was not saved.");
            AssetDatabase.SaveAssets();
            Debug.Log($"[DarkFantasy] Furnished all house rooms: {rooms.GetComponentsInChildren<MeshRenderer>().Length} renderers, 10 blank frames, 3 dining chairs, one plate; 64px matte materials.");
        }

        static Material InteriorMaterial(string name)
        {
            string path=InteriorArt+"Textures/"+name+".png";
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);
            if (importer==null) throw new FileNotFoundException(path);
            if (importer.filterMode!=FilterMode.Point || importer.mipmapEnabled || importer.maxTextureSize!=64 ||
                importer.textureCompression!=TextureImporterCompression.Uncompressed)
            {
                importer.filterMode=FilterMode.Point; importer.mipmapEnabled=false; importer.maxTextureSize=64;
                importer.textureCompression=TextureImporterCompression.Uncompressed; importer.wrapMode=TextureWrapMode.Repeat;
                importer.SaveAndReimport();
            }
            string materialPath=InteriorArt+"Materials/"+name+".mat";
            var mat=AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (!mat)
            {
                mat=new Material(AssetDatabase.LoadAssetAtPath<Material>(ExteriorArt+"HouseInteriorOak64.mat")){name=name};
                AssetDatabase.CreateAsset(mat,materialPath);
            }
            var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            mat.SetTexture("_BaseMap",texture);mat.SetTexture("_MainTex",texture);
            mat.SetColor("_BaseColor",Color.white);mat.SetColor("_Color",Color.white);
            mat.mainTextureScale=Vector2.one;mat.SetFloat("_Metallic",0);MakeHouseSurfaceMatte(mat);
            EditorUtility.SetDirty(mat);return mat;
        }

        static readonly (string id,Vector3 size,bool collider)[] FurnitureModels = {
            ("DiningTable",new Vector3(1.80f,.76f,.90f),true), ("WorkTable",new Vector3(1.60f,.83f,.72f),true),
            ("SideTable",new Vector3(.46f,.43f,.46f),true), ("LongBed",new Vector3(1.25f,.78f,2.52f),true),
            ("ChildBed",new Vector3(.70f,.58f,1.30f),true), ("Chest",new Vector3(.95f,.55f,.50f),true),
            ("Crate",new Vector3(.48f,.42f,.42f),true), ("Shelf",new Vector3(1.10f,.17f,.24f),false),
            ("Cupboard",new Vector3(.95f,1.65f,.36f),true), ("Bookshelf",new Vector3(.95f,1.75f,.36f),true),
            ("Stool",new Vector3(.30f,.38f,.30f),true), ("Books",new Vector3(.28f,.14f,.23f),false),
            ("Bowl",new Vector3(.23f,.08f,.23f),false), ("Mug",new Vector3(.15f,.15f,.19f),false),
            ("Plate",new Vector3(.30f,.025f,.30f),false), ("Pot",new Vector3(.30f,.27f,.30f),false),
            ("Jug",new Vector3(.17f,.29f,.17f),false), ("Logs",new Vector3(.47f,.27f,.43f),false),
            ("Chair",new Vector3(.47f,1.02f,.50f),true), ("Bench",new Vector3(1.25f,.48f,.42f),true),
            ("Workbench",new Vector3(1.70f,.88f,.65f),true), ("SoftArmchair",new Vector3(1.05f,1.35f,1.00f),true)
        };

        static void PrepareFurniturePrefabs()
        {
            Directory.CreateDirectory(InteriorArt+"Materials");Directory.CreateDirectory(InteriorArt+"Prefabs");
            AssetDatabase.Refresh();
            foreach (var f in Directory.GetFiles(InteriorArt+"Textures","*.png")) InteriorMaterial(Path.GetFileNameWithoutExtension(f));
            foreach (var definition in FurnitureModels)
            {
                string path=InteriorArt+"Models/"+definition.id+".fbx";
                var source=AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!source) throw new FileNotFoundException(path);
                var root=new GameObject(definition.id);
                try
                {
                    var geometry=new GameObject("Geometry").transform;geometry.SetParent(root.transform,false);
                    var visual=(GameObject)PrefabUtility.InstantiatePrefab(source,geometry);
                    var bounds=new Bounds();bool first=true;
                    foreach (var r in visual.GetComponentsInChildren<MeshRenderer>())
                    {
                        if (first){bounds=r.bounds;first=false;}else bounds.Encapsulate(r.bounds);
                        r.sharedMaterials=r.sharedMaterials.Select(m=>InteriorMaterial(
                            m && m.name.Contains("_") ? m.name.Substring(m.name.LastIndexOf('_')+1).Replace("Wood","Oak") : "Oak")).ToArray();
                    }
                    if (first || bounds.size.x<.001f || bounds.size.y<.001f || bounds.size.z<.001f)
                        throw new InvalidOperationException("Invalid furniture bounds: "+definition.id);
                    var fit=Vector3.Scale(definition.size,new Vector3(1/bounds.size.x,1/bounds.size.y,1/bounds.size.z));
                    geometry.localScale=fit;
                    bounds=visual.GetComponentsInChildren<MeshRenderer>().Select(r=>r.bounds).Aggregate((a,b)=>{a.Encapsulate(b);return a;});
                    geometry.localPosition-=new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);
                    if ((bounds.size-definition.size).magnitude>.005f)
                        throw new InvalidOperationException("Incorrect physical furniture size: "+definition.id+" "+bounds.size);
                    if (definition.collider)
                        foreach (var filter in visual.GetComponentsInChildren<MeshFilter>())
                            filter.gameObject.AddComponent<MeshCollider>().sharedMesh=filter.sharedMesh;
                    PrefabUtility.SaveAsPrefabAsset(root,InteriorArt+"Prefabs/"+definition.id+".prefab");
                }
                finally{Object.DestroyImmediate(root);}
            }
            MakeSmallDecorPrefabs();
        }

        static GameObject Place(Transform room,string id,string label,float x,float y,float z,float yaw=0)
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(InteriorArt+"Prefabs/"+id+".prefab");
            if (!prefab) throw new FileNotFoundException(id);
            var item=(GameObject)PrefabUtility.InstantiatePrefab(prefab,room);
            item.name=label;item.transform.localPosition=new Vector3(x,y,z);item.transform.localRotation=Quaternion.Euler(0,yaw,0);
            item.transform.localScale=new Vector3(1/PlanScale,1,1/PlanScale);
            PrefabUtility.RecordPrefabInstancePropertyModifications(item.transform);return item;
        }

        static void FurnishGround(Transform root)
        {
            var living=Group(root,"Living room");
            Place(living,"DiningTable","Dining table",-6.75f,0,2.25f);
            Place(living,"Chair","Dining chair 1",-7.53f,0,2.12f,90);
            Place(living,"Chair","Dining chair 2",-5.97f,0,1.82f,-90);
            Place(living,"Chair","Dining chair 3",-6.75f,0,3.52f,180);
            Place(living,"Plate","Only dining plate",-6.75f,.765f,2.25f);
            Place(living,"RugRust","Dining rug",-6.75f,.008f,2.30f);
            Place(living,"RugAsh","Chair rug",-7.50f,.009f,-1.40f);
            Place(living,"SoftArmchair","Frank's soft chair",-7.95f,0,-.95f,90);
            Place(living,"SideTable","Chair side table",-7.05f,0,-1.05f);
            Place(living,"Bowl","Chair bowl",-7.12f,.435f,-1.03f);
            Place(living,"Mug","Chair mug",-6.92f,.435f,-1.07f);
            Place(living,"Stool","Child's stool",-7.09f,0,-2.30f);
            Place(living,"Chest","Linen chest",-8.48f,0,.52f,90);
            Place(living,"LinenStack","Chest linen",-8.48f,.555f,.52f);
            Place(living,"Basket","Open basket",-8.38f,0,1.36f);
            Place(living,"Crate","Crate 1",-8.47f,0,-3.87f);
            Place(living,"Crate","Crate 2",-7.75f,0,-3.89f,8);
            Place(living,"Crate","Crate 3",-8.42f,0,3.49f,90);
            ShelfGroup(living,-7.80f,1.53f,4.59f,180);
            ShelfGroup(living,-8.72f,1.65f,-3.80f,90);
            ShelfGroup(living,-7.08f,1.67f,-4.59f,0);
            Place(living,"WallHide","Wall hide",-8.78f,1.90f,-.90f,90);
            Place(living,"FloorHide","Floor hide",-7.02f,.014f,-1.99f);
            Frame(living,-8.80f,1.65f,.50f,90);Frame(living,-8.80f,1.65f,1.02f,90);

            var kitchen=Group(root,"Kitchen");
            Place(kitchen,"WorkTable","Repaired prep table",-.85f,0,2.25f);
            Place(kitchen,"RepairBoard","Broad leg repair",-1.43f,.05f,1.89f);
            Place(kitchen,"Chair","Kitchen chair",.12f,0,2.07f,-90);
            Place(kitchen,"Stool","Kitchen stool",-1.25f,0,1.18f);
            Place(kitchen,"ButcherBlock","Butcher block",1.48f,0,-2.20f);
            Place(kitchen,"ToolTray","Preparation tools",1.48f,.87f,-2.20f);
            Place(kitchen,"Cupboard","Dry cupboard",-.30f,0,-2.78f);
            ShelfGroup(kitchen,-2.93f,1.59f,.63f,90);ShelfGroup(kitchen,.33f,1.71f,2.60f,180);
            Place(kitchen,"Pot","Covered pot",-.66f,.84f,2.21f);
            Frame(kitchen,2.35f,1.65f,.45f,-90,true);

            var sewing=Group(root,"Sewing room");
            Place(sewing,"Bench","Window bench",8.17f,0,2.95f,90);
            Place(sewing,"Basket","Linen basket",8.29f,0,3.89f);
            Place(sewing,"Cupboard","Cloth cupboard",6.24f,0,4.38f,180);
            Place(sewing,"Shelf","Linen shelf",5.45f,1.49f,3.54f,90);
            Place(sewing,"Crate","Cloth crate 1",5.62f,0,3.08f);
            Place(sewing,"Crate","Cloth crate 2",5.62f,0,3.71f);
            Place(sewing,"LinenStack","Folded linen",8.17f,.485f,3.04f);
            Place(sewing,"ClothRoll","Cloth roll 1",5.59f,1.66f,3.24f);
            Place(sewing,"ClothRoll","Cloth roll 2",5.59f,1.66f,3.70f);
            Place(sewing,"ToolTray","Sewing tray",8.17f,.485f,2.51f);
            Frame(sewing,8.79f,1.66f,3.68f,-90,true);

            var hall=Group(root,"Ground hall");
            Frame(hall,2.59f,1.68f,.17f,90);Frame(hall,2.59f,1.68f,.92f,90);
            Place(hall,"Hooks","Entry hooks and apron",2.60f,1.27f,-2.32f,90);
            var stove=Group(root,"Stove alcove");
            Place(stove,"WoodRack","Firewood rack",5.62f,0,-.81f,90);
            Place(stove,"Poker","Stove poker",6.94f,0,-2.04f);
            var porch=Group(root,"Porch");
            Place(porch,"Bench","Porch bench",1.96f,0,-5.27f);
            Place(porch,"Crate","Porch box",1.63f,0,-6.41f);
        }

        static void FurnishUpper(Transform root)
        {
            var bed=Group(root,"Frank bedroom");
            Place(bed,"LongBed","Frank's long bed",-7.15f,Upper,2.10f);
            Place(bed,"Chest","Bedroom chest",-5.45f,Upper,1.55f,90);
            Place(bed,"SideTable","Washstand",-8.34f,Upper,2.12f);
            Place(bed,"Bowl","Wash bowl",-8.35f,Upper+.435f,2.15f);
            Place(bed,"Jug","Wash jug",-8.19f,Upper+.435f,2.10f);
            Place(bed,"LinenStack","Bed linen",-5.45f,Upper+.555f,1.55f);
            Place(bed,"RugAsh","Bedroom rug",-5.55f,Upper+.009f,2.61f);
            Place(bed,"Hooks","Bedroom clothes",-8.79f,Upper+1.27f,3.87f,90);
            Frame(bed,-8.78f,Upper+1.68f,1.28f,90);
            var letter=Group(root,"Letter room");
            Place(letter,"BrokenDesk","Broken writing desk",-3.60f,Upper,-.52f);
            Place(letter,"Letter","Letter on broken desk",-3.50f,Upper+.81f,-.56f);
            Place(letter,"Stool","Writing stool",-3.61f,Upper,-1.34f);
            Place(letter,"Chest","Letter chest",-.55f,Upper,-.09f);
            Place(letter,"Shelf","Low book shelf",-5.48f,Upper+.76f,-1.72f,90);
            Place(letter,"Books","Old books",-5.42f,Upper+.94f,-1.73f);
            Place(letter,"Crate","Letter room box",-5.12f,Upper,-2.47f);
            Place(letter,"RugRust","Letter room rug",-2.78f,Upper+.009f,-1.37f);
            Frame(letter,-1.68f,Upper+1.64f,.21f,180);
            var child=Group(root,"Nursery");
            Place(child,"ChildBed","Child bed",6.21f,Upper,3.37f);
            Place(child,"Chest","Toy chest",8.27f,Upper,3.90f);
            Place(child,"Shelf","Toy shelf",7.41f,Upper+1.08f,4.59f,180);
            for(int i=0;i<3;i++)Place(child,i==0?"RagDollRepaired":"RagDoll",i==0?"Repaired doll":"Rag doll "+i,7.05f+i*.30f,Upper+1.255f,4.56f);
            Place(child,"RugAsh","Play rug",7.31f,Upper+.009f,2.50f);
            Place(child,"Stool","Small stool",7.41f,Upper,1.52f);
            Place(child,"LinenStack","Child blanket",6.21f,Upper+.58f,3.67f);
            Place(child,"ToyBlocks","Two wooden blocks",7.16f,Upper+.02f,2.59f);
            Frame(child,8.27f,Upper+1.69f,4.61f,180,true);
            var office=Group(root,"Study");
            Place(office,"WorkTable","Study desk",7.08f,Upper,-1.30f,180);
            Place(office,"Chair","Study chair",7.04f,Upper,-2.03f);
            Place(office,"Bookshelf","Study bookshelves",5.65f,Upper,-3.15f,90);
            Place(office,"Books","Ledger stack 1",7.51f,Upper+.84f,-1.30f);
            Place(office,"Books","Ledger stack 2",5.64f,Upper+.55f,-3.09f);
            Place(office,"PaperRoll","Paper bundle 1",5.65f,Upper+1.05f,-3.26f);
            Place(office,"PaperRoll","Paper bundle 2",5.65f,Upper+1.05f,-2.95f);
            Place(office,"Jug","Study jug",5.65f,Upper+1.48f,-3.12f);
            Place(office,"Crate","Study box",5.63f,Upper,-4.26f);
            Frame(office,7.05f,Upper+1.73f,-.94f,0);
            var reserve=Group(root,"Linen reserve");
            Place(reserve,"Chest","Spare linen chest",.15f,Upper,4.37f);
            Place(reserve,"Bench","Linen bench",2.08f,Upper,4.38f,180);
            Place(reserve,"LinenStack","Spare sheets 1",.14f,Upper+.56f,4.38f);
            Place(reserve,"LinenStack","Spare sheets 2",2.10f,Upper+.49f,4.38f);
            Place(reserve,"Basket","Spare basket",3.52f,Upper,4.39f);
            ShelfGroup(reserve,4.88f,Upper+1.40f,3.49f,-90);
            ShelfGroup(reserve,4.88f,Upper+1.90f,3.49f,-90);
            Place(reserve,"Crate","Linen box 1",4.51f,Upper,3.12f);Place(reserve,"Crate","Linen box 2",4.51f,Upper,3.78f);
        }

        static void FurnishCellar(Transform root)
        {
            var workshop=Group(root,"Workshop");
            Place(workshop,"Workbench","Repair workbench",7.52f,Lower,1.28f,180);
            Place(workshop,"ToolTray","Repair tools",7.53f,Lower+.89f,1.27f);
            Place(workshop,"RepairBoard","Wooden splint",7.94f,Lower+.90f,1.36f);
            Place(workshop,"Shelf","Tool shelf",7.56f,Lower+1.62f,1.64f,180);
            Place(workshop,"Shelf","Artifact shelf reserved",8.73f,Lower+1.02f,-1.63f,-90);
            for(int i=0;i<2;i++)Place(workshop,"Crate","Under-bench box "+i,7.12f+i*.65f,Lower,1.26f);
            Place(workshop,"Crate","Workshop side box",8.41f,Lower,-.59f);
            var meat=Group(root,"Meat cellar");
            Place(meat,"Vat","Salting vat",2.74f,Lower,-2.92f);
            Place(meat,"Shelf","Salt shelf",1.93f,Lower+1.46f,-2.62f,180);
            Place(meat,"Crate","Meat box 1",-.98f,Lower,-2.98f);
            Place(meat,"Crate","Meat box 2",2.00f,Lower,-4.39f);
            Place(meat,"Sack","Salt sack 1",2.04f,Lower+.43f,-4.35f);
            Place(meat,"Sack","Salt sack 2",1.52f,Lower,-4.36f);
            Place(meat,"Bowl","Salt bowl",2.10f,Lower+1.64f,-2.62f);
            Place(meat,"MeatRack","Hanging rack reserved for sheep",.20f,Lower,-4.28f);
            Place(meat,"Trough","Rack trough",.20f,Lower,-4.26f);
            var pantry=Group(root,"Pantry");
            Place(pantry,"Chest","Pantry chest",2.62f,Lower,1.22f);
            Place(pantry,"Shelf","Pantry shelf",2.57f,Lower+1.50f,1.63f,180);
            Place(pantry,"Pot","Pantry jar 1",2.30f,Lower+1.68f,1.63f);
            Place(pantry,"Pot","Pantry jar 2",2.78f,Lower+1.68f,1.63f);
            Place(pantry,"Basket","Pantry basket",3.23f,Lower,.99f);
            Place(pantry,"Crate","Pantry box 1",1.45f,Lower,1.20f);
            Place(pantry,"Crate","Pantry box 2",1.45f,Lower,.57f);
            Place(pantry,"LinenStack","Pantry folded cloth 1",1.45f,Lower+.43f,1.20f);
            Place(pantry,"LinenStack","Pantry folded cloth 2",1.45f,Lower+.43f,.57f);
        }

        static void ShelfGroup(Transform room,float x,float y,float z,float yaw)
        {
            var shelf=Place(room,"Shelf","Wall shelf",x,y,z,yaw).transform;
            foreach(var c in new[]{(-.32f,"Books"),(.02f,"Bowl"),(.32f,"Jug")})
            {
                var thing=Place(room,c.Item2,"Shelf "+c.Item2,x,y+.18f,z);
                thing.transform.position=shelf.TransformPoint(new Vector3(c.Item1,.18f,0));
                thing.transform.rotation=shelf.rotation;
                PrefabUtility.RecordPrefabInstancePropertyModifications(thing.transform);
            }
        }
        static void Frame(Transform room,float x,float y,float z,float yaw,bool small=false)
        { Place(room,small?"FrameSmall":"Frame","Blank picture frame",x,y,z,yaw); }

        static void RetextureRooms(Transform house)
        {
            var wallVariants=new[]{InteriorMaterial("LimeWarm"),InteriorMaterial("LimeCool"),InteriorMaterial("KitchenLime"),InteriorMaterial("PlasterWorn"),InteriorMaterial("WorkshopBrick")};
            foreach(var builder in house.GetComponentsInChildren<ProBuilderMesh>())
            {
                if (builder.transform.IsChildOf(house.Find("House | full roof"))) continue;
                var renderer=builder.GetComponent<MeshRenderer>();
                var mats=renderer.sharedMaterials.ToList();
                var filter=builder.GetComponent<MeshFilter>();var normals=filter.sharedMesh.normals;
                var map=house.worldToLocalMatrix*builder.transform.localToWorldMatrix;
                foreach(var face in builder.faces)
                {
                    var old=mats[face.submeshIndex];if(!old)continue;
                    if(old.name=="HouseInteriorPlaster64")
                    {
                        var center=face.distinctIndexes.Aggregate(Vector3.zero,(sum,i)=>sum+map.MultiplyPoint3x4(builder.positions[i]))/face.distinctIndexes.Count();
                        var normal=map.MultiplyVector(normals[face.indexes[0]]).normalized;
                        var p=center+normal*.12f;
                        Material target;
                        if(p.y<-.3f) target=p.x>WorkshopX?wallVariants[4]:InteriorMaterial("CellarFlags");
                        else if(p.y>Upper+.2f)target=p.x>Service&&p.z>-.8f?wallVariants[1]:p.x<Living?wallVariants[3]:wallVariants[0];
                        else target=p.x>Living&&p.x<Kitchen&&p.z>KitchenBottom&&p.z<KitchenTop?wallVariants[2]:p.x>Service&&p.z>.52f?wallVariants[1]:wallVariants[0];
                        if(!mats.Contains(target))mats.Add(target);face.submeshIndex=mats.IndexOf(target);
                    }
                    else if(old.name=="HouseInteriorOak64")
                    {
                        var target=InteriorMaterial(builder.transform.position.y>Upper-.15f?"FloorPine":"FloorOak");
                        if(!mats.Contains(target))mats.Add(target);face.submeshIndex=mats.IndexOf(target);
                    }
                    else if(old.name=="HouseInteriorStone64")
                    {
                        var target=InteriorMaterial(builder.name.Contains("slab")?"CellarFlags":builder.transform.position.x>PlanPoint(new Vector3(WorkshopX,0,0)).x?"WorkshopBrick":"CellarFlags");
                        if(!mats.Contains(target))mats.Add(target);face.submeshIndex=mats.IndexOf(target);
                    }
                }
                renderer.sharedMaterials=mats.ToArray();builder.ToMesh();builder.Refresh();
                EditorUtility.SetDirty(builder);
            }
        }

        [MenuItem("Dark Fantasy/House/Validate furnished interior R1")]
        public static void ValidateFurnishedInterior()
        {
            var root=GameObject.Find("Frank's house | three-floor greybox").transform.Find(FurnishingName);
            if(!root)throw new InvalidOperationException("Missing furnishings.");
            var all=root.GetComponentsInChildren<Transform>();
            if(all.Count(t=>t.name.StartsWith("Dining chair "))!=3 || all.Count(t=>t.name=="Only dining plate")!=1 || all.Count(t=>t.name=="Blank picture frame")!=10)
                throw new InvalidOperationException("The agreed dining or frame counts changed.");
            foreach(var r in root.GetComponentsInChildren<MeshRenderer>())foreach(var m in r.sharedMaterials)
                if(!m || !m.mainTexture || m.mainTexture.width!=64 || m.mainTexture.height!=64 || m.mainTexture.filterMode!=FilterMode.Point)
                    throw new InvalidOperationException("Invalid 64px material: "+r.name);
            Physics.SyncTransforms();
            foreach (var p in new[]{new Vector3(-4.12f,1.13f,1.5f),new Vector3(4.05f,1.13f,0),new Vector3(4.01f,Upper+1.13f,1.4f),new Vector3(8.33f,Upper+1.13f,-4.10f),new Vector3(4.75f,Lower+1.13f,-1.3f)})
                if(Physics.OverlapCapsule(PlanPoint(p-Vector3.up*.65f),PlanPoint(p+Vector3.up*.65f),.38f).Any(c=>c.transform.IsChildOf(root)))
                    throw new InvalidOperationException("Furniture blocks a reserved route: "+p);
            AssertLayout();
            Debug.Log("[DarkFantasy] Furniture validation passed: counts, native 64px materials, reserved route capsules.");
        }
    }
}
