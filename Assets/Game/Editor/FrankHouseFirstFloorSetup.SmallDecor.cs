using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static partial class FrankHouseFirstFloorSetup
    {
        static void MakeSmallDecorPrefabs()
        {
            var fittedDecor = AssetDatabase.LoadAssetAtPath<Mesh>(InteriorArt+"PropFinishR1/House small furnishings.asset");
            var authoredPrefabs = new HashSet<string> { "LinenStack", "Frame", "FrameSmall", "ToolTray", "Hooks" };

            void Save(string id,Action<Transform> build)
            {
                var path=InteriorArt+"Prefabs/"+id+".prefab";
                if(fittedDecor && authoredPrefabs.Contains(id) && AssetDatabase.LoadAssetAtPath<GameObject>(path))
                    return;

                var root=new GameObject(id);
                try { build(root.transform);PrefabUtility.SaveAsPrefabAsset(root,path); }
                finally {Object.DestroyImmediate(root);}
            }
            void Part(Transform parent,string name,Vector3 center,Vector3 size,string material)
            {
                var g=GameObject.CreatePrimitive(PrimitiveType.Cube);g.name=name;g.transform.SetParent(parent,false);
                g.transform.localPosition=center;g.transform.localScale=size;Object.DestroyImmediate(g.GetComponent<Collider>());
                g.GetComponent<Renderer>().sharedMaterial=InteriorMaterial(material);
            }
            void Post(Transform p,float x,float z,float height=.68f) => Part(p,"Upright",new Vector3(x,height/2,z),new Vector3(.055f,height,.055f),"Oak");
            foreach(string rug in new[]{"RugRust","RugAsh"})
                Save(rug,t=>Part(t,"Woven rug",Vector3.zero,new Vector3(2.35f,.012f,1.75f),rug));
            Save("LinenStack",t=>{
                for(int i=0;i<3;i++)Part(t,"Folded linen",new Vector3(i%2*.016f,.045f+i*.068f,0),new Vector3(.43f,.063f,.29f),i==1?"Cloth":"Linen");
            });
            Save("ClothRoll",t=>FacetedPart(t,"Rolled cloth",new Vector3(0,.10f,0),new Vector3(.20f,.20f,.42f),"Linen",true));
            Save("PaperRoll",t=>FacetedPart(t,"Rolled paper",new Vector3(0,.055f,0),new Vector3(.11f,.11f,.30f),"Paper",true));
            Save("RepairBoard",t=>Part(t,"Broad repair patch",new Vector3(0,.20f,0),new Vector3(.15f,.40f,.045f),"Pine"));
            Save("Letter",t=>Part(t,"Unmarked letter sheet",Vector3.zero,new Vector3(.21f,.004f,.28f),"Paper"));
            Save("ToyBlocks",t=>{
                Part(t,"Block one",new Vector3(-.08f,.06f,0),new Vector3(.12f,.12f,.12f),"Pine");
                Part(t,"Block two",new Vector3(.08f,.05f,.05f),new Vector3(.10f,.10f,.10f),"Oak");
            });
            foreach(string doll in new[]{"RagDoll","RagDollRepaired"})Save(doll,t=>{
                FacetedPart(t,"Cloth head",new Vector3(0,.25f,0),new Vector3(.09f,.10f,.08f),"Linen");
                FacetedPart(t,"Stuffed body",new Vector3(0,.15f,0),new Vector3(.10f,.16f,.07f),"RedCloth");
                if(doll=="RagDollRepaired")Part(t,"Repair splint",new Vector3(-.075f,.15f,0),new Vector3(.10f,.035f,.04f),"Pine");
                foreach(float side in new[]{-1f,1f})Part(t,"Cloth leg",new Vector3(side*.03f,.04f,0),new Vector3(.035f,.08f,.045f),"Linen");
            });
            Save("Basket",t=>{
                foreach(float s in new[]{-1f,1f}){
                    Part(t,"Basket side",new Vector3(s*.22f,.18f,0),new Vector3(.035f,.34f,.37f),"Pine");
                    Part(t,"Basket end",new Vector3(0,.18f,s*.17f),new Vector3(.44f,.34f,.035f),"Pine");
                }
                Part(t,"Basket base",new Vector3(0,.018f,0),new Vector3(.46f,.035f,.38f),"Oak");
                for(int i=0;i<4;i++)Part(t,"Wicker band",new Vector3(0,.06f+i*.075f,-.192f),new Vector3(.46f,.014f,.014f),"Oak");
            });
            foreach(string id in new[]{"Frame","FrameSmall"})Save(id,t=>{
                float w=id=="Frame"?.38f:.26f,h=id=="Frame"?.50f:.34f;
                Part(t,"Blank matte insert",Vector3.zero,new Vector3(w-.05f,h-.05f,.012f),"Linen");
                foreach(float s in new[]{-1f,1f}){
                    Part(t,"Frame upright",new Vector3(s*(w-.035f)/2,0,-.006f),new Vector3(.035f,h,.032f),"Oak");
                    Part(t,"Frame rail",new Vector3(0,s*(h-.035f)/2,-.006f),new Vector3(w-.07f,.035f,.032f),"Oak");
                }
            });
            Save("Hooks",t=>{
                Part(t,"Hook board",new Vector3(0,.35f,0),new Vector3(.65f,.09f,.045f),"Oak");
                foreach(float x in new[]{-.22f,0,.22f})Part(t,"Iron hook",new Vector3(x,.32f,-.07f),new Vector3(.025f,.07f,.12f),"Iron");
                Part(t,"Hanging apron",new Vector3(-.15f,0,-.09f),new Vector3(.30f,.58f,.035f),"Cloth");
                FacetedPart(t,"Cloth bag",new Vector3(.17f,.10f,-.12f),new Vector3(.18f,.25f,.10f),"Linen");
            });
            Save("ButcherBlock",t=>{
                foreach(float x in new[]{-.25f,.25f})foreach(float z in new[]{-.22f,.22f})Post(t,x,z,.71f);
                Part(t,"End-grain cutting block",new Vector3(0,.76f,0),new Vector3(.74f,.20f,.66f),"Pine");
            });
            Save("ToolTray",t=>{
                Part(t,"Wooden tray",new Vector3(0,.02f,0),new Vector3(.42f,.04f,.27f),"Oak");
                for(int i=0;i<3;i++){
                    Part(t,"Tool handle",new Vector3(-.12f+i*.12f,.057f,-.06f),new Vector3(.035f,.035f,.15f),"Pine");
                    Part(t,"Tool blade",new Vector3(-.12f+i*.12f,.06f,.045f),new Vector3(.055f,.025f,.09f),"Iron");
                }
            });
            Save("BrokenDesk",t=>{
                var model=AssetDatabase.LoadAssetAtPath<GameObject>(InteriorArt+"Prefabs/WorkTable.prefab");
                var desk=(GameObject)PrefabUtility.InstantiatePrefab(model,t);desk.name="Damaged desk frame";
                Part(t,"Broken corner",new Vector3(.45f,.85f,.18f),new Vector3(.48f,.07f,.38f),"Pine");
                var broken=t.Find("Broken corner");broken.localRotation=Quaternion.Euler(0,-9,12);
            });
            Save("WoodRack",t=>{
                foreach(float x in new[]{-.27f,.27f})foreach(float z in new[]{-.14f,.14f})Post(t,x,z,.62f);
                Part(t,"Rack base",new Vector3(0,.055f,0),new Vector3(.58f,.08f,.36f),"Iron");
                var logs=AssetDatabase.LoadAssetAtPath<GameObject>(InteriorArt+"Prefabs/Logs.prefab");
                for(int i=0;i<2;i++){
                    var g=(GameObject)PrefabUtility.InstantiatePrefab(logs,t);g.transform.localPosition=new Vector3(0,.09f+i*.23f,0);g.transform.localScale=Vector3.one*.87f;
                }
            });
            Save("Poker",t=>{
                Part(t,"Poker shaft",new Vector3(0,.34f,0),new Vector3(.025f,.68f,.025f),"Iron");
                Part(t,"Poker crook",new Vector3(.035f,.04f,0),new Vector3(.09f,.025f,.025f),"Iron");
            });
            Save("Vat",t=>{
                FacetedPart(t,"Salt vat body",new Vector3(0,.32f,0),new Vector3(.58f,.64f,.58f),"Oak");
                foreach(float y in new[]{.12f,.51f})FacetedPart(t,"Iron hoop",new Vector3(0,y,0),new Vector3(.60f,.045f,.60f),"Iron");
                Part(t,"Vat lid",new Vector3(0,.65f,0),new Vector3(.57f,.035f,.57f),"Pine");
            });
            Save("Sack",t=>{
                FacetedPart(t,"Salt sack",new Vector3(0,.17f,0),new Vector3(.35f,.34f,.27f),"Linen");
                FacetedPart(t,"Tied neck",new Vector3(0,.35f,0),new Vector3(.12f,.09f,.12f),"Cloth");
            });
            Save("MeatRack",t=>{
                foreach(float x in new[]{-.8f,.8f})Post(t,x,0,1.95f);
                Part(t,"Hanging rail",new Vector3(0,1.91f,0),new Vector3(1.72f,.10f,.10f),"Oak");
                foreach(float x in new[]{-.5f,0,.5f})Part(t,"Hook",new Vector3(x,1.70f,0),new Vector3(.035f,.35f,.035f),"Iron");
            });
            Save("Trough",t=>{
                Part(t,"Trough bottom",new Vector3(0,.07f,0),new Vector3(1.48f,.08f,.44f),"Oak");
                foreach(float z in new[]{-.24f,.24f})Part(t,"Trough side",new Vector3(0,.15f,z),new Vector3(1.55f,.25f,.05f),"Oak");
            });
            Save("WallHide",t=>Pelt(t,false));Save("FloorHide",t=>Pelt(t,true));
        }

        static void FacetedPart(Transform parent,string name,Vector3 center,Vector3 size,string material,bool sideways=false)
        {
            string path=InteriorArt+"Models/FacetedVessel.asset";
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(!mesh)
            {
                var vertices=new List<Vector3>();var uv=new List<Vector2>();var triangles=new List<int>();
                for(int ring=0;ring<4;ring++)for(int i=0;i<=8;i++){
                    float angle=i*Mathf.PI/4,radius=ring==0?.37f:ring==3?.30f:.5f;
                    vertices.Add(new Vector3(Mathf.Cos(angle)*radius,ring/3f-.5f,Mathf.Sin(angle)*radius));uv.Add(new Vector2(i/8f,ring/3f));
                }
                for(int r=0;r<3;r++)for(int i=0;i<8;i++){
                    int a=r*9+i,b=a+9;triangles.AddRange(new[]{a,b,a+1,a+1,b,b+1});
                }
                for(int i=1;i<7;i++){triangles.AddRange(new[]{0,i+1,i,27,27+i,28+i});}
                mesh=new Mesh{name="Eight-sided cloth vessel"};mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateBounds();AssetDatabase.CreateAsset(mesh,path);
            }
            var g=new GameObject(name);g.transform.SetParent(parent,false);g.transform.localPosition=center;g.transform.localScale=size;
            if(sideways)g.transform.localRotation=Quaternion.Euler(90,0,0);
            g.AddComponent<MeshFilter>().sharedMesh=mesh;g.AddComponent<MeshRenderer>().sharedMaterial=InteriorMaterial(material);
        }
        static void Pelt(Transform parent,bool floor)
        {
            string path=InteriorArt+"Models/Pelt.asset";var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(!mesh){
                var points=new[]{new Vector2(-.15f,.59f),new Vector2(.15f,.59f),new Vector2(.24f,.35f),new Vector2(.49f,.46f),new Vector2(.56f,.29f),new Vector2(.33f,.12f),new Vector2(.30f,-.19f),new Vector2(.48f,-.47f),new Vector2(.26f,-.55f),new Vector2(.12f,-.36f),new Vector2(-.12f,-.36f),new Vector2(-.26f,-.55f),new Vector2(-.48f,-.47f),new Vector2(-.30f,-.19f),new Vector2(-.33f,.12f),new Vector2(-.56f,.29f),new Vector2(-.49f,.46f),new Vector2(-.24f,.35f)};
                var vertices=new List<Vector3>{Vector3.zero};vertices.AddRange(Array.ConvertAll(points,p=>new Vector3(p.x,p.y,0)));
                var triangles=new List<int>();for(int i=0;i<points.Length;i++)triangles.AddRange(new[]{0,(i+1)%points.Length+1,i+1});
                mesh=new Mesh{name="Irregular pelt silhouette"};mesh.SetVertices(vertices);mesh.SetUVs(0,vertices.ConvertAll(v=>new Vector2(v.x+.5f,v.y+.5f)));mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateBounds();AssetDatabase.CreateAsset(mesh,path);
            }
            var g=new GameObject("Tanned hide");g.transform.SetParent(parent,false);if(floor)g.transform.localRotation=Quaternion.Euler(-90,0,0);
            g.AddComponent<MeshFilter>().sharedMesh=mesh;g.AddComponent<MeshRenderer>().sharedMaterial=InteriorMaterial("Hide");
        }
    }
}
