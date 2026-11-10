using System.Collections.Generic;
using UnityEngine;
using DarkFantasy.Items;
using DarkFantasy.Skeleton;
using DarkFantasy.EventFocus;
namespace DarkFantasy
{
    [DefaultExecutionOrder(700),DisallowMultipleComponent]
    public sealed class ArtifactAimFeedback : MonoBehaviour
    {
        [SerializeField] private Material feedbackMaterial;
        [SerializeField] private Color activationColor=new Color32(241,230,204,255);
        [SerializeField,Range(.5f,2)] private float outlinePixels=1;
        [SerializeField,Range(0,1)] private float activationFill=.32f;
        private ItemHands hands;private ArtifactTarget actor;private Camera view;
        private readonly Dictionary<SkinnedMeshRenderer,Mesh> baked=new Dictionary<SkinnedMeshRenderer,Mesh>();
        private readonly HashSet<Renderer> renderers=new HashSet<Renderer>();
        private readonly List<ArtifactTarget> visible=new List<ArtifactTarget>();
        private MaterialPropertyBlock properties;
        private Material fillMaterial;
        private ItemHandCursor dot;
        private ArtifactTarget aimed;
        private double nextScan;
        private NetworkArtifact previous;
        public bool CanActivate => aimed;
        public Color ActivationColor {get=>activationColor;set=>activationColor=value;}
        void Awake(){hands=GetComponent<ItemHands>();actor=GetComponent<ArtifactTarget>();properties=new MaterialPropertyBlock();if(feedbackMaterial){fillMaterial=new Material(feedbackMaterial){hideFlags=HideFlags.HideAndDontSave};fillMaterial.SetFloat("_Cull",2);}}
        void LateUpdate()
        {
            aimed=null;
            view=hands?hands.OwnerViewCamera:null;
            if(!hands||!hands.enabled||!view||!view.isActiveAndEnabled||!DarkFantasy.Rendering.GameplayView.IsGameplayView(view)||Cursor.lockState!=CursorLockMode.Locked||Time.timeScale<=0||PlayerActionLocks.Blocks(this))return;
            var item=hands.Held?hands.Held.GetComponent<NetworkArtifact>():null;
            if(!item||!item.PreviewReady(ArtifactUseMode.Primary,transform)||!feedbackMaterial)return;
            var settings=item.GetComponent<ArtifactDeliverySettings>();var rules=settings?settings.Targeting(ArtifactUseMode.Primary):new ArtifactTargeting();
            if(rules.Mode!=ArtifactTargetMode.Aim)return;
            Vector3 origin=view.transform.position;
            var selection=ArtifactTargetResolver.Resolve(actor,origin,view.transform.forward,origin+view.transform.forward*rules.Range,rules);
            if(selection.Accepted&&selection.Targets.Count>0&&ArtifactPreviewRules.CanTarget(item.Definition,actor,selection.Targets[0],rules,origin))aimed=selection.Targets[0];
            if(Time.unscaledTimeAsDouble>=nextScan||previous!=item)
            {visible.Clear();visible.AddRange(FindObjectsByType<ArtifactTarget>(FindObjectsSortMode.None));nextScan=Time.unscaledTimeAsDouble+.2;previous=item;}
            foreach(var target in visible)
            {
                if(!target||!ArtifactPreviewRules.CanTarget(item.Definition,actor,target,rules,origin))continue;
                Collect(target);bool active=target==aimed;properties.SetColor("_Color",active?activationColor:Color.white);properties.SetFloat("_Width",outlinePixels);properties.SetFloat("_Fill",active?activationFill:0);
                foreach(var r in renderers)Draw(r,active);
            }
        }
        void Collect(ArtifactTarget target)
        {
            renderers.Clear();foreach(var r in target.GetComponentsInChildren<Renderer>())renderers.Add(r);
            var body=target.GetComponent<SkeletonBody>();if(body&&body.World)foreach(var part in body.World.Parts)
                if(part&&part.Location==PartLocation.Installed&&part.Target==body.BodyId)foreach(var r in part.GetComponentsInChildren<Renderer>())renderers.Add(r);
        }
        void Draw(Renderer r,bool active)
        {
            if(!r||!r.enabled||r.forceRenderingOff||!r.gameObject.activeInHierarchy||(view.cullingMask&(1<<r.gameObject.layer))==0)return;
            Mesh mesh=null;Matrix4x4 matrix=r.localToWorldMatrix;
            if(r is SkinnedMeshRenderer skin){if(!baked.TryGetValue(skin,out mesh)){mesh=new Mesh{name="Artifact preview skin",hideFlags=HideFlags.HideAndDontSave};baked[skin]=mesh;}skin.BakeMesh(mesh,true);}
            else {var filter=r.GetComponent<MeshFilter>();if(filter)mesh=filter.sharedMesh;}
            if(!mesh)return;
            properties.SetColor("_Color",active?activationColor:Color.white);properties.SetFloat("_Width",outlinePixels);
            for(int sub=0;sub<mesh.subMeshCount;sub++)Graphics.DrawMesh(mesh,matrix,feedbackMaterial,r.gameObject.layer,view,sub,properties,UnityEngine.Rendering.ShadowCastingMode.Off,false,null,UnityEngine.Rendering.LightProbeUsage.Off);
            if(active&&fillMaterial){var color=activationColor;color.a=activationFill;properties.SetColor("_Color",color);properties.SetFloat("_Width",0);for(int sub=0;sub<mesh.subMeshCount;sub++)Graphics.DrawMesh(mesh,matrix,fillMaterial,r.gameObject.layer,view,sub,properties,UnityEngine.Rendering.ShadowCastingMode.Off,false,null,UnityEngine.Rendering.LightProbeUsage.Off);}
        }
        void OnGUI()
        {
            if(!aimed||!view||Event.current.type!=EventType.Repaint)return;
            if(dot==null)dot=new ItemHandCursor();dot.Draw(view.pixelRect);
        }
        void OnDisable(){aimed=null;visible.Clear();}
        void OnDestroy(){dot?.Dispose();if(fillMaterial)Destroy(fillMaterial);foreach(var mesh in baked.Values)if(mesh)Destroy(mesh);baked.Clear();}
    }
}
