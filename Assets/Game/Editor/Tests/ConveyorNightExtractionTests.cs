using System;
using System.Reflection;
using DarkFantasy.EventFocus;
using DarkFantasy.FranksConveyor;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTests
{
    public sealed class ConveyorNightExtractionTests
    {
        private const BindingFlags InstanceMember = BindingFlags.Instance | BindingFlags.NonPublic;

        [TestCase(false, 0, false)]
        [TestCase(false, 1, false)]
        [TestCase(true, 2, false)]
        [TestCase(true, 1, false)]
        [TestCase(true, 0, true)]
        public void OnlyTheDeliveredSheepAndTheLastFreeDepartureFinishExtraction(
            bool sheepInHub, int freeMembersOnFarm, bool expected)
        {
            Assert.That(ConveyorLevel.NightExtractionReady(sheepInHub, freeMembersOnFarm), Is.EqualTo(expected));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void FirstCrossingLeavesAChoiceToRescueOrAbandonTheCaptive(bool rescueCaptive)
        {
            var root = new GameObject("Night extraction test");
            try
            {
                var level = root.AddComponent<ConveyorLevel>();
                var frank = Child(root.transform, "Frank", Vector3.zero);
                var hub = Child(root.transform, "Hub", Vector3.right * 180f);
                var ritual = Child(root.transform, "Ritual", hub.position + Vector3.forward * 8f);
                var sheep = Child(root.transform, "Sheep", Vector3.zero);
                var carrier = Child(root.transform, "Carrier", Vector3.zero);
                var last = Child(root.transform, "Last free player", Vector3.forward);
                var captive = Child(root.transform, "Captive", Vector3.down * 3f);

                level.Configure(null, carrier, null, hub, ritual, null, null, frank.gameObject, null, null, null, null, null, null);
                level.ConfigureNightCapture(root.AddComponent<HouseWindowLadder>(), root.AddComponent<EventFocusSource>(),
                    frank, frank, Array.Empty<Transform>(), captive, captive.gameObject.AddComponent<DoorInteract>(),
                    captive.gameObject.AddComponent<ConveyorInteraction>(), Array.Empty<AudioClip>());
                Assert.That(level.RegisterCheckpointMember(carrier), Is.True);
                Assert.That(level.RegisterCheckpointMember(last), Is.True);
                Assert.That(level.RegisterCheckpointMember(captive), Is.True);
                Field("phase").SetValue(level, ConveyorPhase.Escape);
                Field("sheep").SetValue(level, sheep.gameObject);
                Field("sheepCarrier").SetValue(level, carrier);
                Field("nightCaptive").SetValue(level, captive);
                var capture = Field("nightCapture");
                object state = Activator.CreateInstance(capture.FieldType);
                var stage = capture.FieldType.GetField("Stage");
                stage.SetValue(state, Enum.Parse(stage.FieldType, "Confined"));
                capture.SetValue(level, state);

                EnterPortal(level, carrier);
                Assert.That(level.Phase, Is.EqualTo(ConveyorPhase.Escape));
                Assert.That(frank.gameObject.activeSelf, Is.True);
                Assert.That(sheep.position, Is.EqualTo(ritual.position));
                Assert.That(carrier.position, Is.EqualTo(hub.position));
                Assert.That(captive.position.y, Is.LessThan(hub.position.y));

                if (rescueCaptive)
                    Assert.That(typeof(ConveyorLevel).GetMethod("ReleaseNightCaptiveForExtraction", InstanceMember)
                        .Invoke(level, Array.Empty<object>()), Is.SameAs(captive));
                EnterPortal(level, last);
                if (rescueCaptive)
                {
                    Assert.That(level.Phase, Is.EqualTo(ConveyorPhase.Escape));
                    EnterPortal(level, captive);
                }

                Assert.That(level.Phase, Is.EqualTo(ConveyorPhase.Hub));
                Assert.That(frank.gameObject.activeSelf, Is.False);
                Assert.That(captive.position.x, Is.GreaterThan(175f));
                Assert.That(captive.position, Is.Not.EqualTo(carrier.position));
                Assert.That(Field("leftCaptive").GetValue(level), Is.EqualTo(!rescueCaptive));
            }
            finally { Object.DestroyImmediate(root); }
        }

        private static Transform Child(Transform parent, string label, Vector3 position)
        {
            var child = new GameObject(label).transform;
            child.SetParent(parent);
            child.position = position;
            return child;
        }

        private static FieldInfo Field(string name) => typeof(ConveyorLevel).GetField(name, InstanceMember);

        private static void EnterPortal(ConveyorLevel level, Transform actor) =>
            typeof(ConveyorLevel).GetMethod("EnterHuntPortal", InstanceMember).Invoke(level, new object[] { actor });
    }
}
