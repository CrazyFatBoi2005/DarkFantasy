using System.Linq;
using DarkFantasy.Locomotion;
using DarkFantasy.Items;
using NUnit.Framework;
using UHPA.Anatomy;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DarkFantasy.Tests
{
    public sealed class WatcherPlayerTests
    {
        [Test]
        public void SavedLabHasOneDriverAndAnIndependentSkull()
        {
            var scene=EditorSceneManager.OpenPreviewScene("Assets/Game/Scenes/Tests/ReadablePixelLab.unity");
            try {
                var hosts=scene.GetRootGameObjects().Where(g=>g.GetComponent<PlayerZombieMover>()).ToArray();
                var player=hosts.Single(g=>g.activeSelf && g.name=="Player");
                Assert.That(hosts.Count(g=>g.activeSelf && g.GetComponentInChildren<WatcherFloatingSkull>()),Is.EqualTo(1));
                Assert.That(hosts.Any(g=>!g.activeSelf && g.GetComponentInChildren<Animator>(true).name=="GloomSprout"),Is.True);
                var animator=player.GetComponentInChildren<Animator>();
                var profile=AssetDatabase.LoadAssetAtPath<RigDefinition>("Assets/Game/Art/Watcher/WatcherAnatomy.asset");
                Assert.That(RigBinder.TryBind(animator.transform,profile,out var rig,out _),Is.True);
                var skull=player.GetComponentInChildren<WatcherFloatingSkull>().SkullRenderer.transform;
                Assert.That(skull.IsChildOf(rig[BoneRole.Head]),Is.False);
                Assert.That(skull.Find("Watcher_Jaw/ToothSockets_Lower"),Is.Not.Null);
                Assert.That(skull.Find("ToothSockets_Upper"),Is.Not.Null);
                Assert.That(player.GetComponentInChildren<Camera>().cullingMask & (1<<skull.gameObject.layer),Is.Zero);
                Assert.That(player.GetComponent<ItemHands>(),Is.Not.Null);
                Assert.That(player.GetComponent<ZombieRagdoll>().CanRagdoll,Is.True);
                Assert.That(player.GetComponent<ZombieRecovery>().HasClips,Is.True);
                var metrics=RigMetrics.Measure(animator,player.GetComponentInChildren<SkinnedMeshRenderer>());
                Assert.That(metrics.Height,Is.InRange(1.65f,1.75f));
                Assert.That(metrics.HeadSize,Is.GreaterThan(.1f));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
