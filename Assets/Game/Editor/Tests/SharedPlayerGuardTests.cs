using System.IO;
using System.Linq;
using DarkFantasy.Cadence;
using DarkFantasy.EditorTools;
using DarkFantasy.Equipment;
using DarkFantasy.Items;
using DarkFantasy.Locomotion;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    /// <summary>
    /// Keeps the owner's rule of 16 November 2026 true for current and future scenes: one shared player with every
    /// new system, and character poses at 8 fps. A scene that builds its own player, or a character without the
    /// pose hold, fails here instead of reaching a playtest.
    /// </summary>
    public sealed class SharedPlayerGuardTests
    {
        private static string Guid(string path) => AssetDatabase.AssetPathToGUID(path);

        private static string ScriptGuid<T>() where T : MonoBehaviour
        {
            var script = AssetDatabase.FindAssets("t:MonoScript " + typeof(T).Name)
                .Select(AssetDatabase.GUIDToAssetPath)
                .FirstOrDefault(p => Path.GetFileNameWithoutExtension(p) == typeof(T).Name);
            Assert.IsNotNull(script, typeof(T).Name + " script not found");
            return Guid(script);
        }

        [Test]
        public void CharacterPosesRunAtEightFramesPerSecond()
        {
            Assert.AreEqual(8, CharacterPoseCadence.Fps);
        }

        [Test]
        public void SharedPlayerCarriesEveryNewSystem()
        {
            var player = AssetDatabase.LoadAssetAtPath<GameObject>(SharedPlayer.Path);
            Assert.IsNotNull(player, "Shared player prefab is missing at " + SharedPlayer.Path);
            Assert.IsNotNull(player.GetComponent<WatcherUhpaLocomotion>(), "UHPA locomotion");
            Assert.IsNotNull(player.GetComponent<WatcherClipAnimation>(), "Watcher clip animation");
            Assert.IsNotNull(player.GetComponent<ItemHands>(), "item hands");
            Assert.AreEqual(2.25f,player.GetComponent<DarkFantasy.FranksConveyor.ConveyorPlayerInteraction>().Reach,
                "Use the same close interaction distance on the farm and in the house.");
            Assert.IsNotNull(player.GetComponent<ItemCarryPose>(), "item carry pose");
            Assert.IsNotNull(player.GetComponent<NetworkEquipment>(), "network equipment");
            Assert.IsNotNull(player.GetComponent<PoseCadenceHold>(), "8 fps pose hold");
            var rig = player.GetComponent<ProceduralRig>();
            Assert.IsNotNull(rig, "procedural rig");
            Assert.AreEqual(0, rig.PoseFps, "the rig builds a continuous pose; the pose hold steps it after the camera has read the head");
        }

        [Test]
        public void OldPlayerPrefabsAreGone()
        {
            foreach (var path in SharedPlayerBuilder.OldPlayers)
                Assert.IsNull(AssetDatabase.LoadMainAssetAtPath(path), path + " must not exist; use " + SharedPlayer.Path);
        }

        [Test]
        public void NoSceneBuildsItsOwnPlayer()
        {
            // A scene file holds the script id of a player component only when the component is written into the
            // scene itself. Instances of the shared prefab keep their components inside the prefab.
            var markers = new[] { ScriptGuid<WatcherUhpaLocomotion>(), ScriptGuid<DarkFantasy.Net.NetPlayer>() };
            var offenders = SharedPlayerBuilder.ProjectScenes()
                .Where(p => { var text = File.ReadAllText(p); return markers.Any(text.Contains); })
                .ToArray();
            Assert.IsEmpty(offenders, "These scenes build a player of their own instead of using " + SharedPlayer.Path);
        }

        [Test]
        public void AnyAnimatedCharacterGetsThePoseHoldAutomatically()
        {
            // A character is found by its Animator over skinned bones, so a new NPC needs no setup.
            var npc = new GameObject("New NPC");
            var ui = new GameObject("UI Animator");
            try
            {
                npc.AddComponent<Animator>();
                var mesh = new GameObject("Body").AddComponent<SkinnedMeshRenderer>();
                mesh.transform.SetParent(npc.transform, false);
                var hip = new GameObject("Hip").transform; hip.SetParent(npc.transform, false);
                var knee = new GameObject("Knee").transform; knee.SetParent(hip, false);
                mesh.bones = new[] { hip, knee };
                ui.AddComponent<Animator>();

                Assert.IsTrue(PoseCadenceFrameStart.NeedsHold(npc), "an animated skinned character needs the hold");
                Assert.IsFalse(PoseCadenceFrameStart.NeedsHold(ui), "a UI animator has no bones to hold");
                PoseCadenceFrameStart.InstallOnCharacters();
                Assert.IsNotNull(npc.GetComponent<PoseCadenceHold>());
                Assert.IsNull(ui.GetComponent<PoseCadenceHold>());
                Assert.IsFalse(PoseCadenceFrameStart.NeedsHold(npc), "a character is given one hold, not one per scan");
            }
            finally
            {
                Object.DestroyImmediate(npc);
                Object.DestroyImmediate(ui);
            }
        }
    }
}
