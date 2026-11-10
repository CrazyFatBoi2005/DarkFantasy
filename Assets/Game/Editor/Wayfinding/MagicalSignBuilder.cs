using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using TMPro;
using UnityEngine.Rendering;

namespace DarkFantasy.EditorTools
{
    [InitializeOnLoad]
    public static class MagicalSignBuilder
    {
        const string Root = "Assets/Game/Art/Wayfinding";
        const string Output = "output/magical-sign-v2";
        public const string PrefabPath = Root + "/MagicalWayfindingSign.prefab";
        static MagicalSignBuilder() { EditorApplication.update += Poll; }
        static void Poll()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            if(File.Exists(Output+"/video.request")){File.Delete(Output+"/video.request");MagicalSignVideo.Capture();return;}
            if (!File.Exists(Output + "/build.request")) return;
            File.Delete(Output + "/build.request");
            try { Build(); } catch (Exception ex) { Directory.CreateDirectory(Output); File.WriteAllText(Output + "/error.txt", ex.ToString()); Debug.LogException(ex); }
        }
        [MenuItem("Dark Fantasy/Wayfinding/Build Magical Sign Prefab")]
        public static void Build()
        {
            Directory.CreateDirectory(Output);
            var face = MagicalGlyphR4MaterialBuilder.Face();
            var sides = MagicalGlyphR4MaterialBuilder.Sides();
            var root = new GameObject("Magical Wayfinding Sign");
            try
            {
                var heading = new GameObject("Heading - arrow points local X").transform; heading.SetParent(root.transform,false);
                MagicalSignVolumeR4Builder.Build(heading);
                for (int side = 0; side < 2; side++)
                {
                    var glyphs = MagicalGlyphMeshBuilder.Build(heading, face, sides, 3.25f, "Frank's Farm");
                    var motionSettings = new SerializedObject(glyphs.GetComponent<MagicalGlyphMotion>());
                    motionSettings.FindProperty("amplitude").floatValue = .014f;motionSettings.FindProperty("angle").floatValue = .8f;motionSettings.ApplyModifiedPropertiesWithoutUndo();
                    glyphs.name = side == 0 ? "Front dimensional inscription" : "Back dimensional inscription";
                    glyphs.transform.localPosition = new Vector3(-.25f, 0, side == 0 ? -.20f : .20f);
                    glyphs.transform.localRotation = Quaternion.Euler(0, side == 0 ? 0 : 180, 0);
                }
                var particleMaterial=AssetDatabase.LoadAssetAtPath<Material>(Root+"/Wisps.mat");
                if(particleMaterial==null)
                {
                    particleMaterial=new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
                    particleMaterial.SetFloat("_Surface",1);particleMaterial.SetFloat("_Blend",0);
                    particleMaterial.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);particleMaterial.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);particleMaterial.SetFloat("_ZWrite",0);
                    particleMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");particleMaterial.renderQueue=3000;
                    var tex=new Texture2D(32,32,TextureFormat.RGBA32,false);tex.name="Soft mote";
                    for(int y=0;y<32;y++)for(int x=0;x<32;x++){float d=Vector2.Distance(new Vector2(x,y),new Vector2(15.5f,15.5f))/15.5f;tex.SetPixel(x,y,new Color(1,1,1,Mathf.Pow(Mathf.Clamp01(1-d),3)));}tex.Apply();
                    AssetDatabase.CreateAsset(tex,Root+"/SoftMote.asset");particleMaterial.SetTexture("_BaseMap",tex);
                    AssetDatabase.CreateAsset(particleMaterial,Root+"/Wisps.mat");
                }
                var mote=new GameObject("Sparse magical wisps");mote.transform.SetParent(heading,false);mote.transform.localPosition=new Vector3(-.1f,.28f,0);
                var ps=mote.AddComponent<ParticleSystem>();ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                var main=ps.main;main.loop=true;main.duration=4;main.startLifetime=new ParticleSystem.MinMaxCurve(1.2f,2f);main.startSpeed=.025f;main.startSize=new ParticleSystem.MinMaxCurve(.035f,.09f);main.startColor=new Color(.45f,.7f,1f,.85f);main.maxParticles=16;main.simulationSpace=ParticleSystemSimulationSpace.Local;
                var emission=ps.emission;emission.rateOverTime=3.5f;
                var shape=ps.shape;shape.shapeType=ParticleSystemShapeType.Box;shape.scale=new Vector3(2.4f,.08f,.25f);
                var velocity=ps.velocityOverLifetime;velocity.enabled=true;velocity.space=ParticleSystemSimulationSpace.Local;velocity.y=.16f;velocity.x=.1f;
                var colors=ps.colorOverLifetime;colors.enabled=true;var gradient=new Gradient();gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(1,.2f),new GradientAlphaKey(0,1)});colors.color=gradient;
                ps.GetComponent<ParticleSystemRenderer>().sharedMaterial=particleMaterial;ps.GetComponent<ParticleSystemRenderer>().sortingOrder=1;
                var sign=root.AddComponent<MagicalWayfindingSign>();sign.Configure(heading,System.Array.Empty<TMP_Text>());
                PrefabUtility.SaveAsPrefabAsset(root,PrefabPath);
            }
            finally {UnityEngine.Object.DestroyImmediate(root);}
            AssetDatabase.SaveAssets();
            Validate();
            Capture();
            File.WriteAllText(Output+"/complete.txt",DateTime.Now.ToString("O")+"\nR4 prefab built; five heading cases, two extruded glyph groups, no facing labels and particle checks passed. Native detail preview captured.\n");
            Debug.Log("[DarkFantasy] Built R4 magical sign with physical glyphs inside bounded cloud; heading checks passed.");
        }
        static void Validate()
        {
            foreach(var direction in new[]{Vector3.right,Vector3.left,Vector3.forward,Vector3.back,new Vector3(2,9,-3)})
            {
                if(!MagicalWayfindingSign.TryResolveHeading(Vector3.zero,direction,out var q))throw new Exception("Missing heading");
                var flat=direction;flat.y=0;
                if(Vector3.Dot(q*Vector3.right,flat.normalized)<.9999f)throw new Exception("Wrong arrow direction");
            }
            if(MagicalWayfindingSign.TryResolveHeading(Vector3.zero,Vector3.up,out _))throw new Exception("Coincident horizontal target should preserve rotation");
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if(prefab.GetComponentsInChildren<MagicalGlyphLabel>().Length!=2 || prefab.GetComponentsInChildren<MagicalSignLabelFacing>().Length!=0 || prefab.GetComponentsInChildren<ParticleSystem>().Length!=1)throw new Exception("Incomplete prefab");
        }
        [MenuItem("Dark Fantasy/Wayfinding/Capture Magical Sign")]
        public static void Capture() => MagicalSignR4Review.Stills("after");
    }
}
