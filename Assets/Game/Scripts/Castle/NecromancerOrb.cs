using Bindings = DarkFantasy.UI.ControlBindings;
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
    /// The necromancer's orb. Every peer shows the pull-in of whichever players the server lists as inside: the body's renderers go
    /// off and a separate ghost (<see cref="OrbBodyGhost"/>) spirals into the orb, then back out on exit. The body's own transform and rig
    /// are never driven, so nothing fights the procedural locomotion. The local player additionally gets a personal menu and an input
    /// lock lease that only this component releases. Several players can be inside at once.
    /// </summary>
    public sealed class NecromancerOrb : MonoBehaviour
    {
        [SerializeField, Tooltip("Where bodies are pulled to. Defaults to this object.")] private Transform pullPoint;
        [SerializeField, Range(.02f, .5f)] private float shrinkTo = .06f;
        [SerializeField, Min(.1f)] private float recheckHiddenSeconds = .5f;
        [SerializeField, Range(0f, 1080f)] private float spinDegrees = 540f;

        private sealed class Occupant
        {
            public NetPlayer Player;
            public OrbBodyGhost Ghost;
            public float Progress;
            public readonly List<Renderer> Hidden = new List<Renderer>();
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
        public int OccupantCount => occupants.Count;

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

        private static NecromancerOrb localMenuOwner;
        private static int escapeFrame = -1;

        /// <summary>
        /// True while the local player's orb menu is open, and on the frame its Esc was used. The pause menu checks it, so the Esc that leaves
        /// the orb does not also open the pause menu and leave the player in a menu instead of the game.
        /// </summary>
        public static bool ReservesEscape => (localMenuOwner != null && localMenuOwner.menu != null) || escapeFrame == Time.frameCount;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetEscape() { localMenuOwner = null; escapeFrame = -1; }

        private void UpdateLocal(CastleTutorialController controller, ulong localId)
        {
            bool inside = controller.OrbContains(localId);
            if (inside && menu == null) OpenMenu(controller, localId);
            else if (!inside && menu != null)
            {
                CloseMenu();
                UiAudio.Play(UiCue.Close, .38f);
            }

            var keyboard = Keyboard.current;
            if (menu != null)
            {
                menu.Tick();
                Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
                localMenuOwner = this;
                if (keyboard != null && !WindowRouter.HasOpenWindows && !WindowRouter.BackConsumedThisFrame && keyboard[Bindings.Back].wasPressedThisFrame) { escapeFrame = Time.frameCount; if(!menu.HandleBack())controller.RequestExitOrb(); }
                near = false;
                return;
            }
            var player = NetPlayer.Local;
            near = player != null && (player.transform.position - PullPosition).sqrMagnitude <= controller.OrbInteractRadius * controller.OrbInteractRadius;
            if (near && keyboard != null && keyboard[CastleControls.OrbKey].wasPressedThisFrame && !AdaptiveMainMenu.IsOpen && !PlayerActionLocks.Blocks(player))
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
            CastleHud.SetBalanceHidden(true);           // the menu shows the balance itself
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
            CastleHud.SetBalanceHidden(false);
            // Dispose only our own lease; other locks (event focus, dialogue) stay in force.
            lease?.Dispose(); lease = null;
            Cursor.lockState = previousLock; Cursor.visible = previousVisible;
        }

        // ------------------------------------------------------------------ pull-in visuals (every peer)

        private void UpdateOccupants(CastleTutorialController controller)
        {
            float step = Time.deltaTime / Mathf.Max(.05f, controller.PullSeconds);
            for (int i = 0; i < NetPlayer.All.Count; i++)
            {
                var player = NetPlayer.All[i];
                if (player == null || !player.IsSpawned) continue;
                ulong id = player.OwnerClientId;
                bool inside = controller.OrbContains(id);
                if (!occupants.TryGetValue(id, out var occupant))
                {
                    if (!inside) continue;
                    occupant = new Occupant { Player = player };
                    occupants[id] = occupant;
                }
                if (occupant.Player != player) { Restore(occupant); occupant.Player = player; occupant.Progress = 0f; }
                bool first = occupant.Ghost == null && occupant.Progress <= 0f && inside;
                if (first) occupant.Ghost = new OrbBodyGhost(player.transform);   // bake the pose where the body stands
                occupant.Progress = Mathf.MoveTowards(occupant.Progress, inside ? 1f : 0f, step);
                Apply(occupant);
            }
            scratch.Clear();
            foreach (var pair in occupants)
                if (pair.Value.Player == null || (pair.Value.Progress <= 0f && !controller.OrbContains(pair.Key))) scratch.Add(pair.Key);
            for (int i = 0; i < scratch.Count; i++) { Restore(occupants[scratch[i]]); occupants.Remove(scratch[i]); }
        }

        private void Apply(Occupant o)
        {
            if (o.Player == null) return;
            if (o.Progress > 0f)
            {
                // Equipment art can spawn renderers later, so a hidden body is rescanned now and then.
                if (o.Hidden.Count == 0 || Time.time >= o.NextScan)
                {
                    var renderers = o.Player.GetComponentsInChildren<Renderer>(true);
                    for (int i = 0; i < renderers.Length; i++)
                        if (renderers[i] != null && renderers[i].enabled && !(renderers[i] is ParticleSystemRenderer) && !(renderers[i] is TrailRenderer) && !(renderers[i] is LineRenderer))
                        { renderers[i].enabled = false; o.Hidden.Add(renderers[i]); }
                    o.NextScan = Time.time + recheckHiddenSeconds;
                }
            }
            else ShowRenderers(o);
            if (o.Ghost != null)
            {
                bool visible = o.Progress > 0f && o.Progress < 1f;
                o.Ghost.Active = visible;
                if (visible) o.Ghost.Pose(PullPosition, o.Progress, shrinkTo, spinDegrees);
            }
        }

        private static void ShowRenderers(Occupant o)
        {
            for (int i = 0; i < o.Hidden.Count; i++) if (o.Hidden[i] != null) o.Hidden[i].enabled = true;
            o.Hidden.Clear();
        }

        private static void Restore(Occupant o)
        {
            ShowRenderers(o);
            if (o.Ghost != null) { o.Ghost.Dispose(); o.Ghost = null; }
        }

        private void RestoreAll()
        {
            if (occupants.Count == 0) return;
            foreach (var occupant in occupants.Values) Restore(occupant);
            occupants.Clear();
        }

        private void OnDisable() {prefabUi?.Hide(); CloseMenu(); RestoreAll(); }

        private DarkFantasy.UI.UiOverlaySurface prefabUi;
        private void OnGUI()
        {
            if(Event.current.type!=EventType.Repaint)return;
            prefabUi ??= new DarkFantasy.UI.UiOverlaySurface("NecromancerOrb",45);
            float uiScale=DarkFantasy.UI.GameplayHudView.ResolveScale(Screen.safeArea);
            float uiWidth=Screen.width/uiScale,uiHeight=Screen.height/uiScale;
            prefabUi.Begin(uiScale);
            try
            {
            if (!near || menu != null) return;
            if (style == null) style = new GUIStyle(GUI.skin.label) { fontSize = 18, alignment = TextAnchor.MiddleCenter };
            prefabUi.Label("line-1",new Rect(uiWidth * .5f - 220f, uiHeight - 110f, 440f, 30f),CastleText.OrbPrompt,"Prompt",false);

            }
            finally{prefabUi.End();}
        }
        private void OnDestroy(){prefabUi?.Dispose();}

    }
}
