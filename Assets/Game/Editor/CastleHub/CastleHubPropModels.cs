using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static class CastleHubPropModels
    {
        public const string Root = "Assets/Game/Art/CastleHub/PropsR1";
        public static readonly string[] Names = { "NecromancerDoor", "PortalGuardian", "CastleGates", "HallColumn", "CentralCarpet" };
        static Material stone, iron, wood, shadow, cloth;
        static string objDirectory;

        public static void ExportObjModels(string directory)
        {
            if(objDirectory!=null)throw new InvalidOperationException("An export is already running.");
            Directory.CreateDirectory(directory);objDirectory=directory;
            try { Door();Guardian();Gates();Column();Carpet(); }
            finally { objDirectory=null; }
        }

        [MenuItem("Dark Fantasy/Castle Hub/Rebuild Prop Models")]
        public static void BuildAssets()
        {
            Directory.CreateDirectory(Root + "/Meshes");
            Directory.CreateDirectory(Root + "/Materials");
            Directory.CreateDirectory(Root + "/Textures");
            Directory.CreateDirectory(Root + "/Prefabs");
            AssetDatabase.Refresh();
            stone = Material("Carved ash limestone", "stone", new Color(.40f,.40f,.38f));
            iron = Material("Forged dark iron", "iron", new Color(.19f,.20f,.22f));
            wood = Material("Ancient black oak", "wood", new Color(.19f,.14f,.11f));
            shadow = Material("Unlit hood recess", "shadow", new Color(.022f,.024f,.03f));
            cloth = Material("Faded burgundy weave", "cloth", new Color(.29f,.10f,.10f));
            Door(); Guardian(); Gates(); Column(); Carpet();
            AssetDatabase.SaveAssets();
            Debug.Log("[DarkFantasy] Rebuilt five castle prop meshes and reusable prefabs; 64x64 diffuse textures, no new runtime behaviour.");
        }

        public static GameObject Place(string name, Transform parent, Vector3 position, Quaternion rotation)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Prefabs/" + name + ".prefab");
            if (!prefab) throw new InvalidOperationException("Missing castle prop " + name);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            instance.transform.localPosition = position;
            instance.transform.localRotation = rotation;
            return instance;
        }

        static void Save(string name, Model model, Material[] materials, Vector3? colliderCenter = null, Vector3? colliderSize = null)
        {
            if(objDirectory!=null)
            {
                model.WriteObj(Path.Combine(objDirectory,name+".obj"));
                return;
            }
            var mesh = model.Finish(name);
            int triangles = Enumerable.Range(0,mesh.subMeshCount).Sum(s => (int)mesh.GetIndexCount(s)/3);
            if (triangles > 1000) throw new InvalidOperationException(name + " exceeds 1000 triangles: " + triangles);
            string path = Root + "/Meshes/" + name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing) { EditorUtility.CopySerialized(mesh,existing); Object.DestroyImmediate(mesh); mesh=existing; }
            else AssetDatabase.CreateAsset(mesh,path);
            var go = new GameObject(name);
            try
            {
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = materials;
                if(colliderSize.HasValue)
                {
                    var collider = go.AddComponent<BoxCollider>();
                    collider.center=colliderCenter.Value; collider.size=colliderSize.Value;
                }
                PrefabUtility.SaveAsPrefabAsset(go,Root + "/Prefabs/" + name + ".prefab");
            }
            finally { Object.DestroyImmediate(go); }
        }

        static void Door()
        {
            var m = new Model(2);
            m.Box(new Vector3(0,1.625f,0), new Vector3(2.65f,3.25f,.22f));
            foreach(int side in new[]{-1,1})
                m.Box(new Vector3(side*1.23f,1.625f,-.15f),new Vector3(.19f,3.25f,.10f));
            foreach(float y in new[]{.10f,3.15f})
                m.Box(new Vector3(0,y,-.15f),new Vector3(2.65f,.2f,.10f));
            foreach(int side in new[]{-1,1})
                m.Beam(new Vector3(side*1.12f,3.03f,-.20f),new Vector3(side*.86f,2.77f,-.20f),.14f);
            foreach(float y in new[]{.58f,2.62f})
            {
                m.Box(new Vector3(-.96f,y,-.23f),new Vector3(.62f,.27f,.12f));
                m.Lathe(new Vector3(-1.23f,y-.25f,-.23f),new[]{.11f,.11f},new[]{0f,.5f},6,1f);
                m.Box(new Vector3(-.92f,y,-.32f),new Vector3(.10f,.10f,.07f));
            }
            foreach(int s in new[]{-1,1})foreach(float y in new[]{.17f,1.1f,2.15f,3.08f})
                m.Box(new Vector3(s*1.23f,y,-.23f),new Vector3(.12f,.12f,.06f));
            foreach(float y in new[]{1.08f,1.62f})m.Box(new Vector3(.96f,y,-.21f),new Vector3(.22f,.22f,.12f));
            m.Beam(new Vector3(.96f,1.08f,-.30f),new Vector3(.96f,1.62f,-.30f),.11f);
            m.Box(new Vector3(0,1.87f,-.19f),new Vector3(.96f,.50f,.12f));
            m.Box(new Vector3(0,1.88f,-.258f),new Vector3(.72f,.10f,.025f),1);
            // The slot is empty. The user's rejected paper triangle/envelope is deliberately absent.
            m.Box(new Vector3(0,2.0f,-.31f),new Vector3(.78f,.15f,.09f));
            foreach(int s in new[]{-1,1})foreach(float y in new[]{1.70f,2.04f})
                m.Box(new Vector3(s*.41f,y,-.27f),new Vector3(.085f,.085f,.06f));
            Save("NecromancerDoor",m,new[]{iron,shadow},new Vector3(0,1.625f,0),new Vector3(2.65f,3.25f,.22f));
        }

        static void Guardian()
        {
            var m = new Model(2);
            m.Lathe(Vector3.zero,new[]{.63f,.54f,.40f,.44f},new[]{0f,1.2f,2.6f,3.35f},16,.68f,true);
            m.Lathe(new Vector3(0,3.05f,0),new[]{.53f,.43f},new[]{0f,.45f},8,.72f);
            foreach(int s in new[]{-1,1})
            {
                m.Beam(new Vector3(s*.49f,3.34f,0),new Vector3(s*.67f,2.74f,-.03f),.38f);
                m.Beam(new Vector3(s*.67f,2.74f,-.03f),new Vector3(s*.15f,s<0?2.87f:2.57f,-.54f),.32f);
                m.Lathe(new Vector3(s*.51f,3.20f,0),new[]{.43f,.25f},new[]{0f,.43f},5,.72f);
                // Broad sleeve drape, rather than small sculpted wrinkles.
                m.Prism(new[]{new Vector2(s*.64f,2.8f),new Vector2(s*.20f,2.6f),new Vector2(s*.43f,1.75f)},-.30f,.11f);
            }
            var outline = new[]{new Vector2(-.39f,3.58f),new Vector2(-.50f,3.90f),new Vector2(-.32f,4.47f),new Vector2(0,4.60f),new Vector2(.32f,4.47f),new Vector2(.50f,3.90f),new Vector2(.39f,3.58f)};
            var inner = outline.Select(v => new Vector2(v.x*.72f,3.99f+(v.y-3.99f)*.75f)).ToArray();
            for(int i=0;i<outline.Length;i++)
            {
                int next=(i+1)%outline.Length;
                Vector3 a=new Vector3(outline[i].x,outline[i].y,-.32f), b=new Vector3(outline[next].x,outline[next].y,-.32f);
                m.Quad(a,b,new Vector3(inner[next].x,inner[next].y,-.38f),new Vector3(inner[i].x,inner[i].y,-.38f),Vector3.back);
                m.Quad(a,new Vector3(a.x*.85f,a.y,.25f),new Vector3(b.x*.85f,b.y,.25f),b,new Vector3(a.x,0,0));
                m.Quad(new Vector3(inner[i].x,inner[i].y,-.38f),new Vector3(inner[next].x,inner[next].y,-.38f),new Vector3(inner[next].x*.8f,inner[next].y,.08f),new Vector3(inner[i].x*.8f,inner[i].y,.08f),Vector3.back,1);
            }
            m.Prism(inner,.08f,.22f,1);
            // Every sword piece shares x=0 and z=-.60: the corrected master has a central straight sword, no staff.
            m.Prism(new[]{new Vector2(-.19f,2.24f),new Vector2(.19f,2.24f),new Vector2(.19f,.48f),new Vector2(0,.03f),new Vector2(-.19f,.48f)},-.67f,-.52f);
            m.Box(new Vector3(0,2.27f,-.60f),new Vector3(.92f,.16f,.23f));
            m.Lathe(new Vector3(0,2.34f,-.60f),new[]{.09f,.09f},new[]{0f,.84f},6,1);
            m.Lathe(new Vector3(0,3.15f,-.60f),new[]{.07f,.17f,.02f},new[]{0f,.14f,.28f},6,1);
            foreach(float y in new[]{2.58f,2.88f})
            {
                m.Box(new Vector3(0,y,-.63f),new Vector3(.29f,.25f,.27f));
                for(int finger=0;finger<3;finger++)m.Box(new Vector3(0,y-.08f+finger*.08f,-.79f),new Vector3(.25f,.055f,.055f));
            }
            Save("PortalGuardian",m,new[]{stone,shadow});
        }

        static void Gates()
        {
            var m = new Model(2);
            const float halfWidth = 2.975f;
            const int boards = 12;
            static float Top(float x) => 5.5f + 2.6f * Mathf.Pow(Mathf.Sin((1 - Mathf.Abs(x) / halfWidth) * Mathf.PI * .5f), .72f);
            for (int i=0; i<boards; i++)
            {
                float left = Mathf.Lerp(-halfWidth, halfWidth, i / (float)boards);
                float right = Mathf.Lerp(-halfWidth, halfWidth, (i+1) / (float)boards) - .012f;
                m.Prism(new[]{new Vector2(left,0),new Vector2(right,0),new Vector2(right,Top(right)),new Vector2(left,Top(left))},-.175f,.175f);
            }

            // A backing closes the narrow plank joints without sticking out above the curved leaves.
            var backing = new List<Vector2> { new(-halfWidth,0), new(halfWidth,0) };
            for (int i=boards; i>=0; i--)
            {
                float x = Mathf.Lerp(-halfWidth, halfWidth, i / (float)boards);
                backing.Add(new Vector2(x, Top(x) - .02f));
            }
            m.Prism(backing.ToArray(), .175f, .23f);
            foreach(int s in new[]{-1,1})
            {
                foreach(float y in new[]{1.15f,3.65f,5.8f})
                {
                    m.Box(new Vector3(s*1.48f,y,-.24f),new Vector3(2.85f,.24f,.13f),1);
                    for(int r=0;r<4;r++)m.Box(new Vector3(s*(.40f+r*.72f),y,-.33f),new Vector3(.13f,.13f,.07f),1);
                }
                m.Box(new Vector3(s*.43f,2.6f,-.29f),new Vector3(.29f,.38f,.15f),1);
                m.Ring(new Vector3(s*.43f,2.35f,-.44f),.27f,.055f,8,1);
            }
            Save("CastleGates",m,new[]{wood,iron},new Vector3(0,3.5f,0),new Vector3(6,7,.35f));
        }

        static void Column()
        {
            var m = new Model(1);
            m.Box(new Vector3(0,.12f,0),new Vector3(1,.24f,1));
            m.Lathe(new Vector3(0,.24f,0),new[]{.53f,.47f,.43f,.35f},new[]{0f,.13f,.40f,.57f},8,1);
            for(int i=0;i<6;i++)m.Lathe(new Vector3(0,.81f+i*.81f,0),new[]{.345f,.345f},new[]{0f,.795f},8,1);
            foreach(int s in new[]{-1,1})
            {
                m.Box(new Vector3(s*.24f,3.2f,-.255f),new Vector3(.105f,4.9f,.13f));
                foreach(float y in new[]{.82f,2.43f,4.05f,5.65f})m.Box(new Vector3(s*.24f,y,-.255f),new Vector3(.15f,.10f,.18f));
            }
            m.Lathe(new Vector3(0,5.67f,0),new[]{.36f,.40f,.53f},new[]{0f,.22f,.48f},8,1);
            m.Box(new Vector3(0,6.27f,0),new Vector3(.98f,.26f,.98f));
            Save("HallColumn",m,new[]{stone});
        }

        static void Carpet()
        {
            var m = new Model(1);
            const int strips=24;
            for(int i=0;i<strips;i++)
            {
                float z=-10+i*20f/strips,next=z+20f/strips;
                float left=-1.9f+(i==3||i==16?.12f:0), right=1.9f-(i==8||i==20?.15f:0);
                m.Quad(new Vector3(left,.006f,z),new Vector3(left,.006f,next),new Vector3(right,.006f,next),new Vector3(right,.006f,z),Vector3.up,0,new Vector2((left+1.9f)/3.8f,(z+10)/20),new Vector2((right+1.9f)/3.8f,(next+10)/20));
            }
            for(int s=-1;s<=1;s+=2)for(int i=0;i<16;i++)
            {
                float x=-1.8f+i*.235f;
                m.Quad(new Vector3(x,.005f,s*10),new Vector3(x+.10f,.005f,s*10),new Vector3(x+.10f,.005f,s*(10.08f+(i%3)*.03f)),new Vector3(x,.005f,s*(10.08f+(i%3)*.03f)),Vector3.up,0,new Vector2(.06f,.06f),new Vector2(.07f,.07f));
            }
            Save("CentralCarpet",m,new[]{cloth});
        }

        static Material Material(string name,string kind,Color color)
        {
            var texture = new Texture2D(64,64,TextureFormat.RGBA32,false);
            var pixels = new Color[4096];
            var random=new System.Random(kind=="wood"?317:kind=="stone"?179:97);
            for(int y=0;y<64;y++)for(int x=0;x<64;x++)
            {
                float broad=Mathf.Sin(x*.29f+y*.17f)*Mathf.Sin(y*.31f-x*.11f);
                float level=broad>.25f?1.10f:broad<-.30f?.87f:1f;
                pixels[y*64+x]=color*level; pixels[y*64+x].a=1;
            }
            if(kind=="iron"||kind=="stone"||kind=="wood")for(int patch=0;patch<30;patch++)
            {
                int cx=random.Next(64),cy=random.Next(64),width=random.Next(2,9),height=random.Next(3,11);
                Color paint=color*(patch%3==0?1.26f:patch%3==1?.78f:1.09f);
                if(kind=="iron")paint=Color.Lerp(paint,new Color(.23f,.19f,.16f),.20f);
                for(int yy=0;yy<height;yy++)for(int xx=0;xx<width;xx++)
                {
                    int px=(cx+xx+(kind=="iron"?yy/2:yy/4))%64,py=(cy+yy)%64;
                    if(xx+yy/3<width+1)pixels[py*64+px]=paint;
                }
            }
            if(kind=="cloth")for(int y=0;y<64;y++)for(int x=0;x<64;x++)
            {
                int edge=Math.Min(x,63-x),end=Math.Min(y,63-y);
                bool border=(edge==2||edge==5||end==1||end==3);
                bool lozenge=new[]{12,32,52}.Any(c=>Math.Abs(x-32)+Math.Abs(y-c)*3<13);
                if(border||lozenge)pixels[y*64+x]=new Color(.40f,.28f,.16f);
                if((x<10&&y>17&&y<21)||(x>53&&y>42&&y<46))pixels[y*64+x]=new Color(.27f,.23f,.18f);
            }
            texture.SetPixels(pixels);texture.Apply();
            string texturePath=Root+"/Textures/"+kind+"-64.png";
            File.WriteAllBytes(texturePath,texture.EncodeToPNG());Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(texturePath,ImportAssetOptions.ForceSynchronousImport);
            var importer=(TextureImporter)AssetImporter.GetAtPath(texturePath);
            importer.filterMode=FilterMode.Point;importer.mipmapEnabled=true;importer.textureCompression=TextureImporterCompression.Uncompressed;
            importer.wrapMode=kind=="cloth"?TextureWrapMode.Clamp:TextureWrapMode.Repeat;importer.maxTextureSize=64;importer.SaveAndReimport();
            string path=Root+"/Materials/"+name+".mat";
            var material=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!material){material=new Material(Shader.Find("DarkFantasy/Castle Prop Lit"));AssetDatabase.CreateAsset(material,path);}
            material.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath));
            material.SetColor("_BaseColor",Color.white);material.SetFloat("_Smoothness",.03f);material.SetFloat("_Metallic",0);
            material.enableInstancing=true;EditorUtility.SetDirty(material);return material;
        }

        sealed class Model
        {
            readonly List<Vector3> vertices=new(); readonly List<Vector2> uvs=new(); readonly List<int>[] indices;
            public Model(int materials){indices=Enumerable.Range(0,materials).Select(_=>new List<int>()).ToArray();}
            public void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 normal,int mat=0,Vector2? min=null,Vector2? max=null)
            {
                if(Vector3.Dot(Vector3.Cross(b-a,c-a),normal)<0)(b,d)=(d,b);
                int n=vertices.Count;vertices.AddRange(new[]{a,b,c,d});
                if(min.HasValue&&max.HasValue)
                {
                    Vector2 lo=min.Value,hi=max.Value;
                    uvs.AddRange(new[]{lo,new Vector2(lo.x,hi.y),hi,new Vector2(hi.x,lo.y)});
                }
                else foreach(var point in new[]{a,b,c,d})uvs.Add(Project(point,normal));
                indices[mat].AddRange(new[]{n,n+1,n+2,n,n+2,n+3});
            }
            public void Box(Vector3 center,Vector3 size,int mat=0)
            {
                Vector3 h=size*.5f;
                foreach(int s in new[]{-1,1})
                {
                    Quad(center+new Vector3(-h.x,-h.y,s*h.z),center+new Vector3(-h.x,h.y,s*h.z),center+new Vector3(h.x,h.y,s*h.z),center+new Vector3(h.x,-h.y,s*h.z),Vector3.forward*s,mat);
                    Quad(center+new Vector3(s*h.x,-h.y,-h.z),center+new Vector3(s*h.x,h.y,-h.z),center+new Vector3(s*h.x,h.y,h.z),center+new Vector3(s*h.x,-h.y,h.z),Vector3.right*s,mat);
                    Quad(center+new Vector3(-h.x,s*h.y,-h.z),center+new Vector3(-h.x,s*h.y,h.z),center+new Vector3(h.x,s*h.y,h.z),center+new Vector3(h.x,s*h.y,-h.z),Vector3.up*s,mat);
                }
            }
            public void Beam(Vector3 a,Vector3 b,float width,int mat=0)
            {
                int start=vertices.Count;Box(Vector3.zero,new Vector3(width,Vector3.Distance(a,b),width),mat);
                Vector3 up=(b-a).normalized,right=Vector3.Cross(up,Vector3.forward).normalized;
                if(right.sqrMagnitude<.001f)right=Vector3.right;
                Vector3 forward=Vector3.Cross(right,up).normalized;
                for(int i=start;i<vertices.Count;i++)
                {
                    Vector3 v=vertices[i];vertices[i]=(a+b)*.5f+right*v.x+up*v.y+forward*v.z;
                }
            }
            public void Lathe(Vector3 origin,float[] radii,float[] heights,int segments,float depth,bool folds=false,int mat=0)
            {
                Func<int,int,Vector3> point=(ring,i)=>{float a=i*2*Mathf.PI/segments,r=radii[ring]*(folds&&i%2==0?.84f:1);return origin+new Vector3(Mathf.Cos(a)*r,heights[ring],Mathf.Sin(a)*r*depth);};
                for(int j=0;j<radii.Length-1;j++)for(int i=0;i<segments;i++)Quad(point(j,i),point(j+1,i),point(j+1,i+1),point(j,i+1),new Vector3(Mathf.Cos((i+.5f)*2*Mathf.PI/segments),0,Mathf.Sin((i+.5f)*2*Mathf.PI/segments)),mat);
                for(int i=1;i<segments-1;i++)
                {
                    Tri(point(0,0),point(0,i),point(0,i+1),Vector3.down,mat);
                    int top=radii.Length-1;Tri(point(top,0),point(top,i),point(top,i+1),Vector3.up,mat);
                }
            }
            void Tri(Vector3 a,Vector3 b,Vector3 c,Vector3 normal,int mat)
            {
                if(Vector3.Dot(Vector3.Cross(b-a,c-a),normal)<0)(b,c)=(c,b);
                int n=vertices.Count;vertices.AddRange(new[]{a,b,c});uvs.AddRange(new[]{Project(a,normal),Project(b,normal),Project(c,normal)});indices[mat].AddRange(new[]{n,n+1,n+2});
            }
            static Vector2 Project(Vector3 point,Vector3 normal)
            {
                // One metre per tile keeps carved robes and narrow column courses from stretching the paint.
                Vector3 axis=new Vector3(Mathf.Abs(normal.x),Mathf.Abs(normal.y),Mathf.Abs(normal.z));
                if(axis.y>axis.x&&axis.y>axis.z)return new Vector2(point.x,point.z);
                return axis.x>axis.z?new Vector2(point.z,point.y):new Vector2(point.x,point.y);
            }
            public void Prism(Vector2[] outline,float front,float back,int mat=0)
            {
                for(int i=1;i<outline.Length-1;i++)
                {
                    Tri(new Vector3(outline[0].x,outline[0].y,front),new Vector3(outline[i].x,outline[i].y,front),new Vector3(outline[i+1].x,outline[i+1].y,front),Vector3.back,mat);
                    Tri(new Vector3(outline[0].x,outline[0].y,back),new Vector3(outline[i].x,outline[i].y,back),new Vector3(outline[i+1].x,outline[i+1].y,back),Vector3.forward,mat);
                }
                Vector2 middle=outline.Aggregate(Vector2.zero,(sum,v)=>sum+v)/outline.Length;
                for(int i=0;i<outline.Length;i++)
                {
                    Vector2 a=outline[i],b=outline[(i+1)%outline.Length],outward=(a+b)*.5f-middle;
                    Quad(new Vector3(a.x,a.y,front),new Vector3(b.x,b.y,front),new Vector3(b.x,b.y,back),new Vector3(a.x,a.y,back),new Vector3(outward.x,outward.y,0),mat);
                }
            }
            public void Ring(Vector3 center,float radius,float width,int segments,int mat)
            {
                for(int i=0;i<segments;i++)
                {
                    float a=i*Mathf.PI*2/segments,b=(i+1)*Mathf.PI*2/segments;
                    Beam(center+new Vector3(Mathf.Sin(a)*radius,Mathf.Cos(a)*radius,0),center+new Vector3(Mathf.Sin(b)*radius,Mathf.Cos(b)*radius,0),width*2,mat);
                }
            }
            public Mesh Finish(string name)
            {
                var mesh=new Mesh{name=name,indexFormat=IndexFormat.UInt16};mesh.SetVertices(vertices);mesh.SetUVs(0,uvs);mesh.subMeshCount=indices.Length;
                for(int i=0;i<indices.Length;i++)mesh.SetTriangles(indices[i],i);
                mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
            }
            public void WriteObj(string path)
            {
                int triangles=indices.Sum(list=>list.Count/3);
                if(triangles>1000)throw new InvalidOperationException("OBJ budget exceeded: "+path);
                var output=new StringBuilder("# DarkFantasy; metres; Y up; front -Z; triangles="+triangles+"\n");
                foreach(var v in vertices)output.AppendFormat(CultureInfo.InvariantCulture,"v {0} {1} {2}\n",v.x,v.y,v.z);
                foreach(var uv in uvs)output.AppendFormat(CultureInfo.InvariantCulture,"vt {0} {1}\n",uv.x,uv.y);
                for(int material=0;material<indices.Length;material++)
                {
                    output.Append("g material_").Append(material).Append('\n');
                    for(int i=0;i<indices[material].Count;i+=3)
                    {
                        output.Append('f');
                        for(int j=0;j<3;j++){int vertex=indices[material][i+j]+1;output.Append(' ').Append(vertex).Append('/').Append(vertex);}
                        output.Append('\n');
                    }
                }
                File.WriteAllText(path,output.ToString());
            }
        }
    }
}
