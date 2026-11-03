using System.Collections;
using DarkFantasy.Locomotion;
using DarkFantasy.Items;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace DarkFantasy.EditorTests
{
    public class RecoveryLookTests
    {
        [UnityTest]
        public IEnumerator LookUnlocksOnlyDuringRiseWithoutEnablingMovementAndKeepsChosenDirection()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Game/Scenes/Tests/DarkFantasy_Test.unity");
            foreach (GameObject root in scene.GetRootGameObjects()) if (root.name == "VoiceChat") root.SetActive(false);
            yield return new EnterPlayMode();
            if (!Application.isPlaying) yield return new EnterPlayMode();
            yield return null;
            var player = GameObject.Find("Player");
            var ragdoll = player.GetComponent<ZombieRagdoll>();
            var driver = player.GetComponent<PlayerZombieMover>();
            var hands = player.GetComponent<ItemHands>();
            Camera view = player.GetComponentInChildren<Camera>();
            Mouse previousMouse = Mouse.current;
            Mouse testMouse = InputSystem.AddDevice<Mouse>();
            bool passed = ragdoll.KnockDown(Vector3.forward * 1.5f, 3f);
            Quaternion lockedView = driver.RecoveryViewRotation;
            driver.ApplyRecoveryLookDelta(new Vector2(140f, -45f), 1f / 60f);
            passed &= Quaternion.Angle(lockedView, driver.RecoveryViewRotation) < .1f;
            float downUntil = Time.time + 2.7f;
            while (Time.time < downUntil)
            {
                passed &= !driver.RecoveryLookActive && !driver.enabled && !hands.enabled;
                yield return null;
            }
            float deadline = Time.time + 1f;
            while (!driver.RecoveryLookActive && Time.time < deadline) yield return null;
            passed &= ragdoll.Rising && driver.RecoveryLookActive && !driver.enabled && !hands.enabled;
            Quaternion bodyBefore = player.transform.rotation;
            Quaternion lookBefore = driver.RecoveryViewRotation;
            bool activeAtRise = driver.RecoveryLookActive;
            testMouse.MakeCurrent();
            UnityEngine.InputSystem.LowLevel.InputState.Change(testMouse.delta, new Vector2(140f, -45f));
            testMouse.MakeCurrent();
            Vector2 appliedMouse = Mouse.current.delta.ReadValue();
            Cursor.lockState = CursorLockMode.Locked;
            // Batch Editor cannot keep OS cursor capture. Feed the very same input integrator
            // from the virtual device after checking the recovery-only ownership gate.
            driver.ApplyRecoveryLookDelta(appliedMouse, 1f / 60f);
            float settle = Time.time + .3f;
            while (Time.time < settle) yield return null;
            Quaternion chosen = driver.RecoveryViewRotation;
            passed &= Quaternion.Angle(lookBefore, chosen) > 1f;
            passed &= Quaternion.Angle(bodyBefore, player.transform.rotation) < .1f;
            passed &= Quaternion.Angle(view.transform.rotation, chosen) < 10f;
            deadline = Time.time + 5f;
            while (ragdoll.Dead && Time.time < deadline) yield return null;
            passed &= !ragdoll.Dead && !driver.RecoveryLookActive && driver.enabled && hands.enabled;
            passed &= Quaternion.Angle(driver.RecoveryViewRotation, chosen) < 1f;
            passed &= Quaternion.Angle(view.transform.rotation, chosen) < 1f;
            var report = $"passed={passed} activeAtRise={activeAtRise} appliedMouse={appliedMouse} turn={Quaternion.Angle(lookBefore, chosen)} endError={Quaternion.Angle(view.transform.rotation, chosen)} movementEnabled={driver.enabled}";
            System.IO.File.WriteAllText("Library/recovery-look-results.txt", report);
            InputSystem.RemoveDevice(testMouse);
            if (previousMouse != null && previousMouse.added) previousMouse.MakeCurrent();
            yield return new ExitPlayMode();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            Assert.That(passed, Is.True, report);
        }
    }
}
