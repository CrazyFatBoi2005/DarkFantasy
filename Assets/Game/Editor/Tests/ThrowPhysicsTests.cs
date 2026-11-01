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
