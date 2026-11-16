using NUnit.Framework;
using UnityEngine;
using DarkFantasy.VFX;
namespace DarkFantasy.EditorTests
{
 public class HeadBindingThreadTests
 {
  GameObject root;Material material;HeadBindingThreads effect;
  [SetUp] public void Setup(){root=new GameObject("Thread test");material=new Material(Shader.Find("DarkFantasy/Head Binding Threads"));effect=new HeadBindingThreads(root.transform,material);}
  [TearDown] public void Cleanup(){Object.DestroyImmediate(root);Object.DestroyImmediate(material);}
  void Step(bool attached,bool nearby,float t,Vector3 target){effect.Update(Vector3.zero,target,attached,nearby,t,Color.cyan,1,new Bounds(target+Vector3.up*.1f,Vector3.one*.1f),0);}
  [Test]
  public void SkullThreadsFadeOutAndRecoverFromTheCurrentOpacity()
  {
   float Fade(float opacity, bool active, float seconds) =>
    DarkFantasy.Skeleton.SkeletonPartView.StepPullOpacity(opacity, active, seconds);

   float halfway = Fade(1f, false, .09f);
   Assert.That(halfway, Is.EqualTo(.5f).Within(.001f));
   Assert.That(Fade(1f, false, .2f), Is.Zero);
   Assert.That(Fade(halfway, true, .01f), Is.InRange(.51f, .99f));
   Assert.That(Fade(halfway, true, .045f), Is.EqualTo(1f));
  }

  [Test]
  public void SkullThreadTurnCrossesAngleWrapWithoutSnappingAndIsFrameRateIndependent()
  {
   float Turn(float start, float target, float seconds) =>
    DarkFantasy.Skeleton.SkeletonPartView.EasePullYaw(start, target, seconds);

   float first = Turn(170f, -170f, .016f);
   Assert.That(first, Is.InRange(170.01f, 189.99f));
   Assert.That(Turn(first, -170f, .016f), Is.EqualTo(Turn(170f, -170f, .032f)).Within(.001f));
   Assert.That(Turn(0f, 180f, .016f), Is.InRange(.01f, 179.99f));
  }

  [Test]
  public void SkullWindupClosesQuicklyAndClampsAtEitherEnd()
  {
   Assert.That(DarkFantasy.Skeleton.SkeletonPartView.WindupCompression(-1f), Is.Zero);
   Assert.That(DarkFantasy.Skeleton.SkeletonPartView.WindupCompression(.5f), Is.GreaterThan(.8f));
   Assert.That(DarkFantasy.Skeleton.SkeletonPartView.WindupCompression(2f), Is.EqualTo(1f));
  }

  [Test] public void DetachmentTracksMovingSkullImmediately(){Step(true,true,0,Vector3.up*.3f);for(int i=1;i<=20;i++){Vector3 target=Vector3.right*i*.15f;Step(false,true,i*.1f,target);Assert.AreEqual(HeadBindingPhase.Reaching,effect.Phase);foreach(var line in root.GetComponentsInChildren<LineRenderer>())if(line.enabled)Assert.Less(Vector3.Distance(line.GetPosition(line.positionCount-1),target),.015f);}}
  [Test] public void MissingTargetLeavesNoPersistentLines(){Step(true,true,0,Vector3.up);Step(false,false,.1f,Vector3.right*4);Step(false,false,2,Vector3.right*4);Assert.AreEqual(HeadBindingPhase.Dormant,effect.Phase);foreach(var line in root.GetComponentsInChildren<LineRenderer>())Assert.IsFalse(line.enabled);}
  [Test] public void ReachingConnectsToTargetWithoutChangingAssemblyState(){Step(false,true,1,Vector3.right);foreach(var line in root.GetComponentsInChildren<LineRenderer>()){if(!line.enabled)continue;var end=line.GetPosition(line.positionCount-1);Assert.That(end.x,Is.InRange(.99f,1.01f));Assert.Less(Mathf.Abs(end.z),.06f);}Assert.AreEqual(HeadBindingPhase.Reaching,effect.Phase);}
  [Test] public void ReattachmentKeepsConnection(){Step(true,true,0,Vector3.up);Step(false,true,.1f,Vector3.right);Step(true,true,.2f,Vector3.up*.3f);Assert.AreEqual(HeadBindingPhase.Attached,effect.Phase);foreach(var line in root.GetComponentsInChildren<LineRenderer>())Assert.Less(Vector3.Distance(line.GetPosition(line.positionCount-1),Vector3.up*.3f),.015f);}
  [Test] public void DistanceFadesStrandsIndividuallyAndRestoresThem(){int previous=24;for(int step=0;step<=30;step++){Step(false,true,step,Vector3.right*(.3f+step*.1f));int count=0;foreach(var line in root.GetComponentsInChildren<LineRenderer>())if(line.enabled)count++;Assert.LessOrEqual(count,previous);previous=count;}Assert.AreEqual(6,previous);Step(true,true,40,Vector3.up*.3f);foreach(var line in root.GetComponentsInChildren<LineRenderer>())Assert.IsTrue(line.enabled);for(int k=0;k<24;k++){float old=1;for(int i=0;i<=100;i++){float v=HeadBindingThreads.StrandVisibility(k,i*.01f);Assert.LessOrEqual(v,old);Assert.Less(old-v,.07f);old=v;}}}
  [Test] public void TwentyFourThreadsRetainFinerStrands(){var lines=root.GetComponentsInChildren<LineRenderer>();Assert.AreEqual(24,lines.Length);for(int i=6;i<12;i++)Assert.Less(lines[i].widthMultiplier,lines[i-6].widthMultiplier*.6f);}
  [Test] public void AnchorUsesCraniumSurfaceNotJawBounds(){
   var skull=GameObject.CreatePrimitive(PrimitiveType.Cube);skull.transform.SetParent(root.transform,false);
   var jaw=GameObject.CreatePrimitive(PrimitiveType.Cube);jaw.transform.SetParent(skull.transform,false);jaw.transform.localPosition=Vector3.down*2;
   var anchor=SkullBindingAnchor.ResolveLocal(skull.GetComponent<Renderer>(),Vector3.down*3,Vector3.back);
   Assert.That(anchor.y,Is.InRange(-.5f,-.45f));
   Assert.Greater(anchor.y,jaw.transform.localPosition.y+1);
  }
  [Test] public void SurfaceAnchorWorksOnRotatedScaledSkull(){
   var skull=GameObject.CreatePrimitive(PrimitiveType.Cube);skull.transform.SetParent(root.transform,false);
   skull.transform.SetPositionAndRotation(new Vector3(2,3,4),Quaternion.Euler(25,60,10));skull.transform.localScale=new Vector3(1.7f,.7f,1.2f);
   var anchor=SkullBindingAnchor.ResolveLocal(skull.GetComponent<Renderer>(),skull.transform.TransformPoint(Vector3.down*3),skull.transform.TransformDirection(Vector3.back));
   float outer=Mathf.Max(Mathf.Abs(anchor.x),Mathf.Abs(anchor.y),Mathf.Abs(anchor.z));
   Assert.That(outer,Is.InRange(.46f,.501f),"Attachment must land just inside transformed mesh surface, not in world-space bounds or empty centre");
  }

