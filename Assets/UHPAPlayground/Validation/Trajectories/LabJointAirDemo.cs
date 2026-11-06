using System;
using UHPA.Trajectories;
using UnityEngine;
namespace UHPA.Playground
{
    /// <summary>Owned isolated visualization of one declared joint program, not a gait or a replacement gameplay controller.</summary>
    public sealed class LabJointAirDemo:MonoBehaviour
    {
        [SerializeField,Tooltip("Three laboratory bodies and their candidate anatomy profiles.")]private DamageRiskMatrix fixtures;
        [SerializeField,Tooltip("Scene observer; never attaches to animated head bones.")]private Camera observer;
        [SerializeField,Tooltip("Maximum conservative inflation of an interval cover before refinement, in metres. This is not a contact tolerance.")]private float maximumInflation=.06f;
        public bool HasOwnedResources=>calibration!=null||query!=null||obstacle!=null||covers!=null;
        private LabJointAirCalibration calibration;private LabBoxClearanceQuery query;private GameObject obstacle;private Material lineMaterial;
        private JointAirCover[] covers;private float elapsed;private bool running,blocked;private int selected;private string status="Choose a body and a scenario.";
        public JointAirResult Result{get;private set;}public string Status=>status;
        public void Configure(DamageRiskMatrix matrix,Camera camera){fixtures=matrix;observer=camera;}
        public void StartRun(int body,bool withObstacle)
        {
            Clear();selected=body;blocked=withObstacle;
            try
            {
                if(fixtures==null||body<0||body>=fixtures.Fixtures.Count)throw new InvalidOperationException("Choose an available body.");
                calibration=LabJointAirCalibration.Create(fixtures.Fixtures[body],Vector3.up*2);query=new LabBoxClearanceQuery(calibration.Actor.transform,64,1<<31);
                if(withObstacle)
                {
                    calibration.Preview(.5f);Vector3 point;
                    try{if(!TrySelectedPoint(calibration.Capture,out point))throw new InvalidOperationException("Selected foot has no vertices.");}finally{calibration.Restore();}
                    obstacle=GameObject.CreatePrimitive(PrimitiveType.Cube);obstacle.name="Owned thin obstacle at actual mid-program foot vertex";obstacle.layer=31;obstacle.transform.position=point;obstacle.transform.localScale=new Vector3(.008f,.08f,.08f);
                }
                UnityEngine.Physics.SyncTransforms();Result=JointAirPlanner.Plan(calibration,query,new JointAirPolicy(128,.0005f,maximumInflation));
                var displayed=Result.Plan;int count=displayed==null?16:displayed.Count;covers=new JointAirCover[count];
                for(int i=0;i<count;i++){if(displayed!=null)covers[i]=displayed[i];else{var failure=calibration.GetCover(i/(float)count,(i+1)/(float)count,.0005f,out covers[i]);if(failure!=JointAirFailure.None)throw new InvalidOperationException(failure.ToString());}}
                calibration.Capture.TryMeasure(out var foot,out _);if(observer!=null){var target=foot.Pose.position+Vector3.up*.25f;observer.transform.position=target+new Vector3(-1.1f,.7f,-1.5f)*Mathf.Max(.6f,calibration.Anatomy.Height*.5f);observer.transform.LookAt(target);}
                status=Result.Succeeded?"Путь подтверждён свободным для выбранной стопы.":"Путь НЕ подтверждён: "+Result.Failure+". Это не утверждение о столкновении всего тела.";elapsed=0;running=true;
            }
            catch(Exception e){Clear();status="Проверка остановлена: "+e.Message;}
        }
        public static bool TrySelectedPoint(SkinnedFootVolumeCapture capture,out Vector3 point)
        {
            point=default;if(capture==null)return false;
            for(int source=0;source<capture.SourceCount;source++)
            {
                var region=capture.GetSelection(source);if(region.VertexCount==0)continue;var skin=capture.GetSource(source);if(skin==null)return false;var baked=new Mesh();
                try{skin.BakeMesh(baked,true);point=skin.transform.TransformPoint(baked.vertices[region.VertexIndices[0]]);return true;}finally{DestroyImmediate(baked);}
            }
            return false;
        }
        private void Update(){if(!running||calibration==null)return;elapsed+=Time.unscaledDeltaTime;calibration.Preview(Mathf.Clamp01(elapsed/4));if(elapsed>=4)running=false;}
        private void OnGUI()
        {
            GUILayout.BeginArea(new Rect(12,12,Mathf.Min(Screen.width-24,1050),175),GUI.skin.box);GUILayout.Label("UHPA · ПУТЬ СТОПЫ В ВОЗДУХЕ · отдельная программа суставов, не походка");
            GUILayout.BeginHorizontal();if(fixtures!=null)for(int i=0;i<fixtures.Fixtures.Count;i++)if(GUILayout.Button(fixtures.Fixtures[i].Name))StartRun(i,blocked);GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();if(GUILayout.Button("Свободный воздух"))StartRun(selected,false);if(GUILayout.Button("Тонкое препятствие"))StartRun(selected,true);if(GUILayout.Button("Повторить"))StartRun(selected,blocked);GUILayout.EndHorizontal();
            GUILayout.Label(status);GUILayout.Label("Зелёные рамки: проверенные интервалы. Оранжевые: иллюстрация, путь не разрешён. Фаза "+Mathf.Clamp01(elapsed/4).ToString("F2"));GUILayout.Label("Подготовок: "+Result.Prepared+" · физических запросов: "+Result.Queries+" · camera остаётся неподвижной. После 4 секунд движение остановится.");GUILayout.EndArea();
        }
        private void OnRenderObject()
        {
            if(covers==null)return;if(lineMaterial==null){var shader=Shader.Find("Hidden/Internal-Colored");if(shader==null)return;lineMaterial=new Material(shader){hideFlags=HideFlags.HideAndDontSave};lineMaterial.SetInt("_ZWrite",0);lineMaterial.SetInt("_Cull",0);lineMaterial.SetInt("_ZTest",(int)UnityEngine.Rendering.CompareFunction.Always);}
            lineMaterial.SetPass(0);GL.PushMatrix();GL.MultMatrix(Matrix4x4.identity);GL.Begin(GL.LINES);GL.Color(Result.Succeeded?new Color(.2f,1,.3f,.6f):new Color(1,.65f,.12f,.6f));
            for(int i=0;i<covers.Length;i++)if(covers[i].IsValid){var s=covers[i].Sweep;for(int corner=0;corner<8;corner++)for(int axis=0;axis<3;axis++)if((corner&(1<<axis))==0){GL.Vertex(Corner(s,corner));GL.Vertex(Corner(s,corner|(1<<axis)));}}
            GL.End();GL.PopMatrix();
        }
        private static Vector3 Corner(BoxSweep s,int bits)=>s.StartCenter+s.Orientation*Vector3.Scale(s.HalfExtents,new Vector3((bits&1)==0?-1:1,(bits&2)==0?-1:1,(bits&4)==0?-1:1));
        private void Clear(){running=false;covers=null;Result=default;if(query!=null)query.Dispose();query=null;if(calibration!=null)calibration.Dispose();calibration=null;if(obstacle!=null)DestroyImmediate(obstacle);obstacle=null;}
        private void OnDisable(){Clear();if(lineMaterial!=null)DestroyImmediate(lineMaterial);lineMaterial=null;}
    }
}
