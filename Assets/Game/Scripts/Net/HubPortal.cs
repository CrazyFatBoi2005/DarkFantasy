using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.Net
{
    /// <summary>Physical server-authoritative portal, with world feedback replicated to every peer.</summary>
    public sealed class HubPortal : NetworkBehaviour
    {
        public static HubPortal Instance { get; private set; }
        [SerializeField] Renderer glow;
        [SerializeField] Renderer[] markers;
        [SerializeField] Light portalLight;
        readonly PortalGathering gathering = new PortalGathering();
        readonly HashSet<ulong> placed = new HashSet<ulong>();
        readonly NetworkVariable<int> present = new NetworkVariable<int>();
        readonly NetworkVariable<int> total = new NetworkVariable<int>();
        readonly NetworkVariable<float> progress = new NetworkVariable<float>();
        MaterialPropertyBlock block;
        public int Present => present.Value;
        public int Total => total.Value;
        public float Progress => progress.Value;
        public bool CanDepart => gathering.Complete;
        void Awake() { Instance = this; block = new MaterialPropertyBlock(); }
        public override void OnDestroy() { if (Instance == this) Instance = null; base.OnDestroy(); }

        void Update()
        {
            if (!IsSpawned) return;
            if (IsServer)
            {
                var ids = NetworkManager.ConnectedClientsIds;
                var roster = new List<ulong>(ids.Count);
                int inside = 0;
                bool ready = true;
                for (int i = 0; i < ids.Count; i++)
                {
                    ulong id = ids[i];
                    roster.Add(id);
                    var obj = NetworkManager.ConnectedClients[id].PlayerObject;
                    var player = obj != null ? obj.GetComponent<NetPlayer>() : null;
                    bool synced = PortalSessionFlow.Instance != null && PortalSessionFlow.Instance.IsSynchronized(id);
                    if (player == null || !player.IsSpawned || !synced) { ready = false; continue; }
                    if (placed.Add(obj.NetworkObjectId))
                    {
                        // West of the still-closed quest gates, with room for four bodies.
                        player.SetRole(PlayerRole.Survivor);
                        player.SetCaught(false);
                        player.SetEscaped(false);
                        player.Teleport(new Vector3(-11.5f - i / 2 * 1.8f, 0.15f, i % 2 == 0 ? -0.9f : 0.9f), Quaternion.Euler(0f, -90f, 0f));
                    }
                    var equipment = obj.GetComponent<DarkFantasy.Equipment.NetworkEquipment>();
                    if (equipment == null || !equipment.HasClass) { ready = false; continue; }
                    if (PortalGathering.Contains(player.transform.position)) inside++;
                }
                gathering.Tick(roster, inside, ready, Time.deltaTime);
                present.Value = inside;
                total.Value = roster.Count;
                progress.Value = gathering.Progress;
                if (gathering.Complete) LobbyState.Instance?.StartGame();
            }
            DrawWorldFeedback();
        }
        void DrawWorldFeedback()
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * Mathf.Lerp(2f, 10f, progress.Value));
            var violet = new Color(0.52f, 0.24f, 0.85f);
            Tint(glow, violet * (1f + progress.Value * (1f + pulse)));
            for (int i = 0; markers != null && i < markers.Length; i++)
            {
                Color color = i < present.Value ? violet * (1.5f + progress.Value * pulse) :
                    i < total.Value ? new Color(0.16f, 0.13f, 0.18f) : new Color(0.035f, 0.03f, 0.04f);
                Tint(markers[i], color);
            }
            if (portalLight != null) portalLight.intensity = 4f + progress.Value * (3f + pulse * 3f);
        }
        void Tint(Renderer target, Color color)
        {
            if (target == null) return;
            target.GetPropertyBlock(block);
            block.SetColor("_BaseColor", color);
            block.SetColor("_EmissionColor", color * 1.7f);
            target.SetPropertyBlock(block);
        }
    }
}
