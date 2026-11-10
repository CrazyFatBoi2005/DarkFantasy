using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkFantasy.EditorTools
{
    /// <summary>Local aperture VFX only. Caller owns replacing membrane and placing returned root.</summary>
    public static class PortalVolumeR4Builder
    {
        const string Root="Assets/Game/Art/PortalArrival/VFX";
        public static GameObject Build(Transform parent,float width=5.2f,float height=5.1f,float spring=3.1f,float depth=1.4f)
        {
            if(parent==null)throw new ArgumentNullException(nameof(parent));
            if(width<=0||height<=0||spring<=0||spring>=height||depth<=0)throw new ArgumentOutOfRangeException(nameof(width));
            var shader=Shader.Find("DarkFantasy/Portal Bounded Cloud R4");
            var backingShader=Shader.Find("DarkFantasy/Portal Opaque Backing R4");
            if(shader==null||backingShader==null||ShaderUtil.ShaderHasError(shader)||ShaderUtil.ShaderHasError(backingShader))
                throw new InvalidOperationException("Import both portal R4 shaders without errors first.");
            var material=LoadMaterial("PortalVolumeR4",shader);
            var noise=AssetDatabase.LoadAssetAtPath<Texture3D>(Root+"/PortalSpatialNoiseR4.asset");
            if(noise==null)
            {
                const int size=32;
                noise=new Texture3D(size,size,size,TextureFormat.RGBA32,false){name="Portal spatial noise R4",wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear};
                var pixels=new Color32[size*size*size];var random=new System.Random(79421);
                for(int i=0;i<pixels.Length;i++){byte n=(byte)random.Next(256);pixels[i]=new Color32(n,n,n,255);}
                noise.SetPixels32(pixels);noise.Apply(false,true);AssetDatabase.CreateAsset(noise,Root+"/PortalSpatialNoiseR4.asset");
            }
            material.SetTexture("_NoiseTex",noise);
            material.SetFloat("_Width",width);material.SetFloat("_Height",height);material.SetFloat("_SpringHeight",spring);material.SetFloat("_Depth",depth);material.SetFloat("_CaptureTime",-1);
            material.SetColor("_CloudColor",new Color(.035f,.075f,.12f,1));
            material.SetColor("_RidgeColor",new Color(.15f,.28f,.40f,1));
            material.SetColor("_CoreColor",new Color(.42f,.65f,.82f,1));material.SetFloat("_GlowStrength",2.4f);
            EditorUtility.SetDirty(material);
            var backing=LoadMaterial("PortalOpaqueBackingR4",backingShader);
            var outline=new List<Vector3>{new Vector3(-width*.5f,0,0),new Vector3(width*.5f,0,0)};
            for(int j=0;j<=32;j++)
            {
                float angle=j*Mathf.PI/32;
                outline.Add(new Vector3(Mathf.Cos(angle)*width*.5f,spring+Mathf.Sin(angle)*(height-spring),0));
            }
            int nPoints=outline.Count;
            var vertices=new List<Vector3>();var triangles=new List<int>();
            foreach(float z in new[]{-depth*.5f,depth*.5f})foreach(var p in outline)vertices.Add(p+Vector3.forward*z);
            int frontCentre=vertices.Count;vertices.Add(new Vector3(0,spring*.5f,-depth*.5f));
            int backCentre=vertices.Count;vertices.Add(new Vector3(0,spring*.5f,depth*.5f));
            for(int j=0;j<nPoints;j++)
            {
                int next=(j+1)%nPoints;
                triangles.AddRange(new[]{frontCentre,next,j,backCentre,j+nPoints,next+nPoints,
                    j,next,next+nPoints,j,next+nPoints,j+nPoints});
            }
            var volumeMesh=MeshAsset("PortalArchVolumeR4",vertices,triangles);
            var backingVertices=new List<Vector3>(outline);int centre=backingVertices.Count;backingVertices.Add(new Vector3(0,spring*.5f,0));
            var backingTriangles=new List<int>();
            for(int j=0;j<nPoints;j++)backingTriangles.AddRange(new[]{centre,j,(j+1)%nPoints});
            var backingMesh=MeshAsset("PortalOpaqueApertureR4",backingVertices,backingTriangles);
            var root=new GameObject("Portal bounded magic R4");root.transform.SetParent(parent,false);
            Child(root.transform,"Opaque inner depth stop",backingMesh,backing);
            Child(root.transform,"Spatial flowing cloud",volumeMesh,material);
            AssetDatabase.SaveAssets();return root;
        }
        static Material LoadMaterial(string name,Shader shader)
        {
            string path=Root+"/"+name+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(m==null){m=new Material(shader){name=name};AssetDatabase.CreateAsset(m,path);}m.shader=shader;EditorUtility.SetDirty(m);return m;
        }
        static Mesh MeshAsset(string name,List<Vector3> v,List<int> t)
        {
            string path=Root+"/"+name+".asset";var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(mesh==null){mesh=new Mesh{name=name};AssetDatabase.CreateAsset(mesh,path);}else mesh.Clear();
            mesh.SetVertices(v);mesh.SetTriangles(t,0);mesh.RecalculateNormals();mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);return mesh;
        }
        static void Child(Transform parent,string name,Mesh mesh,Material material)
        {
            var go=new GameObject(name);go.transform.SetParent(parent,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterial=material;renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
        }
    }
}
