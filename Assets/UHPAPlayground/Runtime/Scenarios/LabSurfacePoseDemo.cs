using System;
using System.Linq;
using UHPA.Anatomy;
using UHPA.Body;
using UHPA.Locomotion;
using UnityEngine;
namespace UHPA.Playground
{
    /// <summary>Disposable static per-foot surface clinic. Does not drive locomotion or change source fixtures.</summary>
    public sealed class LabSurfacePoseDemo:MonoBehaviour
    {
        [SerializeField] private DamageRiskMatrix fixtures;
        private Vector3 origin;
        private int body,variant=4;
        private readonly string[] variants={"Ровно","Левая выше","Левая ниже","Разные уклоны","Высота + уклон"};
        private GameObject actor,owned;
        private Material material;
        private LabPhysicsSupportQuery query;
        private HumanoidLocomotionDriver driver;
        private RigBinding rig;
        private HumanoidMotionInput input;
        private Camera observer,first,previous;
        private bool previousEnabled,failed;
        private string status="Выбери тело и поверхность, затем нажми «Поставить».";
        public string LastFailure{get;private set;}
        public bool Running=>driver!=null&&!failed;
        public Transform Actor=>actor==null?null:actor.transform;
        public int StepCount=>driver==null?0:driver.TotalSteps;
        public LocomotionResult LastResult{get;private set;}
        public void Configure(DamageRiskMatrix source,Vector3? spawn=null){fixtures=source;if(spawn.HasValue)origin=spawn.Value;}
        public void Select(int selectedBody,int selectedVariant){body=Mathf.Clamp(selectedBody,0,2);variant=Mathf.Clamp(selectedVariant,0,4);}
        public void StartRun()
        {
            StopRun();if(!Application.isPlaying||fixtures==null)return;
            try
            {
                var fixture=fixtures.Fixtures[body];actor=Instantiate(fixture.Prefab,origin,Quaternion.identity);actor.name="UHPA disposable surface pose";actor.transform.SetParent(transform,true);
                foreach(var animator in actor.GetComponentsInChildren<Animator>(true))animator.enabled=false;
                if(!RigBinder.TryBind(actor.transform.Find("Visual"),fixture.Profile,out rig,out var validation))throw new InvalidOperationException("Fixture binding failed.");
                var m=HumanoidMeasurements.Capture(rig);var root=new Pose(rig.Root.position,rig.Root.rotation);
                owned=new GameObject("UHPA owned surface patches and views");owned.transform.SetParent(transform,true);material=new Material(Shader.Find("Universal Render Pipeline/Lit"));material.SetColor("_BaseColor",new Color(.24f,.38f,.43f));
                float height=variant==1?.05f:variant==2?-.05f:variant==4?.04f:0;float angle=variant==3?5:variant==4?8:0;
                var left=root.position+root.rotation*m.LeftLeg.ContactReference+Vector3.up*height*m.MinimumLegReach;var right=root.position+root.rotation*m.RightLeg.ContactReference;
                var ln=Quaternion.AngleAxis(angle,root.rotation*Vector3.forward)*Vector3.up;var rn=Quaternion.AngleAxis(-angle,root.rotation*Vector3.forward)*Vector3.up;
                float width=Vector3.ProjectOnPlane(left-right,Vector3.up).magnitude*.8f;
                Patch(left,ln,width,m.MinimumLegReach,"Левая опора");Patch(right,rn,width,m.MinimumLegReach,"Правая опора");
                UnityEngine.Physics.SyncTransforms();query=new LabPhysicsSupportQuery(actor.transform);
                input=new HumanoidMotionInput(root,Vector3.zero,0,new Pose(origin,Quaternion.identity),Vector3.up,new BodyState(LimbAvailability.All,HandMask.None,0));
                driver=new HumanoidLocomotionDriver(rig,GaitSettings.Neutral,input,fixtures.Limits.Capture(),query,null,new SurfaceContactPolicy(15,.15f));
                failed=false;LastFailure=null;Tick(.02f);if(failed)return;
                Bounds bounds;UHPA.Diagnostics.RigGeometry.TryMeasureWorldBounds(actor.transform,out bounds);float size=Mathf.Max(rig.Height,bounds.size.y);
                previous=Camera.main;if(previous!=null){previousEnabled=previous.enabled;previous.enabled=false;}
                observer=View("UHPA surface observer",new Rect(0,0,.5f,.72f));first=View("UHPA surface first person",new Rect(.5f,0,.5f,.72f));
                var focus=actor.transform.position+Vector3.up*size*.4f;observer.transform.position=focus+new Vector3(-1,.25f,1.6f)*size;observer.transform.LookAt(focus);
                var head=fixture.Profile.Bones.First(b=>b.Role==BoneRole.Head);float radius=head.PhysicsRadius*rig[BoneRole.Head].lossyScale.x;
                first.transform.SetPositionAndRotation(rig[BoneRole.Head].TransformPoint(head.PhysicsCenter)+root.rotation*Vector3.forward*radius*1.1f,root.rotation);
                status="Статическая поза: отдельные опоры стоп. Высота до 5% длины ноги, уклон до 8°. Это ещё не ходьба по лестнице.";
            }
            catch(Exception e){StopRun();LastFailure=e.Message;status="Ошибка: "+e.Message;}
        }
        private void Patch(Vector3 point,Vector3 normal,float width,float reach,string label)
        {
            var patch=GameObject.CreatePrimitive(PrimitiveType.Cube);patch.name=label;patch.transform.SetParent(owned.transform);
            patch.transform.SetPositionAndRotation(point-normal*reach*.075f,Quaternion.FromToRotation(Vector3.up,normal));patch.transform.localScale=new Vector3(width,reach*.15f,reach*1.2f);patch.GetComponent<Renderer>().sharedMaterial=material;
        }
        private Camera View(string label,Rect rect)
        {var camera=new GameObject(label).AddComponent<Camera>();camera.transform.SetParent(owned.transform);camera.rect=rect;camera.depth=10;camera.fieldOfView=55;camera.nearClipPlane=rig.Height*.01f;camera.farClipPlane=50;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.055f,.065f,.085f);return camera;}
        public void Tick(float dt)
        {
            if(!Running)return;LastResult=driver.Step(input,dt);
            if(LastResult.Failed){failed=true;LastFailure=LastResult.Reason;status="Остановлено: "+LastFailure;}
        }
        private void FixedUpdate(){Tick(Time.fixedDeltaTime);}
        public void StopRun()
        {
            driver?.Dispose();driver=null;query?.Dispose();query=null;
            if(previous!=null)previous.enabled=previousEnabled;
            if(actor!=null){actor.SetActive(false);Destroy(actor);}if(owned!=null){owned.SetActive(false);Destroy(owned);}if(material!=null)Destroy(material);
            actor=owned=null;rig=null;material=null;observer=first=previous=null;
        }
        private void OnDisable(){StopRun();}
        private void OnGUI()
        {
            GUILayout.BeginArea(new Rect(12,8,Screen.width-24,200),GUI.skin.box);GUILayout.Label("UHPA · ОПОРЫ СТОП · статическая клиника");
            if(fixtures!=null)body=GUILayout.Toolbar(body,fixtures.Fixtures.Select(f=>f.Name).ToArray());variant=GUILayout.Toolbar(variant,variants);
            GUILayout.BeginHorizontal();if(GUILayout.Button("Поставить / повторить"))StartRun();if(GUILayout.Button("Убрать тело"))StopRun();GUILayout.EndHorizontal();
            GUILayout.Label(status);GUILayout.Label("Слева: поза и опоры · справа: независимый взгляд · шагов "+StepCount);
            GUILayout.Label("Ошибка длины "+LastResult.MaxSegmentError.ToString("F5")+" · контакта "+LastResult.MaxContactError.ToString("F5")+" · опоры "+LastResult.MaxSupportPenetration.ToString("F5"));GUILayout.EndArea();
        }
    }
}
