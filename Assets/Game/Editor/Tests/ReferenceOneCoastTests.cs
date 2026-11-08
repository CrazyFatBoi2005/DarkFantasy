using NUnit.Framework;
using DarkFantasy.EditorTools;
namespace DarkFantasy.EditorTests
{
    public sealed class ReferenceOneCoastTests
    {
        [Test]
        public void SpawnCoastPreservesBothAcceptedRouteWidths()
        {
            for(float z=-110;z<-67;z+=.1f)
            {
                float road=z<-89.36f?0:ForestApproachPass.RoadCentre(z);
                float foot=z<-89.36f?0:ForestApproachPass.FootRouteCentre(z);
                Assert.Greater(EnvironmentReferenceOnePass.Coast(z)-.9f,road+2.8f,"cart edge at "+z);
                Assert.Greater(EnvironmentReferenceOnePass.Coast(z)-.9f,foot+.8f,"foot edge at "+z);
            }
            Assert.AreEqual(39,EnvironmentReferenceOnePass.Coast(-67),.001f);
        }
    }
}
