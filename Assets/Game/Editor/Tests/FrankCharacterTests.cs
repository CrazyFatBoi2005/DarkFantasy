using System.Linq;
using DarkFantasy.EditorTools;
using DarkFantasy.Feedback;
using DarkFantasy.Frank;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public sealed class FrankCharacterTests
    {
        [Test]
        public void AFootLandsOncePerStepAndOnlyWhileMoving()
        {
            var foot = new FootPlantDetector();
            int steps = 0;
            const float dt = 1f / 60f;
            // Two seconds of walking: the foot lifts 0.15 m and comes back once per second.
            for (int i = 0; i < 120; i++)
            {
                float height = .08f + Mathf.Max(0f, Mathf.Sin(i * dt * Mathf.PI * 2f)) * .15f;
                if (foot.Tick(height, dt, 1.2f)) steps++;
            }
            Assert.AreEqual(2, steps, "one landing per lift");
            var still = new FootPlantDetector();
            int idleSteps = 0;
            for (int i = 0; i < 120; i++)
                if (still.Tick(.08f + Mathf.Max(0f, Mathf.Sin(i * dt * Mathf.PI * 2f)) * .15f, dt, 0f)) idleSteps++;
            Assert.AreEqual(0, idleSteps, "a foot shuffling in place does not count as a step");
        }

        [Test]
        public void ATrembleNearTheGroundIsNotAStep()
        {
            var foot = new FootPlantDetector();
            int steps = 0;
            for (int i = 0; i < 200; i++) if (foot.Tick(.08f + (i % 2) * .02f, 1f / 60f, 1f)) steps++;
            Assert.AreEqual(0, steps);
        }

        [Test]
        public void TheShakeFadesWithDistance()
        {
            Assert.AreEqual(1f, CameraShake.Falloff(0f));
            Assert.AreEqual(1f, CameraShake.Falloff(CameraShake.Near));
            Assert.AreEqual(0f, CameraShake.Falloff(CameraShake.Far));
            float previous = 1f;
            for (float d = CameraShake.Near; d <= CameraShake.Far; d += .5f)
            {
                float f = CameraShake.Falloff(d);
                Assert.LessOrEqual(f, previous + 1e-5f, "never stronger further away");
                previous = f;
            }
        }

        [TestCase("Wood boot support", "HouseInteriorStone64", "Landing", FrankSurface.Wood)]
        [TestCase(null, "HouseInteriorOak64", "Corridor", FrankSurface.Wood)]
        [TestCase(null, "HouseInteriorStone64", "Basement slab", FrankSurface.Stone)]
        [TestCase(null, null, "Gravel road", FrankSurface.Gravel)]
        [TestCase(null, null, "Relief", FrankSurface.Soil)]
        public void FrankContactsUseTheSupportMaterial(string physics, string render, string name, FrankSurface expected)
            => Assert.AreEqual(expected, FrankContactAudio.ResolveSurface(physics, render, name));

        [Test]
        public void TheGroundMeshDistinguishesPackedRoadFromLeafLitter()
        {
            Assert.AreEqual(FrankSurface.Soil, FrankContactAudio.TerrainSurface(new Vector2(.2f, -30f), new Vector2(999f, 2.8f)));
            Assert.AreEqual(FrankSurface.Soil, FrankContactAudio.TerrainSurface(new Vector2(4f, -65f), new Vector2(.3f, 2.8f)));
            Assert.AreEqual(FrankSurface.Litter, FrankContactAudio.TerrainSurface(new Vector2(4f, -30f), new Vector2(999f, 2.8f)));
        }

        [Test]
        public void AttackPoseReachesAuthoredContactAtTheDamageBoundary()
        {
            const float contact = .55f;
            Assert.AreEqual(0f, FrankCharacter.AttackClipTime(0f, contact));
            Assert.AreEqual(contact, FrankCharacter.AttackClipTime(1f, contact));
            Assert.AreEqual(1f, FrankCharacter.AttackClipTime(2f, contact));
        }

        [Test]
        public void TheFrankPrefabPlaysClipsThroughAHumanoidAvatar()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FrankCharacterBuilder.PrefabPath);
            Assert.IsNotNull(prefab);
            var animator = prefab.GetComponentInChildren<Animator>();
            Assert.IsNotNull(animator);
            Assert.IsTrue(animator.avatar != null && animator.avatar.isValid && animator.avatar.isHuman, "humanoid avatar");
            Assert.IsFalse(animator.applyRootMotion, "the farm moves Frank; clips never do");
            var controller = animator.runtimeAnimatorController as AnimatorController;
            Assert.IsNotNull(controller);
            var states = controller.layers[0].stateMachine.states.Select(s => s.state.name).ToArray();
            CollectionAssert.Contains(states, FrankCharacter.IdleState);
            CollectionAssert.Contains(states, FrankCharacter.WalkState);
            CollectionAssert.Contains(states, FrankCharacter.RunState);
            CollectionAssert.Contains(states, FrankCharacter.ShoveState);
            CollectionAssert.Contains(states, FrankCharacter.StrikeState);
            Assert.IsNotNull(animator.GetComponent<FrankContactAudio>());
            foreach (var attack in controller.layers[0].stateMachine.states.Where(child =>
                         child.state.name == FrankCharacter.ShoveState || child.state.name == FrankCharacter.StrikeState))
            {
                Assert.IsNotNull(attack.state.motion);
                Assert.AreEqual(FrankCharacter.AttackTimeParameter, attack.state.timeParameter);
                Assert.IsTrue(attack.state.timeParameterActive);
            }
            Assert.IsNotNull(animator.GetComponent<FrankCharacter>());
            Assert.IsNotNull(animator.GetComponent<FrankDialogueHead>());
        }

        [Test]
        public void FrankStandsOnTheFarmOnTheProxyEveryScriptFinds()
        {
            var scene = EditorSceneManager.OpenScene(FrankCharacterBuilder.FarmScenePath, OpenSceneMode.Single);
            var proxy = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == FrankCharacterBuilder.ProxyName);
            Assert.IsNotNull(proxy, "the proxy keeps its name");
            var character = proxy.GetComponentInChildren<FrankCharacter>(true);
            Assert.IsNotNull(character, "Frank's body is on the proxy");
            foreach (var r in proxy.GetComponentsInChildren<Renderer>(true))
                if (!r.transform.IsChildOf(character.transform)) Assert.IsFalse(r.enabled, "the stand-in look is hidden: " + r.name);
        }
    }
}
