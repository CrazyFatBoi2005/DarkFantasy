using System.Reflection;
using DarkFantasy.Rendering;
using NUnit.Framework;
using UnityEngine;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTests
{
    public class FogRouteTests
    {
        private GameObject root;
        [SetUp] public void SetUp() => root=new GameObject("Fog route test");
        [TearDown] public void TearDown() => Object.DestroyImmediate(root);
        private FogRoute Route(Vector3[] points,int priority=0)
        {
            var go=new GameObject("Route");go.transform.SetParent(root.transform);var route=go.AddComponent<FogRoute>();
            Set(route,"points",points);Set(route,"priority",priority);Set(route,"corridorRadius",1f);
            Set(route,"from",new FogState(.1f,Color.blue,2,20,0));Set(route,"to",new FogState(.9f,Color.gray,1,8,8));
            Set(route,"transition",AnimationCurve.Linear(0,0,1,1));route.Invalidate();return route;
        }
        private static void Set(object obj,string name,object value) => obj.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).SetValue(obj,value);
        [Test] public void CurvedElevatedPathUsesArcLengthAndReverses()
        {
            var route=Route(new[]{Vector3.zero,new Vector3(0,4,10),new Vector3(10,8,10)});
            Assert.That(route.Length,Is.GreaterThan(Vector3.Distance(Vector3.zero,new Vector3(10,8,10))));
            Assert.That(route.Project(new Vector3(0,4,10),0,false,out float middle,out _),Is.True);
            Assert.That(middle,Is.InRange(.4f,.6f));
            var observer=new FogObserver();observer.Resolve(Vector3.zero,FogState.Default);
            Assert.That(observer.Resolve(new Vector3(10,8,10),FogState.Default).Density,Is.EqualTo(.9f).Within(.001));
            Assert.That(observer.Resolve(Vector3.zero,FogState.Default).Density,Is.EqualTo(.1f).Within(.001));
        }
        [Test] public void OffRouteFreezesAndEachObserverKeepsOwnProgress()
        {
            Route(new[]{Vector3.zero,Vector3.forward*10});var a=new FogObserver();var b=new FogObserver();
            float density=a.Resolve(Vector3.forward*4,FogState.Default).Density;
            b.Resolve(Vector3.forward*9,FogState.Default);
            Assert.That(a.Resolve(new Vector3(40,0,9),FogState.Default).Density,Is.EqualTo(density));
            Assert.That(b.Progress,Is.GreaterThan(a.Progress));
            Assert.That(a.Resolve(Vector3.forward*2,FogState.Default).Density,Is.LessThan(density));
        }
        [Test] public void HighestPriorityWinsAndDisableReturnsToBackground()
        {
            var low=Route(new[]{Vector3.zero,Vector3.forward*10},1);
            var high=Route(new[]{Vector3.zero,Vector3.forward*10},5);var observer=new FogObserver();
            observer.Resolve(Vector3.forward*5,FogState.Default);Assert.That(observer.Route,Is.SameAs(high));
            high.enabled=false;observer.Resolve(Vector3.forward*5,FogState.Default);Assert.That(observer.Route,Is.SameAs(low));
            low.enabled=false;Assert.That(observer.Resolve(Vector3.right*40,FogState.Default).Density,Is.EqualTo(FogState.Default.Density));
        }
        [Test] public void EndpointsClampAndDuplicatePointsRemainFinite()
        {
            var route=Route(new[]{Vector3.zero,Vector3.zero,Vector3.forward*10});
            route.Project(Vector3.back*.5f,0,false,out float start,out _);Assert.That(start,Is.EqualTo(0));
            route.Project(Vector3.forward*10.5f,1,true,out float end,out _);Assert.That(end,Is.EqualTo(1));
            Assert.That(route.Evaluate(-1).Density,Is.EqualTo(.1f));Assert.That(route.Evaluate(2).Density,Is.EqualTo(.9f));
        }
        [Test] public void EqualPriorityKeepsCurrentRoute()
        {
            var a=Route(new[]{Vector3.zero,Vector3.forward*10});var observer=new FogObserver();
            observer.Resolve(Vector3.forward*5,FogState.Default);
            Route(new[]{Vector3.zero,Vector3.forward*10});observer.Resolve(Vector3.forward*6,FogState.Default);
            Assert.That(observer.Route,Is.SameAs(a));
        }
        [Test] public void FogAttenuationIsClearNearAndMonotonicWithDistance()
        {
            var state=FogState.Default;float last=-1;
            for(int i=0;i<=30;i++) {float fog=FogState.Attenuation(i,state);Assert.That(fog,Is.GreaterThanOrEqualTo(last));last=fog;}
            Assert.That(FogState.Attenuation(.45f,state),Is.Zero);
            Assert.That(FogState.Attenuation(100,state),Is.EqualTo(state.Density));
        }
        [Test] public void SelfCrossingKeepsTheFollowedBranch()
        {
            Route(new[]{new Vector3(-5,0,-5),new Vector3(5,0,5),new Vector3(-5,0,5),new Vector3(5,0,-5)});
            var observer=new FogObserver();observer.Resolve(new Vector3(-.2f,0,-.2f),FogState.Default);
            float before=observer.Progress;observer.Resolve(new Vector3(.2f,0,-.2f),FogState.Default);
            Assert.That(Mathf.Abs(observer.Progress-before),Is.LessThan(.08f));
        }
        [Test] public void CameraStateIsIndependentAndDisabledControllerSuppressesLegacyFog()
        {
            Route(new[]{Vector3.zero,Vector3.forward*10});
            var go=new GameObject("Fog controller",typeof(FogController));go.transform.SetParent(root.transform);
            var controller=go.GetComponent<FogController>();
            var a=new GameObject("Camera A",typeof(Camera));a.transform.SetParent(root.transform);a.transform.position=Vector3.forward;
            var b=new GameObject("Camera B",typeof(Camera));b.transform.SetParent(root.transform);b.transform.position=Vector3.forward*9;
            FogController.ApplyForCamera(a.GetComponent<Camera>(),true);float densityA=Shader.GetGlobalVector("_DFWorldFogParams").x;
            FogController.ApplyForCamera(b.GetComponent<Camera>(),true);float densityB=Shader.GetGlobalVector("_DFWorldFogParams").x;
            Assert.That(densityB,Is.GreaterThan(densityA));
            FogController.ApplyForCamera(a.GetComponent<Camera>(),true);
            Assert.That(Shader.GetGlobalVector("_DFWorldFogParams").x,Is.EqualTo(densityA));
            controller.enabled=false;FogController.ApplyForCamera(a.GetComponent<Camera>(),true);
            Assert.That(Shader.GetGlobalFloat("_DFWorldFogActive"),Is.Zero);
            Assert.That(AsciiRenderer.AsciiRuntimeController.FogManagedExternally,Is.True);
            controller.enabled=true;a.GetComponent<Camera>().cullingMask=0;
            FogController.ApplyForCamera(a.GetComponent<Camera>(),true);
            Assert.That(Shader.GetGlobalFloat("_DFWorldFogActive"),Is.Zero,"Presentation/UI cameras bypass fog.");
        }
        [Test] public void CorridorEdgeRemainsInsideWhileTracking()
        {
            var route=Route(new[]{Vector3.zero,Vector3.forward*10});
            Set(route,"corridorRadius",.1f);
            Assert.That(route.Project(new Vector3(.09f,0,5.07f),.5f,true,out _,out float distance),Is.True,
                "Continuity must not choose an outside endpoint over an inside projection.");
            Assert.That(distance,Is.LessThanOrEqualTo(.1f));
        }
        [Test] public void PreviewSceneRouteDoesNotInfluenceGameplay()
        {
            var scene=EditorSceneManager.NewPreviewScene();
            try
            {
                var go=new GameObject("Prefab route preview");SceneManager.MoveGameObjectToScene(go,scene);
                go.AddComponent<FogRoute>();var observer=new FogObserver();
                observer.Resolve(Vector3.forward*5,FogState.Default);
                Assert.That(observer.Route,Is.Null,"Editing a prefab must not register a gameplay fog route.");
            }
            finally {EditorSceneManager.ClosePreviewScene(scene);}
        }
        [Test] public void PreviewSceneControllerCannotReplaceGameplayController()
        {
            var go=new GameObject("World fog",typeof(FogController));go.transform.SetParent(root.transform);
            go.GetComponent<FogController>().Background=new FogState(.2f,Color.gray,2,14,8);
            var cameraGO=new GameObject("World camera",typeof(Camera));cameraGO.transform.SetParent(root.transform);
            var scene=EditorSceneManager.NewPreviewScene();
            try
            {
                var preview=new GameObject("Prefab controller preview");SceneManager.MoveGameObjectToScene(preview,scene);
                preview.AddComponent<FogController>().Background=new FogState(.9f,Color.gray,2,14,8);
                FogController.ApplyForCamera(cameraGO.GetComponent<Camera>(),true);
                Assert.That(Shader.GetGlobalVector("_DFWorldFogParams").x,Is.EqualTo(.2f).Within(.001),
                    "Prefab editing must leave world-camera fog ownership intact.");
            }
            finally {EditorSceneManager.ClosePreviewScene(scene);}
        }
        [Test] public void NonFiniteStateIsValidated()
        {
            var state=new FogState(float.NaN,new Color(float.NaN,2,-1),float.PositiveInfinity,-5,float.NaN);
            Assert.That(state.EndDistance,Is.GreaterThan(state.StartDistance));Assert.That(state.Density,Is.InRange(0,1));
            Assert.That(state.Color.r,Is.EqualTo(.28f));
        }
    }
}
