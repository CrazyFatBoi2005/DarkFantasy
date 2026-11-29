using DarkFantasy.Interaction;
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
        [SerializeField] private Transform faceTarget;
        [SerializeField] private WorkerDialogueStaging staging;
        [SerializeField, Range(20,60)] private float portraitFieldOfView=36;
        private DialogueGraph graph;
        private bool graphErrorReported;
        private void Start() => InteractionVolume.Ensure(this, InteractionVolume.FindPhysical(this));
        public Transform FaceTarget => faceTarget?faceTarget:transform;
        public float PortraitFieldOfView => portraitFieldOfView;
        public WorkerDialogueView Display => view;
        public void ConfigureLineStaging(WorkerDialogueStaging value) => staging = value;
        public bool CanPreview(string phase, ISet<string> flags)
            => isActiveAndEnabled && !Owner && phase != null && graphData && view && view.IsValid
                && TryGetGraph() && graph.Entry(phase, flags) != null;
        private bool TryGetGraph()
        {
            if (graph != null) return true;
            if (graphErrorReported) return false;
            try { graph = DialogueGraph.Parse(graphData.text); return true; }
            catch (Exception error)
            {
                graphErrorReported = true;
                Debug.LogError("[DarkFantasy] Invalid worker dialogue: " + error.Message, this);
                return false;
            }
        }
        public void ConfigureStaging(Transform face,float fieldOfView){faceTarget=face;portraitFieldOfView=Mathf.Clamp(fieldOfView,20,60);}
        public WorkerDialogueInteractor Owner { get; private set; }
        public void Configure(TextAsset data, WorkerDialogueView display) { graphData = data; graph = null; graphErrorReported = false; view = display; }
        public bool TryClaim(WorkerDialogueInteractor owner, string phase, ISet<string> flags, out DialogueSession session)
        {
            session = null;
            if (!CanPreview(phase, flags)) return false;
            session = new DialogueSession(graph, flags);
            if (!session.Open(phase)) { session = null; return false; }
            try { view.Face(owner.ViewCamera); view.Show(session.Current, revision: session.Revision); staging?.Present(session.Current.Id, session.Revision); }
            catch (Exception e) { session.Close(); session = null; staging?.Clear(); view.Hide(); Debug.LogException(e, this); return false; }
            Owner = owner; return true;
        }
        public bool Refresh(WorkerDialogueInteractor owner, DialogueSession session, int selection)
        {
            if (Owner != owner || view == null || !view.IsValid) return false;
            try { view.Face(owner.ViewCamera); view.Show(session.Current, selection, session.Revision); staging?.Present(session.Current.Id, session.Revision); return true; }
            catch (Exception e) { Debug.LogException(e, this); return false; }
        }
        public void Release(WorkerDialogueInteractor owner) { if (Owner != owner) return; Owner = null; staging?.Clear(); if (view != null) view.Hide(); }
        private void OnDisable() { if (Owner != null) Owner.Close(); }
    }
}
