using System.Collections.Generic;

namespace DarkFantasy.Knowledge
{
    /// <summary>Anything whose look depends on whether its item class is known.</summary>
    public interface IKnowledgeSubscriber
    {
        string ItemId { get; }

        void SetKnown(bool known);
    }

    /// <summary>
    /// What the players have identified. Plain C# on purpose: this is the part that decides what
    /// the renderer shows, and it has to be testable without a scene.
    ///
    /// Knowledge is currently shared by the lobby — if nobody has identified an item class, it
    /// renders as unknown for everyone. Moving to per-player knowledge later only changes who owns
    /// this registry: the rendering layer bit it drives is local to each machine and is never
    /// replicated, so two clients can disagree for free.
    /// </summary>
    public sealed class KnowledgeRegistry
    {
        private readonly HashSet<string> known = new();

        // id -> live subscribers, so learning an item touches only its own objects instead of
        // walking the scene.
        private readonly Dictionary<string, List<IKnowledgeSubscriber>> subscribers = new();

        public static KnowledgeRegistry Instance { get; } = new();

        public IReadOnlyCollection<string> KnownIds => known;

        public bool IsKnown(string itemId)
        {
            return !string.IsNullOrEmpty(itemId) && known.Contains(itemId);
        }

        /// <summary>Subscribers get the current state immediately, which covers late spawns.</summary>
        public void Register(IKnowledgeSubscriber subscriber)
        {
            if (subscriber == null || string.IsNullOrEmpty(subscriber.ItemId))
            {
                return;
            }

            if (!subscribers.TryGetValue(subscriber.ItemId, out List<IKnowledgeSubscriber> list))
            {
                list = new List<IKnowledgeSubscriber>();
                subscribers[subscriber.ItemId] = list;
            }

            if (!list.Contains(subscriber))
            {
                list.Add(subscriber);
            }

            subscriber.SetKnown(IsKnown(subscriber.ItemId));
        }

        public void Unregister(IKnowledgeSubscriber subscriber)
        {
            if (subscriber == null || string.IsNullOrEmpty(subscriber.ItemId))
            {
                return;
            }

            if (subscribers.TryGetValue(subscriber.ItemId, out List<IKnowledgeSubscriber> list))
            {
                list.Remove(subscriber);
            }
        }

        public void MarkKnown(string itemId) => SetKnown(itemId, true);

        public void MarkUnknown(string itemId) => SetKnown(itemId, false);

        /// <summary>Applies a whole set at once — used when a client receives the server's state.</summary>
        public void ReplaceAll(IEnumerable<string> knownIds)
        {
            var next = new HashSet<string>(knownIds ?? System.Array.Empty<string>());
            var touched = new HashSet<string>(known);
            touched.UnionWith(next);

            known.Clear();
            foreach (string id in next)
            {
                known.Add(id);
            }

            foreach (string id in touched)
            {
                Publish(id);
            }
        }

        public void Reset()
        {
            var touched = new HashSet<string>(known);
            known.Clear();
            foreach (string id in touched)
            {
                Publish(id);
            }
        }

        private void SetKnown(string itemId, bool value)
        {
            if (string.IsNullOrEmpty(itemId))
            {
                return;
            }

            bool changed = value ? known.Add(itemId) : known.Remove(itemId);
            if (changed)
            {
                Publish(itemId);
            }
        }

        private void Publish(string itemId)
        {
            if (!subscribers.TryGetValue(itemId, out List<IKnowledgeSubscriber> list))
            {
                return;
            }

            bool value = IsKnown(itemId);
            for (int i = list.Count - 1; i >= 0; i--)
            {
                list[i]?.SetKnown(value);
            }
        }
    }
}
