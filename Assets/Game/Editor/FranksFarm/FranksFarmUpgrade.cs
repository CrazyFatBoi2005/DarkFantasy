using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.ProBuilder;
using UnityEngine.Rendering.Universal;
using DarkFantasy.Tests;
using DarkFantasy.Locomotion;
using DarkFantasy.Rendering;

namespace DarkFantasy.EditorTools
{
    public static partial class FranksFarmArchitecture
    {
        const string V3="output/franks-farm-v3";
        const string FarmSheep="Assets/Game/Prefabs/FranksFarm_WanderingSheep.prefab";
        const string FarmPlayer="Assets/Game/Prefabs/FranksFarm_WatcherPlayer.prefab";
        const float RaisedHouse=.54f;
        static IEnumerable<GameObject> SceneObjects(Scene scene) => scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).Select(t=>t.gameObject);
        static Bounds VisualBounds(GameObject go)
        {
            var rr=go.GetComponentsInChildren<Renderer>();
            if(rr.Length==0)throw new InvalidOperationException("No renderer: "+go.name);
            var b=rr[0].bounds;foreach(var r in rr)b.Encapsulate(r.bounds);return b;
        }
        static void RestOn(GameObject go,float y)
        {go.transform.position+=Vector3.up*(y-VisualBounds(go).min.y);}
        static Material Existing(string name)=>AssetDatabase.LoadAssetAtPath<Material>(Root+"/"+name.Replace(' ','_')+".mat");
        static void LoadArchitectureMaterials()
        {
            stone=Existing("Weathered limestone");plaster=Existing("Aged lime plaster");wood=Existing("Old oak");roof=Existing("Slate tiles");
            iron=Existing("Black iron");earth=Existing("Forest floor");trail=Existing("Earth path");linen=Existing("Linen");red=Existing("Faded red cloth");gold=Existing("Brass");
            meshes.Clear();converted.Clear();index=0;
        }
        public static void UpgradeFarm()
        {
            var scene=SceneManager.GetActiveScene();
            if(scene.path!=ScenePath||SceneManager.sceneCount!=1||EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Open only FranksFarm outside Play mode.");
            if(scene.GetRootGameObjects().Any(g=>g.name=="Revision 3 | Farm integration"))
                throw new InvalidOperationException("Revision already applied; edit incrementally instead of applying twice.");
            Directory.CreateDirectory(V3);
            EditorSceneManager.SaveScene(scene,AssetDatabase.GenerateUniqueAssetPath("Assets/Game/Scenes/Backups/FranksFarm_before_gameplay_integration.unity"),true);
            LoadArchitectureMaterials();
            ExportGameplayPrefabs();
            FixFurniture(scene);
            foreach(var r in scene.GetRootGameObjects().Where(g=>g.name.StartsWith("Architecture")||g.name.StartsWith("Interior")))
                r.transform.position+=Vector3.up*RaisedHouse;
            // Ground is removed under the whole house. No coplanar foundation/terrain surfaces remain.
            var ground=SceneObjects(scene).First(g=>g.name=="Landscape base");UnityEngine.Object.DestroyImmediate(ground);
            foreach(var yard in SceneObjects(scene).Where(g=>g.name=="Yard earth").ToArray())UnityEngine.Object.DestroyImmediate(yard);
            Group("Revision 3 | Farm integration");
            Box("Forest ground south",new Vector3(0,-.5f,-64.5f),new Vector3(150,1,121),earth);
            Box("Courtyard ground north",new Vector3(0,-.5f,49.75f),new Vector3(150,1,50.5f),earth);
            Box("Ground west",new Vector3(-48.75f,-.5f,10.25f),new Vector3(52.5f,1,28.5f),earth);
            Box("Ground east",new Vector3(48.75f,-.5f,10.25f),new Vector3(52.5f,1,28.5f),earth);
            // Recessed fill around the stepped footprint remains below the raised foundations.
            Box("Recessed foundation soil",new Vector3(0,-.55f,10.25f),new Vector3(45,.9f,28.5f),earth);
            for(int i=0;i<3;i++)
            {
                float h=.18f*(i+1);
                Box("Front entrance step "+(i+1),new Vector3(0,h/2,-5.65f+i*.65f),new Vector3(4.8f,h,.7f),stone);
                Box("Rear exit step "+(i+1),new Vector3(0,h/2,25.9f-i*.65f),new Vector3(3.4f,h,.7f),stone);
            }
            Box("Raised porch foundation",new Vector3(0,.27f,-2),new Vector3(8,.54f,4),stone);
            AddFoundationFootings();ReplaceSheep(scene);ReplacePlayer(scene);DressExterior();DressSurroundings();
            PersistMeshes();AssetDatabase.SaveAssets();Physics.SyncTransforms();ValidateFarmV3();
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
            CaptureV3();
            Debug.Log("[FarmV3] Saved: scripted sheep prefab, Watcher+render, raised house/steps, grounded props, exterior and surroundings.");
        }
        static void ExportGameplayPrefabs()
        {
            var scene=EditorSceneManager.OpenPreviewScene("Assets/Game/Scenes/Tests/SheepWalkaroundLab.unity");
            try
            {
                var source=scene.GetRootGameObjects().First(g=>g.GetComponent<SheepWanderAgent>()!=null && g.GetComponent<SheepWalkaroundLabControls>()==null);
                var copy=UnityEngine.Object.Instantiate(source);copy.name="Wandering sheep";copy.transform.position=Vector3.zero;copy.transform.rotation=Quaternion.identity;
                try{PrefabUtility.SaveAsPrefabAsset(copy,FarmSheep);}finally{UnityEngine.Object.DestroyImmediate(copy);}
            }
            finally{EditorSceneManager.ClosePreviewScene(scene);}
            scene=EditorSceneManager.OpenPreviewScene("Assets/Game/Scenes/Tests/ReadablePixelLab.unity");
            try
            {
                var source=scene.GetRootGameObjects().Single(g=>g.name=="Player"&&g.activeSelf&&g.GetComponent<PlayerZombieMover>());
                var copy=UnityEngine.Object.Instantiate(source);copy.name="Watcher Player";copy.transform.position=Vector3.zero;copy.transform.rotation=Quaternion.identity;
                try
                {
                    // Lab-only scene references cannot belong to the reusable player prefab.
                    foreach(var component in copy.GetComponentsInChildren<MonoBehaviour>(true))
                    {
                        var so=new SerializedObject(component);var p=so.GetIterator();
                        while(p.NextVisible(true))
                        {
                            if(p.propertyType!=SerializedPropertyType.ObjectReference||p.objectReferenceValue==null||AssetDatabase.Contains(p.objectReferenceValue))continue;
                            var t=p.objectReferenceValue is Component c?c.transform:p.objectReferenceValue is GameObject go?go.transform:null;
                            if(t!=null&&t!=copy.transform&&!t.IsChildOf(copy.transform))p.objectReferenceValue=null;
                        }
                        so.ApplyModifiedPropertiesWithoutUndo();
                    }
                    PrefabUtility.SaveAsPrefabAsset(copy,FarmPlayer);
                }
                finally{UnityEngine.Object.DestroyImmediate(copy);}
            }
            finally{EditorSceneManager.ClosePreviewScene(scene);}
        }
        static void ReplaceSheep(Scene scene)
        {
            foreach(var g in SceneObjects(scene).Where(g=>g.name.StartsWith("Sheep placeholder")).ToArray())UnityEngine.Object.DestroyImmediate(g);
            var habitat=new GameObject("Sheep pen | Scripted flock");habitat.transform.SetParent(group);habitat.transform.position=new Vector3(0,0,54.5f);
            var agents=new List<SheepWanderAgent>();var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(FarmSheep);
            for(int z=0;z<3;z++)for(int x=0;x<10;x++)
            {
                var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab,scene);go.name="Farm sheep "+(agents.Count+1).ToString("00");go.transform.SetParent(habitat.transform);
                go.transform.position=new Vector3(-17+x*3.8f,0,50.7f+z*3.4f);go.transform.rotation=Quaternion.Euler(0,(x*73+z*111)%360,0);
                RestOn(go,.025f);var agent=go.GetComponent<SheepWanderAgent>();agents.Add(agent);
                var a=new SerializedObject(agent);a.FindProperty("randomSeed").intValue=agents.Count*37;a.ApplyModifiedPropertiesWithoutUndo();
            }
            var flock=habitat.AddComponent<SheepFlockHabitat>();var so=new SerializedObject(flock);var list=so.FindProperty("flock");list.arraySize=agents.Count;
            for(int i=0;i<agents.Count;i++)list.GetArrayElementAtIndex(i).objectReferenceValue=agents[i];
            so.FindProperty("halfSize").vector2Value=new Vector2(19.5f,4.5f);so.ApplyModifiedPropertiesWithoutUndo();
        }
        static void ReplacePlayer(Scene scene)
        {
            foreach(var old in scene.GetRootGameObjects().Where(g=>g.name.StartsWith("Walkthrough")).ToArray())UnityEngine.Object.DestroyImmediate(old);
            var player=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(FarmPlayer),scene);
            player.name="Player";player.transform.position=new Vector3(0,.05f,-83);player.transform.rotation=Quaternion.identity;
            player.GetComponent<PlayerZombieMover>().HideDebugOverlay();
            var camera=player.GetComponentInChildren<Camera>();camera.farClipPlane=240;
            // Keep the exact renderer choice and pixel settings authored on the existing player.
            var preview=camera.GetComponent<ReadableRendererPreview>();var so=new SerializedObject(preview);
            camera.GetUniversalAdditionalCameraData().SetRenderer(so.FindProperty("readableIndex").intValue);
        }
        static void FixFurniture(Scene scene)
        {
            var objs=SceneObjects(scene).ToArray();
            var broken=objs.First(g=>g.name=="Table_Large"&&Mathf.Abs(g.transform.position.x+7)<2 && g.transform.position.z<7);
            var source=AssetDatabase.LoadAssetAtPath<GameObject>(Props+"Table_Large.fbx");
            broken.transform.rotation=Quaternion.Euler(0,18,17)*source.transform.rotation;RestOn(broken,.025f);
            var letter=objs.First(g=>g.name.StartsWith("Letter with"));letter.transform.position=new Vector3(-5.8f,.055f,3.6f);letter.transform.rotation=Quaternion.Euler(0,13,0);
            // Pots sat between the shelves. Place their actual mesh bottoms on the board tops.
            var pots=objs.Where(g=>g.name=="Pot_1").OrderBy(g=>g.transform.position.z).ToArray();
            for(int i=0;i<pots.Length;i++){pots[i].transform.position=new Vector3(-13,pots[i].transform.position.y,17.1f+(i/2)*1.1f);RestOn(pots[i],.94f+(i%2)*.65f);}
            foreach(var doll in objs.Where(g=>g.name=="Doll body"||g.name=="Doll head"))doll.transform.position-=Vector3.up*.08f;
            // Candle on the .9m gallery shelf; its board top is .94m above the floor.
            foreach(var c in objs.Where(g=>g.name=="CandleStick"&&g.transform.position.y>3))RestOn(c,4.74f);
        }
        static void DressExterior()
        {
            Group("Revision 3 | Unwelcoming facade");
            var damp=Material("Damp foundation stone","T_UnevenBrick_BaseColor.png",new Color(.25f,.29f,.23f));
            var worn=Material("Rotten shutters","T_WoodTrim_BaseColor.png",new Color(.23f,.19f,.13f));
            plaster.SetColor("_BaseColor",new Color(.43f,.44f,.31f));EditorUtility.SetDirty(plaster);
            roof.SetColor("_BaseColor",new Color(.22f,.25f,.25f));EditorUtility.SetDirty(roof);
            foreach(float x in new[]{-11.3f,-4.5f,4.5f,11.3f,21.3f})
            {
                Box("Damp exterior buttress",new Vector3(x,1.2f,-.48f),new Vector3(.6f,2.4f,.8f),damp);
                Box("Buttress cap",new Vector3(x,2.43f,-.48f),new Vector3(.73f,.13f,.92f),stone);
            }
            // Uneven boarded shutters and iron bars imply a fortified, neglected working house.
            foreach(float x in new[]{-8,8,17})
            {
                for(int j=0;j<3;j++)Box("Exterior iron window bar",new Vector3(x-.45f+j*.45f,2.45f,-.3f),new Vector3(.045f,1.45f,.045f),iron,false);
                var shutter=Box("Warped shutter",new Vector3(x-1.05f,2.45f,-.44f),new Vector3(.55f,1.6f,.10f),worn,false);shutter.transform.rotation=Quaternion.Euler(0,-19,x<0?-6:8);
                Beam("Boarded window brace",new Vector3(x-.8f,1.9f,-.45f),new Vector3(x+.8f,2.7f,-.45f),.14f,worn);
            }
            for(int i=0;i<17;i++)
            {
                float x=-11.5f+i*1.4f;if(Mathf.Abs(x)<2)continue;
                Box("Damp stone plinth",new Vector3(x,.48f,-.29f),new Vector3(1.38f,.85f,.08f),damp,false);
            }
            for(int side=-1;side<=1;side+=2)
            {
                Beam("Hanging iron bracket",new Vector3(side*2.5f,4,-3.1f),new Vector3(side*2.5f,3.65f,-4.1f),.07f,iron);
                for(int i=0;i<6;i++)
                    Box("Charm chain",new Vector3(side*2.5f,3.5f-i*.12f,-4.1f),new Vector3(.045f,.10f,.045f),iron,false);
                for(int i=0;i<3;i++)Beam("Old bone ward",new Vector3(side*2.5f-.22f+i*.18f,2.8f,-4.1f),new Vector3(side*2.5f-.12f+i*.18f,2.35f-i*.1f,-4.1f),.065f,linen);
            }
            Prop("Cage_Small",new Vector3(6,.0f,-2.4f),1.25f,12,true);
            Prop("Chain_Coil",new Vector3(5.9f,0,-3.5f),.12f,0);
            Prop("Bucket_Metal",new Vector3(-5.5f,0,-1.6f),.5f,0,true);
            for(int i=0;i<6;i++)Beam("Splintered fence at porch",new Vector3(-10+i*.8f,0,-6.8f),new Vector3(-10.1f+i*.8f,1.1f+(i%3)*.15f,-6.7f),.12f,worn,true);
            Beam("Sagging fence rail",new Vector3(-10,.65f,-6.7f),new Vector3(-6,.85f,-6.7f),.12f,worn,true);
        }
        static void DressSurroundings()
        {
            Group("Revision 3 | Farmyard clutter and forest enclosure");
            Prop("Stall_Cart_Empty",new Vector3(-15,0,-8),1.8f,-24,true);
            for(int i=0;i<5;i++)Prop("Crate_Wooden",new Vector3(-17+(i%3)*1.1f,(i/3)*.8f,-5-(i%2)*.3f),.8f,i*13,true);
            Prop("Bucket_Wooden_1",new Vector3(-14,0,-6),.55f,0,true);
            for(int row=0;row<3;row++)for(int i=0;i<6-row;i++)
            {
                var log=Cylinder("Stacked cut firewood",new Vector3(14+i*.32f+row*.16f,.17f+row*.28f,-1.7f),.16f,1.5f,wood,7,true);log.transform.rotation=Quaternion.Euler(90,0,0);
            }
            Prop("FarmCrate_Empty",new Vector3(16,0,28),.65f,12,true);Prop("Bucket_Wooden_1",new Vector3(-7.5f,0,38),.5f,0,true);
            for(int i=0;i<5;i++)Prop("Crate_Wooden",new Vector3(18+(i%2),i/2*.65f,29),.65f,0,true);
            var rng=new System.Random(804);
            for(int i=0;i<180;i++)
            {
                var p=new Vector3(-57+(float)rng.NextDouble()*114,0,-7-(float)rng.NextDouble()*100);
                if(DistanceToPath(p)<6 || Vector3.Distance(p,Route[0])<9)continue;
                Prop(i%3==0?"DeadTree_"+(1+i%5):"Pine_"+(1+i%4),p,7+(float)rng.NextDouble()*8,rng.Next(360),false,true);
                Cylinder("Forest tree collision",p+Vector3.up*2,.35f,4,wood,6,true).GetComponent<MeshRenderer>().enabled=false;
            }
            for(int i=0;i<55;i++)
            {
                float side=i%2==0?-1:1;var p=new Vector3(side*(26+(float)rng.NextDouble()*18),0,-90+(float)rng.NextDouble()*154);
                Prop("Rock_Medium_3",p,1.2f+(float)rng.NextDouble()*3.5f,rng.Next(360),true,true);
                if(i%2==0)Prop("DeadTree_"+(1+i%5),p+new Vector3(side*2,0,1),8+rng.Next(6),rng.Next(360),false,true);
            }
            for(int i=0;i<150;i++)
            {
                var p=new Vector3(-24+(float)rng.NextDouble()*48,0,-8-(float)rng.NextDouble()*88);
                if(DistanceToPath(p)<2.7f||Vector3.Distance(p,Route[0])<7)continue;
                Prop(i%4==0?"Fern_1":"Grass_Common_Tall",p,.25f+(float)rng.NextDouble()*.6f,rng.Next(360),false,true);
            }
        }
        public static void ValidateFarmV3()
        {
            var scene=SceneManager.GetActiveScene();var all=SceneObjects(scene).ToArray();
            if(all.Count(g=>g.GetComponent<PlayerZombieMover>())!=1)throw new Exception("Expected one gameplay player");
            if(all.Any(g=>g.GetComponent<FirstPersonController>() && g.GetComponent<FirstPersonController>().enabled))throw new Exception("Old walkthrough driver remains");
            if(all.Count(g=>g.GetComponent<SheepWanderAgent>())!=30)throw new Exception("Expected 30 scripted sheep");
            if(all.Any(g=>g.GetComponent<SheepWalkaroundLabControls>()))throw new Exception("Lab controls leaked into farm");
            if(all.Any(g=>GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(g)>0))throw new Exception("Missing scripts");
            var player=all.Single(g=>g.GetComponent<PlayerZombieMover>());
            if(player.GetComponentInChildren<ReadablePixelCanvas>()==null||player.GetComponentInChildren<WatcherFloatingSkull>()==null)throw new Exception("Player or renderer incomplete");
            Physics.SyncTransforms();
            var probe=new GameObject("Temporary farm route capsule");
            try
            {
                var reference=player.GetComponent<CharacterController>();var cc=probe.AddComponent<CharacterController>();cc.height=reference.height;cc.radius=reference.radius;cc.center=reference.center;cc.stepOffset=.25f;
                probe.transform.position=new Vector3(0,.05f,-7);Physics.SyncTransforms();
                MoveTo(cc,new Vector3(0,RaisedHouse,1));
                if(probe.transform.position.y<RaisedHouse-.1f)throw new Exception("Front steps do not reach house");
                MoveTo(cc,new Vector3(0,RaisedHouse,6));MoveTo(cc,new Vector3(4,RaisedHouse,6));MoveTo(cc,new Vector3(4,RaisedHouse,1.5f));MoveTo(cc,new Vector3(6,RaisedHouse,1.5f));MoveTo(cc,new Vector3(6,RaisedHouse,13.5f));
                MoveTo(cc,new Vector3(-8,4.34f,13.5f));MoveTo(cc,new Vector3(-8,4.34f,18));MoveTo(cc,new Vector3(8,4.34f,18));
                MoveTo(cc,new Vector3(-8,4.34f,18));MoveTo(cc,new Vector3(-8,4.34f,13.5f));MoveTo(cc,new Vector3(6,4.34f,13.5f));MoveTo(cc,new Vector3(6,RaisedHouse,2));MoveTo(cc,new Vector3(6,RaisedHouse,6));MoveTo(cc,new Vector3(0,RaisedHouse,6));MoveTo(cc,new Vector3(0,0,28));
            }
            finally{UnityEngine.Object.DestroyImmediate(probe);}
            Debug.Log("[FarmV3] PASS: player/renderer, 30 prefab sheep, no missing scripts, front stairs -> key -> rear courtyard.");
        }
        static void AddFoundationFootings()
        {
            if(SceneObjects(SceneManager.GetActiveScene()).Any(g=>g.name=="Main foundation footing"))return;
            Box("Main foundation footing",new Vector3(0,.1f,12),new Vector3(24,.22f,24),stone);
            Box("Kitchen foundation footing",new Vector3(-17,.1f,13),new Vector3(10,.22f,18),stone);
            Box("Tools foundation footing",new Vector3(17,.1f,12),new Vector3(10,.22f,24),stone);
        }
        public static void FinishV3()
        {
            LoadArchitectureMaterials();group=SceneManager.GetActiveScene().GetRootGameObjects().First(g=>g.name=="Revision 3 | Farm integration").transform;AddFoundationFootings();PersistMeshes();
            foreach(var yard in SceneObjects(SceneManager.GetActiveScene()).Where(g=>g.name=="Yard earth").ToArray())UnityEngine.Object.DestroyImmediate(yard);
            ValidateFarmV3();EditorSceneManager.SaveScene(SceneManager.GetActiveScene());AssetDatabase.SaveAssets();CaptureV3();
            File.WriteAllText(V3+"/complete.txt","Farm integration saved and verified.");
            if(File.Exists(V3+"/failure.txt"))File.Delete(V3+"/failure.txt");
        }
        public static void CaptureV3()
        {
            Directory.CreateDirectory(V3);var go=new GameObject("Farm review camera");var c=go.AddComponent<Camera>();c.nearClipPlane=.05f;c.farClipPlane=240;c.fieldOfView=65;c.clearFlags=CameraClearFlags.SolidColor;c.backgroundColor=RenderSettings.fogColor;
            try
            {
                var source=SceneObjects(SceneManager.GetActiveScene()).First(g=>g.GetComponent<ReadableRendererPreview>()).GetComponent<ReadableRendererPreview>();
                c.GetUniversalAdditionalCameraData().SetRenderer(new SerializedObject(source).FindProperty("readableIndex").intValue);
                Shot(c,"v3-facade",new Vector3(-6,1.8f,-16),new Vector3(0,3.8f,0));
                Shot(c,"v3-kitchen",new Vector3(-13.5f,2.24f,9),new Vector3(-19,1.94f,17));
                Shot(c,"v3-sheep",new Vector3(-4,1.7f,47),new Vector3(0,1,54));
                Shot(c,"v3-forest",new Vector3(7,1.8f,-58),new Vector3(-6,2,-34));
                foreach(string name in new[]{"v3-facade","v3-kitchen","v3-sheep","v3-forest"})File.Copy(Output+"/"+name+".png",V3+"/"+name+".png",true);
            }
            finally{UnityEngine.Object.DestroyImmediate(go);}
        }
    }
}
