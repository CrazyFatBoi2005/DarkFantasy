using System.Collections;
using System.Linq;
using DarkFantasy.Cadence;
using DarkFantasy.EditorTools;
using DarkFantasy.Feedback;
using DarkFantasy.Frank;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace DarkFantasy.EditorTests
{
    public sealed class FrankLabPlayTests
    {
        [UnityTest, Timeout(600000)]
        public IEnumerator FrankWalksStepsShakesTheCameraHuntsAndHoldsEightFps()
        {
            EditorSceneManager.OpenScene(FrankCharacterBuilder.LabScenePath);
            LogAssert.ignoreFailingMessages = true;
            yield return new EnterPlayMode();
            Assert.IsTrue(Application.isPlaying);
            Time.captureFramerate = 60;
            try
            {
                FrankCharacter frank = null;
                for (int i = 0; i < 120 && frank == null; i++) { yield return null; frank = Object.FindFirstObjectByType<FrankCharacter>(); }
                Assert.IsNotNull(frank);
                int start = Time.frameCount;
                float maxTrauma = 0f;
                while (Time.frameCount < start + 360)
                {
                    yield return null;
                    foreach (var r in Object.FindObjectsByType<CameraShakeReceiver>(FindObjectsSortMode.None)) maxTrauma = Mathf.Max(maxTrauma, r.Trauma);
                }
                Assert.AreEqual(FrankCharacter.WalkState, frank.CurrentState, "walking while moved");
                Assert.Greater(frank.Steps, 4, "steps land while he walks (6 s)");
                Assert.Greater(maxTrauma, 0f, "a step shakes the nearby player's camera");
                Assert.IsNotNull(frank.GetComponentInParent<PoseCadenceHold>() ?? frank.GetComponent<PoseCadenceHold>(), "Frank's poses are held at 8 fps");
                Assert.IsFalse(frank.Hunting);

                frank.ForceHunt = true;
                int steps = frank.Steps; start = Time.frameCount;
                while (Time.frameCount < start + 240) yield return null;
                Assert.IsTrue(frank.Hunting);
                Assert.Greater(frank.HuntWeight, .99f, "the hunt pose blends in fully");
                Assert.Greater(frank.Steps, steps, "steps continue while hunting");
                Debug.Log($"[FrankLab] steps={frank.Steps} speed={frank.Speed:0.00} trauma={maxTrauma:0.00} anim={frank.GetComponent<Animator>().speed:0.00}");
            }
            finally { Time.captureFramerate = 0; }
            yield return new ExitPlayMode();
        }
    }
}
