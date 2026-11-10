using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using DarkFantasy.Paths;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTools
{
    public static class MeadowCardPass
    {
        const string Output="output/meadow-cards";
        const string Root="Ground cover | continuous meadow";
        const int TriangleBudget=100000;

        [MenuItem("Dark Fantasy/Environment/Convert Farm Meadow to Cards")]
        public static void Apply()
        {
            var scene=SceneManager.GetActiveScene();
            if(scene.name!="FranksConveyor" || scene.isDirty || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Open the saved farm scene in Edit Mode.");
            var roots=scene.GetRootGameObjects();
            var meadow=roots.SelectMany(o=>o.GetComponentsInChildren<Transform>()).Single(t=>t.name==Root);
            var chunks=meadow.GetComponentsInChildren<MeshFilter>().Where(m=>m.sharedMesh).ToArray();
            if(chunks.Length==0 || chunks.Any(m=>m.GetComponent<MeshRenderer>().sharedMaterial.GetFloat("_UseCards")>.5f))
                throw new InvalidOperationException("Expected the original blade meadow.");
            var ground=roots.SelectMany(o=>o.GetComponentsInChildren<MeshCollider>()).Single(c=>c.name=="Relief | Continuous authoritative terrain");
            var mask=ground.GetComponent<GroundPathMask>();
            var shader=chunks[0].GetComponent<MeshRenderer>().sharedMaterial.shader;
            if(ShaderUtil.ShaderHasError(shader))throw new InvalidOperationException("Grass shader failed to compile.");
            Directory.CreateDirectory(Output);
            var stamp=DateTime.UtcNow.ToString("yyyyMMdd-HHmmss");
            string backup=Output+"/FranksConveyor-before-cards-"+stamp+".unity";
            File.Copy(scene.path,backup);
            Capture(ground,"before");
            long before=chunks.Sum(c=>(long)c.sharedMesh.GetIndexCount(0)/3);
            var candidates=chunks.Select(c=>Roots(c,mask)).ToArray();
            float spacing=.68f;
            List<Vector3>[] tufts;
            do
            {
                tufts=candidates.Select(points=>points.GroupBy(p=>new Vector2Int(Mathf.FloorToInt(p.x/spacing),Mathf.FloorToInt(p.z/spacing)))
                    .Select(g=>g.First()).ToList()).ToArray();
                if(tufts.Sum(t=>t.Count)*4<=TriangleBudget)break;
                spacing*=1.15f;
            }while(true);

            string folder="Assets/Game/Art/MeadowCards";
            if(!AssetDatabase.IsValidFolder(folder))AssetDatabase.CreateFolder("Assets/Game/Art","MeadowCards");
            string run=AssetDatabase.GUIDToAssetPath(AssetDatabase.CreateFolder(folder,"Cards_"+stamp));
            var atlas=Silhouette();
            AssetDatabase.CreateAsset(atlas,run+"/GrassSilhouettes.asset");
            var material=new Material(chunks[0].GetComponent<MeshRenderer>().sharedMaterial);
            material.SetTexture("_GrassSilhouette",atlas);material.SetFloat("_UseCards",1);
            material.renderQueue=(int)RenderQueue.AlphaTest;
            AssetDatabase.CreateAsset(material,run+"/GrassCards.mat");
            Undo.IncrementCurrentGroup();int undo=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Replace meadow blades with cards");
            var random=new System.Random(9041);
            for(int i=0;i<chunks.Length;i++)
            {
                var chunk=chunks[i]; var renderer=chunk.GetComponent<MeshRenderer>();
                var mesh=Cards(chunk.transform,tufts[i],random);
                AssetDatabase.CreateAsset(mesh,run+"/Chunk_"+i+".asset");
                Undo.RecordObject(chunk,"Replace meadow mesh");chunk.sharedMesh=mesh;
                Undo.RecordObject(renderer,"Use grass cards");renderer.sharedMaterial=material;
                // Avoid rendering the cutout overdraw again for each shadow map.
                renderer.shadowCastingMode=ShadowCastingMode.Off;
                PrefabUtility.RecordPrefabInstancePropertyModifications(chunk);
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            }
            Undo.CollapseUndoOperations(undo);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Capture(ground,"after");
            File.WriteAllText(Output+"/result.txt",$"Before={before}\nAfter={tufts.Sum(t=>t.Count)*4}\nTufts={tufts.Sum(t=>t.Count)}\nSpacing={spacing:F2} m\nBackup={backup}\nAssets={run}\n");
        }

        static List<Vector3> Roots(MeshFilter filter,GroundPathMask mask)
        {
            var mesh=filter.sharedMesh;var v=mesh.vertices;var uv=mesh.uv;
            var roots=new List<Vector3>();
            if(uv.Length!=v.Length)throw new InvalidOperationException("Missing blade roots: "+filter.name);
            var indices=mesh.triangles;
            var used=new HashSet<int>();
            foreach(var index in indices)
            {
                if(!used.Add(index))continue;
                var p=filter.transform.TransformPoint(v[index]);
                if(Mathf.Abs(p.y-uv[index].x)>.018f)continue;
                if(mask && mask.Mask && mask.Mask.isReadable)
                {
                    var b=mask.WorldBounds;float u=(p.x-b.x)/b.z,w=(p.z-b.y)/b.w;
                    if(u>=0&&u<=1&&w>=0&&w<=1&&mask.Mask.GetPixelBilinear(u,w).a>.25f)continue;
                }
                roots.Add(p);
            }
            return roots;
        }

        public static Mesh Cards(Transform parent,List<Vector3> tufts,System.Random random)
        {
            var v=new List<Vector3>();var n=new List<Vector3>();var color=new List<Color>();
            var wind=new List<Vector2>();var uv=new List<Vector2>();var triangles=new List<int>();
            float Next()=> (float)random.NextDouble();
            foreach(var p in tufts)
            {
                float h=.24f+Next()*.23f,w=.45f+Next()*.31f,angle=Next()*Mathf.PI;
                int variant=random.Next(4);float u0=(variant*64+1.5f)/256,u1=(variant*64+62.5f)/256;
                var tint=Color.Lerp(new Color(.73f,.66f,.50f),new Color(.84f,.93f,.73f),Next());
                for(int plane=0;plane<2;plane++)
                {
                    float a=angle+plane*Mathf.PI*.5f;
                    var side=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*w*.5f;
                    int k=v.Count;
                    v.AddRange(new[]{p-side,p+side,p-side+Vector3.up*h,p+side+Vector3.up*h}.Select(parent.InverseTransformPoint));
                    uv.AddRange(new[]{new Vector2(u0,0),new Vector2(u1,0),new Vector2(u0,1),new Vector2(u1,1)});
                    for(int j=0;j<4;j++){n.Add(parent.InverseTransformDirection(Vector3.up));color.Add(tint);wind.Add(new Vector2(p.y,h));}
                    triangles.AddRange(new[]{k,k+2,k+1,k+1,k+2,k+3});
                }
            }
            var mesh=new Mesh{name="Meadow tuft cards",indexFormat=v.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16};
            mesh.SetVertices(v);mesh.SetNormals(n);mesh.SetColors(color);mesh.SetUVs(0,wind);mesh.SetUVs(1,uv);
            mesh.SetTriangles(triangles,0);mesh.RecalculateBounds();var b=mesh.bounds;b.Expand(.6f);mesh.bounds=b;return mesh;
        }

        static Texture2D Silhouette()
        {
            const int size=64;
            var tex=new Texture2D(size*4,size,TextureFormat.RGBA32,true,true){name="Four tuft silhouettes",wrapMode=TextureWrapMode.Clamp};
            var data=new Color32[size*size*4];
            var random=new System.Random(624);
            for(int tile=0;tile<4;tile++)
            for(int blade=0;blade<8;blade++)
            {
                float start=.19f+blade*.085f, height=.35f+(float)random.NextDouble()*.6f;
                float lean=((float)random.NextDouble()-.5f)*.29f,width=.018f+(float)random.NextDouble()*.018f;
                for(int y=0;y<size;y++)
                {
                    float t=(y+.5f)/(size*height);if(t>=1)break;
                    float x=start+lean*t*t,radius=width*(1-t*.85f);
                    for(int col=1;col<size-1;col++)if(Mathf.Abs((col+.5f)/size-x)<radius)
                        data[y*size*4+tile*size+col]=new Color32(255,255,255,255);
                }
            }
            tex.SetPixels32(data);tex.Apply(true);return tex;
        }

        static void Capture(MeshCollider ground,string name)
        {
            var start=new Vector3(0,50,-36);
            if(!ground.Raycast(new Ray(start,Vector3.down),out var hit,100))throw new InvalidOperationException("No ground at the comparison camera.");
            var go=new GameObject("Grass comparison camera");
            var cam=go.AddComponent<Camera>();
            cam.transform.position=hit.point+new Vector3(0,1.4f,0);
            cam.transform.rotation=Quaternion.LookRotation(new Vector3(0,8,0)-cam.transform.position);
            cam.fieldOfView=65;
            var rt=new RenderTexture(1280,800,24);
            var image=new Texture2D(1280,800,TextureFormat.RGB24,false);
            var previous=RenderTexture.active;
            try{cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;image.ReadPixels(new Rect(0,0,1280,800),0,0);image.Apply();File.WriteAllBytes(Output+"/"+name+".png",image.EncodeToPNG());}
            finally{RenderTexture.active=previous;cam.targetTexture=null;UnityEngine.Object.DestroyImmediate(go);UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(image);}
        }
    }
}
