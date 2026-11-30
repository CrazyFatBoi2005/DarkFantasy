using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static partial class LowerBunkerStraightDock
    {
        private static Transform Prop(Transform parent,string type,Vector3 basePosition,float yaw,float height,bool collide)
        {
            var item=PlacePrefab(Load<GameObject>(Interior+type+".prefab"),parent,basePosition);
            item.localRotation=Quaternion.Euler(0,yaw,0);
            foreach(var collider in item.GetComponentsInChildren<Collider>(true)) collider.enabled=collide;
            var renderers=item.GetComponentsInChildren<Renderer>();
            if(renderers.Length==0)throw new InvalidOperationException("No mesh on interior prop "+type);
            var bounds=renderers[0].bounds;foreach(var r in renderers) bounds.Encapsulate(r.bounds);
            item.localScale*=height/Mathf.Max(.01f,bounds.size.y);
            bounds=renderers[0].bounds;foreach(var r in renderers)bounds.Encapsulate(r.bounds);
            item.position+=Vector3.up*(parent.TransformPoint(basePosition).y-bounds.min.y);
            foreach(var r in renderers)
                r.sharedMaterials=r.sharedMaterials.Select(Surface64).ToArray();
            return item;
        }

        private static Material Surface64(Material original)
        {
            if(!original || original.mainTexture is not Texture2D texture || texture.width==64 && texture.height==64)
                return original;
            string source=AssetDatabase.GetAssetPath(texture);
            if(!File.Exists(source)) return original;
            string id=AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(original));
            string output=PrefabFolder+"/"+original.name+" "+id.Substring(0,6)+" 64.mat";
            var ready=AssetDatabase.LoadAssetAtPath<Material>(output);
            if(ready)return ready;
            string mapPath=PrefabFolder+"/"+texture.name+" "+AssetDatabase.AssetPathToGUID(source).Substring(0,6)+" 64.png";
            var map=AssetDatabase.LoadAssetAtPath<Texture2D>(mapPath);
            if(!map)
            {
                var input=new Texture2D(2,2,TextureFormat.RGBA32,false);
                var small=new Texture2D(64,64,TextureFormat.RGBA32,false);
                try
                {
                    if(!input.LoadImage(File.ReadAllBytes(source)))throw new IOException("Expected PNG/JPEG source for "+source);
                    var pixels=input.GetPixels32();var shrunk=new Color32[64*64];
                    for(int y=0;y<64;y++)for(int x=0;x<64;x++)
                    {
                        int x0=x*input.width/64,y0=y*input.height/64;
                        int x1=Math.Max(x0+1,(x+1)*input.width/64),y1=Math.Max(y0+1,(y+1)*input.height/64);
                        int r=0,g=0,b=0,a=0,count=0;
                        for(int sy=y0;sy<y1;sy++)for(int sx=x0;sx<x1;sx++)
                        {var color=pixels[sy*input.width+sx];r+=color.r;g+=color.g;b+=color.b;a+=color.a;count++;}
                        shrunk[y*64+x]=new Color32((byte)(r/count),(byte)(g/count),(byte)(b/count),(byte)(a/count));
                    }
                    small.SetPixels32(shrunk);small.Apply();File.WriteAllBytes(mapPath,small.EncodeToPNG());
                }
                finally{Object.DestroyImmediate(input);Object.DestroyImmediate(small);}
                AssetDatabase.ImportAsset(mapPath,ImportAssetOptions.ForceSynchronousImport);
                var importer=(TextureImporter)AssetImporter.GetAtPath(mapPath);importer.maxTextureSize=64;importer.filterMode=FilterMode.Point;
                importer.mipmapEnabled=false;importer.wrapMode=texture.wrapMode;importer.textureCompression=TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();map=Load<Texture2D>(mapPath);
            }
            var material=new Material(original){name=original.name+" 64"};material.mainTexture=map;
            if(material.HasProperty("_BaseMap"))material.SetTexture("_BaseMap",map);
            if(material.HasProperty("_MainTex"))material.SetTexture("_MainTex",map);
            AssetDatabase.CreateAsset(material,output);return material;
        }

        private static void AddShiftDressing(Transform root,Transform dock,Materials m)
        {
            var desk=Group(root,"Despatch paperwork");
            Prop(desk,"PaperRoll",new Vector3(14.87f,1f,44.48f),-8,.12f,false);
            Prop(desk,"Letter",new Vector3(13.66f,1f,44.53f),12,.015f,false);
            var pad=Block(desk,"Ink pad",new Vector3(12.78f,.987f,44.50f),new Vector3(.21f,.025f,.15f),m.Iron,false);
            Block(pad,"Dried ink",new Vector3(0,.57f,0),new Vector3(.83f,.24f,.78f),m.Rock,false);
            foreach((float x,string name) in new[]{(12.74f,"Incoming slips"),(13.02f,"Filed slips")})
            {
                var tray=Group(desk,name,new Vector3(x,.995f,44.42f));
                Block(tray,"Tray",Vector3.zero,new Vector3(.232f,.023f,.28f),m.Wood,false);
                foreach(float side in new[]{-.109f,.109f})Block(tray,"Rolled edge",new Vector3(side,.029f,0),new Vector3(.016f,.058f,.28f),m.Iron,false);
            }
            var pens=Require(dock,"Receiving pens");
            var wood=m.Wood;
            for(int i=0;i<5;i++)
            {
                var pen=Group(root,"Pen environment "+(i+1),pens.GetChild(i).localPosition);
                if(i==0)
                {
                    for(int j=0;j<17;j++) Rod(pen,"Rush bedding",new Vector3(-2.17f+(j%5)*.105f,.025f,-5.18f+(j/5)*.19f),
                        new Vector3(-1.99f+(j%5)*.09f,.042f,-4.86f+(j/5)*.16f),.018f,wood);
                }
                if(i==1)
                {
                    for(int j=0;j<4;j++)
                    {var plume=Primitive(pen,"Shed flight feather",PrimitiveType.Sphere,new Vector3(1.33f+j*.09f,.034f,-4.65f+j*.1f),new Vector3(.045f,.018f,.15f),m.Brass,false);plume.localRotation=Quaternion.Euler(0,j*43,0);}
                }
                if(i==2)
                {
                    Rod(pen,"Corroded staple",new Vector3(-.69f,0,-4.12f),new Vector3(-.69f,.23f,-4.12f),.043f,m.Iron);
                    Rod(pen,"Worn contact face",new Vector3(-.69f,.23f,-4.12f),new Vector3(-.39f,.23f,-4.12f),.043f,m.Brass);
                    Rod(pen,"Staple toe",new Vector3(-.39f,.23f,-4.12f),new Vector3(-.39f,0,-4.12f),.043f,m.Iron);
                }
                if(i==3)Prop(pen,"Bowl",new Vector3(1.90f,0,-4.69f),35,.13f,false);
                if(i==4)Block(pen,"Basking stone",new Vector3(.72f,.075f,-4.13f),new Vector3(.80f,.15f,1.00f),m.Rock,false);
            }
            var booth=Require(dock,"Inspection booth");
            for(int j=0;j<4;j++)
            {
                var mark=Block(booth,"Claw score",new Vector3(23.66f,.69f,39.09f+j*.035f),new Vector3(.008f,.15f,.011f),m.Brass,false);
                mark.localRotation=Quaternion.Euler(-25,0,0);
            }
        }
    }
}
