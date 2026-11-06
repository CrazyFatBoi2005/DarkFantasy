using System.Collections;
using DarkFantasy.Items;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace DarkFantasy.EditorTests
{
    public class HeldItemPickupTests
    {
        [UnityTest]
        public IEnumerator MovingHandKeepsStoneAtGripAcrossRepeatedPickups()
        {
            if (!Application.isPlaying) EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            var socket = new GameObject("Moving hand");
            var stone = new GameObject("Interpolated stone");
            var body = stone.AddComponent<Rigidbody>();
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            var item = stone.AddComponent<HeldItem>();
            float largestGap = 0f;
            bool restored = true;
            for (int pickup = 0; pickup < 3; pickup++)
            {
                body.position = new Vector3(8f, 0f, pickup);
                yield return new WaitForFixedUpdate();
                item.AttachTo(socket.transform);
                for (int frame = 0; frame < 12; frame++)
                {
                    socket.transform.SetPositionAndRotation(new Vector3(frame * .13f, 1f, pickup),
                        Quaternion.Euler(frame * 5f, frame * 11f, 0f));
                    yield return null;
                    largestGap = Mathf.Max(largestGap, Vector3.Distance(item.Grip.position, socket.transform.position));
                }
                item.Release(Vector3.zero);
                restored &= body.interpolation == RigidbodyInterpolation.Interpolate;
            }
            Object.Destroy(stone);
            Object.Destroy(socket);
            yield return new ExitPlayMode();
            Assert.That(largestGap, Is.LessThan(.001f), "Physics rendering must not pull a held stone away from its animated socket");
            Assert.That(restored, Is.True, "Released stones must regain smooth physics movement");
        }
    }
}
