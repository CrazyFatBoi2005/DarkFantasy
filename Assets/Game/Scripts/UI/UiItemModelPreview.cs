using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;

namespace DarkFantasy.UI
{
    /// <summary>Visual meshes only: browsing never creates equipment, physics or networking behaviours.</summary>
    public sealed class UiItemModelPreview : IDisposable
    {
        private GameObject root, model;
        private Camera camera;
        private RenderTexture texture;
        private readonly List<Mesh> baked=new List<Mesh>();
        private GameObject source;
        private float yaw=-18, pitch=8, zoom=1;
        private Bounds bounds;
        public Texture Texture=>texture;
        public void Set(GameObject value)
        {
            if(source==value)return;
            Dispose();source=value;yaw=-18;pitch=8;zoom=1;
            if(value==null)return;
            root=new GameObject("Shop preview — visual meshes only"){hideFlags=HideFlags.DontSave};
            model=new GameObject("Model"){layer=31};model.transform.SetParent(root.transform,false);
            model.transform.localScale=value.transform.lossyScale;
            EquipmentItemPreviewCache.CopyVisuals(value.transform,model.transform,baked);
            var renderers=model.GetComponentsInChildren<MeshRenderer>();
            if(renderers.Length==0){Dispose();return;}
            bounds=renderers[0].bounds;foreach(var r in renderers)bounds.Encapsulate(r.bounds);
            camera=new GameObject("Shop preview camera").AddComponent<Camera>();camera.transform.SetParent(root.transform,false);
            camera.enabled=false;camera.cameraType=CameraType.Preview;camera.cullingMask=1<<31;
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.clear;
            camera.orthographic=true;camera.aspect=1;camera.nearClipPlane=.01f;camera.farClipPlane=Mathf.Max(10,bounds.size.magnitude*10);
            camera.allowHDR=false;camera.allowMSAA=false;camera.useOcclusionCulling=false;
            var extra=camera.GetUniversalAdditionalCameraData();extra.renderPostProcessing=false;extra.renderShadows=false;
            Light(new Vector3(35,-35,0),2);Light(new Vector3(-20,145,0),.8f);
            texture=new RenderTexture(80,80,24,RenderTextureFormat.ARGB32){name="Shop item model",hideFlags=HideFlags.DontSave,filterMode=FilterMode.Point};texture.Create();
            Render();
        }
        public void Rotate(Vector2 delta){yaw-=delta.x*.35f;pitch=Mathf.Clamp(pitch+delta.y*.25f,-70,70);Render();}
        public void Zoom(float delta){zoom=Mathf.Clamp(zoom*Mathf.Exp(delta*.001f),.65f,2.2f);Render();}
        public void Reset(){yaw=-18;pitch=8;zoom=1;Render();}
        private void Render()
        {
            if(camera==null||texture==null)return;
            root.SetActive(true);
            var rotation=Quaternion.Euler(pitch,yaw,0);
            camera.orthographicSize=Mathf.Max(.01f,bounds.extents.magnitude)*1.12f/zoom;
            camera.transform.SetPositionAndRotation(bounds.center-rotation*Vector3.forward*Mathf.Max(2,bounds.size.magnitude*3),rotation);
            try
            {
                if(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset)
                    UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=texture});
                else{camera.targetTexture=texture;camera.Render();}
            }
            finally{root.SetActive(false);}
        }
        private void Light(Vector3 euler,float intensity)
        {
            var light=new GameObject("Preview light").AddComponent<Light>();light.transform.SetParent(root.transform,false);
            light.transform.rotation=Quaternion.Euler(euler);light.type=LightType.Directional;light.intensity=intensity;
            light.cullingMask=1<<31;light.shadows=LightShadows.None;
        }
        public void Dispose()
        {
            if(root!=null){root.SetActive(false);Destroy(root);}root=null;model=null;camera=null;source=null;
            if(texture!=null){texture.Release();Destroy(texture);}texture=null;
            foreach(var mesh in baked)Destroy(mesh);baked.Clear();
        }
        private static void Destroy(Object value){if(value==null)return;if(Application.isPlaying)Object.Destroy(value);else Object.DestroyImmediate(value);}
    }
}
