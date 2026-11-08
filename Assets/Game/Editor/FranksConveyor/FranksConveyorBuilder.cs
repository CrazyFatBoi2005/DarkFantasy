using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.ProBuilder;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using DarkFantasy.FranksConveyor;
using DarkFantasy.Locomotion;
using DarkFantasy.Rendering;
using DarkFantasy.Tests;
using TMPro;

namespace DarkFantasy.EditorTools
{
    [InitializeOnLoad]
    public static partial class FranksConveyorBuilder
    {
        public const string ScenePath="Assets/Game/Scenes/FranksConveyor.unity";
        public const string Output="output/franks-conveyor-build";
        const string Root="Assets/Game/Art/FranksConveyor";
        const string Props="Assets/AssetReview/q_fantasy-props-megakit/FBX_Exports/";
        const string Nature="Assets/AssetReview/q_stylized-nature-megakit/FBX_q_stylized-nature-megakit/FBX (Unity)/";
        static Transform group;
        static Material stone,wood,plaster,roof,earth,trail,iron,linen,gold,water,green,rune;
        static readonly List<ProBuilderMesh> meshes=new List<ProBuilderMesh>();
        static readonly Dictionary<Material,Material> converted=new Dictionary<Material,Material>();
        static ConveyorLevel level;
        static ConveyorSorting sorting;
        static GameObject player,door,key,frank,jar;
        static Transform carry,hub,ritual;
        static Light sun,window;
        static RuneFreightLift lift;
        static Material daySky,nightSky;
        static TMP_FontAsset labelFont;
        static double next;
        static FranksConveyorBuilder(){EditorApplication.update+=Poll;}
        static void Poll()
        {
            if(EditorApplication.timeSinceStartup<next||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;
            next=EditorApplication.timeSinceStartup+1;
            if(File.Exists(Output+"/capture.request")){File.Delete(Output+"/capture.request");Capture();return;}
            if(!File.Exists(Output+"/build.request"))return;
            File.Delete(Output+"/build.request");
            try{Build();File.WriteAllText(Output+"/complete.txt","Scene saved. "+meshes.Count+" ProBuilder meshes.");}
            catch(Exception e){File.WriteAllText(Output+"/failure.txt",e.ToString());Debug.LogException(e);}
        }
        [MenuItem("Dark Fantasy/Franks Conveyor/Build Separate Prototype")]
        public static void Build()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Stop Play first.");
            Directory.CreateDirectory(Root+"/Meshes");Directory.CreateDirectory(Output);AssetDatabase.Refresh();
            var old=SceneManager.GetActiveScene();
            if(old.isDirty&&!string.IsNullOrEmpty(old.path))EditorSceneManager.SaveScene(old);
            if(File.Exists(ScenePath))
            {
                var previous=EditorSceneManager.OpenScene(ScenePath);
                EditorSceneManager.SaveScene(previous,AssetDatabase.GenerateUniqueAssetPath("Assets/Game/Scenes/Backups/FranksConveyor_before_rebuild.unity"),true);
            }
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            meshes.Clear();converted.Clear();labelFont=CreateLabelFont();
            stone=Existing("Weathered limestone");wood=Existing("Old oak");plaster=Existing("Aged lime plaster");roof=Existing("Slate tiles");earth=Mat("Plateau soil",new Color(.22f,.25f,.17f));trail=Mat("Worn path",new Color(.34f,.29f,.21f));iron=Existing("Black iron");linen=Existing("Linen");gold=Existing("Brass");
            water=Mat("Cavern water",new Color(.025f,.085f,.10f));green=Mat("Moss",new Color(.15f,.22f,.11f));rune=Mat("Cold rune",new Color(.19f,.48f,.50f),true);
            level=new GameObject("Conveyor | Level flow").AddComponent<ConveyorLevel>();sorting=level.gameObject.AddComponent<ConveyorSorting>();
            Landscape();House();Farm();Underground();Lift();Conveyor();Hub();Player();Lighting();RelocateFreight();Atmosphere();LivingLandscape();
            level.Configure(sorting,player.transform,carry,hub,ritual,door,key,frank,window,sun,daySky,nightSky,jar,MakeBell());
            var levelData=new SerializedObject(level);levelData.FindProperty("normalSheepMaterial").objectReferenceValue=AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/Sheep/GaitV4/SheepV4.mat");levelData.ApplyModifiedPropertiesWithoutUndo();
            SaveMeshes();Physics.SyncTransforms();EditorSceneManager.SaveScene(scene,ScenePath);AssetDatabase.SaveAssets();
            Validate();Capture();
            if(SceneView.lastActiveSceneView!=null)SceneView.lastActiveSceneView.LookAt(new Vector3(0,3,26),Quaternion.Euler(32,-35,0),90);
            Debug.Log("[DarkFantasy] FranksConveyor saved: cliff farm, furnished house, freight lift, 5+3 deliveries, barn, escape and hub. "+meshes.Count+" ProBuilder meshes.");
        }
        static TMP_FontAsset CreateLabelFont()
        {
            string path=Root+"/ConveyorLabels.asset";var font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);if(font!=null)return font;
            font=TMP_FontAsset.CreateFontAsset(AssetDatabase.LoadAssetAtPath<Font>("Assets/TextMesh Pro/Fonts/LiberationSans.ttf"),48,6,UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA,2048,2048,AtlasPopulationMode.Dynamic,false);
            font.name="Conveyor Labels";string chars="←↑→↓—«»";for(int c=32;c<127;c++)chars+=(char)c;for(int c=0x400;c<=0x45f;c++)chars+=(char)c;
            font.TryAddCharacters(chars);font.atlasPopulationMode=AtlasPopulationMode.Static;font.fallbackFontAssetTable=new List<TMP_FontAsset>();
            AssetDatabase.CreateAsset(font,path);AssetDatabase.AddObjectToAsset(font.material,font);foreach(var texture in font.atlasTextures)if(texture!=null)AssetDatabase.AddObjectToAsset(texture,font);AssetDatabase.SaveAssets();return font;
        }
        static Material Existing(string n)=>AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/FranksFarmArchitecture/"+n.Replace(' ','_')+".mat");
        static Material Mat(string n,Color c,bool emit=false)
        {
            var p=Root+"/"+n.Replace(' ','_')+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(p);
            if(m==null){m=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(m,p);}
            m.SetColor("_BaseColor",c);m.SetFloat("_Smoothness",.05f);if(emit){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",c*.8f);}return m;
        }
        static void Group(string name){group=new GameObject(name).transform;}
        static GameObject Box(string name,Vector3 p,Vector3 s,Material m,bool collision=true)
        {
            var pb=ShapeGenerator.GenerateCube(PivotLocation.Center,s);pb.ToMesh();pb.Refresh();pb.preserveMeshAssetOnDestroy=true;meshes.Add(pb);
            var go=pb.gameObject;go.name=name;go.transform.SetParent(group);go.transform.position=p;go.GetComponent<Renderer>().sharedMaterial=m;
            foreach(var c in go.GetComponents<Collider>())UnityEngine.Object.DestroyImmediate(c);
            if(collision)go.AddComponent<BoxCollider>().size=s;
            var mesh=go.GetComponent<MeshFilter>().sharedMesh;var vs=mesh.vertices;var ns=mesh.normals;var uv=new Vector2[vs.Length];
            for(int i=0;i<vs.Length;i++){var v=vs[i];var n=ns[i];uv[i]=(Mathf.Abs(n.y)>.7?new Vector2(v.x,v.z):Mathf.Abs(n.x)>.7?new Vector2(v.z,v.y):new Vector2(v.x,v.y))*.45f;}mesh.uv=uv;return go;
        }
        static GameObject Shape(string n,Vector3 p,Vector3 s,Material m,PrimitiveType type=PrimitiveType.Sphere)
        {
            var go=GameObject.CreatePrimitive(type);go.name=n;go.transform.SetParent(group);go.transform.position=p;go.transform.localScale=s;go.GetComponent<Renderer>().sharedMaterial=m;UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());return go;
        }
        static void Beam(string n,Vector3 a,Vector3 b,float w,Material m){var go=Box(n,(a+b)*.5f,new Vector3(w,Vector3.Distance(a,b),w),m,false);go.transform.rotation=Quaternion.FromToRotation(Vector3.up,b-a);}
        static void Sign(string text,Vector3 p,float yaw=180,float size=.18f)
        {
            var go=new GameObject("Sign | "+text);go.transform.SetParent(group);go.transform.position=p;go.transform.rotation=Quaternion.Euler(0,yaw+180,0);
            var tm=go.AddComponent<TextMeshPro>();tm.font=labelFont;tm.text=text;tm.fontSize=size*16;tm.alignment=TextAlignmentOptions.Center;tm.enableWordWrapping=false;tm.rectTransform.sizeDelta=new Vector2(16,8);tm.color=new Color(.85f,.79f,.61f);tm.isOverlay=false;

        }
        static GameObject Button(string name,Vector3 p,FarmAction action,string label,RuneFreightLift freight=null)
        {
            var go=Box(name,p,new Vector3(.65f,.6f,.5f),gold);go.AddComponent<ConveyorInteraction>().Configure(action,label,level,freight);return go;
        }
        static void Lamp(Vector3 p,float range=8,float intensity=2)
        {
            Box("Lamp bracket",p,new Vector3(.3f,.55f,.3f),iron,false);Shape("Lamp glow",p,Vector3.one*.22f,gold);
            var go=new GameObject("Warm pool");go.transform.SetParent(group);go.transform.position=p;var l=go.AddComponent<Light>();l.type=LightType.Point;l.color=new Color(1,.62f,.28f);l.range=range;l.intensity=intensity;l.shadows=LightShadows.None;
        }
        static GameObject Prop(string file,Vector3 bottom,float height,float yaw=0,bool collision=true,bool nature=false)
        {
            var source=AssetDatabase.LoadAssetAtPath<GameObject>((nature?Nature:Props)+file+".fbx");if(source==null)return null;
            var go=(GameObject)PrefabUtility.InstantiatePrefab(source);go.transform.SetParent(group);go.transform.rotation=Quaternion.Euler(0,yaw,0)*go.transform.rotation;
            var rr=go.GetComponentsInChildren<Renderer>();if(rr.Length==0)return go;
            Bounds b=rr[0].bounds;foreach(var r in rr)b.Encapsulate(r.bounds);go.transform.localScale*=height/Mathf.Max(.001f,b.size.y);
            b=rr[0].bounds;foreach(var r in rr)b.Encapsulate(r.bounds);go.transform.position+=bottom-new Vector3(b.center.x,b.min.y,b.center.z);
            foreach(var r in rr)r.sharedMaterials=r.sharedMaterials.Select(Convert).ToArray();
            foreach(var c in go.GetComponentsInChildren<Collider>())UnityEngine.Object.DestroyImmediate(c);
            if(collision){b=rr[0].bounds;foreach(var r in rr)b.Encapsulate(r.bounds);var box=new GameObject(file+" collision");box.transform.SetParent(group);box.transform.position=b.center;box.AddComponent<BoxCollider>().size=new Vector3(b.size.x*.8f,b.size.y,b.size.z*.8f);}return go;
        }
        static Material Convert(Material original)
        {
            if(original==null)return wood;if(converted.TryGetValue(original,out var found))return found;
            string path=Root+"/Prop_"+original.name.Replace('/','_')+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(m==null){m=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(m,path);}
            var tex=original.GetTexturePropertyNames().FirstOrDefault(p=>original.GetTexture(p)!=null&&(p=="_BaseMap"||p=="_MainTex"));
            if(tex!=null)m.SetTexture("_BaseMap",original.GetTexture(tex));m.SetColor("_BaseColor",new Color(.72f,.68f,.58f));m.SetFloat("_Smoothness",.03f);
            if(original.name.Contains("Leaves_Pine")){m.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/AssetReview/q_stylized-nature-megakit/Textures_q_stylized-nature-megakit/Leaf_Pine.png"));m.SetColor("_BaseColor",new Color(.24f,.31f,.18f));}
            if(original.name.Contains("Leaves")){m.SetFloat("_Cull",0);m.SetFloat("_AlphaClip",1);m.EnableKeyword("_ALPHATEST_ON");m.SetFloat("_Cutoff",.45f);}
            converted[original]=m;return m;
        }
        static void Fence(float x1,float x2,float z,float y=0)
        {
            for(float x=x1;x<=x2+.1f;x+=2.5f)Box("Fence post",new Vector3(x,y+.8f,z),new Vector3(.19f,1.6f,.19f),wood);
            for(int r=0;r<2;r++)Box("Fence rail",new Vector3((x1+x2)/2,y+.55f+r*.6f,z),new Vector3(x2-x1,.15f,.15f),wood);
        }
        static void Landscape()
        {
            Group("01 | Cliff and forest approach");
            Box("Forest plateau",new Vector3(-4,-1,-55),new Vector3(86,2,110),earth);
            // Soil stops at the house foundation and lift shaft, avoiding overlapping floors.
            Box("Farm plateau west",new Vector3(-20,-1,49),new Vector3(26,2,98),earth);
            Box("Farm plateau east",new Vector3(23,-1,49),new Vector3(30,2,98),earth);
            Box("Yard central route",new Vector3(.5f,-1,55),new Vector3(15,2,62),earth);
            Box("Yard far landing",new Vector3(.5f,-1,96),new Vector3(15,2,6),earth);
            Box("Yard south",new Vector3(0,-1,22),new Vector3(14,2,8),earth);
            for(int i=0;i<16;i++)
            {
                float z=-100+i*7;float x=Mathf.Sin(i*.55f)*8;
                Box("Winding trail",new Vector3(x,.025f,z),new Vector3(5,.05f,8),trail,false).transform.rotation=Quaternion.Euler(0,Mathf.Cos(i*.55f)*18,0);
                if(i<13)foreach(float side in new[]{-1f,1f})Prop("Pine_1",new Vector3(x+side*(9+i%3*3),0,z),9+(i%4)*2,i*37,false,true);
            }
            for(int i=0;i<15;i++)
            {
                var rock=Prop("Rock_Medium_3",new Vector3(39+(i%3)*2,-36,-6+i*8),38+(i%3)*2,i*31,false,true);if(rock!=null){rock.name="Natural cliff buttress";rock.transform.localScale=new Vector3(rock.transform.localScale.x*.55f,rock.transform.localScale.y,rock.transform.localScale.z*.65f);}
                Box("East cliff parapet",new Vector3(33, .55f,-5+i*7),new Vector3(.65f,1.1f,7),stone);
            }
            Box("West boundary",new Vector3(-34,1.7f,49),new Vector3(1,3.4f,98),stone);Box("North boundary",new Vector3(0,1.7f,98),new Vector3(68,3.4f,1),stone);
            Box("Distant river",new Vector3(95,-30,15),new Vector3(110,.3f,300),water,false);
            for(int i=0;i<8;i++)Prop("Rock_Medium_2",new Vector3(160+i%2*40,-30,-80+i*40),70+i%3*10,i*43,false,true);
            for(int i=0;i<20;i++){float z=-90+i*9;Prop("Rock_Medium_1",new Vector3(-29-i%3*2,-.4f,z),2+i%4,i*53,false,true);}
            for(int i=0;i<12;i++){Prop("Pine_2",new Vector3(-30,0,5+i*8),10+i%4,i*29,false,true);Prop("CommonTree_2",new Vector3(27,0,20+i*6),7+i%3,i*17,false,true);}
            Portal(new Vector3(0,0,-101),false);
            Sign("ЗАКАЗ\nОвца с человеческими глазами.\nДоставить живой к этому порталу.",new Vector3(3,1.6f,-90),180,.15f);
        }
        static void Portal(Vector3 p,bool castle)
        {
            Box("Portal left",p+new Vector3(-2,2,0),new Vector3(.7f,4,.9f),stone);Box("Portal right",p+new Vector3(2,2,0),new Vector3(.7f,4,.9f),stone);Box("Portal lintel",p+new Vector3(0,4.1f,0),new Vector3(4.8f,.8f,1),stone);
            var veil=Box("Portal veil",p+new Vector3(0,2,0),new Vector3(3.3f,3.8f,.1f),rune,false);
            if(!castle)Button("Portal return seal",p+new Vector3(-2.1f,1.4f,.65f),FarmAction.Portal,"Вернуться с овцой в замок");
        }
        static void WallX(string n,float a,float b,float z,float doorX=999)
        {
            if(doorX<900){Box(n+" left",new Vector3((a+doorX-1.4f)/2,2.4f,z),new Vector3(doorX-1.4f-a,4,.4f),plaster);Box(n+" right",new Vector3((b+doorX+1.4f)/2,2.4f,z),new Vector3(b-doorX-1.4f,4,.4f),plaster);Box(n+" header",new Vector3(doorX,3.9f,z),new Vector3(2.8f,1,.4f),wood);}
            else Box(n,new Vector3((a+b)/2,2.4f,z),new Vector3(b-a,4,.35f),plaster);
        }
        static void FrontFacade()
        {
            foreach(var span in new[]{new Vector2(-12,-8.2f),new Vector2(-5.8f,-1.4f),new Vector2(1.4f,5.8f),new Vector2(8.2f,12)})
                Box("Front facade pier",new Vector3((span.x+span.y)/2,2.4f,0),new Vector3(span.y-span.x,4,.4f),plaster);
            Box("Front door lintel",new Vector3(0,3.9f,0),new Vector3(2.8f,1,.4f),wood);
            foreach(float x in new[]{-7f,7f})
            {
                Box("Window stone sill",new Vector3(x,1,0),new Vector3(2.4f,1.2f,.4f),stone);
                Box("Window upper lintel",new Vector3(x,3.9f,0),new Vector3(2.4f,1,.4f),plaster);
                Box("Window cross upright",new Vector3(x,2.5f,-.1f),new Vector3(.14f,1.8f,.3f),wood);
                Box("Window cross bar",new Vector3(x,2.5f,-.1f),new Vector3(2.4f,.14f,.3f),wood);
                foreach(float side in new[]{-1f,1f}){var shutter=Box("Open oak shutter",new Vector3(x+side*1.6f,2.5f,-.35f),new Vector3(.75f,1.8f,.12f),wood,false);shutter.transform.rotation=Quaternion.Euler(0,side*22,0);}
            }
        }
        static void House()
        {
            Group("02 | Compact house shell");
            Box("Raised foundation",new Vector3(0,.2f,9),new Vector3(24,.4f,18),stone);
            for(int i=0;i<3;i++)Box("Front stair",new Vector3(0,.07f*(i+1),-1.5f+i*.5f),new Vector3(4.2f,.14f*(i+1),.55f),stone);
            for(int i=0;i<3;i++)Box("Rear stair",new Vector3(0,.07f*(3-i),18.3f+i*.5f),new Vector3(4,.14f*(3-i),.55f),stone);
            FrontFacade();WallX("Rear facade",-12,12,18,0);
            foreach(float x in new[]{-12f,12f})
            {
                Box("Side wall sill",new Vector3(x,1,9),new Vector3(.4f,1.2f,18),stone);Box("Side wall head",new Vector3(x,3.9f,9),new Vector3(.4f,1,18),plaster);
                for(int z=0;z<18;z+=3){Box("Window pier",new Vector3(x,2.4f,z+1),new Vector3(.4f,1.8f,1.6f),plaster);Box("Window mullion",new Vector3(x,2.4f,z+2.4f),new Vector3(.14f,1.8f,.1f),wood);}
            }
            foreach(float x in new[]{-2f,2f})foreach(var pair in new[]{new Vector2(0,3),new Vector2(5.8f,12),new Vector2(14.8f,18)})Box("Hall partition",new Vector3(x,2.4f,(pair.x+pair.y)/2),new Vector3(.3f,4,pair.y-pair.x),plaster);
            WallX("West cross wall",-12,-2,10);WallX("East cross wall",2,12,10);
            for(int x=-12;x<=12;x+=4){Box("Facade upright",new Vector3(x,2.4f,-.25f),new Vector3(.22f,4,.25f),wood,false);Box("Rear upright",new Vector3(x,2.4f,18.25f),new Vector3(.22f,4,.25f),wood,false);}
            for(int z=0;z<=18;z+=3){Box("Ceiling beam",new Vector3(0,4.25f,z),new Vector3(24,.3f,.3f),wood,false);}
            Box("Ceiling",new Vector3(0,4.5f,9),new Vector3(24,.3f,18),wood);
            ArchitecturalHouse();
            door=Box("Front door | locked at night",new Vector3(0,1.9f,0),new Vector3(2.75f,3,.25f),wood);door.AddComponent<ConveyorInteraction>().Configure(FarmAction.Exit,"Открыть переднюю дверь ключом",level);door.SetActive(false);
            Group("03 | Rooms and story props");
            Prop("Table_Large",new Vector3(-7,.42f,5),1.15f,90);Prop("Chair_1",new Vector3(-7,.42f,3),1.25f,180);Prop("Cauldron",new Vector3(-10,.42f,8),1.1f);Prop("Barrel_Apples",new Vector3(-10,.42f,2),1.1f);
            Prop("Shelf_Simple",new Vector3(-10,.42f,9),2.1f);Prop("Pot_1",new Vector3(-7,1.6f,5),.35f);Prop("Mug",new Vector3(-6,1.6f,5),.2f);
            for(int i=0;i<3;i++){Shape("Hanging butchered carcass",new Vector3(-10+i*1.3f,2.2f,7.8f),new Vector3(.4f,1.2f,.5f),linen,PrimitiveType.Capsule);Beam("Meat hook",new Vector3(-10+i*1.3f,2.8f,7.8f),new Vector3(-10+i*1.3f,4,7.8f),.05f,iron);Box("Knife blade",new Vector3(-7+i*.4f,1.7f,5),new Vector3(.08f,.04f,.5f),iron,false);}
            Prop("WeaponStand",new Vector3(9,.42f,6),2.2f);Prop("Anvil_Log",new Vector3(6,.42f,4),1.25f);Prop("Bookcase_2",new Vector3(10,.42f,2),2.7f);Prop("Chest",new Vector3(5,.42f,8),.8f);
            Prop("Bed_Twin2",new Vector3(-9,.42f,14),1.3f);Prop("Nightstand_Shelf",new Vector3(-5,.42f,16),.9f);
            for(int i=0;i<3;i++){Shape("Doll head",new Vector3(-5+i*.55f,1.6f,16),Vector3.one*.2f,linen);Box("Doll body",new Vector3(-5+i*.55f,1.37f,16),new Vector3(.18f,.3f,.15f),wood,false);}
            Prop("Bed_Twin2",new Vector3(8,.42f,15),1.7f);Prop("Nightstand_Shelf",new Vector3(5,.42f,16),1);Prop("Book_Stack_2",new Vector3(5,1.45f,16),.3f);
            key=Button("Visible bedroom key",new Vector3(1.7f,1.8f,14),FarmAction.Key,"Взять ключ от передней двери");Prop("Key_Gold",new Vector3(1.6f,2.1f,14),.4f,90,false);
            Sign("ФРЭНК",new Vector3(2.2f,2.4f,13),270,.13f);
            Box("Broken table top",new Vector3(-5,.7f,11.8f),new Vector3(2,.15f,1),wood).transform.rotation=Quaternion.Euler(0,12,18);
            var letter=Button("Wife letter",new Vector3(-4.2f,.8f,11.5f),FarmAction.Lore,"Письмо: «Ты обещал, Фрэнк. Я забираю малышку»");letter.GetComponent<Renderer>().sharedMaterial=linen;
            foreach(var p in new[]{new Vector3(-10,3,4),new Vector3(10,3,4),new Vector3(-10,3,14),new Vector3(10,3,14)}){var g=new GameObject("Window bounce");g.transform.SetParent(group);g.transform.position=p;var l=g.AddComponent<Light>();l.color=new Color(.48f,.59f,.75f);l.intensity=.65f;l.range=8;}
            frank=new GameObject("Frank | silhouette proxy");frank.transform.SetParent(group);frank.transform.position=new Vector3(2.8f,.4f,-2);
            var parent=group;group=frank.transform;Shape("Coat",frank.transform.position+Vector3.up*1.1f,new Vector3(.9f,1.6f,.6f),wood,PrimitiveType.Capsule);Shape("Head",frank.transform.position+Vector3.up*2.1f,Vector3.one*.48f,linen);Beam("Butcher cleaver handle",frank.transform.position+new Vector3(.6f,.5f,0),frank.transform.position+new Vector3(.6f,1.6f,0),.12f,wood);Box("Cleaver",frank.transform.position+new Vector3(.7f,.7f,0),new Vector3(.5f,.6f,.1f),iron,false);group=parent;
        }
        static void Gable(float z)
        {
            var vertices=new[]{new Vector3(-12,4.4f,z-.12f),new Vector3(12,4.4f,z-.12f),new Vector3(0,9.1f,z-.12f),new Vector3(-12,4.4f,z+.12f),new Vector3(12,4.4f,z+.12f),new Vector3(0,9.1f,z+.12f)};
            var pb=ProBuilderMesh.Create(vertices,new[]{new Face(new[]{2,1,0}),new Face(new[]{3,4,5}),new Face(new[]{0,1,3,1,4,3}),new Face(new[]{1,2,4,2,5,4}),new Face(new[]{2,0,5,0,3,5})});pb.ToMesh();pb.Refresh();pb.preserveMeshAssetOnDestroy=true;pb.name="Plaster gable";pb.transform.SetParent(group);pb.GetComponent<Renderer>().sharedMaterial=plaster;meshes.Add(pb);
        }
        static void Farm()
        {
            Group("04 | Spacious surface farm");
            for(int i=0;i<3;i++)
            {
                float z=43+i*17;Fence(-29,-8,z);Fence(-29,-8,z+13);
                foreach(float x in new[]{-29f,-8f})Box("Pen side",new Vector3(x,.7f,z+6.5f),new Vector3(.18f,1.4f,13),wood);
                Box("Trough",new Vector3(-26,.45f,z+4),new Vector3(1.1f,.9f,4),wood);Box("Trough water",new Vector3(-26,.91f,z+4),new Vector3(.85f,.04f,3.6f),water,false);
                for(int j=0;j<4;j++)Sheep(new Vector3(-23+(j%2)*6,0,z+3+(j/2)*5),"Ordinary sheep",true);
            }
            Button("Feed crate",new Vector3(-7,1,44),FarmAction.Feed,"Разложить корм");Sign("КОРМ",new Vector3(-7,2,44));
            Button("Water pump",new Vector3(-7,1,61),FarmAction.Pump,"Наполнить поилки");Beam("Pump handle",new Vector3(-7,1.3f,61),new Vector3(-6.3f,1.7f,61),.12f,iron);
            Button("Brush bench",new Vector3(-7,1,78),FarmAction.Brush,"Вычистить шерсть");
            for(int i=0;i<4;i++)
            {
                float x=13+i*5;Box("Vegetable bed",new Vector3(x,.15f,65),new Vector3(3,.3f,24),trail);
                for(int j=0;j<12;j++)Shape("Cabbage",new Vector3(x,.45f,54+j*2),new Vector3(.8f,.6f,.8f),green);
            }
            for(int i=0;i<5;i++){Prop("Barrel_Apples",new Vector3(15+i*2,0,39),1.1f);Prop("FarmCrate_Carrot",new Vector3(15+i*2,0,42),.6f);}
            Box("Service awning",new Vector3(20,3,35),new Vector3(14,.3f,6),roof,false).transform.rotation=Quaternion.Euler(9,0,0);
            foreach(float x in new[]{14f,26f})Box("Awning support",new Vector3(x,1.5f,32),new Vector3(.3f,3,.3f),wood);
            Prop("Stall_Cart_Empty",new Vector3(19,0,33),2.1f,90);Prop("Crate_Wooden",new Vector3(27,0,35),1.2f);
            Sign("ПРИЁМКА ЧУДНЫХ\nВНИЗ",new Vector3(0,4.2f,84.5f),180,.2f);
        }
        static GameObject Sheep(Vector3 p,string name,bool wander)
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/FranksFarm_WanderingSheep.prefab");
            var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab);go.name=name;go.transform.SetParent(group);go.transform.position=p;
            var agent=go.GetComponent<SheepWanderAgent>();if(agent!=null)agent.enabled=wander;
            if(wander){var habitat=go.AddComponent<SheepFlockHabitat>();var so=new SerializedObject(habitat);var a=so.FindProperty("flock");a.arraySize=1;a.GetArrayElementAtIndex(0).objectReferenceValue=agent;so.FindProperty("halfSize").vector2Value=new Vector2(2,2);so.ApplyModifiedPropertiesWithoutUndo();}
            else foreach(var c in go.GetComponentsInChildren<Collider>())UnityEngine.Object.DestroyImmediate(c);
            return go;
        }
        static void Underground()
        {
            Group("05 | Cavern and narrow working pier");
            Box("Cavern water",new Vector3(0,-29,65),new Vector3(105,.25f,120),water,false);
            Box("Cavern west wall",new Vector3(-48,-17,60),new Vector3(6,24,130),stone).GetComponent<Renderer>().enabled=false;Box("Cavern east wall",new Vector3(48,-17,60),new Vector3(6,24,130),stone).GetComponent<Renderer>().enabled=false;
            Box("Cavern back",new Vector3(0,-17,117),new Vector3(96,24,5),stone).GetComponent<Renderer>().enabled=false;Box("Cavern front",new Vector3(0,-17,17),new Vector3(96,24,5),stone).GetComponent<Renderer>().enabled=false;
            // Separate ceiling sections leave the freight shaft open.
            Box("Cavern ceiling west",new Vector3(-26,-4,65),new Vector3(42,2,100),stone);Box("Cavern ceiling east",new Vector3(26,-4,65),new Vector3(42,2,100),stone);Box("Cavern ceiling north",new Vector3(0,-4,78),new Vector3(10,2,80),stone);
            for(int i=0;i<12;i++)foreach(float x in new[]{-39f,39f}){Prop("Rock_Medium_3",new Vector3(x,-32,25+i*8),25+i%3*4,i*43,false,true);}
            for(int i=0;i<9;i++)Prop("Rock_Medium_2",new Vector3(-34+i*8,-32,110),25+i%3*4,i*59,false,true);
            for(int z=33;z<110;z++)Box("Pier oak plank",new Vector3(0,-26.15f,z),new Vector3(5.8f,.3f,.94f),wood);
            for(int z=34;z<110;z+=5)foreach(float x in new[]{-2.8f,2.8f})
            {Box("Pier pile",new Vector3(x,-29,z),new Vector3(.45f,7,.45f),wood);Box("Safety rail",new Vector3(x,-25.05f,z),new Vector3(.13f,.15f,4.8f),wood);if(z%10==4)Lamp(new Vector3(x,-23.7f,z),9,2.5f);}
            for(int i=0;i<8;i++)
            {var fish=Shape("Large river fish silhouette",new Vector3(-18+i*5,-28.5f,45+i*7),new Vector3(1.4f,.9f,4.8f),iron);fish.transform.rotation=Quaternion.Euler(0,i*47,0);}
            Group("06 | Workers barn below");
            Box("Barn access",new Vector3(-8,-26.2f,37),new Vector3(12,.4f,4),wood);
            Box("Workers room floor",new Vector3(-18,-26.2f,38),new Vector3(14,.4f,14),wood);
            Box("Barn far wall",new Vector3(-25,-24,38),new Vector3(.4f,4,14),wood);Box("Barn rear wall",new Vector3(-18,-24,45),new Vector3(14,4,.4f),wood);Box("Barn south wall",new Vector3(-18,-24,31),new Vector3(14,4,.4f),wood);Box("Barn roof",new Vector3(-18,-21.8f,38),new Vector3(14,.4f,14),roof);
            for(int i=0;i<4;i++){Prop("Bed_Twin2",new Vector3(-22+(i%2)*5,-26,33+(i/2)*8),1.2f,90);Box("Bed bundle",new Vector3(-22+(i%2)*5,-25.4f,33+(i/2)*8),new Vector3(1.4f,.2f,.7f),linen,false);}
            Prop("Table_Large",new Vector3(-18,-26,38),1.1f);Prop("Stool",new Vector3(-18,-26,36),.7f);Prop("Stool",new Vector3(-18,-26,40),.7f);
            Button("Rest bed",new Vector3(-14,-25.2f,42),FarmAction.Rest,"Лечь «спать» — перейти к ночной смене");
            Button("Barn game",new Vector3(-14,-24.8f,38),FarmAction.Game,"Бросить костяную шайбу — поймай силу около 50%");
            var game=new GameObject("Barn | bone quoits").AddComponent<BarnQuoits>();game.transform.SetParent(group);
            var launch=new GameObject("Quoit launch").transform;launch.SetParent(game.transform);launch.position=new Vector3(-15,-24.5f,38);
            var target=new GameObject("Quoit target").transform;target.SetParent(game.transform);target.position=new Vector3(-20,-24.75f,38);
            Box("Quoit board",new Vector3(-20,-25,38),new Vector3(2.6f,.3f,3.3f),wood);
            foreach(float zz in new[]{36.4f,39.6f})Box("Quoit lip",new Vector3(-20,-24.7f,zz),new Vector3(2.7f,.4f,.12f),wood);
            Box("Quoit backstop",new Vector3(-21.3f,-24.7f,38),new Vector3(.12f,.4f,3.3f),wood);
            Shape("Quoit bullseye",new Vector3(-20,-24.83f,38),new Vector3(1.2f,.03f,1.2f),gold,PrimitiveType.Cylinder);
            game.Configure(launch,target,linen);
            Shape("Delivery bell",new Vector3(-12,-22.7f,37),new Vector3(.8f,.8f,.8f),gold,PrimitiveType.Capsule);Lamp(new Vector3(-18,-23,38),10,3);
            Sign("ВАШ САРАЙ\nСкелеты не спят.\nНо отдыхать никто не запрещал.",new Vector3(-20,-23.8f,44.7f),180,.15f);
        }
        static void Lift()
        {
            Group("07 | Rune freight room");
            lift=new GameObject("Rune freight lift").AddComponent<RuneFreightLift>();lift.transform.SetParent(group);
            var cabin=new GameObject("Moving room").transform;cabin.SetParent(group);cabin.position=new Vector3(0,0,29.5f);
            var parent=group;group=cabin;
            Box("Cabin floor",new Vector3(0,-.15f,29.5f),new Vector3(5.8f,.3f,6),wood);
            foreach(float x in new[]{-2.9f,2.9f})Box("Cabin side",new Vector3(x,1.8f,29.5f),new Vector3(.25f,3.6f,6),wood);
            Box("Cabin roof",new Vector3(0,3.7f,29.5f),new Vector3(5.8f,.3f,6),wood);
            var closed=Box("Cabin travel gate",new Vector3(0,1.7f,26.5f),new Vector3(5.6f,3.4f,.2f),iron);
            var rear=Box("Cabin rear travel gate",new Vector3(0,1.7f,32.5f),new Vector3(5.6f,3.4f,.2f),iron);rear.transform.SetParent(closed.transform,true);
            Button("Room rune lever",new Vector3(2.35f,1.4f,29.5f),FarmAction.LiftToggle,"Подъёмник: другой этаж",lift);
            Sign("F · РУНА ПЕРЕХОДА",new Vector3(2.7f,2.4f,29.5f),270,.13f);
            Lamp(new Vector3(0,3.1f,29.5f),7,2);
            group=parent;
            // Stationary safety doors seal BOTH openings of an empty landing.
            var topGate=Box("Upper landing front gate",new Vector3(0,1.8f,26.3f),new Vector3(5.9f,3.6f,.2f),wood);
            Box("Upper landing rear gate",new Vector3(0,1.8f,32.7f),new Vector3(5.9f,3.6f,.2f),wood).transform.SetParent(topGate.transform,true);
            var bottomGate=Box("Lower landing rear gate",new Vector3(0,-24.2f,32.7f),new Vector3(5.9f,3.6f,.2f),wood);
            Box("Lower landing front gate",new Vector3(0,-24.2f,26.3f),new Vector3(5.9f,3.6f,.2f),wood).transform.SetParent(bottomGate.transform,true);
            for(int i=0;i<4;i++){float x=i%2==0?-3.2f:3.2f;float z=i<2?26.1f:32.9f;Box("Shaft masonry column",new Vector3(x,-10,z),new Vector3(.5f,32,.5f),stone);Beam("Hoist chain",new Vector3(x*.7f,-26,z),new Vector3(x*.7f,7,z),.08f,iron);}
            Box("Shaft west wall",new Vector3(-3.3f,-11,29.5f),new Vector3(.3f,30,6.8f),stone);Box("Shaft east wall",new Vector3(3.3f,-11,29.5f),new Vector3(.3f,30,6.8f),stone);
            Button("Call lift from yard",new Vector3(3.8f,1.3f,25),FarmAction.LiftUp,"Вызвать подъёмник наверх",lift);
            Box("Upper rear landing",new Vector3(0,-.15f,33.4f),new Vector3(6,.3f,1.8f),stone);
            Box("Call landing footing",new Vector3(3.8f,-.15f,25),new Vector3(2,.3f,3),stone);
            Button("Call lift from pier",new Vector3(2,-24.7f,34),FarmAction.LiftDown,"Вызвать подъёмник вниз",lift);
            lift.Configure(cabin,new Vector3(0,0,29.5f),new Vector3(0,-26,29.5f),topGate,bottomGate,closed);
        }
        static GameObject Animal(int index,Vector3 p)
        {
            if(index==7){var target=Sheep(p,"Target | human-eyed sheep",false);target.GetComponent<SheepWanderAgent>().SetEyes(AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/Sheep/GaitV4/SheepV4HumanEyes.mat"));return target;}
            var parent=group;var root=new GameObject("Creature silhouette "+index);root.transform.SetParent(group);root.transform.position=p;group=root.transform;
            var material=index==2?gold:index==3?iron:linen;
            Shape("Body",p+Vector3.up*.75f,new Vector3(1.2f,1.1f,1.8f),material,PrimitiveType.Capsule);
            int legs=index==4?8:4;
            for(int i=0;i<legs;i++){float z=-.6f+(i/2)*1.2f/(legs/2-1);Box("Leg",p+new Vector3(i%2==0?-.55f:.55f,.3f,z),new Vector3(.17f,.6f,.17f),wood,false);}
            Shape("Head",p+new Vector3(0,1.25f,.85f),new Vector3(.7f,.7f,.7f),material);
            if(index==0||index==1||index==5){Shape("Beak",p+new Vector3(0,1.2f,1.35f),new Vector3(.3f,.25f,.6f),gold,PrimitiveType.Cube);}
            if(index==1||index==5)for(int j=0;j<3;j++)Box("Crest",p+new Vector3(0,1.75f,.7f+j*.2f),new Vector3(.14f,.4f,.14f),gold,false);
            if(index==2)foreach(float side in new[]{-1f,1f})Beam("Antenna",p+new Vector3(side*.2f,1.4f,1),p+new Vector3(side*.8f,1.9f,1.6f),.1f,gold);
            if(index==3||index==6)foreach(float side in new[]{-1f,1f})Box("Pointed ear",p+new Vector3(side*.25f,1.75f,.8f),new Vector3(.16f,.5f,.2f),rune,false);
            group=parent;return root;
        }
        static void Conveyor()
        {
            Group("08 | Conveyor rails and pens");
            var docks=new Transform[5];var release=new Transform[5];var gates=new Transform[5];
            for(int i=0;i<5;i++)
            {
                float z=49+i*11;
                Box("Pen floor "+(i+1),new Vector3(12,-26.2f,z),new Vector3(10,.4f,8),wood);
                foreach(float x in new[]{7f,17f}){Box("Pen pile",new Vector3(x,-29,z),new Vector3(.5f,7,.5f),wood);for(int j=0;j<=8;j++)Box("Cage bars",new Vector3(x,-24.3f,z-4+j),new Vector3(.12f,3.4f,.12f),iron);}
                foreach(float zz in new[]{z-4,z+4})Box("Cell partition",new Vector3(12,-24.3f,zz),new Vector3(10,3.4f,.2f),wood);
                Box("Cell roof",new Vector3(12,-22.5f,z),new Vector3(10,.25f,8),wood);
                var gate=Box("Pen gate "+(i+1),new Vector3(7,-24.5f,z),new Vector3(.18f,3,2),iron);gates[i]=gate.transform;
                var dock=new GameObject("Dock "+i).transform;dock.SetParent(group);dock.position=new Vector3(5,-26,z);docks[i]=dock;
                var rp=new GameObject("Release point "+i).transform;rp.SetParent(group);rp.position=new Vector3(11,-26,z);release[i]=rp;
                Sign((i+1).ToString(),new Vector3(7,-22.9f,z),270,.45f);Lamp(new Vector3(7,-22.8f,z),8,2);
            }
            Box("Conveyor rail left",new Vector3(3.4f,-26.4f,71),new Vector3(.15f,.3f,50),iron,false);Box("Conveyor rail right",new Vector3(6.6f,-26.4f,71),new Vector3(.15f,.3f,50),iron,false);
            var carriage=new GameObject("Animal carriage").transform;carriage.SetParent(group);carriage.position=docks[0].position;
            var parent=group;group=carriage;Box("Carriage deck",carriage.position,new Vector3(3.4f,.3f,3.5f),wood,false);
            foreach(float x in new[]{-1.5f,1.5f})foreach(float z in new[]{-1.5f,1.5f})Box("Rune cage bar",carriage.position+new Vector3(x,1.4f,z),new Vector3(.1f,2.8f,.1f),rune,false);
            Box("Rune cage crown",carriage.position+Vector3.up*2.9f,new Vector3(3.4f,.15f,3.5f),iron,false);group=parent;
            var entries=new ConveyorAnimal[8];string[] names={"Совомедведь","Кокатрис","Ржавник","Мерцающий пёс","Василиск","Кокатрис","Мерцающий пёс","Овца"};
            string[] features={"Клюв совы, широкие медвежьи лапы, густая шерсть.","Петушиный гребень, перья, чешуйчатый хвост.","Панцирь, два длинных усика, рыжая ржавчина.","Собачья морда, острые уши, мерцающий силуэт.","Восемь лап, чешуя, тяжёлое низкое тело.","Перья, петушиный гребень, чешуйчатый хвост.","Собачья морда и мерцающий силуэт.","Овечья шерсть. Взгляд слишком осмысленный. Глаза — человеческие."};
            int[] mapping={0,1,2,3,4,1,3,0};
            for(int i=0;i<8;i++)entries[i]=new ConveyorAnimal{name=names[i],features=features[i],pen=mapping[i],visual=Animal(i,new Vector3(0,-26,46))};
            sorting.Configure(entries,carriage,docks,release,gates);
            Button("Delivery bell control",new Vector3(-1.7f,-24.7f,42),FarmAction.StartDelivery,"Начать первую поставку");
            Button("Inspector desk",new Vector3(1.7f,-24.8f,47),FarmAction.Inspect,"Осмотреть прибывшее животное");
            Button("Navigator catalogue",new Vector3(-1.7f,-24.8f,58),FarmAction.Catalogue,"Прочитать каталог загонов");
            Sign("НАВИГАТОР\nКлюв и лапы → 1\nПерья и гребень → 2\nУсики и панцирь → 3\nПёс и мерцание → 4\nВосемь лап → 5",new Vector3(-2.7f,-23.8f,58),90,.12f);
            Box("Operator booth floor",new Vector3(-7,-26.2f,51),new Vector3(9,.4f,8),wood);
            Box("Blind operator screen",new Vector3(-3.1f,-24,51),new Vector3(.35f,4,6),wood);
            Box("Operator rear screen",new Vector3(-7,-24,55),new Vector3(8,4,.3f),wood);
            Button("Blind operator lever",new Vector3(-5.5f,-24.7f,52),FarmAction.Operator,"Управление платформой: стрелки ← →");
            Sign("УПРАВЛЯЮЩИЙ\n← / →\nСлушай навигатора",new Vector3(-7,-23.8f,54.7f),180,.16f);Lamp(new Vector3(-8,-23.5f,51),6,2);
            Button("Manifest desk",new Vector3(1.5f,-24.7f,54),FarmAction.Clerk,"Подать лист: ↑↓ вид, ←→ загон");
            Button("Service release",new Vector3(1.6f,-24.7f,49),FarmAction.Release,"Открыть сервисную защёлку и взять овцу");
        }
        static void Hub()
        {
            Group("09 | Safe castle ritual room");
            Box("Hub floor",new Vector3(180,-.25f,0),new Vector3(22,.5f,26),stone);
            foreach(float x in new[]{169f,191f})Box("Castle wall",new Vector3(x,3.5f,0),new Vector3(.6f,7,26),stone);
            foreach(float z in new[]{-13f,13f})Box("Castle end wall",new Vector3(180,3.5f,z),new Vector3(22,7,.6f),stone);
            Box("Vault ceiling",new Vector3(180,7.2f,0),new Vector3(22,.5f,26),wood);
            for(int z=-10;z<=10;z+=5)foreach(float x in new[]{170f,190f}){Box("Castle pillar",new Vector3(x,3.5f,z),new Vector3(1.1f,7,1.1f),stone);Lamp(new Vector3(x+(x<180?1:-1),3,z),10,4);}
            Portal(new Vector3(180,0,-11),true);hub=new GameObject("Hub arrival").transform;hub.SetParent(group);hub.position=new Vector3(180,.1f,-7);
            ritual=new GameObject("Sheep ritual resting point").transform;ritual.SetParent(group);ritual.position=new Vector3(180,.15f,4);
            for(int i=0;i<16;i++){float a=i*Mathf.PI/8;Box("Ritual rune",new Vector3(180+Mathf.Cos(a)*3,.03f,4+Mathf.Sin(a)*3),new Vector3(.15f,.04f,.6f),rune,false).transform.rotation=Quaternion.Euler(0,-a*Mathf.Rad2Deg,0);}
            Button("Ritual seal",new Vector3(180,1,8),FarmAction.Ritual,"Освободить овцу и запечатать скинволкера");
            Prop("Table_Large",new Vector3(184,0,7),1.2f);jar=Shape("First ingredient | trapped skinwalker",new Vector3(184,1.6f,7),new Vector3(.5f,.8f,.5f),rune,PrimitiveType.Capsule);jar.SetActive(false);
            Sign("ДОМА\nПервый ингредиент",new Vector3(180,3,12.5f),180,.25f);
        }
        static void Player()
        {
            Group("10 | Existing playable Watcher and renderer");
            player=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/FranksFarm_WatcherPlayer.prefab"));player.name="Player";player.transform.position=new Vector3(0,.15f,-94);player.GetComponent<PlayerZombieMover>().HideDebugOverlay();
            player.AddComponent<ConveyorPlayerInteraction>();var camera=player.GetComponentInChildren<Camera>();camera.farClipPlane=350;camera.clearFlags=CameraClearFlags.Skybox;
            var preview=camera.GetComponent<ReadableRendererPreview>();var so=new SerializedObject(preview);camera.GetUniversalAdditionalCameraData().SetRenderer(so.FindProperty("readableIndex").intValue);
            carry=new GameObject("Conveyor sheep carry").transform;carry.SetParent(camera.transform,false);
        }
        static void Lighting()
        {
            Group("11 | Day to night lighting");
            sun=new GameObject("Sun and moon").AddComponent<Light>();sun.transform.SetParent(group);sun.type=LightType.Directional;sun.intensity=1.1f;sun.color=new Color(1,.86f,.68f);sun.transform.rotation=Quaternion.Euler(42,-38,0);sun.shadows=LightShadows.Soft;
            RenderSettings.sun=sun;RenderSettings.ambientMode=AmbientMode.Trilight;RenderSettings.ambientSkyColor=new Color(.38f,.43f,.48f);RenderSettings.ambientEquatorColor=new Color(.23f,.25f,.24f);RenderSettings.ambientGroundColor=new Color(.08f,.09f,.1f);
            var skyPath=Root+"/DaySky.mat";daySky=AssetDatabase.LoadAssetAtPath<Material>(skyPath);if(daySky==null){daySky=new Material(Shader.Find("DarkFantasy/Conveyor Cloud Sky"));AssetDatabase.CreateAsset(daySky,skyPath);}daySky.shader=Shader.Find("DarkFantasy/Conveyor Cloud Sky");daySky.SetColor("_SkyTint",new Color(.48f,.56f,.65f));daySky.SetFloat("_AtmosphereThickness",.65f);daySky.SetFloat("_Exposure",.7f);daySky.SetColor("_GroundColor",new Color(.32f,.37f,.42f));RenderSettings.skybox=daySky;
            nightSky=AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/FranksFarmAtmosphere/FarmNightSky.mat");RenderSettings.fog=true;RenderSettings.fogMode=FogMode.Linear;RenderSettings.fogColor=new Color(.25f,.3f,.32f);RenderSettings.fogStartDistance=65;RenderSettings.fogEndDistance=210;
            window=new GameObject("Frank awake window").AddComponent<Light>();window.transform.SetParent(group);window.transform.position=new Vector3(10,3,15);window.color=new Color(1,.65f,.25f);window.intensity=8;window.range=15;window.enabled=false;
        }
        static AudioClip MakeBell()
        {
            string path=Root+"/DeliveryBell.wav";int rate=22050,count=rate*2;
            using(var stream=new FileStream(path,FileMode.Create))using(var writer=new BinaryWriter(stream))
            {writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));writer.Write(36+count*2);writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));writer.Write(16);writer.Write((short)1);writer.Write((short)1);writer.Write(rate);writer.Write(rate*2);writer.Write((short)2);writer.Write((short)16);writer.Write(System.Text.Encoding.ASCII.GetBytes("data"));writer.Write(count*2);for(int i=0;i<count;i++){double t=(double)i/rate;double v=(System.Math.Sin(t*2*System.Math.PI*440)+.4*System.Math.Sin(t*2*System.Math.PI*710)+.2*System.Math.Sin(t*2*System.Math.PI*1080))*System.Math.Exp(-t*3)*.4;writer.Write((short)(v*short.MaxValue));}}
            AssetDatabase.ImportAsset(path);return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }
        static void SaveMeshes()
        {
            AssetDatabase.StartAssetEditing();
            try
            {
                for(int i=0;i<meshes.Count;i++)
                {
                    var mesh=meshes[i].GetComponent<MeshFilter>().sharedMesh;
                    if(!AssetDatabase.Contains(mesh))AssetDatabase.CreateAsset(mesh,AssetDatabase.GenerateUniqueAssetPath(Root+"/Meshes/PB_"+i.ToString("D4")+".asset"));
                }
            }
            finally{AssetDatabase.StopAssetEditing();}
        }
        public static void Validate()
        {
            var scene=SceneManager.GetActiveScene();if(scene.path!=ScenePath)throw new InvalidOperationException("Wrong scene");
            int missing=scene.GetRootGameObjects().Sum(r=>r.GetComponentsInChildren<Transform>(true).Sum(t=>GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject)));
            if(missing!=0)throw new Exception("Missing scripts: "+missing);
            if(UnityEngine.Object.FindFirstObjectByType<RuneFreightLift>()==null||UnityEngine.Object.FindFirstObjectByType<ConveyorLevel>()==null)throw new Exception("Missing runtime mechanics");
            var points=new[]{new Vector3(0,1,-5),new Vector3(0,1,3),new Vector3(0,1,9),new Vector3(0,1,16),new Vector3(0,1,22),new Vector3(0,1,55),new Vector3(0,1,84),new Vector3(0,-25,98),new Vector3(0,-25,120),new Vector3(0,-25,160),new Vector3(-18,-25,98)};
            foreach(var p in points)if(!Physics.Raycast(p,Vector3.down,2))throw new Exception("No floor at "+p);
            ValidateYardAccess();
            File.WriteAllText(Output+"/validation.txt","PASS: "+points.Length+" floor probes; no missing scripts; lift and level flow present. Native scene: "+ScenePath);
        }
        public static void Capture()
        {
            var go=new GameObject("Temporary review camera");var c=go.AddComponent<Camera>();c.fieldOfView=58;c.farClipPlane=350;c.clearFlags=CameraClearFlags.Skybox;c.GetUniversalAdditionalCameraData().SetRenderer(-1);
            try
            {
                Shot(c,"01-cliff-farm",new Vector3(76,29,-55),new Vector3(0,2,25));
                Shot(c,"02-arrival",new Vector3(22,3,-23),new Vector3(0,4,6));
                Shot(c,"03-yard",new Vector3(4,2.2f,24),new Vector3(0,3,88));
                Shot(c,"04-underground",new Vector3(0,-23.8f,94),new Vector3(5,-24,141));
                Shot(c,"05-conveyor",new Vector3(-11,-20,103),new Vector3(6,-24,122));
                Shot(c,"06-barn",new Vector3(-12,-23.8f,96),new Vector3(-20,-24.8f,99));
                Shot(c,"07-house",new Vector3(0,2,2),new Vector3(-6,1.5f,6));
            }
            finally{UnityEngine.Object.DestroyImmediate(go);}
        }
        static void Shot(Camera c,string name,Vector3 p,Vector3 target)
        {
            c.transform.position=p;c.transform.LookAt(target);var rt=new RenderTexture(1280,800,24);var tex=new Texture2D(1280,800,TextureFormat.RGB24,false);var prev=RenderTexture.active;
            try{c.targetTexture=rt;c.Render();c.Render();c.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,1280,800),0,0);tex.Apply();File.WriteAllBytes(Output+"/"+name+".png",tex.EncodeToPNG());}
            finally{c.targetTexture=null;RenderTexture.active=prev;rt.Release();UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(tex);}
        }
    }
}
