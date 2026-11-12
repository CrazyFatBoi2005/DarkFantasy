using System;
using System.Linq;
using System.Reflection;
using DarkFantasy.Dialogue;
using DarkFantasy.EventFocus;
using NUnit.Framework;
using UnityEngine;
namespace DarkFantasy.EditorTests
{
    public sealed class DialoguePresentationTests
    {
        [Test] public void CaptionPagesPreserveWordsAndFitBudget()
        {
            string text=string.Join(" ",Enumerable.Repeat("Старый рабочий помнит ферму.",20));
            var pages=WorkerDialogueView.SplitCaption(text);
            Assert.That(pages.Count,Is.GreaterThan(1));Assert.That(pages.All(p=>p.Length<=150),Is.True);
            Assert.That(string.Join(" ",pages),Is.EqualTo(text));
        }
        [Test] public void EmptyCaptionIsOneSafePage(){Assert.That(WorkerDialogueView.SplitCaption(null),Is.EqualTo(new[]{""}));}
        [Test] public void LongTokenDoesNotLoopOrLoseCharacters()
        {var pages=WorkerDialogueView.SplitCaption(new string('x',401));Assert.That(string.Concat(pages),Is.EqualTo(new string('x',401)));Assert.That(pages.Count,Is.EqualTo(3));}
        [Test] public void CloseRestoresCameraAndKeepsUnrelatedLock()
        {
            var go=new GameObject("Dialogue lifecycle test");var cameraGo=new GameObject("Dialogue camera");
            try
            {
                var camera=cameraGo.AddComponent<Camera>();var input=go.AddComponent<WorkerDialogueInteractor>();input.Configure(camera,null);
                var locks=go.GetComponent<PlayerActionLocks>();using(var external=locks.Acquire())
                {
                    Set(input,"lease",locks.Acquire());Set(input,"ownsPresentation",true);Set(input,"previousFieldOfView",61f);
                    Set(input,"previousCursor",Cursor.lockState);Set(input,"previousCursorVisible",Cursor.visible);camera.fieldOfView=36;
                    input.Close();Assert.That(camera.fieldOfView,Is.EqualTo(61f));Assert.That(locks.IsBlocked,Is.True);
                }
                Assert.That(locks.IsBlocked,Is.False);
            }
            finally{UnityEngine.Object.DestroyImmediate(go);UnityEngine.Object.DestroyImmediate(cameraGo);}
        }
        [Test] public void DisableReleasesClosingGuardWithoutClearingOtherOwners()
        {
            var go=new GameObject("Dialogue closing test");try
            {
                var input=go.AddComponent<WorkerDialogueInteractor>();var locks=go.GetComponent<PlayerActionLocks>();
                using(var external=locks.Acquire()){Set(input,"releaseGuard",locks.Acquire());
                    // Runtime-only MonoBehaviours do not receive OnDisable from an Edit Mode toggle.
                    // Exercise that callback here; WorkerDialogueSmoke also disables it in actual Play.
                    typeof(WorkerDialogueInteractor).GetMethod("OnDisable",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(input,null);
                    Assert.That(locks.IsBlocked,Is.True);}
                Assert.That(locks.IsBlocked,Is.False);
            }finally{UnityEngine.Object.DestroyImmediate(go);}
        }
        [Test] public void LetterboxMapsOnlyThePresentedImage()
        {
            var image = new Rect(100, 50, 800, 600);
            Assert.That(WorkerDialogueView.TryViewportPoint(new Vector2(500, 350), image, out var uv), Is.True);
            Assert.That(uv, Is.EqualTo(Vector2.one * .5f));
            Assert.That(WorkerDialogueView.TryViewportPoint(new Vector2(99, 350), image, out _), Is.False);
        }

        [Test] public void StageRefreshDoesNotRestartAndCloseClearsHeldPose()
        {
            var actor = new GameObject("Dialogue staging test");
            var visual = new GameObject("Visual rig");
            visual.transform.SetParent(actor.transform, false);
            var clip = new AnimationClip();
            try
            {
                clip.SetCurve("", typeof(Transform), "m_LocalPosition.x", AnimationCurve.Linear(0, 0, 1, .2f));
                var stage = actor.AddComponent<WorkerDialogueStaging>();
                stage.ConfigureExample(visual.AddComponent<Animator>(), clip);
                stage.Present("worker.intro", 1);
                stage.Advance(.3f);
                Assert.That(stage.SampleTime, Is.EqualTo(.3).Within(.001));
                stage.Present("worker.intro", 1);
                Assert.That(stage.SampleTime, Is.EqualTo(.3).Within(.001));
                stage.Present("worker.intro", 2);
                Assert.That(stage.SampleTime, Is.Zero);
                stage.Present("worker.blunt", 3);
                Assert.That(stage.ActiveStage, Is.EqualTo("worker.blunt"));
                stage.Advance(10);
                Assert.That(stage.SampleTime, Is.EqualTo(.5).Within(.001));
                stage.Present("worker.courtesy", 4);
                Assert.That(stage.ActiveStage, Is.Null);
                Assert.That(visual.transform.localPosition, Is.EqualTo(Vector3.zero));
                stage.Present("worker.blunt", 5);
                stage.Clear();
                Assert.That(stage.ActiveStage, Is.Null);
                Assert.That(visual.transform.localPosition, Is.EqualTo(Vector3.zero));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(actor);
                UnityEngine.Object.DestroyImmediate(clip);
            }
        }

        static void Set(object owner,string name,object value)=>owner.GetType().GetField(name,BindingFlags.NonPublic|BindingFlags.Instance).SetValue(owner,value);
    }
}
