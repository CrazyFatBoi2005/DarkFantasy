using DarkFantasy.Items;
using UnityEngine;

namespace DarkFantasy.Castle
{
    /// <summary>
    /// Server-side memory of who last let go of the tutorial stone, and whether by a throw. It listens to the real item system
    /// (<see cref="NetworkArtifactCarry"/> snapshots, written only by the server after it validated the owner's request), so
    /// "put down" and "thrown" are the item system's own verdicts, not a client claim. It also remembers the stone's home so a
    /// lost stone can be put back.
    /// </summary>
    [DisallowMultipleComponent, RequireComponent(typeof(NetworkArtifactCarry), typeof(ThrownStone))]
    public sealed class TutorialStoneTracker : MonoBehaviour
    {
        private NetworkArtifactCarry carry;
        private ThrownStone stone;
        private ulong lastCarrier = ArtifactCarryRegistry.Nobody;
        private Vector3 homePosition;
        private Quaternion homeRotation;
        private bool homeCaptured;

        public ulong LastReleaser { get; private set; } = ArtifactCarryRegistry.Nobody;
        public bool LastReleaseWasThrow { get; private set; }
        public NetworkArtifactCarry Carry => carry != null ? carry : carry = GetComponent<NetworkArtifactCarry>();
        public ThrownStone Stone => stone != null ? stone : stone = GetComponent<ThrownStone>();

        private void Awake()
        {
            CaptureHome();
        }

        private void CaptureHome()
        {
            if (homeCaptured) return;
            homeCaptured = true; homePosition = transform.position; homeRotation = transform.rotation;
        }

        private void OnEnable() { CaptureHome(); Carry.Changed += OnChanged; }
        private void OnDisable() { if (carry != null) carry.Changed -= OnChanged; }

        private void OnChanged(ArtifactCarrySnapshot snapshot)
        {
            if (snapshot.Carrier != ArtifactCarryRegistry.Nobody) { lastCarrier = snapshot.Carrier; return; }
            if (lastCarrier == ArtifactCarryRegistry.Nobody) return;   // periodic position publish while nobody holds it
            LastReleaser = lastCarrier;
            LastReleaseWasThrow = snapshot.Thrown;
            lastCarrier = ArtifactCarryRegistry.Nobody;
        }

        /// <summary>Server. Lets go of the stone if somebody holds it and puts it back at its home.</summary>
        public void ResetToHome()
        {
            if (Carry.IsSpawned && Carry.IsServer) Carry.ServerRelease();
            transform.SetPositionAndRotation(homePosition, homeRotation);
            var body = GetComponent<Rigidbody>();
            if (body != null)
            {
                body.position = homePosition; body.rotation = homeRotation;
                if (!body.isKinematic) { body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; }
            }
            LastReleaser = ArtifactCarryRegistry.Nobody; LastReleaseWasThrow = false; lastCarrier = ArtifactCarryRegistry.Nobody;
        }
    }
}
