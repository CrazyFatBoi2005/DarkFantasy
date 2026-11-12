using System;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace DarkFantasy.Dialogue
{
    [DisallowMultipleComponent]
    public sealed class WorkerDialogueStaging : MonoBehaviour
    {
        public enum Playback { PlayOnce, StillFrame }

        [Serializable]
        private sealed class Stage
        {
            [SerializeField, Tooltip("The node ID in the existing dialogue graph, e.g. worker.intro.")] internal string nodeId;
            [SerializeField] internal Playback playback;
            [SerializeField, Tooltip("A clip for the dedicated visual Animator. Use transform curves without root motion or events.")] internal AnimationClip clip;
            [SerializeField, Range(0, 1), Tooltip("Position in the clip to hold for Still Frame (0 is the beginning, 1 is the end).")] internal float stillFrame;
        }

        [SerializeField, Tooltip("An Animator on the worker's visual rig. Leave its controller empty; dialogue owns the rig while a stage is shown.")] private Animator visualAnimator;
        [SerializeField] private Stage[] stages = Array.Empty<Stage>();

        private PlayableGraph graph;
        private AnimationClipPlayable source;
        private Transform[] rig;
        private Vector3[] positions, scales;
        private Quaternion[] rotations;
        private double playTime, duration;
        private int revision = -1;
        private string nodeId;
        private bool playOnce;

        public string ActiveStage => graph.IsValid() ? nodeId : null;
        public double SampleTime => playTime;
        public bool HasAuthoredStages => stages != null && stages.Length > 0;

        public void ConfigureExample(Animator animator, AnimationClip motion)
        {
            if (HasAuthoredStages) return;
            visualAnimator = animator;
            stages = new[]
            {
                new Stage { nodeId = "worker.intro", clip = motion, playback = Playback.PlayOnce },
                new Stage { nodeId = "worker.blunt", clip = motion, playback = Playback.StillFrame, stillFrame = .5f }
            };
        }

        public void Present(string id, int visitRevision)
        {
            // Revisiting a node is a new stage; refreshing selection or paging is not.
            if (revision == visitRevision && nodeId == id) return;
            Clear();
            nodeId = id;
            revision = visitRevision;
            if (!isActiveAndEnabled || !visualAnimator || !visualAnimator.isActiveAndEnabled ||
                visualAnimator.runtimeAnimatorController || stages == null) return;

            foreach (var stage in stages)
            {
                if (stage == null || stage.nodeId != id || !stage.clip || stage.clip.legacy) continue;
                try { StartStage(stage); }
                catch { Clear(); throw; }
                return;
            }
        }

        private void StartStage(Stage stage)
        {
            rig = visualAnimator.GetComponentsInChildren<Transform>(true);
            positions = new Vector3[rig.Length];
            rotations = new Quaternion[rig.Length];
            scales = new Vector3[rig.Length];
            for (int i = 0; i < rig.Length; i++)
            {
                positions[i] = rig[i].localPosition;
                rotations[i] = rig[i].localRotation;
                scales[i] = rig[i].localScale;
            }

            graph = PlayableGraph.Create("Worker dialogue pose");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            source = AnimationClipPlayable.Create(graph, stage.clip);
            source.SetApplyFootIK(false);
            source.SetApplyPlayableIK(false);
            source.SetSpeed(0);
            AnimationPlayableOutput.Create(graph, "Worker visual rig", visualAnimator).SetSourcePlayable(source);
            duration = stage.clip.length;
            playOnce = stage.playback == Playback.PlayOnce;
            graph.Play();
            Sample(playOnce ? 0 : duration * Mathf.Clamp01(stage.stillFrame));
        }

        private void Sample(double time)
        {
            playTime = time;
            source.SetTime(time);
            graph.Evaluate(0);
        }

        public void Advance(float seconds)
        {
            if (graph.IsValid() && playOnce && playTime < duration && seconds > 0)
                Sample(Math.Min(duration, playTime + seconds));
        }

        private void Update() => Advance(Time.unscaledDeltaTime);

        public void Clear()
        {
            if (graph.IsValid()) graph.Destroy();
            // Removing an Animator output can leave its last evaluated pose on the rig.
            if (rig != null)
            {
                for (int i = 0; i < rig.Length; i++)
                {
                    if (!rig[i]) continue;
                    rig[i].SetLocalPositionAndRotation(positions[i], rotations[i]);
                    rig[i].localScale = scales[i];
                }
            }
            rig = null;
            positions = scales = null;
            rotations = null;
            nodeId = null;
            revision = -1;
            playTime = duration = 0;
        }

        private void OnDisable() => Clear();
    }
}
