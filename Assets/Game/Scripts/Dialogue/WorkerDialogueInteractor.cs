using System;
using System.Collections.Generic;
using DarkFantasy.EventFocus;
using DarkFantasy.FranksConveyor;
using UnityEngine;
using UnityEngine.InputSystem;
namespace DarkFantasy.Dialogue
{
    [DefaultExecutionOrder(-200)]
    [RequireComponent(typeof(PlayerActionLocks))]
    public sealed class WorkerDialogueInteractor : MonoBehaviour
    {
        [SerializeField] private Camera view;
        [SerializeField] private ConveyorLevel level;
        [SerializeField, Min(.5f)] private float reach = 3.5f;
        private readonly HashSet<string> flags = new HashSet<string>();
        private WorkerDialogueNpc npc;
        private DialogueSession session;
        private IDisposable lease;
        private string openedPhase;
        private int selection;
        public Camera ViewCamera => view;
        public bool IsTalking => npc != null && session != null && session.Active;
        public void Configure(Camera camera, ConveyorLevel farm) { view = camera; level = farm; }
        public static string MapPhase(ConveyorPhase phase)
        {
            switch (phase) { case ConveyorPhase.Arrival: case ConveyorPhase.DayDelivery: return "first_shift";
                case ConveyorPhase.Rest: return "rest"; case ConveyorPhase.NightDelivery: return "night"; default: return null; }
        }
        public static int ResolveQuickChoice(int selection, int slot, int count)
        { int index = selection / 4 * 4 + slot; return slot >= 0 && slot < 4 && index >= 0 && index < count ? index : -1; }
        private string Phase => level != null ? MapPhase(level.Phase) : "first_shift";
        private void Update()
        {
            if (session != null && npc == null) Close();
            if (view == null || !view.isActiveAndEnabled || Keyboard.current == null) { Close(); return; }
            var kb = Keyboard.current;
            if (IsTalking)
            {
                if (!npc.isActiveAndEnabled || Phase != openedPhase || Vector3.Distance(view.transform.position, npc.transform.position) > reach + 1f || Cursor.lockState != CursorLockMode.Locked || kb.escapeKey.wasPressedThisFrame) { Close(); return; }
                int count = session.Current.Choices.Count;
                if (count == 0) { Close(); return; }
                if (kb.downArrowKey.wasPressedThisFrame) selection = (selection + 1) % count;
                if (kb.upArrowKey.wasPressedThisFrame) selection = (selection + count - 1) % count;
                int choice = kb.digit1Key.wasPressedThisFrame ? 0 : kb.digit2Key.wasPressedThisFrame ? 1 : kb.digit3Key.wasPressedThisFrame ? 2 : kb.digit4Key.wasPressedThisFrame ? 3 : -1;
                if (choice >= 0) choice = ResolveQuickChoice(selection, choice, count);
                if (kb.enterKey.wasPressedThisFrame) choice = selection;
                if (choice >= 0 && choice < count)
                { session.Choose(session.Current.Choices[choice].Id, session.Revision); selection = 0; if (!session.Active) { Close(); return; } }
                if (!npc.Refresh(this, session, selection)) Close(); return;
            }
            if (!kb.fKey.wasPressedThisFrame || PlayerActionLocks.Blocks(this) || Phase == null || Cursor.lockState != CursorLockMode.Locked) return;
            if (Physics.Raycast(view.transform.position, view.transform.forward, out var hit, reach, ~0, QueryTriggerInteraction.Ignore))
            {
                var target = hit.collider.GetComponentInParent<WorkerDialogueNpc>();
                if (target != null) Open(target);
            }
        }
        public bool Open(WorkerDialogueNpc target)
        {
            if (target == null || !target.isActiveAndEnabled || !isActiveAndEnabled || IsTalking || PlayerActionLocks.Blocks(this) || Phase == null || view == null || !view.isActiveAndEnabled || Cursor.lockState != CursorLockMode.Locked) return false;
            if (!Physics.Raycast(view.transform.position, view.transform.forward, out var hit, reach, ~0, QueryTriggerInteraction.Ignore) || hit.collider.GetComponentInParent<WorkerDialogueNpc>() != target) return false;
            if (!target.TryClaim(this, Phase, flags, out var opened)) return false;
            npc = target; session = opened; openedPhase = Phase; selection = 0;
            try { lease = GetComponent<PlayerActionLocks>().Acquire(); }
            catch { Close(); throw; }
            return true;
        }
        public bool ChooseIndex(int index)
        {
            if (!IsTalking || index < 0 || index >= session.Current.Choices.Count) return false;
            bool chosen = session.Choose(session.Current.Choices[index].Id, session.Revision);
            selection = 0;
            if (!session.Active) Close(); else if (!npc.Refresh(this, session, selection)) Close();
            return chosen;
        }
        public void Close()
        {
            session?.Close(); session = null;
            if (npc != null) npc.Release(this); npc = null;
            lease?.Dispose(); lease = null;
        }
        private void OnDisable() { Close(); }
        private void OnDestroy() { Close(); }
    }
}
