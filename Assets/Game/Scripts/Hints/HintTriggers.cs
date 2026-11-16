using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Events;

namespace DarkFantasy.Hints
{
    public enum HintTriggerAction : byte
    {
        /// <summary>Starts the encounter (personal run for the player who entered, or the team run).</summary>
        StartEncounter = 0,
        /// <summary>Reports that the taught action was performed (by the player who entered, or by the whole team).</summary>
        ReportTaskDone = 1,
        /// <summary>Only raises the UnityEvent.</summary>
        EventOnly = 2,
    }

    public enum HintTriggerWho : byte { EnteringPlayer = 0, WholeTeam = 1 }

    /// <summary>
    /// "Enter area" trigger. The SERVER tests the positions of the connected players against this box every frame (not physics callbacks:
    /// remote bodies on the server are moved by replication, so position is the reliable truth). Edge-triggered per player; leaving re-arms it unless Once is set.
    /// Also usable as a pressure plate: set the action to ReportTaskDone.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HintAreaTrigger : MonoBehaviour
    {
        [SerializeField] private string encounterId = "";
        [SerializeField] private HintTriggerAction action = HintTriggerAction.StartEncounter;
        [SerializeField] private HintTriggerWho who = HintTriggerWho.EnteringPlayer;
        [Tooltip("Box size in metres. The transform is the centre of the bottom edge.")]
        [SerializeField] private Vector3 size = new Vector3(2f, 2.5f, 2f);
        [SerializeField] private bool oncePerPlayer = true;
        [SerializeField] private UnityEvent onEntered = new UnityEvent();

        private readonly HashSet<ulong> inside = new HashSet<ulong>();
        private readonly HashSet<ulong> used = new HashSet<ulong>();
        private readonly List<ulong> scratch = new List<ulong>();

        public string EncounterId => encounterId;
        public Vector3 Size => size;
        public event Action<ulong> Entered;

        public bool Contains(Vector3 point)
            => HintBarrierMath.Contains(transform.TransformPoint(new Vector3(0, size.y * .5f, 0)), transform.rotation, Vector3.Scale(size, transform.lossyScale) * .5f, point);

        private void Update()
        {
            var director = HintDirector.Instance;
            if (director == null || !director.IsServerActive) return;
            scratch.Clear();
            director.GetServerPlayers(scratch);
            for (int i = 0; i < scratch.Count; i += 1)
            {
                ulong client = scratch[i];
                if (!director.TryGetPlayerPosition(client, out var position)) continue;
                bool now = Contains(position + Vector3.up * .1f);
                if (now) { if (inside.Add(client)) OnEntered(director, client); }
                else inside.Remove(client);
            }
            // Players who disconnected must not stay "inside".
            if (inside.Count > scratch.Count) inside.RemoveWhere(c => !scratch.Contains(c));
        }

        private void OnEntered(HintDirector director, ulong client)
        {
            if (oncePerPlayer && !used.Add(client)) return;
            Entered?.Invoke(client);
            try { onEntered.Invoke(); } catch (Exception ex) { Debug.LogException(ex, this); }
            if (string.IsNullOrEmpty(encounterId) || action == HintTriggerAction.EventOnly) return;
            if (action == HintTriggerAction.StartEncounter)
            {
                if (who == HintTriggerWho.EnteringPlayer) director.ServerTriggerFor(encounterId, client); else director.ServerTrigger(encounterId);
            }
            else
            {
                if (who == HintTriggerWho.EnteringPlayer) director.ServerReportTaskDone(encounterId, client);
                else director.ServerReportTaskDoneForAll(encounterId);
            }
        }

        /// <summary>Forgets who already entered (new stage, restored progress).</summary>
        public void ResetUsed() { used.Clear(); inside.Clear(); }

        public static HintAreaTrigger Create(string name, string encounter, HintTriggerAction triggerAction, Vector3 position, Quaternion rotation, Vector3 boxSize,
            HintTriggerWho forWho = HintTriggerWho.EnteringPlayer, Transform parent = null)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, rotation);
            var t = go.AddComponent<HintAreaTrigger>();
            t.encounterId = encounter; t.action = triggerAction; t.size = boxSize; t.who = forWho;
            return t;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = action == HintTriggerAction.ReportTaskDone ? new Color(.4f, 1f, .5f, .5f) : new Color(.4f, .7f, 1f, .5f);
            Gizmos.matrix = Matrix4x4.TRS(transform.TransformPoint(new Vector3(0, size.y * .5f, 0)), transform.rotation, transform.lossyScale);
            Gizmos.DrawWireCube(Vector3.zero, size);
        }
    }

    /// <summary>
    /// "Stage started" trigger. Wire any stage UnityEvent (or call from code) to <see cref="Fire"/>. Server only; on a client it does nothing.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HintStageTrigger : MonoBehaviour
    {
        [SerializeField] private string encounterId = "";

        public string EncounterId => encounterId;
        /// <summary>Starts the encounter for its configured recipients.</summary>
        public void Fire() { HintDirector.Instance?.ServerTrigger(encounterId); }
        /// <summary>Starts a personal run for the host player.</summary>
        public void FireForHost() { HintDirector.Instance?.ServerTriggerFor(encounterId, 0UL); }
        public void CancelEncounter() { HintDirector.Instance?.ServerCancel(encounterId); }
        /// <summary>Reports the taught action for every connected player.</summary>
        public void ReportTaskDoneForAll() { HintDirector.Instance?.ServerReportTaskDoneForAll(encounterId); }
        public void ReportTaskDoneForHost() { HintDirector.Instance?.ServerReportTaskDone(encounterId, 0UL); }

        public static HintStageTrigger Create(string name, string encounter, Transform parent = null)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            var t = go.AddComponent<HintStageTrigger>(); t.encounterId = encounter; return t;
        }
    }

    /// <summary>
    /// "Tried to pass a closed barrier" trigger. When a held player touches the barrier (the client reports the touch, the server also
    /// reports it when it puts someone back) this starts a PERSONAL run of the encounter for that player. A cooldown stops repeated touches
    /// from re-starting the hint; a hint that is already running or queued for the player is refused by the director anyway.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HintBarrierContactTrigger : MonoBehaviour
    {
        [SerializeField] private HintBarrier barrier;
        [SerializeField] private string encounterId = "";
        [SerializeField, Min(0f)] private float cooldownSeconds = 8f;
        [SerializeField] private UnityEvent onContact = new UnityEvent();
        private readonly Dictionary<ulong, double> last = new Dictionary<ulong, double>();

        public event Action<ulong> Contacted;

        private void OnEnable() { if (barrier != null) barrier.ContactedOnServer += Handle; }
        private void OnDisable() { if (barrier != null) barrier.ContactedOnServer -= Handle; }

        private void Handle(ulong client)
        {
            double now = Time.unscaledTimeAsDouble;
            if (last.TryGetValue(client, out var t) && now - t < cooldownSeconds) return;
            last[client] = now;
            Contacted?.Invoke(client);
            try { onContact.Invoke(); } catch (Exception ex) { Debug.LogException(ex, this); }
            if (!string.IsNullOrEmpty(encounterId)) HintDirector.Instance?.ServerTriggerFor(encounterId, client);
        }

        public static HintBarrierContactTrigger Create(string name, HintBarrier target, string encounter, Transform parent = null)
        {
            var go = new GameObject(name);
            go.SetActive(false);
            if (parent != null) go.transform.SetParent(parent, false);
            var t = go.AddComponent<HintBarrierContactTrigger>(); t.barrier = target; t.encounterId = encounter;
            go.SetActive(true);
            return t;
        }
    }
}
