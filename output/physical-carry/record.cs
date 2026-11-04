var p=GameObject.Find("Player");
var hands=p.GetComponent<DarkFantasy.Items.ItemHands>();
if(hands.Held!=null)hands.Place();
var lamp=GameObject.Find("RingLantern_Fitting").GetComponent<DarkFantasy.Items.HeldItem>();
typeof(DarkFantasy.Items.ItemHands).GetMethod("Adopt",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).Invoke(hands,new object[]{lamp});
var mover=p.GetComponent<DarkFantasy.Locomotion.PlayerZombieMover>();
mover.Autopilot=true;mover.HideDebugOverlay();
typeof(DarkFantasy.Locomotion.PlayerZombieMover).GetField("pitch",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).SetValue(mover,75f);
var cc=p.GetComponent<CharacterController>();cc.enabled=false;p.transform.SetPositionAndRotation(new Vector3(-5,.03f,-15),Quaternion.identity);cc.enabled=true;
var eye=hands.OwnerViewCamera;
var thirdObject=new GameObject("Physical carry comparison camera");
var third=thirdObject.AddComponent<Camera>();third.CopyFrom(eye);third.enabled=false;third.fieldOfView=52f;
var hide=p.GetComponent<DarkFantasy.Locomotion.HeadSelfHide>();
var head=hide.HeadBone;
foreach(var skin in p.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.forceMatrixRecalculationPerRender=true;
var rt=new RenderTexture(960,540,24);rt.Create();
var tex=new Texture2D(960,540,TextureFormat.RGB24,false);
var animator=p.GetComponentInChildren<Animator>();
var upper=animator.GetBoneTransform(HumanBodyBones.RightUpperArm);var lower=animator.GetBoneTransform(HumanBodyBones.RightLowerArm);var hand=animator.GetBoneTransform(HumanBodyBones.RightHand);
float upperLength=Vector3.Distance(upper.position,lower.position),lowerLength=Vector3.Distance(lower.position,hand.position);
float maxContact=0,maxStretch=0,maxTilt=0;
int frame=-24;bool busy=false;int oldCapture=Time.captureFramerate;Time.captureFramerate=24;
System.Action<Camera,string> capture=(camera,path)=>{
DarkFantasy.Rendering.FogController.ApplyForCamera(camera,true);
UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(camera,new UnityEngine.Rendering.Universal.UniversalRenderPipeline.SingleCameraRequest{destination=rt});
var previous=RenderTexture.active;RenderTexture.active=rt;
tex.ReadPixels(new Rect(0,0,960,540),0,0);tex.Apply();RenderTexture.active=previous;
System.IO.File.WriteAllBytes(path,tex.EncodeToPNG());
};
System.Action<UnityEngine.Rendering.ScriptableRenderContext,Camera[]> callback=null;
callback=(context,cameras)=>{
if(busy)return;busy=true;
try{
float t=frame/24f;
mover.AutoMove=t>=1&&t<4?Vector2.up:(t>=6&&t<7.5f?new Vector2(-.6f,.5f):Vector2.zero);
mover.AutoTurn=t>=3&&t<4?.28f:(t>=5&&t<6?-.35f:0f);
if(frame>=0){
maxContact=Mathf.Max(maxContact,Vector3.Distance(lamp.Grip.position,hands.RightSocket.position));
maxStretch=Mathf.Max(maxStretch,Mathf.Abs(Vector3.Distance(upper.position,lower.position)-upperLength),Mathf.Abs(Vector3.Distance(lower.position,hand.position)-lowerLength));
maxTilt=Mathf.Max(maxTilt,Vector3.Angle(lamp.transform.up,Vector3.up));
capture(eye,"output/physical-carry/frames/first_"+frame.ToString("D4")+".png");
third.transform.position=p.transform.position+p.transform.right*1.8f+p.transform.forward*.8f+Vector3.up*1.05f;
third.transform.LookAt(p.transform.position+Vector3.up*.78f);
var hiddenScale=head.localScale;
try{head.localScale=hide.VisibleHeadScale;capture(third,"output/physical-carry/frames/third_"+frame.ToString("D4")+".png");}
finally{head.localScale=hiddenScale;}
}
frame++;
if(frame>=216){
UnityEngine.Rendering.RenderPipelineManager.endFrameRendering-=callback;Time.captureFramerate=oldCapture;
mover.AutoMove=Vector2.zero;mover.AutoTurn=0;mover.Autopilot=false;
rt.Release();UnityEngine.Object.Destroy(rt);UnityEngine.Object.Destroy(tex);UnityEngine.Object.Destroy(thirdObject);
System.IO.File.WriteAllText("output/physical-carry/metrics.txt","frames=216 fps=24 grip_error_m="+maxContact+" bone_length_error_m="+maxStretch+" item_tilt_degrees="+maxTilt);
Debug.Log("[PhysicalCarryComparison] Complete");
}
}catch(System.Exception e){UnityEngine.Rendering.RenderPipelineManager.endFrameRendering-=callback;Time.captureFramerate=oldCapture;mover.Autopilot=false;Debug.LogException(e);}finally{busy=false;}
};
UnityEngine.Rendering.RenderPipelineManager.endFrameRendering+=callback;
return "Recording synchronized real first/third-person cameras";
