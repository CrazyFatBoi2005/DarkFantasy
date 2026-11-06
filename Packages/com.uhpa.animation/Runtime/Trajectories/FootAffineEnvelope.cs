using System;
using UHPA.Contacts;
using UnityEngine;
namespace UHPA.Trajectories
{
    public enum FootEnvelopeFailure{None,InvalidRequest,ModelMismatch,ExpansionBudget,PoseOutside,NumericalRange,SourceUnavailable}
    public readonly struct FootAffineFrame
    {
        public bool IsValid{get;}
        public Vector3 X{get;}public Vector3 Y{get;}public Vector3 Z{get;}public Vector3 Translation{get;}
        public FootAffineFrame(Vector3 x,Vector3 y,Vector3 z,Vector3 translation)
        {if(!SupportMath.Finite(x)||!SupportMath.Finite(y)||!SupportMath.Finite(z)||!SupportMath.Finite(translation))throw new ArgumentException("Capture finite affine columns and translation.");X=x;Y=y;Z=z;Translation=translation;IsValid=true;}
        public static FootAffineFrame Lerp(FootAffineFrame a,FootAffineFrame b,float t)
        {if(!a.IsValid||!b.IsValid||!SupportMath.Finite(t)||t<0||t>1)throw new ArgumentException("Interpolate valid frames within [0,1].");return new FootAffineFrame(FootAffineMath.Lerp(a.X,b.X,t),FootAffineMath.Lerp(a.Y,b.Y,t),FootAffineMath.Lerp(a.Z,b.Z,t),FootAffineMath.Lerp(a.Translation,b.Translation,t));}
        internal void Apply(Vector3 p,out double x,out double y,out double z)
        {x=(double)X.x*p.x+(double)Y.x*p.y+(double)Z.x*p.z+Translation.x;y=(double)X.y*p.x+(double)Y.y*p.y+(double)Z.y*p.z+Translation.y;z=(double)X.z*p.x+(double)Y.z*p.y+(double)Z.z*p.z+Translation.z;}
    }
    public readonly struct FootAffineLimit
    {
        public bool IsValid{get;}
        public double X{get;}public double Y{get;}public double Z{get;}public double Translation{get;}
        public FootAffineLimit(double x,double y,double z,double translation)
        {if(!FootAffineMath.Nonnegative(x)||!FootAffineMath.Nonnegative(y)||!FootAffineMath.Nonnegative(z)||!FootAffineMath.Nonnegative(translation))throw new ArgumentException("Capture finite nonnegative norm limits.");X=x;Y=y;Z=z;Translation=translation;IsValid=true;}
        /// <summary>Difference between two observations, NOT a bound on any intervening nonlinear motion.</summary>
        public static FootAffineLimit ObservedDelta(FootAffineFrame a,FootAffineFrame b,double margin=0)
        {if(!a.IsValid||!b.IsValid||!FootAffineMath.Nonnegative(margin))throw new ArgumentException("Capture finite observations and margin.");return new FootAffineLimit(FootAffineMath.Distance(a.X,b.X)+margin,FootAffineMath.Distance(a.Y,b.Y)+margin,FootAffineMath.Distance(a.Z,b.Z)+margin,FootAffineMath.Distance(a.Translation,b.Translation)+margin);}
        public bool Covers(FootAffineFrame reference,FootAffineFrame candidate)=>IsValid&&reference.IsValid&&candidate.IsValid&&FootAffineMath.Distance(reference.X,candidate.X)<=X&&FootAffineMath.Distance(reference.Y,candidate.Y)<=Y&&FootAffineMath.Distance(reference.Z,candidate.Z)<=Z&&FootAffineMath.Distance(reference.Translation,candidate.Translation)<=Translation;
        public static double MaximumPointChange(Vector3 point,in FootAffineLimit limit)
        {if(!SupportMath.Finite(point)||!limit.IsValid)throw new ArgumentException("Capture a finite point and limit.");return Math.Abs((double)point.x)*limit.X+Math.Abs((double)point.y)*limit.Y+Math.Abs((double)point.z)*limit.Z+limit.Translation;}
    }
    public readonly struct FootAffineInfluence
    {
        public bool IsValid{get;}
        public int Dependency{get;}public Vector3 Point{get;}public double Weight{get;}
        public FootAffineInfluence(int dependency,Vector3 point,double weight)
        {if(dependency<0||!SupportMath.Finite(point)||double.IsNaN(weight)||double.IsInfinity(weight)||Math.Abs(weight)>1)throw new ArgumentException("Capture a finite bounded signed influence.");Dependency=dependency;Point=point;Weight=weight;IsValid=true;}
    }
    public sealed class FootAffineVertex
    {
        private readonly FootAffineInfluence[] influences;
        public int InfluenceCount=>influences.Length;
        public FootAffineInfluence this[int index]=>influences[index];
        public FootAffineVertex(params FootAffineInfluence[] source)
        {if(source==null||source.Length<1||source.Length>5)throw new ArgumentException("Capture one to five influences, including optional origin correction.");influences=(FootAffineInfluence[])source.Clone();foreach(var influence in influences)if(!influence.IsValid)throw new ArgumentException("Default influences are invalid.");}
    }
    public readonly struct FootEnvelopePolicy
    {
        public bool IsValid{get;}public float MaximumExpansion{get;}public float Padding{get;}public float MaximumWorldCoordinate{get;}
        public FootEnvelopePolicy(float maximumExpansion,float padding,float maximumWorldCoordinate)
        {if(!SupportMath.Finite(maximumExpansion)||maximumExpansion<0||!SupportMath.Finite(padding)||padding<=0||!SupportMath.Finite(maximumWorldCoordinate)||maximumWorldCoordinate<=0)throw new ArgumentException("Capture explicit finite envelope and numerical budgets.");MaximumExpansion=maximumExpansion;Padding=padding;MaximumWorldCoordinate=maximumWorldCoordinate;IsValid=true;}
    }
    public readonly struct FootEnvelopeResult
    {
        private readonly bool initialized;private readonly FootEnvelopeFailure failure;
        public FootEnvelopeFailure Failure=>initialized?failure:FootEnvelopeFailure.SourceUnavailable;
        public bool Succeeded=>Failure==FootEnvelopeFailure.None;
        public FootAffineEnvelope Envelope{get;}
        internal FootEnvelopeResult(FootEnvelopeFailure reason,FootAffineEnvelope envelope=null){initialized=true;failure=reason;Envelope=envelope;}
    }
    /// <summary>Immutable captured affine geometry. Conditional envelope covers the family of frames inside its explicit limits.</summary>
    public sealed class FootAffineModel
    {
        private readonly FootAffineFrame[] reference;
        private readonly FootAffineVertex[] vertices;
        public int DependencyCount=>reference.Length;public int VertexCount=>vertices.Length;
        public FootAffineFrame Reference(int index)=>reference[index];
        public FootAffineModel(FootAffineFrame[] frames,FootAffineVertex[] points)
        {
            if(frames==null||frames.Length<1||frames.Length>4096||points==null||points.Length<1||points.Length>1000000)throw new ArgumentException("Capture bounded nonempty geometry.");reference=(FootAffineFrame[])frames.Clone();vertices=(FootAffineVertex[])points.Clone();
            foreach(var frame in reference)if(!frame.IsValid)throw new ArgumentException("Default frames are invalid.");
            foreach(var vertex in vertices){if(vertex==null)throw new ArgumentException("A vertex is missing.");for(int i=0;i<vertex.InfluenceCount;i++)if(vertex[i].Dependency>=reference.Length)throw new ArgumentException("Influence dependency is outside the model.");}
        }
        private void Evaluate(int index,FootAffineFrame[] frames,out double x,out double y,out double z)
        {x=0;y=0;z=0;var v=vertices[index];for(int i=0;i<v.InfluenceCount;i++){var influence=v[i];frames[influence.Dependency].Apply(influence.Point,out double a,out double b,out double c);x+=a*influence.Weight;y+=b*influence.Weight;z+=c*influence.Weight;}}
        public Vector3 EvaluateVertex(int index,FootAffineFrame[] frames)
        {if(frames==null||frames.Length!=reference.Length)throw new ArgumentException("Supply all affine dependencies.");foreach(var frame in frames)if(!frame.IsValid)throw new ArgumentException("Supply valid frames.");Evaluate(index,frames,out double x,out double y,out double z);var result=new Vector3((float)x,(float)y,(float)z);if(!SupportMath.Finite(result))throw new ArgumentException("Point exceeds float coordinates.");return result;}
        public FootEnvelopeResult Build(FootAffineLimit[] limits,in FootEnvelopePolicy policy)
        {
            if(!policy.IsValid||limits==null||limits.Length!=reference.Length)return new FootEnvelopeResult(FootEnvelopeFailure.InvalidRequest);
            var captured=(FootAffineLimit[])limits.Clone();foreach(var limit in captured)if(!limit.IsValid)return new FootEnvelopeResult(FootEnvelopeFailure.InvalidRequest);
            if(!TermsWithin(reference,captured,policy.MaximumWorldCoordinate))return new FootEnvelopeResult(FootEnvelopeFailure.NumericalRange);
            double minX=double.PositiveInfinity,minY=minX,minZ=minX,maxX=double.NegativeInfinity,maxY=maxX,maxZ=maxX,expansion=0,magnitude=1;
            for(int i=0;i<vertices.Length;i++)
            {
                Evaluate(i,reference,out double x,out double y,out double z);if(!FootAffineMath.Finite(x)||!FootAffineMath.Finite(y)||!FootAffineMath.Finite(z))return new FootEnvelopeResult(FootEnvelopeFailure.NumericalRange);
                minX=Math.Min(minX,x);maxX=Math.Max(maxX,x);minY=Math.Min(minY,y);maxY=Math.Max(maxY,y);minZ=Math.Min(minZ,z);maxZ=Math.Max(maxZ,z);magnitude=Math.Max(magnitude,Math.Max(Math.Abs(x),Math.Max(Math.Abs(y),Math.Abs(z))));
                double change=0;var vertex=vertices[i];for(int j=0;j<vertex.InfluenceCount;j++){var influence=vertex[j];change+=Math.Abs(influence.Weight)*FootAffineLimit.MaximumPointChange(influence.Point,captured[influence.Dependency]);}
                if(!FootAffineMath.Finite(change))return new FootEnvelopeResult(FootEnvelopeFailure.NumericalRange);expansion=Math.Max(expansion,change);
            }
            if(expansion>policy.MaximumExpansion)return new FootEnvelopeResult(FootEnvelopeFailure.ExpansionBudget);
            // Covers float output rounding and native affine reconstruction within the declared coordinate clinic.
            double padding=policy.Padding+64*1.1920928955078125e-7*Math.Max(policy.MaximumWorldCoordinate,Math.Max(magnitude,expansion));
            var center=new Vector3((float)((minX+maxX)*.5),(float)((minY+maxY)*.5),(float)((minZ+maxZ)*.5));var half=new Vector3((float)((maxX-minX)*.5+expansion+padding),(float)((maxY-minY)*.5+expansion+padding),(float)((maxZ-minZ)*.5+expansion+padding));
            try{var box=new SwingBox(half,center);var range=new BoxSweep(center,center,half,Quaternion.identity);return new FootEnvelopeResult(FootEnvelopeFailure.None,new FootAffineEnvelope(this,captured,box,expansion,policy));}
            catch(ArgumentException){return new FootEnvelopeResult(FootEnvelopeFailure.NumericalRange);}
        }
        internal bool TermsWithin(FootAffineFrame[] frames,FootAffineLimit[] limits,double maximum)
        {
            foreach(var vertex in vertices)for(int i=0;i<vertex.InfluenceCount;i++)
            {
                var influence=vertex[i];if(influence.Weight==0)continue;var f=frames[influence.Dependency];var limit=limits==null?new FootAffineLimit(0,0,0,0):limits[influence.Dependency];var p=influence.Point;
                for(int axis=0;axis<3;axis++)if((Math.Abs((double)f.X[axis])+limit.X)*Math.Abs((double)p.x)>maximum||(Math.Abs((double)f.Y[axis])+limit.Y)*Math.Abs((double)p.y)>maximum||(Math.Abs((double)f.Z[axis])+limit.Z)*Math.Abs((double)p.z)>maximum||Math.Abs((double)f.Translation[axis])+limit.Translation>maximum)return false;
            }
            return true;
        }
    }
    public sealed class FootAffineEnvelope
    {
        private readonly FootAffineLimit[] limits;
        public FootAffineModel Model{get;}public SwingBox Box{get;}public double Expansion{get;}public FootEnvelopePolicy Policy{get;}
        public bool IsRigidWithinLimits=>Expansion==0;
        internal FootAffineEnvelope(FootAffineModel model,FootAffineLimit[] source,SwingBox box,double expansion,FootEnvelopePolicy policy){Model=model;limits=source;Box=box;Expansion=expansion;Policy=policy;}
        public FootEnvelopeFailure Validate(FootAffineModel model,FootAffineFrame[] current)
        {
            if(!ReferenceEquals(Model,model))return FootEnvelopeFailure.ModelMismatch;
            if(current==null||current.Length!=limits.Length)return FootEnvelopeFailure.InvalidRequest;
            for(int i=0;i<limits.Length;i++)if(!current[i].IsValid)return FootEnvelopeFailure.InvalidRequest;else if(!limits[i].Covers(Model.Reference(i),current[i]))return FootEnvelopeFailure.PoseOutside;
            if(!Model.TermsWithin(current,null,Policy.MaximumWorldCoordinate))return FootEnvelopeFailure.NumericalRange;
            return FootEnvelopeFailure.None;
        }
    }
    internal static class FootAffineMath
    {
        public static bool Finite(double v)=>!double.IsNaN(v)&&!double.IsInfinity(v);
        public static bool Nonnegative(double v)=>Finite(v)&&v>=0;
        public static double Distance(Vector3 a,Vector3 b){double x=(double)a.x-b.x,y=(double)a.y-b.y,z=(double)a.z-b.z;return Math.Sqrt(x*x+y*y+z*z);}
        public static Vector3 Lerp(Vector3 a,Vector3 b,float t)=>new Vector3((float)((1-(double)t)*a.x+(double)t*b.x),(float)((1-(double)t)*a.y+(double)t*b.y),(float)((1-(double)t)*a.z+(double)t*b.z));
    }
}
