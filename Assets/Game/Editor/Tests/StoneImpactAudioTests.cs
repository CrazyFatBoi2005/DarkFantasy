using System.Collections;
using System.Reflection;
using DarkFantasy.Items;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace DarkFantasy.EditorTests
{
    public class StoneImpactAudioTests
    {
        private static void Invoke(StoneImpactAudio audio, string method) => typeof(StoneImpactAudio)
            .GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(audio, null);

        [Test]
        public void SourceLivesOnStoneAndUsesSpatialRolloffAndListenerSettings()
        {
            var stone = new GameObject("Spatial stone");
            try
            {
                var audio = stone.AddComponent<StoneImpactAudio>();
                audio.ConfigureSource();
                var source = stone.GetComponent<AudioSource>();
                Assert.That(source.transform, Is.SameAs(stone.transform));
                Assert.That(source.spatialBlend, Is.EqualTo(1f));
                Assert.That(source.rolloffMode, Is.EqualTo(AudioRolloffMode.Logarithmic));
                Assert.That(source.minDistance, Is.GreaterThan(0f));
                Assert.That(source.maxDistance, Is.GreaterThan(source.minDistance));
                Assert.That(source.ignoreListenerVolume, Is.False);
                Assert.That(source.ignoreListenerPause, Is.False);
                Assert.That(source.playOnAwake, Is.False);
                Assert.That(source.loop, Is.False);
            }
            finally { Object.DestroyImmediate(stone); }
        }

        [Test]
        public void ImpactUsesRelativeNormalSpeedRatherThanTangentialSliding()
        {
            Assert.That(StoneImpactAudio.NormalImpactSpeed(Vector3.forward * 12f, Vector3.up), Is.Zero);
            Assert.That(StoneImpactAudio.NormalImpactSpeed(new Vector3(12f, -3f, 0f), Vector3.up), Is.EqualTo(3f));
            Assert.That(StoneImpactAudio.NormalImpactSpeed(Vector3.up * 8f, Vector3.up * 2f), Is.EqualTo(8f));
            Assert.That(StoneImpactAudio.NormalImpactSpeed(Vector3.one, Vector3.zero), Is.Zero);
            Assert.That(StoneImpactAudio.NormalImpactSpeed(new Vector3(float.NaN, 0f, 0f), Vector3.right), Is.Zero);
        }

        [Test]
        public void TinyContactsCooldownHeldAndDisableDoNotEmitExtraHits()
        {
            var stone = new GameObject("Contact qualification");
            var socket = new GameObject("Hand socket");
            StoneImpactAudio audio = null;
            try
            {
                audio = stone.AddComponent<StoneImpactAudio>();
                Invoke(audio, "OnEnable");
                Assert.That(audio.PlayImpact(.2f, 1f), Is.False);
                Assert.That(audio.PlayImpact(float.NaN, 1f), Is.False);
                Assert.That(audio.PlayImpact(4f, 1f), Is.True);
                Assert.That(audio.PlayImpact(8f, 1.01f), Is.False);
                Assert.That(audio.LastImpactSpeed, Is.EqualTo(4f));
                Assert.That(audio.PlayImpact(2f, 1.1f), Is.True);
                stone.GetComponent<HeldItem>().AttachTo(socket.transform);
                Assert.That(audio.LastImpactSpeed, Is.Zero, "Pickup resets the contact voice and cooldown");
                Assert.That(audio.PlayImpact(10f, 2f), Is.False);
                stone.GetComponent<HeldItem>().Release(Vector3.zero);
                Assert.That(audio.PlayImpact(3f, 2f), Is.True, "A placed/falling stone is also a sound source");
                audio.enabled = false;
                Invoke(audio, "OnDisable");
                Assert.That(audio.PlayImpact(10f, 3f), Is.False);
                Assert.That(audio.LastImpactSpeed, Is.Zero);
                Assert.That(stone.GetComponent<AudioSource>().isPlaying, Is.False);
                Assert.That(audio.PlayedImpactCount, Is.EqualTo(3));
            }
            finally
            {
                if (audio != null) Invoke(audio, "OnDisable");
                Object.DestroyImmediate(stone);
                Object.DestroyImmediate(socket);
            }
        }

        [UnityTest]
        public IEnumerator RealDroppedPrefabEmitsContactFromItsOwnPosition()
        {
            if (!Application.isPlaying) EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            if (!Application.isPlaying) yield return new EnterPlayMode();
            Vector3 origin = new Vector3(13000f, 100f, 13000f);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.position = origin - Vector3.up * .1f;
            floor.transform.localScale = new Vector3(4f, .2f, 4f);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/Item_Stone.prefab");
            var stone = Object.Instantiate(prefab, origin + Vector3.up * .7f, Quaternion.identity);
            var audio = stone.GetComponent<StoneImpactAudio>();
            bool configured = audio != null && stone.GetComponent<AudioSource>().spatialBlend == 1f;
            // Placement must sound too; no armed throw or synthetic collision event is involved.
            stone.GetComponent<HeldItem>().Release(Vector3.zero);
            float deadline = Time.time + 2f;
            while (audio != null && audio.PlayedImpactCount == 0 && Time.time < deadline) yield return null;
            bool emitted = audio != null && audio.PlayedImpactCount > 0 && audio.LastImpactSpeed > .55f;
            bool atContact = Mathf.Abs(stone.transform.position.y - origin.y - .09f) < .2f;
            Object.Destroy(stone);
            Object.Destroy(floor);
            yield return new ExitPlayMode();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Assert.That(configured && emitted && atContact, Is.True, "Dropped stone must emit a spatial contact at its actual floor impact");
        }
    }
}
