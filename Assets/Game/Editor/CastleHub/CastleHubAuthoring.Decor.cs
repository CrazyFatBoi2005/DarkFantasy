using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkFantasy.Castle;
using DarkFantasy.FranksConveyor;
using UnityEditor;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static partial class CastleHubAuthoring
    {
        static void Portal()
        {
            var source=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/VFX/QuestPortalVFX.prefab");
            var instance=(GameObject)PrefabUtility.InstantiatePrefab(source,environment);
            instance.name="Story portal | shared conveyor VFX";
            instance.transform.localPosition=new Vector3(0,0,11.85f);instance.transform.localRotation=Quaternion.Euler(0,180,0);
            Arch("Portal stone",new Vector3(0,0,11.55f),6.3f,3.6f,8.4f,.58f,stone,Quaternion.identity);
            Block("Portal threshold",new Vector3(0,.06f,11.3f),new Vector3(6.4f,.12f,1.0f),floor,true);
            foreach(int sign in new[]{-1,1})
            {
                float x=sign*3.55f;
                Block("Guardian plinth",new Vector3(x,.4f,11.2f),new Vector3(1.2f,.8f,1.2f),floor);
                Frustum("Guardian robe",new Vector3(x,.8f,11.3f),.64f,.27f,3.5f,stone);
                Frustum("Guardian shoulders",new Vector3(x,3.9f,11.3f),.62f,.42f,.7f,stone);
                Frustum("Guardian hood",new Vector3(x,4.5f,11.25f),.58f,.2f,.9f,stone);
                Block("Hood shadow",new Vector3(x,4.75f,10.73f),new Vector3(.53f,.6f,.025f),iron);
                Beam("Guardian arm",new Vector3(x,4.15f,11.0f),new Vector3(sign*2.9f,3.75f,10.8f),.3f,stone);
                Block("Guardian hand",new Vector3(sign*2.9f,3.75f,10.65f),new Vector3(.3f,.4f,.25f),stone);
            }
            // Separate destination layer preserves the shared cloud/backing materials.
            string texturePath=Root+"/FarmDestination.png";
            var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            if(texture)
            {
                var image=MakeMaterial("Farm destination",Color.white,texture);
                image.shader=Shader.Find("DarkFantasy/Castle Portal Destination");image.SetColor("_BaseColor",new Color(.72f,.8f,.95f,.35f));
                image.SetTextureScale("_BaseMap",new Vector2(.6f,.75f));image.SetTextureOffset("_BaseMap",new Vector2(.35f,.1f));
                var go=Block("Farm destination preview",new Vector3(0,2.75f,11.42f),new Vector3(4.8f,4.8f,.015f),image);
                go.GetComponent<Renderer>().shadowCastingMode=ShadowCastingMode.Off;
            }
            Solid("Portal story boundary",new Vector3(0,3,12.32f),new Vector3(6,6,.18f));
        }
        static void Frustum(string name,Vector3 origin,float bottom,float top,float height,Material material)
        {
            const int n=8;var points=new List<Vector3>();var faces=new List<Face>();
            for(int j=0;j<2;j++)for(int i=0;i<n;i++){float angle=i*Mathf.PI*2/n;points.Add(origin+new Vector3(Mathf.Cos(angle)*(j==0?bottom:top),j*height,Mathf.Sin(angle)*(j==0?bottom:top)));}
            for(int i=0;i<n;i++){int k=(i+1)%n;faces.Add(new Face(new[]{i,k,k+n,i,k+n,i+n}));}
            for(int i=1;i<n-1;i++){faces.Add(new Face(new[]{n,n+i,n+i+1}));faces.Add(new Face(new[]{0,i+1,i}));}
            CustomMesh(name,points,faces,material);
        }
        static void Window()
        {
            var rotation=Quaternion.Euler(0,90,0);var origin=new Vector3(-6.88f,.65f,-5);
            // The outer wall opening is rectangular; stone infill closes the frame's unused margins.
            Block("Window margin front",new Vector3(-7.15f,3.5f,-7.75f),new Vector3(.6f,7,1.0f),stone);
            Block("Window margin rear",new Vector3(-7.15f,3.5f,-2.25f),new Vector3(.6f,7,1.0f),stone);
            Block("Window lower apron",new Vector3(-7.15f,.35f,-5),new Vector3(.6f,.7f,5.0f),stone);
            Block("Window upper spandrel",new Vector3(-7.4f,7.0f,-5),new Vector3(.4f,.7f,5),stone);
            Arch("Bridge window",origin,4.5f,4.5f,6.7f,.35f,stone,rotation);
            Block("Window sill",new Vector3(-6.85f,.65f,-5),new Vector3(.9f,.3f,5.0f),floor);
            var texture=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Game/Art/OvernightVisual/DistantCastleBridge.png");
            var material=MakeMaterial("Distant bridge window",new Color(.17f,.2f,.28f),texture);
            material.shader=Shader.Find("DarkFantasy/Castle Window View");material.SetColor("_BaseColor",new Color(.45f,.5f,.6f));
            material.SetTextureScale("_BaseMap",new Vector2(.245f,1));material.SetTextureOffset("_BaseMap",new Vector2(.45f,0));
            Block("Bridge beyond glazing",new Vector3(-7.32f,3.7f,-5),new Vector3(.02f,6.0f,4.45f),material);
            for(int i=-1;i<=1;i++)Beam("Tracery mullion",new Vector3(-6.8f,.8f,-5+i*1.1f),new Vector3(-6.8f,5.7f,-5+i*1.1f),.12f,iron);
            Arch("Central window tracery",origin+Vector3.up*3.5f,1.8f,.3f,2.3f,.11f,iron,rotation);
        }
        static void Gates()
        {
            Arch("Entrance gates",new Vector3(0,0,-11.86f),6.1f,5.5f,8.4f,.65f,stone,Quaternion.identity);
            for(int i=0;i<12;i++)
            {
                float x=-2.75f+i*.5f;float h=6.0f+1.5f*(1-Mathf.Abs(x)/3);
                Block("Black oak gate plank",new Vector3(x,h*.5f,-12),new Vector3(.48f,h,.25f),oak);
            }
            Block("Gate continuous dark backing",new Vector3(0,3.3f,-12.19f),new Vector3(5.95f,6.6f,.08f),oak);
            foreach(int side in new[]{-1,1})
            {
                foreach(float y in new[]{1.2f,3.6f,5.8f})
                {
                    Block("Gate iron band",new Vector3(side*1.5f,y,-11.81f),new Vector3(2.75f,.24f,.14f),iron);
                    for(int j=0;j<4;j++)Block("Gate rivet",new Vector3(side*(.35f+j*.72f),y,-11.7f),new Vector3(.09f,.1f,.08f),iron);
                }
                Block("Gate ring escutcheon",new Vector3(side*.28f,2.5f,-11.66f),new Vector3(.22f,.4f,.12f),iron);
            }
            Solid("Closed entrance gates",new Vector3(0,3.5f,-12),new Vector3(6,7,.35f));
        }
        static void LowerRooms()
        {
            Arch("Downstairs entrance",new Vector3(6.9f,0,6),3.6f,2.5f,4.5f,.35f,stone,Quaternion.Euler(0,90,0));
            const int steps=16;
            for(int i=0;i<steps;i++)Block("Descending tread",new Vector3(7.25f+i*.36f,-.12f-i*.24f,6),new Vector3(.36f,.24f,3.2f),floor);
            var ramp=new GameObject("Stair walking ramp");ramp.transform.SetParent(environment,false);
            ramp.transform.localPosition=new Vector3(9.95f,-1.93f,6);ramp.transform.localRotation=Quaternion.Euler(0,0,-33.69f);
            ramp.AddComponent<BoxCollider>().size=new Vector3(6.93f,.16f,3.2f);
            foreach(int sign in new[]{-1,1})
            {
                Block("Stair enclosure",new Vector3(10,-.1f,6+sign*1.83f),new Vector3(6.5f,7.1f,.5f),stone,true);
                Beam("Descending handrail",new Vector3(7,1.1f,6+sign*1.55f),new Vector3(12.7f,-2.65f,6+sign*1.55f),.1f,iron);
            }
            Block("Lower landing",new Vector3(15.6f,-3.96f,7.8f),new Vector3(7,.35f,6.9f),floor,true);
            Block("Lower landing rear wall",new Vector3(15.6f,-1.8f,4.2f),new Vector3(7.5f,4.5f,.5f),stone,true);
            Block("Lower landing outer wall",new Vector3(19.3f,-1.8f,7.8f),new Vector3(.5f,4.5f,7.5f),stone,true);
            Block("Lower vault",new Vector3(15.6f,.4f,7.8f),new Vector3(7.5f,.4f,7.5f),stone);
            for(int room=0;room<2;room++)
            {
                float x=room==0?13.7f:17.7f;
                Block("Lower chamber floor",new Vector3(x,-3.96f,13.9f),new Vector3(3.8f,.35f,5),floor,true);
                Block("Lower chamber back",new Vector3(x,-1.7f,16.5f),new Vector3(4.2f,4.5f,.4f),stone,true);
                foreach(int s in new[]{-1,1})Block("Lower chamber wall",new Vector3(x+s*1.95f,-1.7f,13.7f),new Vector3(.3f,4.5f,5.5f),stone,true);
                Block("Lower chamber ceiling",new Vector3(x,.4f,13.7f),new Vector3(4.2f,.4f,5.5f),stone);
                foreach(int s in new[]{-1,1})Block("Door jamb",new Vector3(x+s*1.5f,-2,11.2f),new Vector3(.45f,3.7f,.5f),stone,true);
                if(room==0)
                {
                    Arch("Lantern storeroom",new Vector3(x,-3.78f,11.15f),2.7f,2.25f,3.65f,.3f,stone,Quaternion.identity);
                    var hinge=Group("Lantern store door | shared DoorInteract");hinge.localPosition=new Vector3(x-1.3f,-3.78f,11.14f);
                    var door=hinge.gameObject.AddComponent<DoorInteract>();door.Configure(-105);hinge.gameObject.AddComponent<ConveyorInteraction>().Configure(FarmAction.Door,"склад фонарей",null);
                    Block("Store oak leaf",new Vector3(1.27f,1.55f,0),new Vector3(2.54f,3.1f,.16f),oak,true,hinge);
                    foreach(float y in new[]{.6f,2.4f})Block("Store iron strap",new Vector3(1.27f,y,-.12f),new Vector3(2.5f,.18f,.08f),iron,false,hinge);
                    var initial=hinge.gameObject.AddComponent<CastleHubDoorInitialState>();initial.Configure(door);
                }
                else IronLetterDoor(x);
            }
            LanternHeap();
            Candle(new Vector3(15.65f,-1.1f,10.8f),Quaternion.identity,1.8f,4.3f);
            Candle(new Vector3(10,-.45f,7.65f),Quaternion.identity,1.4f,4.5f);
        }
        static void IronLetterDoor(float x)
        {
            var doorIron=MakeMaterial("Necromancer hammered iron",new Color(.19f,.21f,.23f));doorIron.SetFloat("_Metallic",.5f);doorIron.SetFloat("_Smoothness",.2f);
            Block("Square iron door | necromancer",new Vector3(x,-2.1f,11.13f),new Vector3(2.65f,3.25f,.22f),doorIron,true);
            Block("Straight stone lintel",new Vector3(x,-.35f,11.1f),new Vector3(3.4f,.35f,.6f),stone);
            foreach(int s in new[]{-1,1})
            {
                Block("Iron door border",new Vector3(x+s*1.24f,-2.1f,10.97f),new Vector3(.14f,3.15f,.1f),iron);
                foreach(float y in new[]{-3.4f,-.8f})Block("Iron rivet",new Vector3(x+s*1.24f,y,10.88f),new Vector3(.11f,.11f,.09f),brass);
            }
            Block("Letter receiver surround",new Vector3(x,-1.83f,10.9f),new Vector3(.78f,.42f,.13f),iron);
            Block("Letter-only dark slot",new Vector3(x,-1.8f,10.81f),new Vector3(.61f,.08f,.025f),MakeMaterial("Mail slot darkness",new Color(.018f,.02f,.025f)));
            var flap=Block("Mail flap",new Vector3(x,-1.7f,10.72f),new Vector3(.66f,.15f,.045f),iron);flap.transform.localRotation=Quaternion.Euler(-25,0,0);
            Beam("Letter envelope mark",new Vector3(x-.13f,-1.72f,10.68f),new Vector3(x,-1.78f,10.67f),.015f,brass);
            Beam("Letter envelope mark",new Vector3(x,-1.78f,10.67f),new Vector3(x+.13f,-1.72f,10.68f),.015f,brass);
            Block("Door pull",new Vector3(x+.95f,-2.0f,10.8f),new Vector3(.09f,.47f,.15f),iron);
            foreach(float y in new[]{-3,-1.0f})Block("Door hinge",new Vector3(x-1.15f,y,10.88f),new Vector3(.31f,.3f,.15f),iron);
        }
        static void LanternHeap()
        {
            var source=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Art/LightSources/RingLantern/RingLantern_Fitting.prefab");
            var random=new System.Random(2826);
            for(int i=0;i<130;i++)
            {
                float x=(float)random.NextDouble()*2.9f-1.45f,z=(float)random.NextDouble()*3.5f;
                float mound=2.15f*(1-Mathf.Clamp01(Mathf.Abs(x)/2.3f))*(.6f+.4f*z/3.5f);
                float y=(float)random.NextDouble()*mound;
                var temp=Object.Instantiate(source);temp.transform.SetParent(environment,false);
                temp.transform.localPosition=new Vector3(13.7f+x,-3.5f+y,12.2f+z);
                temp.transform.localRotation=Quaternion.Euler((float)random.NextDouble()*320, (float)random.NextDouble()*360,(float)random.NextDouble()*320);
                temp.transform.localScale=Vector3.one*1.65f;
                foreach(var mesh in temp.GetComponentsInChildren<MeshFilter>(true))
                {
                    var renderer=mesh.GetComponent<MeshRenderer>();if(!renderer||!mesh.sharedMesh||renderer.sharedMaterial==null||mesh.name.Contains("Fire"))continue;
                    var copy=new GameObject("Piled lantern visual");copy.transform.SetParent(environment,false);
                    copy.transform.SetPositionAndRotation(mesh.transform.position,mesh.transform.rotation);copy.transform.localScale=mesh.transform.lossyScale;
                    copy.AddComponent<MeshFilter>().sharedMesh=mesh.sharedMesh;copy.AddComponent<MeshRenderer>().sharedMaterials=renderer.sharedMaterials;
                    Register(copy.GetComponent<MeshFilter>(),renderer.sharedMaterial);
                }
                Object.DestroyImmediate(temp);
            }
            Solid("Lantern mound collision",new Vector3(13.7f,-2.85f,14.45f),new Vector3(3.1f,1.8f,3.9f));
            Block("Store candle bracket",new Vector3(15.3f,-1.45f,14.5f),new Vector3(.7f,.15f,.55f),iron);
            Candle(new Vector3(15.2f,-1.35f,14.5f),Quaternion.identity,2.1f,4.5f);
        }
        static void Furniture()
        {
            var table=AssetDatabase.LoadAssetAtPath<GameObject>(SharedArt+"HouseInteriorR1/Prefabs/WorkTable.prefab");
            if(table){var go=(GameObject)PrefabUtility.InstantiatePrefab(table,environment);go.transform.localPosition=new Vector3(-5.5f,0,-9);go.transform.localRotation=Quaternion.Euler(0,90,0);}
            var stool=AssetDatabase.LoadAssetAtPath<GameObject>(SharedArt+"HouseInteriorR1/Prefabs/Stool.prefab");
            if(stool){var go=(GameObject)PrefabUtility.InstantiatePrefab(stool,environment);go.transform.localPosition=new Vector3(-4.6f,0,-9);}
            foreach(float z in new[]{-9f,-2f,7.5f})foreach(int s in new[]{-1,1})
            {
                Block("Candle shelf",new Vector3(s*6.65f,2.4f,z),new Vector3(.65f,.15f,.55f),iron);
                Candle(new Vector3(s*6.6f,2.5f,z),Quaternion.identity,2.1f,5.2f);
            }
            Candle(new Vector3(-5.6f,1.1f,-9),Quaternion.identity,1.8f,4.4f);
            foreach(int s in new[]{-1,1})Candle(new Vector3(s*3.7f,2.4f,-11.4f),Quaternion.identity,2.0f,5);
        }
        static void Candle(Vector3 position,Quaternion rotation,float intensity,float range)
        {
            var parent=Group("Visible candle and local flame light");parent.localPosition=position;parent.localRotation=rotation;
            Block("Wax",new Vector3(0,.13f,0),new Vector3(.1f,.26f,.1f),bone,false,parent);
            var emission=MakeMaterial("Flame",new Color(.9f,.48f,.12f));emission.DisableKeyword("_EMISSION");
            emission.shader=Shader.Find("Universal Render Pipeline/Unlit");emission.SetColor("_BaseColor",new Color(1,.55f,.12f));
            var flame=Block("Flame",new Vector3(0,.31f,0),new Vector3(.055f,.12f,.055f),emission,false,parent);
            var light=flame.AddComponent<Light>();light.type=LightType.Point;light.color=new Color(1,.6f,.25f);light.intensity=intensity;light.range=range;light.shadows=LightShadows.None;
        }
        static void Carpet()
        {
            var source=AssetDatabase.LoadAssetAtPath<GameObject>(SharedArt+"HouseInteriorR1/Prefabs/RugRust.prefab");
            var surfaceRoot=Group("One central worn carpet");surfaceRoot.localPosition=new Vector3(0,.014f,0);
            var fit=Group("Authored carpet visual fit",surfaceRoot);fit.localScale=new Vector3(1.61f,1,11.36f);
            var rug=(GameObject)PrefabUtility.InstantiatePrefab(source,fit);rug.name="Shared worn rug visual";
            var rugMesh=rug.GetComponentInChildren<MeshFilter>();
            File.WriteAllText(Output+"/rug-diagnostic.txt","Source="+AssetDatabase.GetAssetPath(rugMesh.sharedMesh)+" normals="+rugMesh.sharedMesh.normals.Length+" vertices="+rugMesh.sharedMesh.vertexCount+" averageY="+(rugMesh.sharedMesh.normals.Length>0?rugMesh.sharedMesh.normals.Average(n=>n.y):0));
            var rugRenderer=rugMesh.GetComponent<MeshRenderer>();
            string rugMaterialPath=Root+"/Materials/Hub carpet.mat";
            var rugMaterial=AssetDatabase.LoadAssetAtPath<Material>(rugMaterialPath);
            if(!rugMaterial){rugMaterial=new Material(rugRenderer.sharedMaterial);AssetDatabase.CreateAsset(rugMaterial,rugMaterialPath);}
            rugMaterial.shader=Shader.Find("DarkFantasy/Castle Prop Lit");rugRenderer.sharedMaterial=rugMaterial;EditorUtility.SetDirty(rugMaterial);PrefabUtility.RecordPrefabInstancePropertyModifications(rugRenderer);
            var collider=surfaceRoot.gameObject.AddComponent<BoxCollider>();collider.size=new Vector3(3.8f,.03f,20);
            var dustObject=new GameObject("Pooled carpet footstep dust");dustObject.transform.SetParent(environment,false);
            var particles=dustObject.AddComponent<ParticleSystem>();var main=particles.main;main.playOnAwake=true;main.loop=true;main.maxParticles=128;main.simulationSpace=ParticleSystemSimulationSpace.World;main.startLifetime=.85f;main.startSpeed=.12f;main.startSize=new ParticleSystem.MinMaxCurve(.08f,.2f);main.startColor=new Color(.32f,.29f,.24f,.2f);main.gravityModifier=.03f;
            main.cullingMode=ParticleSystemCullingMode.AlwaysSimulate;
            var fade=particles.colorOverLifetime;fade.enabled=true;var gradient=new Gradient();gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(1,.15f),new GradientAlphaKey(0,1)});fade.color=new ParticleSystem.MinMaxGradient(gradient);
            var emission=particles.emission;emission.enabled=false;var shape=particles.shape;shape.enabled=false;
            var renderer=dustObject.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=MakeMaterial("Dust",new Color(.32f,.29f,.24f,.2f));renderer.sharedMaterial.shader=Shader.Find("DarkFantasy/Castle Carpet Dust");renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
            var surface=surfaceRoot.gameObject.AddComponent<CarpetDustSurface>();
            var surfaceData=new SerializedObject(surface);surfaceData.FindProperty("dust").objectReferenceValue=particles;surfaceData.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
