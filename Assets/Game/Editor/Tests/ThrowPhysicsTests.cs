using System.Collections;
using DarkFantasy.Items;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace DarkFantasy.EditorTests
{
    public class ThrowPhysicsTests
    {
        [UnityTest]
        public IEnumerator ParkedLampLeavesCurrentHandUpwardAndLandsAboveFloor()
        {
            yield return new EnterPlayMode();
            Scene scene = SceneManager.CreateScene("Parked lamp physics", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            var cameraObject = new GameObject("Test camera", typeof(Camera));
            var lightObject = new GameObject("Test light", typeof(Light));
            SceneManager.MoveGameObjectToScene(cameraObject, scene);
            SceneManager.MoveGameObjectToScene(lightObject, scene);
            lightObject.GetComponent<Light>().type = LightType.Directional;
            var floor = new GameObject("Floor", typeof(BoxCollider));
            SceneManager.MoveGameObjectToScene(floor, scene);
            floor.transform.position = new Vector3(0f, -.1f, 0f);
            floor.GetComponent<BoxCollider>().size = new Vector3(100f, .2f, 100f);
            var hand = new GameObject("Moving hand");
            SceneManager.MoveGameObjectToScene(hand, scene);
            hand.transform.position = Vector3.up * 2f;
            var prop = new GameObject("Parked lamp", typeof(BoxCollider), typeof(Rigidbody));
            SceneManager.MoveGameObjectToScene(prop, scene);
            var body = prop.GetComponent<Rigidbody>();
            var collider = prop.GetComponent<BoxCollider>();
            collider.size = Vector3.one * .2f;
            collider.enabled = false;
            body.isKinematic = true;
            body.position = Vector3.down * 4f;
            var item = prop.AddComponent<HeldItem>();
            item.AttachTo(hand.transform);
            hand.transform.position += Vector3.forward;
            Vector3 launchOrigin = new Vector3(1f, 2f, 1f);
            item.Release(new ThrowLaunch(launchOrigin, new Vector3(0f, 6f, 8f), Physics.gravity, 0f, .18f));
            PhysicsScene physics = scene.GetPhysicsScene();
            physics.Simulate(.02f);
            bool wentUp = body.position.y > 2f && body.linearVelocity.y > 5f
                && Mathf.Abs(body.position.x - launchOrigin.x) < .01f;
            for (int i = 0; i < 300; i++) physics.Simulate(.02f);
            bool landed = collider.enabled && collider.bounds.min.y >= -.03f && body.position.y < .3f;
            string result = $"wentUp={wentUp}, landed={landed}, body={body.position}, bounds={collider.bounds}";
            yield return SceneManager.UnloadSceneAsync(scene);
            yield return new ExitPlayMode();
            Assert.That(wentUp, Is.True, result);
            Assert.That(landed, Is.True, result);
        }

        [UnityTest]
        public IEnumerator PredictionAgreesWithIsolatedPhysicsSimulation()
        {
            yield return new EnterPlayMode();
            Scene scene = SceneManager.CreateScene("Throw physics reference",
                new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            var referenceObject = new GameObject("Physics reference");
            SceneManager.MoveGameObjectToScene(referenceObject, scene);
            var cameraObject = new GameObject("Test camera", typeof(Camera));
            var lightObject = new GameObject("Test light", typeof(Light));
            SceneManager.MoveGameObjectToScene(cameraObject, scene);
            SceneManager.MoveGameObjectToScene(lightObject, scene);
            lightObject.GetComponent<Light>().type = LightType.Directional;
            var body = referenceObject.AddComponent<Rigidbody>();
            body.linearDamping = .6f;
            body.linearVelocity = new Vector3(0f, 3f, 6f);
            Vector3 position = Vector3.zero;
            Vector3 velocity = body.linearVelocity;
            PhysicsScene physics = scene.GetPhysicsScene();
            for (int i = 0; i < 50; i++)
            {
                ThrowMath.Step(ref position, ref velocity, Physics.gravity, .6f, .02f);
                physics.Simulate(.02f);
            }
            float positionError = (position - body.position).magnitude;
            float velocityError = (velocity - body.linearVelocity).magnitude;
            yield return SceneManager.UnloadSceneAsync(scene);
            yield return new ExitPlayMode();
            Assert.That(positionError, Is.LessThan(.02f));
            Assert.That(velocityError, Is.LessThan(.02f));
        }
    }
}
