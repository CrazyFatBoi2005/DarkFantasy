using System;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEngine.ProBuilder;
using UnityEngine.SceneManagement;
namespace DarkFantasy.EditorTools
{
    public static partial class FranksConveyorBuilder
    {
        // Roof is authored in a local x/y/z frame: ridge follows local z.
        static void PitchedRoof(string name,Vector3 origin,float width,float depth,float rise,float yaw=0)
        {
            var rot=Quaternion.Euler(0,yaw,0);
            Func<Vector3,Vector3> P=v=>origin+rot*v;
            float half=width*.5f, angle=Mathf.Atan2(rise,half)*Mathf.Rad2Deg;
            float slope=Mathf.Sqrt(half*half+rise*rise);
            foreach(float side in new[]{-1f,1f})
            {
                var slab=Box(name+" slate slope",P(new Vector3(side*half*.5f,rise*.5f,0)),new Vector3(slope+.5f,.18f,depth+.8f),roof,false);
                slab.transform.rotation=rot*Quaternion.Euler(0,0,-side*angle);
                // Broad shingle courses and staggered joints survive the pixel renderer.
                for(int row=0;row<7;row++)
                {
                    float t=(row+.5f)/7;
                    var course=Box(name+" slate course",P(new Vector3(side*half*t,rise*(1-t)+.13f,0)),new Vector3(slope/7+.1f,.09f,depth+.9f),roof,false);
                    course.transform.rotation=rot*Quaternion.Euler(0,0,-side*angle);

                }
            }
            Beam(name+" ridge",P(new Vector3(0,rise+.12f,-depth*.5f-.5f)),P(new Vector3(0,rise+.12f,depth*.5f+.5f)),.24f,roof);
            foreach(float z in new[]{-depth*.5f,depth*.5f})
            {
                var v=new[]{P(new Vector3(-half,0,z)),P(new Vector3(half,0,z)),P(new Vector3(0,rise,z))};
                var face=new Face(z<0?new[]{2,1,0}:new[]{0,1,2});
                var pb=ProBuilderMesh.Create(v,new[]{face});pb.ToMesh();pb.Refresh();pb.preserveMeshAssetOnDestroy=true;pb.name=name+" gable infill";pb.transform.SetParent(group);pb.GetComponent<Renderer>().sharedMaterial=plaster;meshes.Add(pb);
                float outZ=z+Mathf.Sign(z)*.16f;
                Beam(name+" barge left",P(new Vector3(-half-.3f,-.1f,outZ)),P(new Vector3(0,rise+.2f,outZ)),.24f,wood);
                Beam(name+" barge right",P(new Vector3(half+.3f,-.1f,outZ)),P(new Vector3(0,rise+.2f,outZ)),.24f,wood);
                Beam(name+" king post",P(new Vector3(0,0,outZ)),P(new Vector3(0,rise,outZ)),.2f,wood);
                Beam(name+" tie",P(new Vector3(-half,0,outZ)),P(new Vector3(half,0,outZ)),.25f,wood);
            }
        }
        static void ArchitecturalHouse()
        {
            // Cross-gabled farmhouse: long main ridge, projecting west gable and entry dormer.
            PitchedRoof("Main house",new Vector3(0,4.65f,9),18.5f,24.5f,5.2f,90);
            PitchedRoof("West projecting gable",new Vector3(-7,4.65f,1.8f),8.2f,7.4f,4.7f);
            PitchedRoof("Entry dormer",new Vector3(3.8f,5.6f,2.4f),4.3f,4.8f,3.1f);
            // Stone plinth, expressed timber floor beam and corner quoins.
            foreach(float z in new[]{-.32f,18.32f})
            {
                foreach(float x in new[]{-7f,7f})Box("Stone plinth",new Vector3(x,.7f,z),new Vector3(9.7f,.6f,.35f),stone,false);
                Box("Heavy eaves tie",new Vector3(0,4.35f,z),new Vector3(24.5f,.34f,.4f),wood,false);
                for(int x=-11;x<12;x+=3)Box("Projecting corbel",new Vector3(x,4.05f,z-.18f),new Vector3(.28f,.65f,.8f),wood,false);
            }
            foreach(float x in new[]{-12f,12f})foreach(float z in new[]{0f,18f})for(int r=0;r<7;r++)
                Box("Corner masonry quoin",new Vector3(x, .75f+r*.5f,z),new Vector3(r%2==0?1:.65f,.42f,r%2==0?.65f:1),stone,false);
            foreach(float x in new[]{-7f,7f})
            {
                foreach(float dx in new[]{-1.3f,1.3f})Box("Window jamb",new Vector3(x+dx,2.5f,-.32f),new Vector3(.22f,2.15f,.25f),wood,false);
                foreach(float y in new[]{1.45f,3.55f})Box("Window head and sill",new Vector3(x,y,-.4f),new Vector3(2.95f,.22f,.5f),wood,false);
                foreach(float dx in new[]{-.65f,.65f})Box("Window lattice",new Vector3(x+dx,2.5f,-.25f),new Vector3(.08f,1.8f,.1f),wood,false);
            }
            // A raised attic window makes the west gable a building, not a roof triangle.
            Box("Attic window recess",new Vector3(-7,6.1f,-1.94f),new Vector3(2,1.9f,.12f),iron,false);
            foreach(float x in new[]{-8.1f,-7f,-5.9f})Box("Attic oak jamb",new Vector3(x,6.1f,-2.05f),new Vector3(.15f,2.1f,.2f),wood,false);
            foreach(float y in new[]{5.05f,6.1f,7.15f})Box("Attic window rail",new Vector3(-7,y,-2.05f),new Vector3(2.4f,.16f,.2f),wood,false);
            Box("Chimney masonry",new Vector3(-9,7.7f,9),new Vector3(1.6f,8,1.8f),stone);
            for(int i=0;i<3;i++)Box("Chimney cap course",new Vector3(-9,11.5f+i*.22f,9),new Vector3(2-.15f*i,.18f,2.2f-.15f*i),stone,false);
            PitchedRoof("Entrance canopy",new Vector3(0,3.15f,-2.1f),5.6f,4.6f,1.5f);
            foreach(float x in new[]{-2.5f,2.5f})
            {
                Box("Porch footing",new Vector3(x,.25f,-4),new Vector3(.6f,.5f,.6f),stone);
                Box("Porch oak column",new Vector3(x,1.8f,-4),new Vector3(.26f,3.1f,.26f),wood);
                Beam("Porch knee brace",new Vector3(x,2.2f,-4),new Vector3(x-Mathf.Sign(x)*.8f,3.1f,-4),.18f,wood);
            }
            // Lean-to woodshed at the cliff-facing side.
            Box("Woodshed paved base",new Vector3(14,.12f,5),new Vector3(4,.24f,7),stone);
            var lean=Box("Woodshed slate roof",new Vector3(14,3,5),new Vector3(4.7f,.2f,7.7f),roof,false);lean.transform.rotation=Quaternion.Euler(0,0,-16);
            foreach(float z in new[]{1.7f,8.3f})Box("Woodshed post",new Vector3(15.8f,1.3f,z),new Vector3(.25f,2.6f,.25f),wood);
            for(int i=0;i<12;i++)Beam("Stacked firewood",new Vector3(12.6f,.45f+(i/4)*.38f,2.5f+(i%4)*.7f),new Vector3(14,.45f+(i/4)*.38f,2.5f+(i%4)*.7f),.32f,wood);
        }
        static void RelocateFreight()
        {
            foreach(var root in SceneManager.GetActiveScene().GetRootGameObjects())
                if(root.name.StartsWith("05 |")||root.name.StartsWith("06 |")||root.name.StartsWith("07 |")||root.name.StartsWith("08 |"))root.transform.position+=Vector3.forward*60;
            // Lift endpoints are world coordinates, unlike its child geometry.
            var so=new SerializedObject(lift);so.FindProperty("upper").vector3Value+=Vector3.forward*60;so.FindProperty("lower").vector3Value+=Vector3.forward*60;so.ApplyModifiedPropertiesWithoutUndo();
            Group("12 | Far yard freight house and approach");
            foreach(float x in new[]{-5f,5f})Box("Freight stone buttress",new Vector3(x,3,89.5f),new Vector3(2,6,9),stone);
            Box("Freight portal lintel",new Vector3(0,5.2f,85),new Vector3(12,1.6f,1.5f),stone);
            PitchedRoof("Freight chapel",new Vector3(0,6,89.5f),12,10,3.4f);
            foreach(float x in new[]{-4f,4f}){Box("Rune pier",new Vector3(x,2.5f,84.5f),new Vector3(.6f,5,.5f),stone,false);Lamp(new Vector3(x,3,83.8f),7,2);}
            // Clear central work route through the animal yards.
            for(int z=23;z<85;z+=2)Box("Worn yard paving",new Vector3(Mathf.Sin(z*.1f)*1.4f,.035f,z),new Vector3(4.8f,.07f,1.8f),stone,false);
            for(int z=24;z<98;z+=3)
            {Box("Cliff parapet",new Vector3(35,1,z),new Vector3(1,2,2.9f),stone);Box("Parapet coping",new Vector3(35,2.05f,z),new Vector3(1.2f,.18f,3),stone,false);}
        }
        static void Atmosphere()
        {
            Group("13 | Airborne dust and cavern motes");
            var material=AssetDatabase.LoadAssetAtPath<Material>(Root+"/AirMotes.mat");
            if(material==null){material=new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));AssetDatabase.CreateAsset(material,Root+"/AirMotes.mat");}
            material.SetFloat("_Surface",1);material.SetFloat("_Blend",0);material.SetFloat("_SrcBlend",5);material.SetFloat("_DstBlend",10);material.SetFloat("_ZWrite",0);material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");material.renderQueue=3000;
            foreach(var p in new[]{new Vector3(0,3,-8),new Vector3(0,3,45),new Vector3(0,3,78),new Vector3(0,-23,105),new Vector3(0,-23,145)})
            {
                var go=new GameObject("Slow drifting dust");go.transform.SetParent(group);go.transform.position=p;
                var ps=go.AddComponent<ParticleSystem>();ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                var main=ps.main;main.duration=24;main.loop=true;main.prewarm=true;main.startLifetime=new ParticleSystem.MinMaxCurve(14,24);main.startSpeed=new ParticleSystem.MinMaxCurve(.03f,.11f);main.startSize=new ParticleSystem.MinMaxCurve(.025f,.075f);main.startColor=new Color(.74f,.73f,.66f,.25f);main.maxParticles=180;main.simulationSpace=ParticleSystemSimulationSpace.World;
                var emission=ps.emission;emission.rateOverTime=6;
                var shape=ps.shape;shape.shapeType=ParticleSystemShapeType.Box;shape.scale=new Vector3(22,5,28);
                var velocity=ps.velocityOverLifetime;velocity.enabled=true;velocity.space=ParticleSystemSimulationSpace.World;velocity.x=.1f;velocity.y=.025f;velocity.z=.035f;
                var noise=ps.noise;noise.enabled=true;noise.strength=.12f;noise.frequency=.15f;noise.scrollSpeed=.08f;
                var color=ps.colorOverLifetime;color.enabled=true;var gradient=new Gradient();gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(1,.2f),new GradientAlphaKey(1,.75f),new GradientAlphaKey(0,1)});color.color=gradient;
                go.GetComponent<ParticleSystemRenderer>().sharedMaterial=material;ps.Play();ps.Simulate(18,true,false,true);ps.Play();
            }
        }
    }
}
