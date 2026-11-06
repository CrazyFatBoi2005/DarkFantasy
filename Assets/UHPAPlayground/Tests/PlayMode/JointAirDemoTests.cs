using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
namespace UHPA.Playground.Tests
{
    public sealed class JointAirDemoTests
    {
        private GameObject owned;
        [UnityTearDown]public IEnumerator Cleanup(){if(owned!=null){owned.SetActive(false);Object.DestroyImmediate(owned);}yield return null;}
        [UnityTest]public IEnumerator ThreeBodyButtonsAndBothScenariosHaveConsistentResultsAndCleanup()
        {
            var matrix=UnityEditor.AssetDatabase.LoadAssetAtPath<DamageRiskMatrix>("Assets/UHPAPlayground/Data/Scenarios/DamageRiskMatrix.asset");owned=new GameObject("Owned joint air demo UI test");var demo=owned.AddComponent<LabJointAirDemo>();demo.Configure(matrix,null);
            for(int body=0;body<3;body++)
            {
                demo.StartRun(body,false);Assert.That(demo.Result.Succeeded,Is.True,body+" "+demo.Status);demo.StartRun(body,true);Assert.That(demo.Result.Succeeded,Is.False,body+" "+demo.Status);Assert.That(demo.Result.Failure,Is.EqualTo(UHPA.Trajectories.JointAirFailure.SubdivisionBudget),body+" "+demo.Status);
            }
            demo.StartRun(-1,false);Assert.That(demo.Result.Succeeded,Is.False);Assert.That(demo.Status,Does.StartWith("Проверка остановлена:"));Assert.That(demo.HasOwnedResources,Is.False);
            JsonUtility.FromJsonOverwrite("{\"maximumInflation\":0}",demo);demo.StartRun(0,true);Assert.That(demo.Result.Succeeded,Is.False);Assert.That(demo.HasOwnedResources,Is.False,"Failure after actor, query and obstacle creation must release owned state");yield return null;
        }
    }
}
