using System.Collections.Generic;
using DarkFantasy.Knowledge;
using NUnit.Framework;

namespace DarkFantasy.EditorTests
{
    /// <summary>
    /// The registry decides what the renderer shows, and the cases that break it are the boring
    /// ones: a late spawn, a reconnect that replaces the whole set, a host holding two states.
    /// </summary>
    public class KnowledgeRegistryTests
    {
        private sealed class FakeSubscriber : IKnowledgeSubscriber
        {
            public FakeSubscriber(string itemId) => ItemId = itemId;

            public string ItemId { get; }

            public bool Known { get; private set; }

            public int Updates { get; private set; }

            public void SetKnown(bool known)
            {
                Known = known;
                Updates++;
            }
        }

        private KnowledgeRegistry registry;

        [SetUp]
        public void SetUp() => registry = new KnowledgeRegistry();

        [Test]
        public void UnknownByDefault()
        {
            var dagger = new FakeSubscriber("dagger");
            registry.Register(dagger);

            Assert.That(registry.IsKnown("dagger"), Is.False);
            Assert.That(dagger.Known, Is.False);
            Assert.That(dagger.Updates, Is.EqualTo(1), "Registering must push the current state once.");
        }

        [Test]
        public void MarkingKnownUpdatesEveryInstanceOfThatItem()
        {
            var first = new FakeSubscriber("dagger");
            var second = new FakeSubscriber("dagger");
            var other = new FakeSubscriber("candle");
            registry.Register(first);
            registry.Register(second);
            registry.Register(other);

            registry.MarkKnown("dagger");

            Assert.That(first.Known, Is.True);
            Assert.That(second.Known, Is.True);
            Assert.That(other.Known, Is.False, "Learning one item class must not touch another.");
        }

        [Test]
        public void LateSpawnArrivesWithCurrentState()
        {
            registry.MarkKnown("dagger");

            var spawned = new FakeSubscriber("dagger");
            registry.Register(spawned);

            Assert.That(spawned.Known, Is.True);
        }

        [Test]
        public void UnregisteredSubscriberStopsReceivingUpdates()
        {
            var dagger = new FakeSubscriber("dagger");
            registry.Register(dagger);
            int updatesAtRegister = dagger.Updates;

            registry.Unregister(dagger);
            registry.MarkKnown("dagger");

            Assert.That(dagger.Updates, Is.EqualTo(updatesAtRegister));
        }

        [Test]
        public void ReplaceAllAppliesServerStateInBothDirections()
        {
            var dagger = new FakeSubscriber("dagger");
            var candle = new FakeSubscriber("candle");
            registry.Register(dagger);
            registry.Register(candle);
            registry.MarkKnown("dagger");

            // Reconnect: the server sends the authoritative set, which both adds and removes.
            registry.ReplaceAll(new List<string> { "candle" });

            Assert.That(dagger.Known, Is.False);
            Assert.That(candle.Known, Is.True);
        }

        [Test]
        public void MarkingKnownTwiceDoesNotRepublish()
        {
            var dagger = new FakeSubscriber("dagger");
            registry.Register(dagger);
            registry.MarkKnown("dagger");
            int updates = dagger.Updates;

            registry.MarkKnown("dagger");

            Assert.That(dagger.Updates, Is.EqualTo(updates), "Redundant marks must not spam renderers.");
        }

        [Test]
        public void ResetReturnsWorldToFullyUnknown()
        {
            var dagger = new FakeSubscriber("dagger");
            registry.Register(dagger);
            registry.MarkKnown("dagger");

            registry.Reset();

            Assert.That(registry.IsKnown("dagger"), Is.False);
            Assert.That(dagger.Known, Is.False);
        }

        [Test]
        public void SeparateRegistriesDoNotShareState()
        {
            // The host runs a server-side registry and a local one; leaking between them would
            // show the host a world where everything is already identified.
            var hostView = new KnowledgeRegistry();
            var serverView = new KnowledgeRegistry();
            var local = new FakeSubscriber("dagger");
            hostView.Register(local);

            serverView.MarkKnown("dagger");

            Assert.That(local.Known, Is.False);
            Assert.That(hostView.IsKnown("dagger"), Is.False);
        }
    }
}
