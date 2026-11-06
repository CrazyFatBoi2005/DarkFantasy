using UnityEngine;
namespace UHPA.Contacts
{
    /// <summary>A local material contact on one version of a rigid support. It does not query physics or write any Transform.</summary>
    public sealed class SupportAnchor
    {
        private ulong id;
        private uint revision;
        private Vector3 localPoint,localNormal;
        private Quaternion localRotation;
        private readonly SupportMotionLimits limits;
        private Pose lastFrame,lastPose;
        private Vector3 lastNormal;
        public ulong SupportId => id;
        public uint SupportRevision => revision;
        public Pose LastPose => lastPose;
        public Vector3 LastNormal => lastNormal;
        private SupportAnchor(in SupportFrame frame,Pose support,Pose contact,Vector3 normal,in SupportMotionLimits policy)
        {limits=policy;CaptureValid(frame,support,contact,normal);}
        private void CaptureValid(in SupportFrame frame,Pose support,Pose contact,Vector3 normal)
        {
            id=frame.Id;revision=frame.Revision;lastFrame=support;lastPose=contact;lastNormal=normal;
            var inverse=Quaternion.Inverse(support.rotation);
            localPoint=inverse*(contact.position-support.position);localNormal=inverse*normal;
            SupportMath.TryUnit(inverse*contact.rotation,out localRotation);
        }
        private static bool Validate(in SupportFrame frame,Pose worldContact,Vector3 worldNormal,in SupportMotionLimits limits,out Pose pose,out Pose contact,out Vector3 normal,out SupportFailure failure)
        {
            pose=default;contact=default;normal=default;failure=SupportFailure.None;
            if(!limits.IsValid){failure=SupportFailure.InvalidLimits;return false;}
            if(!frame.Available){failure=SupportFailure.Unavailable;return false;}
            if(frame.Id==0||!SupportMath.TryPose(frame.Pose,out pose)){failure=SupportFailure.InvalidFrame;return false;}
            if(!SupportMath.TryPose(worldContact,out contact)||!SupportMath.TryUnit(worldNormal,out normal)||!SupportMath.Finite(contact.position-pose.position))
            {failure=SupportFailure.InvalidContact;return false;}
            if(!SupportMath.Finite(Quaternion.Inverse(pose.rotation)*(contact.position-pose.position))){failure=SupportFailure.InvalidContact;return false;}
            if(Vector3.Angle(normal,limits.ReferenceUp)>limits.MaxNormalTiltDegrees){failure=SupportFailure.TiltExceeded;return false;}
            return true;
        }
        public static bool TryCapture(in SupportFrame frame,Pose worldContact,Vector3 worldNormal,in SupportMotionLimits limits,out SupportAnchor anchor,out SupportFailure failure)
        {
            anchor=null;if(!Validate(frame,worldContact,worldNormal,limits,out var pose,out var contact,out var normal,out failure))return false;
            anchor=new SupportAnchor(frame,pose,contact,normal,limits);return true;
        }
        /// <summary>Explicitly release/replant this contact without allocating a replacement. Its motion policy stays frozen; rejection preserves all state.</summary>
        public bool TryRebind(in SupportFrame frame,Pose worldContact,Vector3 worldNormal,out SupportFailure failure)
        {
            if(!Validate(frame,worldContact,worldNormal,limits,out var pose,out var contact,out var normal,out failure))return false;
            CaptureValid(frame,pose,contact,normal);return true;
        }
        private SupportResolution Frozen(SupportFailure reason=SupportFailure.None)=>new SupportResolution(lastPose,lastNormal,reason);
        public SupportResolution Resolve(ISupportFrameSource source,float dt)
        {
            if(!SupportMath.Finite(dt)||dt<0)return Frozen(SupportFailure.InvalidDeltaTime);
            if(dt==0)return Frozen();
            if(source==null||!source.TryGetFrame(id,out var frame))return Frozen(SupportFailure.Unavailable);
            return Resolve(frame,dt);
        }
        public SupportResolution Resolve(in SupportFrame frame,float dt)
        {
            if(!SupportMath.Finite(dt)||dt<0)return Frozen(SupportFailure.InvalidDeltaTime);
            if(dt==0)return Frozen();
            if(!frame.Available)return Frozen(SupportFailure.Unavailable);
            if(frame.Id==0||!SupportMath.TryPose(frame.Pose,out var support))return Frozen(SupportFailure.InvalidFrame);
            if(frame.Id!=id||frame.Revision!=revision)return Frozen(SupportFailure.IdentityChanged);
            var position=support.position+support.rotation*localPoint;
            if(!SupportMath.Finite(position)||!SupportMath.TryUnit(support.rotation*localRotation,out var rotation)||!SupportMath.TryUnit(support.rotation*localNormal,out var normal))return Frozen(SupportFailure.InvalidFrame);
            var pointDelta=position-lastPose.position;
            if(!SupportMath.Finite(pointDelta))return Frozen(SupportFailure.NonFiniteMotion);
            if(pointDelta.magnitude>limits.MaxContactStepMetres)return Frozen(SupportFailure.TranslationDiscontinuity);
            if(Vector3.Angle(normal,limits.ReferenceUp)>limits.MaxNormalTiltDegrees)return Frozen(SupportFailure.TiltExceeded);
            float angle=Quaternion.Angle(lastPose.rotation,rotation);
            if(angle>limits.MaxRotationStepDegrees)return Frozen(SupportFailure.RotationDiscontinuity);
            SupportMath.TryUnit(support.rotation*Quaternion.Inverse(lastFrame.rotation),out var deltaRotation);
            var deltaPose=new Pose(support.position-deltaRotation*lastFrame.position,deltaRotation);
            var velocity=pointDelta/dt;
            deltaRotation.ToAngleAxis(out var degrees,out var axis);
            if(degrees>180)degrees-=360;
            var angular=Mathf.Abs(degrees)<1e-6f?Vector3.zero:axis*(degrees*Mathf.Deg2Rad/dt);
            if(!SupportMath.Finite(velocity)||!SupportMath.Finite(angular)||!SupportMath.Finite(deltaPose.position))return Frozen(SupportFailure.NonFiniteMotion);
            lastFrame=support;lastPose=new Pose(position,rotation);lastNormal=normal;
            return new SupportResolution(lastPose,normal,SupportFailure.None,true,pointDelta,velocity,deltaPose,angular);
        }
    }
}
