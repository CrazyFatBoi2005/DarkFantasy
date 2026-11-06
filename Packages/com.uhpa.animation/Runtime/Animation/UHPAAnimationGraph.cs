using System;
using UHPA.Anatomy;
using UHPA.Baked;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace UHPA.Animation
{
    /// <summary>Owns the graph and binding buffers. The rig is borrowed until after Dispose.</summary>
    public sealed class UHPAAnimationGraph : IDisposable
    {
        private PlayableGraph graph;
        private AnimationScriptPlayable playable;
        private NativeArray<TransformStreamHandle> handles;
        private NativeArray<byte> present;
        private NativeArray<UHPAJobDiagnostics> diagnostics;
        private NativeArray<UHPALocalPose> bindPose;
        private NativeArray<UHPALocalPose> lastPose;
        private UHPAAnimationJob job;
        private readonly Animator animator;

        public UHPAJobDiagnostics Diagnostics => diagnostics.IsCreated ? diagnostics[0] : default;

        public UHPAAnimationGraph(Animator animator, RigBinding binding, UHPARigData rig)
        {
            if (animator == null || binding == null || rig == null || !rig.IsCreated)
                throw new ArgumentException("Animator, binding and live baked rig are required.");
            this.animator = animator;
            try
            {
                // Capture the authored scene pose before Rebind can substitute Avatar defaults.
                bindPose = new NativeArray<UHPALocalPose>(rig.Bones.Length, Allocator.Persistent);
                lastPose = new NativeArray<UHPALocalPose>(rig.Bones.Length, Allocator.Persistent);
                for (int i = 0; i < bindPose.Length; i++)
                {
                    var bone = binding[(BoneRole)i];
                    if (rig.Bones[i].Present == 0 || bone == null)
                        continue;
                    var pose = new UHPALocalPose { Position = bone.localPosition, Rotation = bone.localRotation };
                    bindPose[i] = pose;
                    lastPose[i] = pose;
                }
                // Rebind invalidates previously issued stream handles, so it must run before binding them.
                // It also initializes a freshly added, controller-less Animator for immediate manual evaluation.
                animator.Rebind();
                handles = new NativeArray<TransformStreamHandle>(rig.Bones.Length, Allocator.Persistent);
                present = new NativeArray<byte>(rig.Bones.Length, Allocator.Persistent);
                diagnostics = new NativeArray<UHPAJobDiagnostics>(1, Allocator.Persistent);
                for (int i = 0; i < handles.Length; i++)
                {
                    var bone = binding[(BoneRole)i];
                    if (rig.Bones[i].Present == 0 || bone == null)
                        continue;
                    handles[i] = animator.BindStreamTransform(bone);
                    present[i] = 1;
                }
                var parent = binding[BoneRole.Hips].parent;
                job = new UHPAAnimationJob
                {
                    Handles = handles, Present = present, Body = rig.Body, Bones = rig.Bones,
                    Diagnostics = diagnostics, BindPose = bindPose, LastPose = lastPose,
                    HipsParentScale = parent == null ? new float3(1) : (float3)parent.lossyScale
                };
                graph = PlayableGraph.Create("UHPA " + animator.gameObject.name);
                graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
                playable = AnimationScriptPlayable.Create(graph, job, 0);
                // Physics/Recovery later feed a mixer upstream of this UHPA node.
                var output = AnimationPlayableOutput.Create(graph, "UHPA Pose", animator);
                output.SetSourcePlayable(playable);
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public void Play()
        {
            graph.Play();
        }
        public void SetManualUpdate(bool manual) => graph.SetTimeUpdateMode(manual ? DirectorUpdateMode.Manual : DirectorUpdateMode.GameTime);
        public void Evaluate(float deltaTime) => graph.Evaluate(deltaTime);

        public void SetInput(in UHPAPoseInput input)
        {
            job.Input = input;
            playable.SetJobData(job);
        }

        public void Dispose()
        {
            // Destroy completes graph readers before the borrowed rig can be released by the caller.
            if (graph.IsValid())
                graph.Destroy();
            if (handles.IsCreated) handles.Dispose();
            if (present.IsCreated) present.Dispose();
            if (diagnostics.IsCreated) diagnostics.Dispose();
            if (bindPose.IsCreated) bindPose.Dispose();
            if (lastPose.IsCreated) lastPose.Dispose();
            handles = default;
            present = default;
            diagnostics = default;
            bindPose = default;
            lastPose = default;
        }
    }
}
