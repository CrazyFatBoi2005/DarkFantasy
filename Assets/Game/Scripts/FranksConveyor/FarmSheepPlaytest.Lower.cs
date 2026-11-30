#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkFantasy.FranksConveyor
{
    public sealed partial class FarmSheepPlaytest
    {
        private enum LowerProfile { None, Day, Night }
        private const string LowerProfileKey = "DarkFantasy.FranksConveyor.LowerProfile";
        private const int LowerPartySize = 4;
        private static bool commandLineConsumed;
        private static FarmSheepPlaytest pendingLowerLobby;
        [SerializeField] private Transform[] daySpawnSlots;
        [SerializeField] private Transform[] nightSpawnSlots;
        private readonly Dictionary<ulong, int> lowerSpawns = new();
        private LowerProfile lowerProfile;
        private bool lowerHost, lowerGuest, lowerEquipmentReady, lowerResetting;
        internal static bool SkipRavenWarmup => pendingLowerLobby;
        internal static bool OwnsSceneLifecycle(NetworkManager network) =>
            network && pendingLowerLobby && pendingLowerLobby.manager == network;
        private bool InLowerSession => lowerHost || lowerGuest || level && level.LowerPreviewActive;

        private void ReadLowerLaunch()
        {
#if UNITY_EDITOR
            string selection = UnityEditor.SessionState.GetString(LowerProfileKey, "");
            UnityEditor.SessionState.EraseString(LowerProfileKey);
            if (selection.Length != 0) lowerProfile = ParseProfile(selection);
#endif
            if (commandLineConsumed) return;
            commandLineConsumed = true;
            var args = Environment.GetCommandLineArgs();
            string profile = ReadOption(args, "-farm-lower-profile");
            string launch = ReadOption(args, "-farm-lower-launch");
            if (profile != null) lowerProfile = ParseProfile(profile);
            if (launch == null) return;
            string target = ReadOption(args, "-farm-lower-address");
            if (!string.IsNullOrWhiteSpace(target)) address = target;
            switch (launch)
            {
                case "solo" when lowerProfile != LowerProfile.None: StartCoroutine(AutoLaunch(true, true)); break;
                case "host" when lowerProfile != LowerProfile.None: StartCoroutine(AutoLaunch(true, false)); break;
                case "guest":
                    lowerGuest = true;
                    StartCoroutine(AutoLaunch(false, false));
                    break;
                default:
                    Debug.LogError("[DarkFantasy] Lower conveyor requires -farm-lower-launch solo|host|guest. Solo and host require -farm-lower-profile day|night.", this);
                    break;
            }
        }

        private static string ReadOption(string[] args, string flag)
        {
            int index = Array.IndexOf(args, flag);
            return index >= 0 && index + 1 < args.Length && !args[index + 1].StartsWith("-", StringComparison.Ordinal)
                ? args[index + 1] : null;
        }

        private static LowerProfile ParseProfile(string profile) => profile switch
        {
            "day" => LowerProfile.Day,
            "night" => LowerProfile.Night,
            _ => LowerProfile.None
        };

        private IEnumerator AutoLaunch(bool host, bool solo)
        {
            yield return null;
            if (!Launch(host, solo)) Debug.LogError("[DarkFantasy] Could not start the lower conveyor playtest.", this);
        }

        private bool ConfigureLowerSession(bool host, bool solo)
        {
            lowerHost = host && lowerProfile != LowerProfile.None;
            lowerGuest = !host && (lowerGuest || lowerProfile != LowerProfile.None);
            lowerEquipmentReady = !networkLantern;
            lowerSpawns.Clear();
            if (lowerHost)
            {
                var slots = lowerProfile == LowerProfile.Day ? daySpawnSlots : nightSpawnSlots;
                if (slots == null || slots.Length != LowerPartySize || slots.Any(slot =>
                    !slot || !slot.gameObject.activeInHierarchy || slot.gameObject.scene != level.gameObject.scene) ||
                    slots.Distinct().Count() != LowerPartySize)
                {
                    Debug.LogError("[DarkFantasy] The lower preview needs four distinct authored spawn points.", this);
                    lowerHost = false;
                    return false;
                }

                manager.NetworkConfig.ConnectionApproval = true;
                manager.ConnectionApprovalCallback = (request, response) =>
                {
                    bool canJoin = (!solo || request.ClientNetworkId == NetworkManager.ServerClientId) &&
                        TryLowerSpawn(request.ClientNetworkId, out _);
                    response.Approved = response.CreatePlayerObject = canJoin;
                    if (!canJoin) response.Reason = solo ? "Solo playtest" : "Lower conveyor playtest is full";
                };
            }
            if (lowerGuest)
            {
                // Connection approval is part of NGO's matching network configuration.
                manager.NetworkConfig.ConnectionApproval = true;
                manager.ConnectionApprovalCallback = null;
            }
            if (lowerHost || lowerGuest) pendingLowerLobby = this;
            return true;
        }

        private bool TryLowerSpawn(ulong clientId, out Pose pose)
        {
            var slots = lowerProfile == LowerProfile.Day ? daySpawnSlots : nightSpawnSlots;
            if (!lowerSpawns.TryGetValue(clientId, out var index))
            {
                index = 0;
                while (index < slots.Length && lowerSpawns.ContainsValue(index)) index++;
                if (index == slots.Length)
                {
                    pose = default;
                    return false;
                }
                lowerSpawns.Add(clientId, index);
            }
            pose = new Pose(slots[index].position, slots[index].rotation);
            return true;
        }

        private IEnumerator StartLowerShift(NetworkObject player)
        {
            // The regular lobby completes the local setup and hands out its usual equipment.
            float setupDeadline = Time.unscaledTime + 30f;
            float checkpointDeadline = float.PositiveInfinity;
            while (player && player.IsSpawned && manager.IsServer)
            {
                yield return null;
                var lift = FarmLiftNetwork.Active;
                if (!lowerEquipmentReady || !lift || !lift.IsSpawned)
                {
                    if (Time.unscaledTime >= setupDeadline) break;
                    continue;
                }
                if (float.IsPositiveInfinity(checkpointDeadline))
                {
                    lift.RestoreLanding(false);
                    checkpointDeadline = Time.unscaledTime + 5f;
                }
                if (level.TryStartLowerPreview(lowerProfile == LowerProfile.Night))
                {
                    Debug.Log($"[DarkFantasy] Lower conveyor playtest started: {lowerProfile}.", this);
                    yield break;
                }
                if (Time.unscaledTime >= checkpointDeadline) break;
            }
            if (lowerResetting || !manager || !manager.IsServer) yield break;
            Debug.LogError("[DarkFantasy] Unable to initialize the lower shift with its checkpoint and starting equipment.", this);
            EndLowerSession();
        }

        private void Update()
        {
            if (manager.IsConnectedClient && InLowerSession &&
                UnityEngine.InputSystem.Keyboard.current?.f10Key.wasPressedThisFrame == true)
                EndLowerSession();
        }

        private void ClearLowerWarmup()
        {
            if (pendingLowerLobby == this) pendingLowerLobby = null;
        }

        private void EndLowerSession()
        {
            if (lowerResetting) return;
            lowerResetting = true;
            lowerProfile = LowerProfile.None;
            // Keep ownership through NGO shutdown and the asynchronous scene reload.
            // OnDestroy releases this lobby when the ordinary farm replaces it.
            pendingLowerLobby = this;
            StartCoroutine(ReloadNormalFarm());
        }

        private IEnumerator ReloadNormalFarm()
        {
            yield return null;
            var scene = level.gameObject.scene;
            if (manager && manager.IsListening)
            {
                manager.Shutdown();
                yield return null;
                while (manager && manager.ShutdownInProgress) yield return null;
            }
            // NGO parks the lobby in DontDestroyOnLoad. Bring it back into the farm so the reload retires it.
            if (gameObject.scene != scene) SceneManager.MoveGameObjectToScene(gameObject, scene);
            SceneManager.LoadSceneAsync(scene.path, LoadSceneMode.Single);
        }
    }
}
#endif
