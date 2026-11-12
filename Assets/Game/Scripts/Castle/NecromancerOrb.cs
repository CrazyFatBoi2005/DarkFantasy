using System;
using System.Collections.Generic;
using DarkFantasy.Equipment;
using DarkFantasy.EventFocus;
using DarkFantasy.Net;
using DarkFantasy.UI;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DarkFantasy.Castle
{
    /// <summary>
    /// The necromancer's orb. Every peer animates the pull-in of whichever players the server lists as inside
    /// (the skeleton model shrinks toward the orb and is hidden, then returns on exit); the local player
    /// additionally gets a personal menu and an input lock lease that only this component releases.
    /// </summary>
    public sealed class NecromancerOrb : MonoBehaviour
    {
        [SerializeField, Tooltip("Where bodies are pulled to. Defaults to this object.")] private Transform pullPoint;
        [SerializeField, Range(.02f, .5f)] private float shrinkTo = .05f;
        [SerializeField, Min(.1f)] private float recheckHiddenSeconds = .5f;

        private sealed class Occupant
        {
            public NetPlayer Player;
            public Transform Visual;
            public Vector3 BaseScale, BaseLocalPosition;
            public float Progress;
            public readonly List<Renderer> Hidden = new List<Renderer>();
            public bool IsHidden;
            public float NextScan;
        }

        private readonly Dictionary<ulong, Occupant> occupants = new Dictionary<ulong, Occupant>();
        private readonly List<ulong> scratch = new List<ulong>();
        private OrbShopMenu menu;
        private IDisposable lease;
        private CursorLockMode previousLock;
        private bool previousVisible, near;
        private GUIStyle style;

        private Vector3 PullPosition => pullPoint != null ? pullPoint.position : transform.position;

        private void Update()
        {
            var controller = CastleTutorialController.Instance;
            var manager = NetworkManager.Singleton;
            if (controller == null || !controller.IsSpawned || manager == null || !manager.IsListening)
            {
                CloseMenu(); RestoreAll(); near = false; return;
            }
            UpdateLocal(controller, manager.LocalClientId);
            UpdateOccupants(controller);
        }

        private void UpdateLocal(CastleTutorialController controller, ulong localId)
        {
            bool inside = controller.OrbContains(localId);
            if (inside && menu == null) OpenMenu(controller, localId);
            else if (!inside && menu != null) CloseMenu();

            var keyboard = Keyboard.current;
            if (menu != null)
            {
                menu.Tick();
                Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
                if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) controller.RequestExitOrb();
                near = false;
                return;
            }
            var player = NetPlayer.Local;
            near = player != null && (player.transform.position - PullPosition).sqrMagnitude <= controller.OrbInteractRadius * controller.OrbInteractRadius;
            if (near && keyboard != null && keyboard.fKey.wasPressedThisFrame && !AdaptiveMainMenu.IsOpen && !PlayerActionLocks.Blocks(player))
                controller.RequestEnterOrb();
        }

        private void OpenMenu(CastleTutorialController controller, ulong localId)
        {
            var manager = NetworkManager.Singleton;
            var playerObject = manager.LocalClient != null ? manager.LocalClient.PlayerObject : null;
            var equipment = playerObject != null ? playerObject.GetComponent<NetworkEquipment>() : null;
            if (equipment == null) return;
            var locks = playerObject.GetComponent<PlayerActionLocks>();
            if (locks == null) locks = playerObject.gameObject.AddComponent<PlayerActionLocks>();
            lease = locks.Acquire();
            previousLock = Cursor.lockState; previousVisible = Cursor.visible;
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            menu = new OrbShopMenu(controller, equipment, localId);
            menu.ExitRequested += OnExitRequested;
        }

        private void OnExitRequested()
        {
            var controller = CastleTutorialController.Instance;
            if (controller != null && controller.IsSpawned) controller.RequestExitOrb();
        }

        private void CloseMenu()
        {
            if (menu == null) return;
            menu.ExitRequested -= OnExitRequested;
            menu.Dispose(); menu = null;
            // Dispose only our own lease; other locks (event focus, dialogue) stay in force.
            lease?.Dispose(); lease = null;
            Cursor.lockState = previousLock; Cursor.visible = previousVisible;
        }

        // ------------------------------------------------------------------ pull-in visuals (every peer)

        private void UpdateOccupants(CastleTutorialController controller)
        {
            float dt = Time.deltaTime / Mathf.Max(.05f, controller.PullSeconds);
            for (int i = 0; i < NetPlayer.All.Count; i++)
            {
                var player = NetPlayer.All[i];
                if (player == null || !player.IsSpawned) continue;
                ulong id = player.OwnerClientId;
                bool inside = controller.OrbContains(id);
                if (!occupants.TryGetValue(id, out var occupant))
                {
                    if (!inside) continue;
                    occupant = Capture(player);
                    occupants[id] = occupant;
                }
                if (occupant.Player != player) { Restore(occupant); occupant.Player = player; }
                occupant.Progress = Mathf.MoveTowards(occupant.Progress, inside ? 1f : 0f, dt);
                Apply(occupant);
            }
            scratch.Clear();
            foreach (var pair in occupants)
                if (pair.Value.Player == null || (pair.Value.Progress <= 0f && !controller.OrbContains(pair.Key))) scratch.Add(pair.Key);
            for (int i = 0; i < scratch.Count; i++) { Restore(occupants[scratch[i]]); occupants.Remove(scratch[i]); }
        }

        private static Occupant Capture(NetPlayer player)
        {
            var occupant = new Occupant { Player = player };
            var body = player.GetComponent<DarkFantasy.Skeleton.SkeletonBody>();
            var animator = body != null ? body.Model : null;
            if (animator != null && animator.transform != player.transform)
            {
                occupant.Visual = animator.transform;
                occupant.BaseScale = occupant.Visual.localScale;
                occupant.BaseLocalPosition = occupant.Visual.localPosition;
            }
            return occupant;
        }

        private void Apply(Occupant o)
        {
            if (o.Player == null) return;
            float e = o.Progress * o.Progress * (3f - 2f * o.Progress);
            if (o.Visual != null && o.Visual.parent != null)
            {
                o.Visual.localScale = Vector3.Lerp(o.BaseScale, o.BaseScale * shrinkTo, e);
                o.Visual.localPosition = Vector3.Lerp(o.BaseLocalPosition, o.Visual.parent.InverseTransformPoint(PullPosition), e);
            }
            bool hide = o.Progress >= .98f;
            if (hide && (!o.IsHidden || Time.time >= o.NextScan))
            {
                // Equipment art can spawn renderers later, so a hidden body is rescanned now and then.
                var renderers = o.Player.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < renderers.Length; i++)
                    if (renderers[i] != null && renderers[i].enabled) { renderers[i].enabled = false; o.Hidden.Add(renderers[i]); }
                o.IsHidden = true; o.NextScan = Time.time + recheckHiddenSeconds;
            }
            else if (!hide && o.IsHidden) ShowRenderers(o);
        }

        private static void ShowRenderers(Occupant o)
        {
            for (int i = 0; i < o.Hidden.Count; i++) if (o.Hidden[i] != null) o.Hidden[i].enabled = true;
            o.Hidden.Clear(); o.IsHidden = false;
        }

        private static void Restore(Occupant o)
        {
            ShowRenderers(o);
            if (o.Visual != null) { o.Visual.localScale = o.BaseScale; o.Visual.localPosition = o.BaseLocalPosition; }
        }

        private void RestoreAll()
        {
            if (occupants.Count == 0) return;
            foreach (var occupant in occupants.Values) Restore(occupant);
            occupants.Clear();
        }

        private void OnDisable() { CloseMenu(); RestoreAll(); }

        private void OnGUI()
        {
            if (!near || menu != null) return;
            if (style == null) style = new GUIStyle(GUI.skin.label) { fontSize = 18, alignment = TextAnchor.MiddleCenter };
            GUI.Label(new Rect(Screen.width * .5f - 220f, Screen.height - 110f, 440f, 30f), "F — войти в шар некроманта", style);
        }
    }
}
