using DarkFantasy.FranksConveyor;
using DarkFantasy.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public sealed class WellCrankTests
    {
        [Test]
        public void HeldUseTurnsAboutTheAuthoredLocalAxis()
        {
            var root = new GameObject("Well crank test");
            try
            {
                var actor = new GameObject("Player").AddComponent<ConveyorPlayerInteraction>();
                actor.transform.SetParent(root.transform);
                var target = MakeCrank(root.transform, out var crank, out var pivot);
                Quaternion rest = Quaternion.Euler(0f, 38f, 24f);
                pivot.localRotation = rest;
                crank.Configure(pivot);

                target.Use(actor);
                Assert.That(crank.Angle, Is.Zero, "A discrete interaction cannot start an ongoing turn.");
                for (int i = 0; i < 4; i++) target.UseHeld(actor, .25f);
                Assert.That(crank.Angle, Is.EqualTo(120f).Within(.001f));
                Assert.That(Quaternion.Angle(pivot.localRotation, rest * Quaternion.AngleAxis(120f, Vector3.right)), Is.LessThan(.05f));
                Assert.That(Quaternion.Angle(target.transform.rotation, Quaternion.identity), Is.LessThan(.05f), "Collider stays still.");
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void ObstructionAndMenuBlockFocusAndHeldUse()
        {
            var root = new GameObject("Well crank reach test");
            try
            {
                var actor = new GameObject("Player").AddComponent<ConveyorPlayerInteraction>();
                actor.transform.SetParent(root.transform);
                var aim = new Vector3(0f, 1.2f, 0f);
                var camera = new GameObject("View").AddComponent<Camera>();
                camera.transform.SetParent(actor.transform);
                camera.transform.position = aim;
                var target = MakeCrank(root.transform, out var crank, out _);
                var obstacle = new GameObject("Wall");
                obstacle.transform.SetParent(root.transform);
                obstacle.transform.position = aim + Vector3.forward;
                obstacle.AddComponent<BoxCollider>().size = new Vector3(1f, 1f, .1f);
                var ray = new Ray(aim, Vector3.forward);

                Physics.SyncTransforms();
                Assert.That(actor.PickTarget(ray), Is.Null);
                target.UseHeld(actor, .25f);
                Assert.That(crank.Angle, Is.Zero);

                obstacle.SetActive(false);
                Physics.SyncTransforms();
                Assert.That(actor.PickTarget(ray), Is.SameAs(target));
                using (GameplayInputGate.Acquire())
                {
                    Assert.That(actor.PickTarget(ray), Is.Null);
                    target.UseHeld(actor, .25f);
                    Assert.That(crank.Angle, Is.Zero);
                }
                target.UseHeld(actor, .25f);
                Assert.That(crank.Angle, Is.EqualTo(30f).Within(.001f));

                target.transform.position += 5f * Vector3.forward;
                Physics.SyncTransforms();
                Assert.That(actor.PickTarget(ray), Is.Null);
                target.UseHeld(actor, .25f);
                Assert.That(crank.Angle, Is.EqualTo(30f).Within(.001f));
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void SharedPlayerOutlineUsesOnlyTheAuthoredMovingHandle()
        {
            var player = AssetDatabase.LoadAssetAtPath<GameObject>(EditorTools.SharedPlayer.Path);
            Assert.That(player.GetComponent<ConveyorAimHighlight>().enabled, Is.True);
            var well = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Art/InteractiveWell/InteractiveWell.prefab");
            var crank = well.GetComponentInChildren<WellCrank>();
            var interaction = crank.GetComponent<ConveyorInteraction>();
            var outlineRoot = interaction.OutlineRoot;
            Assert.That(outlineRoot, Is.Not.SameAs(interaction.transform));
            Assert.That(outlineRoot.parent, Is.SameAs(interaction.transform.parent));
            var renderers = outlineRoot.GetComponentsInChildren<MeshRenderer>();
            Assert.That(renderers, Is.Not.Empty);
            Assert.That(renderers.Length, Is.LessThan(well.GetComponentsInChildren<MeshRenderer>().Length));
        }

        private static ConveyorInteraction MakeCrank(Transform parent, out WellCrank crank, out Transform pivot)
        {
            var target = new GameObject("Crank hub");
            target.transform.SetParent(parent);
            target.transform.position = new Vector3(0f, 1.2f, 3f);
            crank = target.AddComponent<WellCrank>();
            target.GetComponent<BoxCollider>().size = new Vector3(.4f, .4f, .4f);
            pivot = new GameObject("Crank visual pivot").transform;
            pivot.SetParent(target.transform, false);
            crank.Configure(pivot);
            var interaction = target.AddComponent<ConveyorInteraction>();
            interaction.Configure(FarmAction.Crank, "удерживать: крутить рукоять", null);
            Physics.SyncTransforms();
            return interaction;
        }
    }
}
