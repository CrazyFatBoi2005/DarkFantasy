using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.Net
{
    public enum RoundPhase : byte
    {
        /// <summary>Bodies are in the world, nobody has pressed start.</summary>
        Lobby = 0,
        Running = 1,
        MonsterWon = 2,
        SurvivorsWon = 3,
    }

    /// <summary>
    /// The whole maze mini-game: one monster, everyone else runs for the exit. Server-authoritative
    /// and deliberately small — this exists to get three people plus a monster into the same
    /// corridors so the locomotion, the camera and the voice chat can be judged under load. It is
    /// not the game.
    ///
    /// Catching is a distance check on the server, not a trigger volume: the monster body is
    /// rescaled at runtime (<see cref="NetPlayer"/>), and a scaled trigger is a second thing to
    /// keep in sync with the visual for no benefit at this size.
    ///
    /// Round state lives in one NetworkVariable. Clients read it to draw the HUD and never write.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MazeGame : NetworkBehaviour
    {
        public static MazeGame Instance { get; private set; }

        [Header("Spawns")]
        [Tooltip("Where the monster starts. Usually the middle of the maze.")]
        [SerializeField] private Transform monsterSpawn;

        [Tooltip("Survivors take these in order, wrapping if there are more players than points.")]
        [SerializeField] private Transform[] survivorSpawns = new Transform[0];

        [Header("Rules")]
        [Tooltip("Metres between body centres that count as a catch. Generous on purpose — the "
                 + "monster capsule is already scaled up and near-misses read as unfair.")]
        [SerializeField] private float catchRadius = 1.9f;

        [Tooltip("Seconds the survivors have. 0 disables the clock.")]
        [SerializeField] private float roundSeconds = 300f;

        [Tooltip("Head start before the monster is allowed to catch anybody.")]
        [SerializeField] private float monsterHoldSeconds = 12f;

        private readonly NetworkVariable<RoundPhase> phase =
            new NetworkVariable<RoundPhase>(RoundPhase.Lobby,
                NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        /// <summary>Server clock, replicated so every client draws the same countdown.</summary>
        private readonly NetworkVariable<float> timeLeft =
            new NetworkVariable<float>(0f,
                NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        /// <summary>Counts down from <see cref="monsterHoldSeconds"/>; the monster cannot catch while &gt; 0.</summary>
        private readonly NetworkVariable<float> holdLeft =
            new NetworkVariable<float>(0f,
                NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private readonly List<NetPlayer> players = new List<NetPlayer>();

        /// <summary>Bodies the server has already put somewhere. Everything a client spawns arrives
        /// at the prefab's own origin, so without this every joiner materialises inside the last
        /// one and the pile shoves itself apart.</summary>
        private readonly HashSet<ulong> placed = new HashSet<ulong>();

        private int spawnCursor;

        public RoundPhase Phase => phase.Value;
        public float TimeLeft => timeLeft.Value;
        public float HoldLeft => holdLeft.Value;

        private void Awake() => Instance = this;

        public override void OnDestroy()
        {
            if (Instance == this) Instance = null;
            base.OnDestroy();
        }

        public override void OnNetworkSpawn()
        {
            if (!IsServer) return;
            NetworkManager.OnClientDisconnectCallback += OnClientLeft;
        }

        public override void OnNetworkDespawn()
        {
            if (NetworkManager != null) NetworkManager.OnClientDisconnectCallback -= OnClientLeft;
        }

        private void OnClientLeft(ulong _) => Refresh();

        // ---------------------------------------------------------------- round

        /// <summary>Host only. Rolls fresh roles, scatters everybody and starts the clock.</summary>
        public void StartRound()
        {
            if (!IsServer) return;

            Refresh();
            if (players.Count == 0) return;

            // Random monster rather than "the host is always it" — three playtests in a row with
            // the same person chasing tells you nothing about how the role feels.
            int monsterIndex = Random.Range(0, players.Count);
            spawnCursor = 0;

            for (int i = 0; i < players.Count; i++)
            {
                var player = players[i];
                bool monster = i == monsterIndex;
                player.SetRole(monster ? PlayerRole.Monster : PlayerRole.Survivor);
                player.SetCaught(false);
                player.SetEscaped(false);
                player.Teleport(SpawnFor(monster), Quaternion.identity);
            }

            timeLeft.Value = roundSeconds;
            holdLeft.Value = monsterHoldSeconds;
            phase.Value = RoundPhase.Running;
        }

        /// <summary>Host only. Drops back to the pre-round state without moving anybody.</summary>
        public void StopRound()
        {
            if (!IsServer) return;
            phase.Value = RoundPhase.Lobby;
        }

        private Vector3 SpawnFor(bool monster)
        {
            if (monster)
            {
                return monsterSpawn != null ? monsterSpawn.position : transform.position;
            }

            if (survivorSpawns == null || survivorSpawns.Length == 0) return transform.position;

            // Wrap rather than clamp: four players on three points beats four players in a heap.
            for (int step = 0; step < survivorSpawns.Length; step++)
            {
                var point = survivorSpawns[spawnCursor % survivorSpawns.Length];
                spawnCursor++;
                if (point != null) return point.position;
            }

            return transform.position;
        }

        // ---------------------------------------------------------------- simulation

        private void Update()
        {
            if (!IsServer) return;

            Refresh();
            PlaceNewcomers();

            if (phase.Value != RoundPhase.Running) return;

            float dt = Time.deltaTime;
            if (holdLeft.Value > 0f) holdLeft.Value = Mathf.Max(0f, holdLeft.Value - dt);

            if (roundSeconds > 0f)
            {
                timeLeft.Value = Mathf.Max(0f, timeLeft.Value - dt);
                if (timeLeft.Value <= 0f)
                {
                    // The clock running out is the monster's win: anybody still in the corridors
                    // never made it out.
                    phase.Value = RoundPhase.MonsterWon;
                    DarkFantasy.Castle.CastleHooks.ReportTeamDown();
                    return;
                }
            }

            if (holdLeft.Value <= 0f) CheckCatches();
            CheckEnd();
        }

        /// <summary>Server only. Scatters bodies that have never been placed, so the pre-round
        /// lobby is people standing around a maze rather than one four-headed zombie.</summary>
        private void PlaceNewcomers()
        {
            for (int i = 0; i < players.Count; i++)
            {
                var player = players[i];
                if (!placed.Add(player.NetworkObjectId)) continue;
                player.Teleport(SpawnFor(false), Quaternion.identity);
            }
        }

        private void CheckCatches()
        {
            NetPlayer monster = null;
            for (int i = 0; i < players.Count; i++)
            {
                if (players[i].IsMonster) { monster = players[i]; break; }
            }

            if (monster == null) return;

            float sqr = catchRadius * catchRadius;
            Vector3 at = monster.transform.position;
            for (int i = 0; i < players.Count; i++)
            {
                var player = players[i];
                if (!player.IsRunning) continue;
                if ((player.transform.position - at).sqrMagnitude <= sqr) player.SetCaught(true);
            }
        }

        private void CheckEnd()
        {
            int running = 0;
            int escaped = 0;
            int survivors = 0;

            for (int i = 0; i < players.Count; i++)
            {
                var player = players[i];
                if (player.IsMonster) continue;
                survivors++;
                if (player.Escaped) escaped++;
                else if (!player.Caught) running++;
            }

            if (survivors == 0 || running > 0) return;
            phase.Value = escaped > 0 ? RoundPhase.SurvivorsWon : RoundPhase.MonsterWon;
            if (escaped > 0) DarkFantasy.Castle.CastleHooks.ReportSortieSucceeded(); else DarkFantasy.Castle.CastleHooks.ReportTeamDown();
        }

        /// <summary>Server only. Called by <see cref="EscapeZone"/>.</summary>
        public void ReportEscape(NetPlayer player)
        {
            if (!IsServer || player == null) return;
            if (phase.Value != RoundPhase.Running || !player.IsRunning) return;
            player.SetEscaped(true);
        }

        /// <summary>
        /// Rebuilds the player list from the spawn registry. Cheap and done per frame on the server
        /// on purpose: players join and leave mid-round during a playtest, and a cached list that
        /// misses one is a monster that cannot catch it.
        /// </summary>
        private void Refresh()
        {
            players.Clear();
            for (int i = 0; i < NetPlayer.All.Count; i++)
            {
                var player = NetPlayer.All[i];
                if (player != null) players.Add(player);
            }
        }

        // ---------------------------------------------------------------- HUD

        /// <summary>Snapshot for <see cref="RoundHud"/>, computed on whichever machine asks.</summary>
        public static void Counts(out int running, out int escapedOut, out int caughtOut)
        {
            running = escapedOut = caughtOut = 0;
            for (int i = 0; i < NetPlayer.All.Count; i++)
            {
                var player = NetPlayer.All[i];
                if (player == null || player.IsMonster) continue;
                if (player.Escaped) escapedOut++;
                else if (player.Caught) caughtOut++;
                else running++;
            }
        }
    }
}
