using System;
using System.Collections.Generic;
using UHPA.Anatomy;
using UHPA.Locomotion;
using UHPA.Trajectories;
using UnityEngine;
namespace UHPA.Playground
{
    /// <summary>Allocating authoring clinic. Factory owns its cloned body and cloned meshes; borrowed gameplay skeletons cannot be supplied.</summary>
    public sealed class LabJointAirCalibration:IJointAirCoverProvider,IDisposable
    {
        private readonly List<Mesh> meshes=new List<Mesh>();private Quaternion[] rest;private FootEnvelopePolicy envelopePolicy;private bool disposed;
        public GameObject Actor{get;private set;}public RigBinding Rig{get;private set;}public LimbAnatomy Leg{get;private set;}public HumanoidMeasurements Anatomy{get;private set;}
        public FootJointProgram Program{get;private set;}public SkinnedFootVolumeCapture Capture{get;private set;}
        private LabJointAirCalibration(){}
        public static LabJointAirCalibration Create(LabRigFixture fixture,Vector3 position,bool right=false)
        {
            if(fixture==null||fixture.Prefab==null||fixture.Profile==null)throw new ArgumentException("Choose a complete laboratory fixture.");
            var result=new LabJointAirCalibration();
            try
            {
                result.Actor=UnityEngine.Object.Instantiate(fixture.Prefab,position,Quaternion.identity);result.Actor.name="UHPA owned air calibration — "+fixture.Name;
                foreach(var behaviour in result.Actor.GetComponentsInChildren<MonoBehaviour>(true))behaviour.enabled=false;
                foreach(var animator in result.Actor.GetComponentsInChildren<Animator>(true))animator.enabled=false;
                foreach(var collider in result.Actor.GetComponentsInChildren<Collider>(true))collider.enabled=false;
                foreach(var body in result.Actor.GetComponentsInChildren<Rigidbody>(true)){body.isKinematic=true;body.useGravity=false;}
                foreach(var skin in result.Actor.GetComponentsInChildren<SkinnedMeshRenderer>(true))if(skin.sharedMesh!=null){var mesh=UnityEngine.Object.Instantiate(skin.sharedMesh);result.meshes.Add(mesh);skin.sharedMesh=mesh;}
                if(!RigBinder.TryBind(result.Actor.transform.Find("Visual"),fixture.Profile,out var rig,out _))throw new InvalidOperationException("Fixture cannot bind.");
                result.Rig=rig;result.Anatomy=HumanoidMeasurements.Capture(rig);result.Leg=right?result.Anatomy.RightLeg:result.Anatomy.LeftLeg;var leg=result.Leg;
                var policy=new FootRegionPolicy(.5f,leg.LowerLength*.2f,leg.LowerLength*.9f,leg.Reach,200000,200000,result.Anatomy.Height*.0001f);
                if(!SkinnedFootVolumeCapture.TryCapture(rig,leg,policy,out var capture,out var reason))throw new InvalidOperationException("Foot region: "+reason);
                result.Capture=capture;var targets=new[]{new JointRotationTarget(rig[leg.UpperRole],rig[leg.UpperRole].localRotation*Quaternion.Euler(8,2,0)),new JointRotationTarget(rig[leg.MiddleRole],rig[leg.MiddleRole].localRotation*Quaternion.Euler(12,0,0)),new JointRotationTarget(rig[leg.EndRole],rig[leg.EndRole].localRotation*Quaternion.Euler(15,-4,0))};
                if(!FootJointProgram.TryCapture(capture,rig.Root,targets,out var program,out var failure))throw new InvalidOperationException("Joint program: "+failure);
                result.Program=program;result.rest=new Quaternion[program.Count];for(int i=0;i<program.Count;i++)result.rest[i]=program.Transform(i).localRotation;
                result.envelopePolicy=new FootEnvelopePolicy(leg.Reach*2,result.Anatomy.Height*.0001f,100);return result;
            }
            catch{result.Dispose();throw;}
        }
        public JointAirFailure ValidateSnapshot()
        {
            if(disposed||Actor==null||Capture==null||Capture.AuditSource()!=FootVolumeFailure.None)return JointAirFailure.SourceUnavailable;
            return Map(Program.ValidateCurrent(0));
        }
        private static JointAirFailure Map(JointProgramFailure value)
        {return value==JointProgramFailure.None?JointAirFailure.None:value==JointProgramFailure.StructureChanged?JointAirFailure.StructureChanged:value==JointProgramFailure.PoseMismatch?JointAirFailure.PoseMismatch:value==JointProgramFailure.SourceUnavailable?JointAirFailure.SourceUnavailable:value==JointProgramFailure.NumericalRange?JointAirFailure.NumericalRange:JointAirFailure.InvalidRequest;}
        public void Restore()
        {if(!disposed&&rest!=null)for(int i=0;i<rest.Length;i++)if(Program.Transform(i)!=null)Program.Transform(i).localRotation=rest[i];}
        public void Preview(float phase)
        {if(disposed)throw new ObjectDisposedException(nameof(LabJointAirCalibration));for(int i=0;i<Program.Count;i++)Program.Transform(i).localRotation=Program.Tree.LocalRotation(i,phase);}
        public JointAirFailure GetCover(float begin,float end,float skin,out JointAirCover cover)
        {
            cover=default;var status=ValidateSnapshot();if(status!=JointAirFailure.None)return status;
            if(float.IsNaN(begin)||float.IsNaN(end)||begin<0||end>1||end<=begin||float.IsNaN(skin)||float.IsInfinity(skin)||skin<=0)return JointAirFailure.InvalidRequest;
            try
            {
                Preview(begin);var result=Program.CertifyInterval(begin,end,envelopePolicy);
                if(!result.Succeeded)return result.Failure==JointProgramFailure.EnvelopeRejected&&result.EnvelopeFailure==FootEnvelopeFailure.ExpansionBudget?JointAirFailure.RefinementRequired:result.Failure==JointProgramFailure.EnvelopeRejected?JointAirFailure.EnvelopeRejected:Map(result.Failure);
                var certificate=result.Certificate;var failure=certificate.ValidateCurrent(begin,out var pose);if(failure!=JointProgramFailure.None)return Map(failure);
                cover=new JointAirCover(begin,end,pose,certificate.Envelope.Box,Program.WorldFootMotion(begin,end),skin,certificate.Envelope.Expansion);return JointAirFailure.None;
            }
            catch(ArgumentException){return JointAirFailure.NumericalRange;}
            finally{Restore();}
        }
        public void Dispose()
        {
            if(disposed)return;disposed=true;if(Capture!=null)Capture.Dispose();if(Actor!=null){Actor.SetActive(false);UnityEngine.Object.DestroyImmediate(Actor);}foreach(var mesh in meshes)if(mesh!=null)UnityEngine.Object.DestroyImmediate(mesh);meshes.Clear();
        }
    }
}
