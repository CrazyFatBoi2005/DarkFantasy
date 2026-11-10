using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEngine.ProBuilder;
using DarkFantasy.FranksConveyor;
namespace DarkFantasy.EditorTools
{
    public static partial class FranksConveyorBuilder
    {
        static float GroundHeight(float x,float z)
        {
            float shoulder=Mathf.SmoothStep(0,1,(Mathf.Abs(x)-6)/9);
            float height=.025f+shoulder*(.12f+Mathf.PerlinNoise(x*.085f+12,z*.075f)*1.7f);
            if(z>40&&z<92&&x< -7&&x> -30)height=.025f;
            if(z>30&&z<79&&x>11)height=.025f;
            if(z>82&&Mathf.Abs(x)<9)height=.025f;
            return height;
        }
        static void GroundPatch(string name,float x0,float x1,float z0,float z1)
        {
            int nx=Mathf.CeilToInt((x1-x0)/2),nz=Mathf.CeilToInt((z1-z0)/2);
            var vertices=new Vector3[(nx+1)*(nz+1)];var faces=new List<Face>();
            for(int z=0;z<=nz;z++)for(int x=0;x<=nx;x++)
            {float xx=Mathf.Lerp(x0,x1,(float)x/nx),zz=Mathf.Lerp(z0,z1,(float)z/nz);vertices[z*(nx+1)+x]=new Vector3(xx,GroundHeight(xx,zz),zz);}
            for(int z=0;z<nz;z++)for(int x=0;x<nx;x++){int a=z*(nx+1)+x,b=a+nx+1;faces.Add(new Face(new[]{a,b,a+1,a+1,b,b+1}){smoothingGroup=1});}
            var pb=ProBuilderMesh.Create(vertices,faces);pb.ToMesh();pb.Refresh();pb.preserveMeshAssetOnDestroy=true;pb.name=name;pb.transform.SetParent(group);pb.GetComponent<Renderer>().sharedMaterial=earth;meshes.Add(pb);
            foreach(var c in pb.GetComponents<Collider>())UnityEngine.Object.DestroyImmediate(c);
            pb.gameObject.AddComponent<MeshCollider>().sharedMesh=pb.GetComponent<MeshFilter>().sharedMesh;
            var mesh=pb.GetComponent<MeshFilter>().sharedMesh;var vv=mesh.vertices;var uv=new Vector2[vv.Length];for(int i=0;i<vv.Length;i++)uv[i]=new Vector2(vv[i].x*.13f,vv[i].z*.13f);mesh.uv=uv;
        }
        static void LivingLandscape()
        {
            Group("14 | Worn earth vegetation and wind");
            // Dedicated scene soil texture: broad patches rather than a uniform solid plane.
            string texturePath=Root+"/SoilVariation.asset";var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            if(texture==null){texture=new Texture2D(128,128,TextureFormat.RGBA32,false);texture.name="Broad soil variation";AssetDatabase.CreateAsset(texture,texturePath);}
            for(int y=0;y<128;y++)for(int x=0;x<128;x++)
            {float n=Mathf.PerlinNoise(x*.035f+7,y*.035f)+.22f*Mathf.PerlinNoise(x*.21f,y*.21f);float v=Mathf.Lerp(.66f,1.2f,Mathf.Clamp01(n));texture.SetPixel(x,y,new Color(v,v,v,1));}
            texture.wrapMode=TextureWrapMode.Repeat;texture.Apply();EditorUtility.SetDirty(texture);earth.SetTexture("_BaseMap",texture);
            GroundPatch("Undulating forecourt margins",-32,32,-34,-3);
            GroundPatch("Rolling western yard margin",-33,-6,20,97);
            GroundPatch("Rolling eastern yard margin",6,32,20,97);
            // An unobstructed central spine; the shaft cutout is deliberately excluded.
            GroundPatch("Worn central earth",-6,6,20,84);
            var rng=new System.Random(1937);var moving=new List<Transform>();
            for(int i=0;i<650;i++)
            {
                float x=(float)rng.NextDouble()*62-31,z= i<180?-33+(float)rng.NextDouble()*28:22+(float)rng.NextDouble()*74;
                if(Mathf.Abs(x)<6.2f || (z>51&&z<79&&x>11) || (z>82&&Mathf.Abs(x)<10))continue;
                float h=GroundHeight(x,z);var plant=Prop(i%4==0?"Grass_Wispy_Tall":"Grass_Common_Short",new Vector3(x,h,z),.3f+(float)rng.NextDouble()*.45f,i*67,false,true);
                if(plant!=null&&i%3==0)moving.Add(plant.transform);
            }
            for(int i=0;i<18;i++)
            {
                float x=i%2==0?-31:30,z=24+i*3.8f;
                var bush=Prop("Bush_Common",new Vector3(x,GroundHeight(x,z),z),.8f+(i%3)*.25f,i*41,false,true);if(bush!=null)moving.Add(bush.transform);
            }
            for(int i=0;i<6;i++)
            {
                float z=29+i*9.1f,x=(i%2==0?-1:1)*(4.1f+(i%3)*.4f);
                var verts=new List<Vector3>{new Vector3(x,.035f,z)};var faces=new List<Face>();
                for(int j=0;j<13;j++){float a=j*2*Mathf.PI/12;float r=.7f+(float)rng.NextDouble()*.35f;verts.Add(new Vector3(x+Mathf.Cos(a)*r,.035f,z+Mathf.Sin(a)*r*1.8f));}
                for(int j=1;j<=12;j++)faces.Add(new Face(new[]{0,j+1,j}));
                var pb=ProBuilderMesh.Create(verts,faces);pb.ToMesh();pb.Refresh();pb.preserveMeshAssetOnDestroy=true;pb.name="Irregular damp soil";pb.transform.SetParent(group);pb.GetComponent<Renderer>().sharedMaterial=trail;meshes.Add(pb);
                foreach(var c in pb.GetComponents<Collider>())UnityEngine.Object.DestroyImmediate(c);
            }
            foreach(var p in new[]{new Vector3(-10,0,31),new Vector3(9,0,46),new Vector3(8,0,81)})
            {
                Prop("Crate_Wooden",p, .8f,17,false);Prop("Barrel_Apples",p+new Vector3(1,0,1),1.1f,0,false);
                for(int i=0;i<5;i++)Prop("Grass_Wispy_Tall",p+new Vector3(-1.2f+i*.45f,.03f,-.5f),.6f,i*45,false,true);
            }
            var flock=new List<Transform>();
            for(int i=0;i<5;i++)
            {
                var bird=new GameObject("Circling crow silhouette").transform;bird.SetParent(group);bird.position=new Vector3(i*5,18+i,45);var saved=group;group=bird;
                Beam("Left wing",bird.position+new Vector3(-.65f,0,.12f),bird.position,.09f,iron);Beam("Right wing",bird.position,bird.position+new Vector3(.65f,0,.12f),.09f,iron);group=saved;flock.Add(bird);
            }
            var motion=new GameObject("Farm wind and distant birds").AddComponent<FarmAmbientMotion>();motion.transform.SetParent(group);motion.Configure(moving.ToArray(),flock.ToArray());
            var audio=motion.gameObject.AddComponent<AudioSource>();audio.clip=WindClip();audio.loop=true;audio.playOnAwake=true;audio.volume=.07f;audio.spatialBlend=0;
        }
        static AudioClip WindClip()
        {
            string path=Root+"/FarmWind.wav";int rate=22050,count=rate*16;var values=new float[count];var r=new System.Random(987);float v=0;
            for(int i=0;i<count;i++){v=v*.98f+((float)r.NextDouble()*2-1)*.02f;values[i]=v*3*(.7f+.3f*Mathf.Sin(i*2*Mathf.PI/count));}
            int fade=rate;for(int i=0;i<fade;i++){float t=(float)i/fade;values[i]=Mathf.Lerp(values[count-fade+i],values[i],t);}
            using(var stream=new FileStream(path,FileMode.Create))using(var w=new BinaryWriter(stream))
            {w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));w.Write(36+count*2);w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));w.Write(16);w.Write((short)1);w.Write((short)1);w.Write(rate);w.Write(rate*2);w.Write((short)2);w.Write((short)16);w.Write(System.Text.Encoding.ASCII.GetBytes("data"));w.Write(count*2);for(int i=0;i<count;i++)w.Write((short)(Mathf.Clamp(values[i],-1,1)*32767));}
            AssetDatabase.ImportAsset(path);return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }
        static void ValidateYardAccess()
        {
            // Regression for the invisible cavern-front collider at z=77 blocking the brush.
            for(int z=24;z<84;z+=2)
            {
                var a=new Vector3(-5.5f,1,z);var b=a+Vector3.forward*2;
                if(Physics.CapsuleCast(a,a+Vector3.up*.7f,.3f,Vector3.forward,out var hit,2,~0,QueryTriggerInteraction.Ignore))throw new Exception("Yard approach blocked: "+hit.collider.name+" at "+z);
            }
            var origin=new Vector3(-5.5f,1,78);
            if(!Physics.Raycast(origin,Vector3.left,out var brush,2.5f)||brush.collider.name!="Brush bench")throw new Exception("Brush interaction approach is blocked");
            File.WriteAllText(Output+"/yard-access.txt","PASS: capsule corridor from z24 to84; direct ray reaches Brush bench. Hidden cavern bounds end below ground.");
        }
    }
}
