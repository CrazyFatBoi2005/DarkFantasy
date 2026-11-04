using System; using System.IO; using System.Text; using DarkFantasy.Locomotion; using UnityEngine;
public static class Probe {
 public static void Run(){ var report=new StringBuilder();
 foreach(float factor in new[]{.98f,1.1f}) foreach(float cadence in new[]{2.6f,4.5f}) foreach(float wrong in new[]{0f,1f}){
 var m=new RigMetrics{Height=1.7000002f,LegLength=.4932438f,Thigh=.2190022f,Shin=.1519703f,StanceWidth=.2481138f,AnkleHeight=.1030890f,HipToJointDrop=.04211092f,RootToSole=0f,ArmLength=.3661543f,HeadSize=.7223409f,TorsoLength=.4868135f};
 float stride=m.Scaled(factor),dt=1f/60f,speed=m.Scaled(.7f)*cadence,distance=speed*dt;
 var p=new FootPlanner{ContinuousSwing=true,PlantBias=.14f/stride,CrossMargin=stride*(factor<1f?.2f:.15f)};Vector3 ground=Vector3.zero;
 p.Reset(ground,Vector3.forward,Vector3.up,StridePhase.StepInterval(stride),m);
 FootTarget.GroundProbe floor=(Vector3 from,float max,out Vector3 point,out Vector3 normal)=>{point=new Vector3(from.x,0,from.z);normal=Vector3.up;return from.y>=0&&from.y<=max;};
 float previous=p.AuthoredGaitPhase,maxJump=0;int jumps=0,stalls=0;var rows=new StringBuilder("frame,phase,delta,step,accum,leftSwing,rightSwing\n");
 for(int i=0;i<1200;i++){ground+=Vector3.forward*distance;p.Step(dt,true,ground,Vector3.forward,Vector3.forward*speed,Vector3.up,distance,0,stride,m.Scaled(.12f),.7f,.6f,55,.5f,1,.4f,m.Scaled(.12f),m,Wrongness.Evaluate(wrong),floor);
 float phase=p.AuthoredGaitPhase,delta=Mathf.DeltaAngle(previous*360,phase*360)/360f; if(i>60){maxJump=Mathf.Max(maxJump,Mathf.Abs(delta));if(Mathf.Abs(delta)>.12f)jumps++;if(Mathf.Abs(delta)<.00001f)stalls++;} rows.AppendLine($"{i},{phase:F6},{delta:F6},{p.StepIndex},{p.StrideAccum:F5},{p.Left.Swinging},{p.Right.Swinging}"); previous=phase; }
 string name=$"stride{factor}_cadence{cadence}_wrong{wrong}";File.WriteAllText(name+".csv",rows.ToString());report.AppendLine($"{name}: max phase jump={maxJump:F4}cycles, >.12 jumps={jumps}, stalled frames={stalls}/1139"); }
 File.WriteAllText("result.txt",report.ToString());Debug.Log("PHASE_REVIEW_COMPLETE");}
}