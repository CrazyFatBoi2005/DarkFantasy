using System.IO;
using System.Reflection;
using AsciiRenderer;
using DarkFantasy.Rendering;
using DarkFantasy.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DarkFantasy.EditorTests
{
    public class FogRenderTests
    {
        [Test]
        public void OwnDepthFogPreservesNearEffectsAcrossBackgroundsAndOccludesBehindWalls()
        {
            if(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null) Assert.Ignore("Requires graphics device.");
            FogSetup.Install();
            var root=new GameObject("Fog rendering regression");
            Material wallMaterial=null,particleMaterial=null,lineMaterial=null;
            RenderTexture target=null;Texture2D pixels=null;GameObject ascii=null;
            var oldActive=RenderTexture.active;
            FullScreenPassRendererFeature asciiFeature=null;
            try
            {
                var cameraGO=new GameObject("Fog camera",typeof(Camera));cameraGO.transform.SetParent(root.transform);
                var camera=cameraGO.GetComponent<Camera>();camera.enabled=false;camera.transform.position=new Vector3(8000,8000,8000);
                camera.nearClipPlane=.05f;camera.farClipPlane=80;camera.fieldOfView=65;
                camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.black;
                camera.GetUniversalAdditionalCameraData().requiresDepthTexture=true;
                camera.GetUniversalAdditionalCameraData().renderPostProcessing=true;
                target=new RenderTexture(960,540,24,RenderTextureFormat.ARGB32);target.Create();camera.targetTexture=target;
                pixels=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
                ascii=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(AsciiRendererPrefab.PrefabPath));
                var controller=ascii.GetComponent<AsciiRuntimeController>();controller.Settings.fixedCanvas=false;controller.Apply();
                var fog=ascii.GetComponent<FogController>();Assert.That(fog,Is.Not.Null);
                typeof(FogController).GetField("targetCamera",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(fog,camera);
                fog.Background=FogState.Default;
                wallMaterial=new Material(Shader.Find("Universal Render Pipeline/Unlit"));wallMaterial.SetColor("_BaseColor",new Color(.01f,.01f,.01f));
                var wall=GameObject.CreatePrimitive(PrimitiveType.Cube);wall.transform.SetParent(root.transform);
                wall.transform.position=camera.transform.position+new Vector3(-2.8f,0,8);wall.transform.localScale=new Vector3(5,12,.2f);
                wall.GetComponent<Renderer>().sharedMaterial=wallMaterial;
                particleMaterial=new Material(Shader.Find("DarkFantasy/Fog Ember"));particleMaterial.SetColor("_BaseColor",new Color(.35f,.08f,.01f,1));
                var left=Quad(root.transform,camera,new Vector3(-1.2f,.6f,4),.35f,particleMaterial);
                var right=Quad(root.transform,camera,new Vector3(1.2f,.6f,4),.35f,particleMaterial);
                left.SetActive(false);right.SetActive(false);
                // Keep the common ASCII pass bypassed only for the radiometric own-depth comparison.
                controller.enabled=false;
                asciiFeature=(FullScreenPassRendererFeature)new SerializedObject(controller).FindProperty("rendererFeature").objectReferenceValue;
                asciiFeature.SetActive(false);
                Shader.SetGlobalVector("_DFColdFogParams",Vector4.zero);
                var baseline=Capture(camera,target,pixels,"backgrounds");
                left.SetActive(true);right.SetActive(true);
                var particles=Capture(camera,target,pixels,"particles-own-depth");
                float a=DeltaAt(camera,left.transform.position,baseline,particles,target);
                float b=DeltaAt(camera,right.transform.position,baseline,particles,target);
                Assert.That(a,Is.GreaterThan(5),"Near particles must remain visible over a wall.");
                Assert.That(b,Is.GreaterThan(5),"Near particles must remain visible over empty fog.");
                Assert.That(a/b,Is.InRange(.75f,1.25f),"Particle attenuation must not follow background depth.");
                left.SetActive(false);right.SetActive(false);
                lineMaterial=new Material(Shader.Find("DarkFantasy/ThrowPreview"));
                var near=Line(root.transform,camera,1.2f,-.28f,lineMaterial);
                var far=Line(root.transform,camera,24f,.28f,lineMaterial);
                near.enabled=false;far.enabled=false;var noLines=Capture(camera,target,pixels,"trajectory-background");
                near.enabled=true;far.enabled=true;var lines=Capture(camera,target,pixels,"trajectory-fog");
                float nearSignal=GreenDelta(camera,near.GetPosition(0)*.5f+near.GetPosition(1)*.5f,noLines,lines,target);
                float farSignal=GreenDelta(camera,far.GetPosition(0)*.5f+far.GetPosition(1)*.5f,noLines,lines,target);
                Assert.That(nearSignal,Is.GreaterThan(30),"Launch end must stay clear with fog enabled.");
                Assert.That(farSignal,Is.LessThan(nearSignal*.3f),"Very distant trajectory must attenuate.");
                controller.enabled=true;controller.Apply();asciiFeature.SetActive(true);
                near.enabled=false;far.enabled=false;
                var asciiBackground=Capture(camera,target,pixels,"common-ascii-background");
                left.SetActive(true);right.SetActive(true);near.enabled=true;far.enabled=true;
                var asciiEffects=Capture(camera,target,pixels,"common-ascii-fog");
                float asciiWall=DeltaAt(camera,left.transform.position,asciiBackground,asciiEffects,target);
                float asciiSky=DeltaAt(camera,right.transform.position,asciiBackground,asciiEffects,target);
                Assert.That(asciiWall,Is.GreaterThan(5));Assert.That(asciiSky,Is.GreaterThan(5));
                Assert.That(asciiWall/asciiSky,Is.InRange(.5f,2f),"Final ASCII must preserve both nearby particles.");
                float asciiNear=GreenDelta(camera,(near.GetPosition(0)+near.GetPosition(1))*.5f,asciiBackground,asciiEffects,target);
                float asciiFar=GreenDelta(camera,(far.GetPosition(0)+far.GetPosition(1))*.5f,asciiBackground,asciiEffects,target);
                Assert.That(asciiNear,Is.GreaterThan(30));Assert.That(asciiFar,Is.LessThan(asciiNear*.3f));
                Debug.Log($"[DarkFantasy] Final ASCII fog signals particles={asciiWall:F2}/{asciiSky:F2}, trajectory={asciiNear:F2}/{asciiFar:F2}");
                Assert.That(ShaderUtil.ShaderHasError(particleMaterial.shader),Is.False);
                Assert.That(ShaderUtil.ShaderHasError(lineMaterial.shader),Is.False);
                Assert.That(ShaderUtil.ShaderHasError(Shader.Find("Hidden/DarkFantasy/WorldFog")),Is.False);
                Debug.Log($"[DarkFantasy] Fog regression particle signals wall={a:F2},sky={b:F2}; trajectory near={nearSignal:F2},far={farSignal:F2}");
                // A real opaque occluder must still hide both kinds of effect.
                wall.transform.position=camera.transform.position+Vector3.forward*.4f;wall.transform.localScale=new Vector3(10,10,.1f);
                var blocked=Capture(camera,target,pixels,"effects-occluded");
                near.enabled=false;far.enabled=false;left.SetActive(false);right.SetActive(false);
                var blockedWithoutEffects=Capture(camera,target,pixels,"occluder-only");
                CollectionAssert.AreEqual(blockedWithoutEffects,blocked,"Fog must not allow trajectories through walls.");
                fog.enabled=false;FogController.ApplyForCamera(camera,true);
                Assert.That(Shader.GetGlobalFloat("_DFWorldFogActive"),Is.Zero);
            }
            finally
            {
                RenderTexture.active=oldActive;if(asciiFeature!=null)asciiFeature.SetActive(true);if(ascii!=null) Object.DestroyImmediate(ascii);Object.DestroyImmediate(root);
                foreach(var m in new[]{wallMaterial,particleMaterial,lineMaterial}) if(m!=null) Object.DestroyImmediate(m);
                if(target!=null) {target.Release();Object.DestroyImmediate(target);}if(pixels!=null)Object.DestroyImmediate(pixels);
            }
        }
        private static GameObject Quad(Transform root,Camera camera,Vector3 offset,float size,Material material)
        {
            var quad=GameObject.CreatePrimitive(PrimitiveType.Quad);quad.transform.SetParent(root);
            quad.transform.position=camera.transform.position+offset;quad.transform.localScale=Vector3.one*size;
            quad.GetComponent<Renderer>().sharedMaterial=material;return quad;
        }
        private static LineRenderer Line(Transform root,Camera camera,float depth,float screenY,Material material)
        {
            var go=new GameObject("Trajectory "+depth,typeof(LineRenderer));go.transform.SetParent(root);
            var line=go.GetComponent<LineRenderer>();line.sharedMaterial=material;line.useWorldSpace=true;line.generateLightingData=true;
            line.positionCount=2;line.widthMultiplier=depth*.018f;line.startColor=line.endColor=new Color(.2f,.9f,.12f);
            line.SetPositions(new[]{camera.ViewportToWorldPoint(new Vector3(.56f,.5f+screenY,depth)),camera.ViewportToWorldPoint(new Vector3(.85f,.5f+screenY,depth))});return line;
        }
        private static Color32[] Capture(Camera camera,RenderTexture target,Texture2D pixels,string name)
        {
            FogController.ApplyForCamera(camera,true);
            UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=target});
            RenderTexture.active=target;pixels.ReadPixels(new Rect(0,0,target.width,target.height),0,0);pixels.Apply();
            Directory.CreateDirectory("output/route-fog");File.WriteAllBytes("output/route-fog/"+name+".png",pixels.EncodeToPNG());return pixels.GetPixels32();
        }
        private static float DeltaAt(Camera camera,Vector3 p,Color32[] before,Color32[] after,RenderTexture rt)
        {
            var uv=camera.WorldToViewportPoint(p);int x=Mathf.RoundToInt(uv.x*rt.width),y=Mathf.RoundToInt(uv.y*rt.height);
            float sum=0;for(int dy=-2;dy<=2;dy++)for(int dx=-2;dx<=2;dx++){int i=(y+dy)*rt.width+x+dx;sum+=(Mathf.GammaToLinearSpace(after[i].r/255f)-Mathf.GammaToLinearSpace(before[i].r/255f))*255f;}return sum/25;
        }
        private static float GreenDelta(Camera camera,Vector3 p,Color32[] before,Color32[] after,RenderTexture rt)
        {
            var uv=camera.WorldToViewportPoint(p);int x=Mathf.RoundToInt(uv.x*rt.width),y=Mathf.RoundToInt(uv.y*rt.height);
            float sum=0;for(int dy=-1;dy<=1;dy++)for(int dx=-2;dx<=2;dx++){int i=(y+dy)*rt.width+x+dx;sum+=after[i].g-before[i].g;}return sum/15;
        }
    }
}
