using System;
using NUnit.Framework;
using UHPA.Trajectories;
using UnityEngine;
namespace UHPA.Tests
{
    public sealed class FootRegionTests
    {
        private static FootRegionPolicy Policy()=>new FootRegionPolicy(.5f,.05f,.5f,1,100,100,.0001f);
        [Test] public void ASeedIncludesItsWholeTriangleIncludingNonSeedCorners()
        {
            var vertices=new[]{new Vector3(0,0,0),new Vector3(.1f,.2f,0),new Vector3(-.1f,.2f,0),new Vector3(0,.5f,0)};
            var result=FootRegionSelection.Select(vertices,new[]{0,1,2,1,2,3},new[]{1f,0f,0f,0f},Vector3.zero,Vector3.up,Policy());
            Assert.That(result.Failure,Is.EqualTo(FootVolumeFailure.None));Assert.That(result.SeedCount,Is.EqualTo(1));Assert.That(result.TriangleCount,Is.EqualTo(1));Assert.That(result.VertexCount,Is.EqualTo(3));Assert.That(result.VertexIndices,Is.EquivalentTo(new[]{0,1,2}));Assert.That(result.TriangleIndices,Is.EqualTo(new[]{0,1,2}));
        }
        [Test] public void SelectionIsIndependentOfWorldAxesAndTranslation()
        {
            var vertices=new[]{new Vector3(0,0,0),new Vector3(.1f,0,0),new Vector3(0,.1f,0)};var q=Quaternion.Euler(34,-17,28);var offset=new Vector3(4,2,-3);var transformed=Array.ConvertAll(vertices,p=>offset+q*p);
            var result=FootRegionSelection.Select(transformed,new[]{0,1,2},new[]{1f,1f,1f},offset,q*Vector3.up,Policy());Assert.That(result.Failure,Is.EqualTo(FootVolumeFailure.None));Assert.That(result.SeedCount,Is.EqualTo(2));Assert.That(result.VertexCount,Is.EqualTo(3));
        }
        [Test] public void EmptyInvalidTopologyAndHugeCrossRegionTriangleAreExplicitFailures()
        {
            var points=new[]{Vector3.zero,Vector3.right*.1f,Vector3.up*.1f};var triangles=new[]{0,1,2};
            Assert.That(FootRegionSelection.Select(points,triangles,new[]{0f,0f,0f},Vector3.zero,Vector3.up,Policy()).Failure,Is.EqualTo(FootVolumeFailure.EmptyRegion));
            Assert.That(FootRegionSelection.Select(points,new[]{0,1,7},new[]{1f,1f,1f},Vector3.zero,Vector3.up,Policy()).Failure,Is.EqualTo(FootVolumeFailure.InvalidGeometry));
            points[2]=Vector3.up*10;Assert.That(FootRegionSelection.Select(points,triangles,new[]{1f,0f,0f},Vector3.zero,Vector3.up,Policy()).Failure,Is.EqualTo(FootVolumeFailure.RegionLimit));
            Assert.That(default(FootRegionPolicy).IsValid,Is.False);Assert.That(FootRegionSelection.Select(points,triangles,new[]{1f,0f,0f},Vector3.zero,Vector3.up,default).Failure,Is.EqualTo(FootVolumeFailure.InvalidRequest));
        }
        [Test] public void APointOrCollinearFaceCannotPretendToBeAnAnatomicalSurface()
        {
            var points=new[]{Vector3.zero,Vector3.right*.1f,Vector3.right*.2f};var share=new[]{1f,1f,1f};
            Assert.That(FootRegionSelection.Select(points,new[]{0,0,0},share,Vector3.zero,Vector3.up,Policy()).Failure,Is.EqualTo(FootVolumeFailure.InvalidGeometry));
            Assert.That(FootRegionSelection.Select(points,new[]{0,1,2},share,Vector3.zero,Vector3.up,Policy()).Failure,Is.EqualTo(FootVolumeFailure.InvalidGeometry));
        }
    }
}
