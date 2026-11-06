using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace UHPA.Playground.Tests
{
    public sealed class HealthySceneSafetyTests
    {
        [Test]
        public void OpeningExistingLabDoesNotCloseADirtyInactiveAdditiveScene()
        {
            var previous=SceneManager.GetActiveScene();
            const string folder="Assets/UHPAPlayground/Tests/Generated";
            if(!UnityEditor.AssetDatabase.IsValidFolder(folder))UnityEditor.AssetDatabase.CreateFolder("Assets/UHPAPlayground/Tests","Generated");
            if(string.IsNullOrEmpty(previous.path))EditorSceneManager.SaveScene(previous,UnityEditor.AssetDatabase.GenerateUniqueAssetPath(folder+"/HealthyRunnerContext.unity"));
            var clean=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
            string cleanPath=UnityEditor.AssetDatabase.GenerateUniqueAssetPath(folder+"/HealthyCleanFixture.unity");
            EditorSceneManager.SaveScene(clean,cleanPath);
            var dirty=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
            try
            {
                var marker=new GameObject("Owned unsaved safety marker");SceneManager.MoveGameObjectToScene(marker,dirty);EditorSceneManager.MarkSceneDirty(dirty);SceneManager.SetActiveScene(clean);
                var type=AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType("UHPA.Playground.Editor.LabHealthySceneSetup")).First(t=>t!=null);
                var exception=Assert.Throws<TargetInvocationException>(()=>type.GetMethod("Open").Invoke(null,null));
                Assert.That(exception.InnerException,Is.TypeOf<InvalidOperationException>());
                Assert.That(dirty.isLoaded&&dirty.isDirty,Is.True);Assert.That(marker!=null,Is.True);Assert.That(SceneManager.GetActiveScene(),Is.EqualTo(clean));
            }
            finally{EditorSceneManager.CloseScene(dirty,true);EditorSceneManager.CloseScene(clean,true);SceneManager.SetActiveScene(previous);UnityEditor.AssetDatabase.DeleteAsset(cleanPath);}
        }
    }
}
