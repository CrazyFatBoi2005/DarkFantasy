using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.Castle
{
    public enum ObstacleFlow : byte
    {
        /// <summary>Part of the corridor sequence: only the player's current obstacle is evaluated, its end barrier stays closed until it is done.</summary>
        Linear = 0,
        /// <summary>Evaluated whenever the player is near it (the secret niche, the inspect-and-equip pedestal).</summary>
        Side = 1,
    }

    public enum ObstacleResult : byte { None = 0, Completed = 1, Mistake = 2 }

    /// <summary>
    /// One teaching obstacle of one corridor. Evaluation runs on the server only and reads real systems; the end barrier is a
    /// plain collider that works without the hints system and can be handed over with
    /// <see cref="CastleTutorialController.UseExternalGate"/>. Authoring anchors (Start, End, HintPerch, HintText, Barrier) are
    /// plain transforms created by the builder.
    /// </summary>
    public abstract class TutorialObstacle : MonoBehaviour
    {
        public static readonly List<TutorialObstacle> All = new List<TutorialObstacle>();

        [SerializeField] protected TutorialStep step;
        [SerializeField, Min(0)] protected int corridor;
        [SerializeField] private Transform start, end, hintPerch, hintText;
        [SerializeField, Tooltip("Plain collider closed until the step is done (Linear obstacles). No visual of its own.")] private GameObject barrier;
        [SerializeField, Min(.5f)] private float startRadius = 2.5f;

        public const ulong Unbound = ulong.MaxValue;

        public TutorialStep Step => step;
        public int Corridor => corridor;
        public Transform Start => start != null ? start : transform;
        public Transform End => end != null ? end : transform;
        public Transform HintPerch => hintPerch != null ? hintPerch : Start;
        public Transform HintText => hintText != null ? hintText : Start;
        public GameObject Barrier => barrier;
        public virtual ObstacleFlow Flow => ObstacleFlow.Linear;
        /// <summary>Server. Stage of the lesson inside this obstacle, for the teaching layer: pick-up 0 take / 1 put down / 2 throw; skeleton 0 before the pad / 1 skull off. 0 for obstacles without stages.</summary>
        public virtual int ProgressStage => 0;
        /// <summary>Server. The latest mistake was a timeout and not a real failure (only the skeleton lesson has such a mistake).</summary>
        public bool LastMistakeTimedOut { get; protected set; }
        /// <summary>Server. The client this corridor is assigned to right now.</summary>
        public ulong BoundClient { get; private set; } = Unbound;
        /// <summary>True when an external system owns this barrier; the plain collider stays off.</summary>
        public bool ExternalGate { get; private set; }

        public void SetExternalGate(bool external) => ExternalGate = external;

        protected virtual void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        protected virtual void OnDisable() => All.Remove(this);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => All.Clear();

        protected virtual void Update()
        {
            if (barrier == null || Flow != ObstacleFlow.Linear) return;
            var controller = CastleTutorialController.Instance;
            bool open = ExternalGate || controller == null || !controller.IsSpawned || controller.PassOpen(corridor, step);
            if (barrier.activeSelf == open) barrier.SetActive(!open);
        }

        /// <summary>Server. False when the real system this obstacle needs is missing for this player (the controller then skips it and says so).</summary>
        public virtual bool ServerAvailable(NetworkObject player) => true;

        /// <summary>Server, once per frame while this obstacle is the player's active one.</summary>
        public abstract ObstacleResult ServerTick(CastleTutorialController controller, ulong clientId, NetworkObject player, float dt);

        /// <summary>Server. Puts the obstacle back to its start (after a mistake, or when its corridor changes owner).</summary>
        public virtual void ServerReset(NetworkObject player) { }

        public virtual Transform RetryPoint => Start;
        public virtual void ServerRetry(NetworkObject player) => ServerReset(player);

        internal void Bind(ulong clientId, NetworkObject player)
        {
            if (BoundClient == clientId) return;
            bool hadOwner = BoundClient != Unbound;
            BoundClient = clientId;
            if (hadOwner) ServerReset(player);
        }

        internal void Unbind()
        {
            if (BoundClient == Unbound) return;
            BoundClient = Unbound;
            ServerReset(null);
        }

        public bool StartReached(Vector3 position)
        {
            Vector3 d = position - Start.position;
            return new Vector2(d.x, d.z).sqrMagnitude <= startRadius * startRadius && Mathf.Abs(d.y) <= 2.5f;
        }
    }
}