  [Test] public void MotesRenderAlongBindingAndHideWithIt(){Step(true,true,1,Vector3.up*.3f);var ps=root.GetComponentInChildren<ParticleSystem>();Assert.IsNotNull(ps);Assert.AreEqual(48,ps.particleCount);Assert.IsTrue(ps.GetComponent<ParticleSystemRenderer>().enabled);effect.Hide();Assert.IsFalse(ps.GetComponent<ParticleSystemRenderer>().enabled);}
  [Test] public void StrandsPreserveSelectedHue(){Step(true,true,1,Vector3.up*.3f);var block=new MaterialPropertyBlock();foreach(var line in root.GetComponentsInChildren<LineRenderer>()){line.GetPropertyBlock(block);Assert.AreEqual(Color.cyan,block.GetColor("_Tint"));}}
  [Test] public void GradientSpansBlackSelectedColorAndWhite(){Color tint=new Color(.15f,.4f,.9f);Assert.AreEqual(Color.black,HeadBindingThreads.GradientColor(tint,0,0));Assert.AreEqual(tint,HeadBindingThreads.GradientColor(tint,1,0));Assert.AreEqual(Color.white,HeadBindingThreads.GradientColor(tint,.3f,1));Assert.AreEqual(Color.Lerp(Color.black,tint,.5f),HeadBindingThreads.GradientColor(tint,.5f,0));}

  [Test] public void DistanceResponseIsContinuousAndKeepsMinimumSpread(){float previous=0;for(int i=0;i<=60;i++){float d=i*.1f;float value=HeadBindingThreads.DistanceSpread(d,.012f,.22f);Assert.That(value,Is.InRange(.012f,.22f));Assert.GreaterOrEqual(value,previous);Assert.Less(value-previous,.02f);previous=value;}Assert.AreEqual(.012f,HeadBindingThreads.DistanceSpread(0,.012f,.22f));}
  [Test] public void FarTargetStaysConnectedButWidensAndFragments(){Step(false,true,1,Vector3.right*.35f);float near=effect.Spread;Step(false,true,2,Vector3.right*4);Assert.IsTrue(effect.IsVisible);Assert.AreEqual(HeadBindingPhase.Reaching,effect.Phase);Assert.Greater(effect.Spread,near*5);Assert.AreEqual(1,effect.Scatter);foreach(var line in root.GetComponentsInChildren<LineRenderer>())if(line.enabled)Assert.Less(Vector3.Distance(line.GetPosition(line.positionCount-1),Vector3.right*4),.015f);}
  [Test] public void InvalidSpreadRangeStillHonorsMinimum(){Assert.AreEqual(.05f,HeadBindingThreads.DistanceSpread(10,.05f,.01f));}

 }
}
