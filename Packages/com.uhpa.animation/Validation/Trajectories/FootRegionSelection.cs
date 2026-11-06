using System;
using System.Collections.Generic;
using UHPA.Contacts;
using UnityEngine;
namespace UHPA.Trajectories
{
    public enum FootVolumeFailure{None,InvalidRequest,UnsupportedSource,InvalidGeometry,EmptyRegion,RegionLimit,SourceChanged,PoseChanged,Unavailable,NumericalRange}
    /// <summary>Explicit authoring hypothesis in metres; never an implicit body-independent foot size.</summary>
    public readonly struct FootRegionPolicy
    {
        public bool IsValid{get;}
        public float MinimumLegShare{get;}
        public float MaximumSeedHeight{get;}
        public float MaximumSeedRadius{get;}
        public float MaximumRegionRadius{get;}
        public int MaximumVertices{get;}
        public int MaximumTriangles{get;}
        public float Padding{get;}
        public FootRegionPolicy(float minimumLegShare,float maximumSeedHeight,float maximumSeedRadius,float maximumRegionRadius,int maximumVertices,int maximumTriangles,float padding)
        {
            if(!SupportMath.Finite(minimumLegShare)||minimumLegShare<=0||minimumLegShare>1||!SupportMath.Finite(maximumSeedHeight)||maximumSeedHeight<0||!SupportMath.Finite(maximumSeedRadius)||maximumSeedRadius<=0||!SupportMath.Finite(maximumRegionRadius)||maximumRegionRadius<maximumSeedRadius||maximumVertices<3||maximumTriangles<1||!SupportMath.Finite(padding)||padding<=0)throw new ArgumentException("Capture finite bounded anatomical region settings.");
            MinimumLegShare=minimumLegShare;MaximumSeedHeight=maximumSeedHeight;MaximumSeedRadius=maximumSeedRadius;MaximumRegionRadius=maximumRegionRadius;MaximumVertices=maximumVertices;MaximumTriangles=maximumTriangles;Padding=padding;IsValid=true;
        }
    }
    /// <summary>Frozen one-ring surface region: every triangle incident to a seed is included in full.</summary>
    public sealed class FootRegionSelection
    {
        public FootVolumeFailure Failure{get;}
        public bool Succeeded=>Failure==FootVolumeFailure.None;
        public int SeedCount{get;}
        public int TriangleCount=>TriangleIndices.Count/3;
        public int VertexCount=>VertexIndices.Count;
        public IReadOnlyList<int> VertexIndices{get;}
        public IReadOnlyList<int> TriangleIndices{get;}
        private FootRegionSelection(FootVolumeFailure failure,int seeds=0,int[] vertices=null,int[] triangles=null)
        {Failure=failure;SeedCount=seeds;VertexIndices=Array.AsReadOnly(vertices??Array.Empty<int>());TriangleIndices=Array.AsReadOnly(triangles??Array.Empty<int>());}
        public static FootRegionSelection Select(Vector3[] worldVertices,int[] triangles,float[] legShares,Vector3 ankle,Vector3 up,in FootRegionPolicy policy)
        {
            if(!policy.IsValid||worldVertices==null||triangles==null||legShares==null||!SupportMath.Finite(ankle)||!SupportMath.TryUnit(up,out var normal))return new FootRegionSelection(FootVolumeFailure.InvalidRequest);
            if(worldVertices.Length!=legShares.Length||triangles.Length%3!=0)return new FootRegionSelection(FootVolumeFailure.InvalidGeometry);
            var seeds=new bool[worldVertices.Length];int seedCount=0;
            for(int i=0;i<worldVertices.Length;i++)
            {
                if(!SupportMath.Finite(worldVertices[i])||!SupportMath.Finite(legShares[i])||legShares[i]<0||legShares[i]>1.00001f)return new FootRegionSelection(FootVolumeFailure.InvalidGeometry);
                double dx=(double)worldVertices[i].x-ankle.x,dy=(double)worldVertices[i].y-ankle.y,dz=(double)worldVertices[i].z-ankle.z;
                double height=dx*normal.x+dy*normal.y+dz*normal.z,distance=Math.Sqrt(dx*dx+dy*dy+dz*dz);
                if(legShares[i]>=policy.MinimumLegShare&&height<=policy.MaximumSeedHeight&&distance<=policy.MaximumSeedRadius){seeds[i]=true;seedCount++;}
            }
            var selected=new bool[worldVertices.Length];var faces=new List<int>();int count=0;bool hasSurface=false;
            for(int i=0;i<triangles.Length;i+=3)
            {
                int a=triangles[i],b=triangles[i+1],c=triangles[i+2];if(a<0||b<0||c<0||a>=seeds.Length||b>=seeds.Length||c>=seeds.Length)return new FootRegionSelection(FootVolumeFailure.InvalidGeometry);
                if(!seeds[a]&&!seeds[b]&&!seeds[c])continue;
                double ux=(double)worldVertices[b].x-worldVertices[a].x,uy=(double)worldVertices[b].y-worldVertices[a].y,uz=(double)worldVertices[b].z-worldVertices[a].z;
                double vx=(double)worldVertices[c].x-worldVertices[a].x,vy=(double)worldVertices[c].y-worldVertices[a].y,vz=(double)worldVertices[c].z-worldVertices[a].z;
                double crossX=uy*vz-uz*vy,crossY=uz*vx-ux*vz,crossZ=ux*vy-uy*vx;
                hasSurface|=crossX!=0||crossY!=0||crossZ!=0;
                for(int j=0;j<3;j++)
                {
                    int index=triangles[i+j];double dx=(double)worldVertices[index].x-ankle.x,dy=(double)worldVertices[index].y-ankle.y,dz=(double)worldVertices[index].z-ankle.z;
                    if(Math.Sqrt(dx*dx+dy*dy+dz*dz)>policy.MaximumRegionRadius)return new FootRegionSelection(FootVolumeFailure.RegionLimit);
                    if(!selected[index]){selected[index]=true;count++;}faces.Add(index);
                }
                if(count>policy.MaximumVertices||faces.Count/3>policy.MaximumTriangles)return new FootRegionSelection(FootVolumeFailure.RegionLimit);
            }
            if(faces.Count==0)return new FootRegionSelection(FootVolumeFailure.EmptyRegion);
            if(!hasSurface||count<3)return new FootRegionSelection(FootVolumeFailure.InvalidGeometry);
            var indices=new int[count];int cursor=0;for(int i=0;i<selected.Length;i++)if(selected[i])indices[cursor++]=i;
            return new FootRegionSelection(FootVolumeFailure.None,seedCount,indices,faces.ToArray());
        }
    }
}
