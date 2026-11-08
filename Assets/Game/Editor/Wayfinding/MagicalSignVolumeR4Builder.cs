using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkFantasy.EditorTools
{
    /// <summary>Builds only the magical volume child; caller owns prefab integration.</summary>
    public static class MagicalSignVolumeR4Builder
    {
        const string Root = "Assets/Game/Art/Wayfinding";
        public const string MaterialPath = Root + "/MagicSignVolumeR4.mat";
        public static GameObject Build(Transform heading)
        {
            if(heading==null)throw new ArgumentNullException(nameof(heading));
            var shader=Shader.Find("DarkFantasy/Magic Sign Bounded Volume R4");
            if(shader==null||ShaderUtil.ShaderHasError(shader))throw new InvalidOperationException("Import valid MagicSignVolumeR4.shader first.");
            const string noisePath=Root+"/MagicSignSpatialNoiseR4.asset";
            var noise=AssetDatabase.LoadAssetAtPath<Texture3D>(noisePath);
            if(noise==null)
            {
                const int size=32;
                noise=new Texture3D(size,size,size,TextureFormat.RGBA32,false){name="Sign spatial density noise R4",wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear};
                var pixels=new Color32[size*size*size];
                var random=new System.Random(48317);
                for(int j=0;j<pixels.Length;j++){byte value=(byte)random.Next(256);pixels[j]=new Color32(value,value,value,255);}
                noise.SetPixels32(pixels);noise.Apply(false,true);
                AssetDatabase.CreateAsset(noise,noisePath);
            }
            var material=AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if(material==null){material=new Material(shader);AssetDatabase.CreateAsset(material,MaterialPath);}
            material.shader=shader;material.SetTexture("_NoiseTex",noise);material.SetFloat("_CaptureTime",-1);
            material.SetColor("_CloudColor", new Color(.025f,.060f,.105f,1));
            material.SetColor("_RidgeColor", new Color(.13f,.27f,.39f,1));
            material.SetColor("_ContourColor", new Color(.20f,.45f,.65f,1));
            material.SetFloat("_Density",5.2f);material.SetFloat("_ContourStrength",.85f);
            material.SetFloat("_Steps",64);material.SetColor("_FilamentColor",new Color(.42f,.68f,.85f,1));
            material.SetFloat("_FilamentStrength",2.4f);
            EditorUtility.SetDirty(material);
            var volume=GameObject.CreatePrimitive(PrimitiveType.Cube);
            volume.name="R4 bounded magical cloud and flowing contour";
            UnityEngine.Object.DestroyImmediate(volume.GetComponent<Collider>());
            volume.transform.SetParent(heading,false);
            volume.transform.localScale=new Vector3(5.4f,2.4f,1.2f);
            var renderer=volume.GetComponent<MeshRenderer>();renderer.sharedMaterial=material;
            renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
            AssetDatabase.SaveAssets();
            return volume;
        }
    }
}
