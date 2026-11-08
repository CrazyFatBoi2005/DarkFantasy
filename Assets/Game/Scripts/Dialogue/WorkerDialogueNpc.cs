using System;
using System.Collections.Generic;
using UnityEngine;
namespace DarkFantasy.Dialogue
{
    [DisallowMultipleComponent]
    public sealed class WorkerDialogueNpc : MonoBehaviour
    {
        [SerializeField] private TextAsset graphData;
        [SerializeField] private WorkerDialogueView view;
        private DialogueGraph graph;
        public WorkerDialogueInteractor Owner { get; private set; }
        public void Configure(TextAsset data, WorkerDialogueView display) { graphData = data; view = display; }
        public bool TryClaim(WorkerDialogueInteractor owner, string phase, ISet<string> flags, out DialogueSession session)
        {
            session = null;
            if (Owner != null || graphData == null || view == null || !view.IsValid) return false;
            try { if (graph == null) graph = DialogueGraph.Parse(graphData.text); session = new DialogueSession(graph, flags); if (!session.Open(phase)) return false; }
            catch (Exception e) { Debug.LogError("[DarkFantasy] Invalid worker dialogue: " + e.Message, this); session = null; return false; }
            try { view.Face(owner.ViewCamera); view.Show(session.Current); }
            catch (Exception e) { session.Close(); session = null; view.Hide(); Debug.LogException(e, this); return false; }
            Owner = owner; return true;
        }
        public bool Refresh(WorkerDialogueInteractor owner, DialogueSession session, int selection)
        {
            if (Owner != owner || view == null || !view.IsValid) return false;
            try { view.Face(owner.ViewCamera); view.Show(session.Current, selection); return true; }
            catch (Exception e) { Debug.LogException(e, this); return false; }
        }
        public void Release(WorkerDialogueInteractor owner) { if (Owner != owner) return; Owner = null; if (view != null) view.Hide(); }
        private void OnDisable() { if (Owner != null) Owner.Close(); }
    }
}
