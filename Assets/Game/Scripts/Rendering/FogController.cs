using System.Collections.Generic;
using DarkFantasy.Rendering;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DarkFantasy.Rendering
{
    [ExecuteAlways, DisallowMultipleComponent, AddComponentMenu("Dark Fantasy/Rendering/Fog Controller")]
    public sealed class FogController : MonoBehaviour
    {
        [Header("Background fog")]
        [SerializeField] private FogState background = FogState.Default;
        [SerializeField, Tooltip("Outdoor atmospheric scattering for this controller only; leaves shared renderer material unchanged.")] private bool exteriorLighting;
        public bool ExteriorLighting { get => exteriorLighting; set => exteriorLighting=value; }
        [Header("View and smoothing")]
        [SerializeField, Min(0f), Tooltip("Seconds to smooth route handoffs and sudden movement. Zero follows position immediately.")] private float smoothingTime = .2f;
        [SerializeField, Tooltip("Optional camera restriction. Empty applies independently to every gameplay camera.")] private Camera targetCamera;
        [SerializeField, Tooltip("Optional player position for the selected camera. Empty uses each camera position.")] private Transform observer;
        private sealed class View
        {
            public readonly FogObserver Observer = new();
            public FogState State;
            public bool Initialized;
            public int Frame = -1;
        }
        private readonly Dictionary<Camera,View> views = new();
        private static readonly Dictionary<Camera, CameraViewLease> cameraViews = new();
        private sealed class CameraViewLease : System.IDisposable
        {
            public readonly Camera Camera, Observer;
            public CameraViewLease(Camera camera, Camera observer) { Camera=camera;Observer=observer; }
            public void Dispose()
            {
                if(!ReferenceEquals(Camera,null) && cameraViews.TryGetValue(Camera,out var current) && ReferenceEquals(current,this))
                    cameraViews.Remove(Camera);
            }
        }
        public static System.IDisposable RegisterCameraView(Camera camera,Camera observer)
        {
            if(camera==null || observer==null) throw new System.ArgumentNullException();
            if(cameraViews.ContainsKey(camera)) throw new System.InvalidOperationException("Camera already has a fog observer.");
            var lease=new CameraViewLease(camera,observer);cameraViews.Add(camera,lease);return lease;
        }
        private static FogController owner;
        private static readonly List<FogController> controllers = new();
        public FogState Background { get => background; set { background=value; background.Validate(); } }
        public static bool Managed => owner != null;
        public bool TryGetState(Camera camera,out FogState state)
        {
            if(camera!=null && views.TryGetValue(camera,out var view) && view.Initialized) {state=view.State;return true;}
            state=background;return false;
        }
        public static bool ApplyForCamera(Camera camera, bool allowOffscreen = false)
        {
            if(owner==null) return false;
            owner.Apply(camera,allowOffscreen); return true;
        }
        private void Awake()
        {
            Register();
        }
        private void OnEnable()
        {
            Register();
        }
        private void Register()
        {
            if(!gameObject.scene.IsValid()) return;
#if UNITY_EDITOR
            // Prefab editing must never take ownership of gameplay-camera globals.
            if(UnityEditor.SceneManagement.EditorSceneManager.IsPreviewScene(gameObject.scene)) return;
#endif
            if(!controllers.Contains(this)) controllers.Add(this);
            owner=controllers[controllers.Count-1];
            RenderPipelineManager.beginCameraRendering-=BeginCamera;
            RenderPipelineManager.beginCameraRendering+=BeginCamera;
        }
        private void BeginCamera(ScriptableRenderContext context,Camera camera) { if(owner==this) Apply(camera,false); }
        private void Apply(Camera camera,bool allowOffscreen)
        {
            Camera viewCamera=camera;
            if(camera!=null && cameraViews.TryGetValue(camera,out var proxy) && proxy.Observer!=null)
            { viewCamera=proxy.Observer;allowOffscreen=true; }
            bool use=isActiveAndEnabled && camera!=null && camera.cameraType==CameraType.Game &&
                (allowOffscreen || targetCamera==viewCamera || GameplayView.IsGameplayView(camera)) &&
                camera.cullingMask!=0 && (targetCamera==null || viewCamera==targetCamera) &&
                camera.GetUniversalAdditionalCameraData().renderType==CameraRenderType.Base;
            FogState state=background;
            if(use)
            {
                if(!views.TryGetValue(viewCamera,out var view)) { view=new View();views.Add(viewCamera,view); }
                if(view.Frame!=Time.frameCount || !Application.isPlaying)
                {
                    var desired=view.Observer.Resolve(targetCamera==viewCamera && observer!=null ? observer.position : viewCamera.transform.position,background);
                    float t=!view.Initialized || smoothingTime<=0f || !Application.isPlaying ? 1f : 1f-Mathf.Exp(-Time.unscaledDeltaTime/smoothingTime);
                    view.State=FogState.Blend(view.State,desired,t);view.Initialized=true;view.Frame=Time.frameCount;
                }
                state=view.State;
            }
            Shader.SetGlobalFloat("_DFWorldFogExterior",use && exteriorLighting?1f:0f);
            Shader.SetGlobalFloat("_DFWorldFogActive",use?1f:0f);
            Shader.SetGlobalVector("_DFWorldFogParams",new Vector4(use?state.Density:0f,state.StartDistance,state.EndDistance,state.Softness));
            // Globals do not receive Material.SetColor's color-space handling.
            Shader.SetGlobalColor("_DFWorldFogColor",QualitySettings.activeColorSpace==ColorSpace.Linear?state.Color.linear:state.Color);
        }
        private void OnDisable()
        {
            if(owner!=this) return;
            // Stay subscribed while disabled so every following camera explicitly gets zero fog.
            Shader.SetGlobalFloat("_DFWorldFogExterior",0f);Shader.SetGlobalFloat("_DFWorldFogActive",0f);
            Shader.SetGlobalVector("_DFWorldFogParams",Vector4.zero);views.Clear();
        }
        private void OnDestroy()
        {
            RenderPipelineManager.beginCameraRendering-=BeginCamera;
            controllers.Remove(this);
            if(owner!=this) return;
            owner=controllers.Count>0 ? controllers[controllers.Count-1] : null;
            Shader.SetGlobalFloat("_DFWorldFogExterior",0f);Shader.SetGlobalFloat("_DFWorldFogActive",0f);Shader.SetGlobalVector("_DFWorldFogParams",Vector4.zero);
        }
        private void OnValidate() { background.Validate(); smoothingTime=Mathf.Max(0f,smoothingTime); }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void RestoreSceneControllers()
        {
            foreach(var controller in FindObjectsByType<FogController>(FindObjectsInactive.Include))
                if(controller.gameObject.activeInHierarchy)
                {
                    controller.Register();
                    RenderPipelineManager.beginCameraRendering-=controller.BeginCamera;
                    RenderPipelineManager.beginCameraRendering+=controller.BeginCamera;
                }
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { owner=null;controllers.Clear();cameraViews.Clear();
            Shader.SetGlobalFloat("_DFWorldFogExterior",0f);Shader.SetGlobalFloat("_DFWorldFogActive",0f);Shader.SetGlobalVector("_DFWorldFogParams",Vector4.zero); }
    }
}
