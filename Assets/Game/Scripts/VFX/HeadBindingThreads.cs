using UnityEngine;
using UnityEngine.Rendering;

namespace DarkFantasy.VFX
{
    public enum HeadBindingPhase { Dormant, Attached, Dispersing, Reaching }

    // Cosmetic only: consumes assembly state, never applies forces or assembly commands.
    public sealed class HeadBindingThreads
    {
        public HeadBindingPhase Phase { get; private set; }
        public bool IsVisible { get; private set; }
        public float Scatter { get; private set; }
        public float Spread { get; private set; }
        public static float DistanceWeight(float distance,float diffuseDistance=3f){float t=Mathf.InverseLerp(.3f,Mathf.Max(.31f,diffuseDistance),distance);return t*t*(3-2*t);}
        public static float DistanceSpread(float distance,float minimum,float maximum,float diffuseDistance=3f)=>Mathf.Lerp(Mathf.Max(.001f,minimum),Mathf.Max(Mathf.Max(.001f,minimum),maximum),DistanceWeight(distance,diffuseDistance));
        private readonly LineRenderer[] lines = new LineRenderer[24];
        private readonly ParticleSystem particles;
        private readonly ParticleSystemRenderer particleRenderer;
        private readonly ParticleSystem.Particle[] motes=new ParticleSystem.Particle[48];
        private readonly MaterialPropertyBlock particleProps=new MaterialPropertyBlock();
        private readonly Vector3[] points = new Vector3[40];
        private readonly MaterialPropertyBlock props = new MaterialPropertyBlock();
        // Stable strand identities fade individually as distance grows; no detach burst.
        public static float StrandVisibility(int index,float scatter) {
            if(index%4==0)return 1;
            int rank=(index*7)%24;
            float end=.25f+rank/23f*.7f;
            return 1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(Mathf.Max(0,end-.25f),end,scatter));
        }

        public HeadBindingThreads(Transform parent, Material material)
        {
            for (int i=0;i<lines.Length;i++)
            {
                var go=new GameObject("Binding thread "+i);go.transform.SetParent(parent,false);
                var line=go.AddComponent<LineRenderer>();lines[i]=line;
                line.sharedMaterial=material;line.useWorldSpace=true;line.positionCount=points.Length;
                line.alignment=LineAlignment.View;line.textureMode=LineTextureMode.Stretch;
                line.numCapVertices=3;line.numCornerVertices=2;
                line.shadowCastingMode=ShadowCastingMode.Off;line.receiveShadows=false;line.enabled=false;
                line.widthMultiplier=i<6?.023f+(i%3)*.004f:i<12?.011f+(i%3)*.002f:.007f+(i%4)*.0015f;
            }
            var moteObject=new GameObject("Binding motes");moteObject.transform.SetParent(parent,false);
            particles=moteObject.AddComponent<ParticleSystem>();particles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=particles.main;main.playOnAwake=false;main.loop=false;main.simulationSpace=ParticleSystemSimulationSpace.World;main.maxParticles=motes.Length;main.startSpeed=0;
            var emission=particles.emission;emission.enabled=false;var shape=particles.shape;shape.enabled=false;
            particleRenderer=particles.GetComponent<ParticleSystemRenderer>();particleRenderer.sharedMaterial=material;particleRenderer.renderMode=ParticleSystemRenderMode.Billboard;
            particleRenderer.shadowCastingMode=ShadowCastingMode.Off;particleRenderer.receiveShadows=false;
            particles.Play();particles.Pause();particleRenderer.enabled=false;
        }
        public void Hide(){IsVisible=false;foreach(var line in lines)if(line)line.enabled=false;if(particleRenderer)particleRenderer.enabled=false;}
        public static Color GradientColor(Color tint,float level,float whiteFlash)
            =>Color.Lerp(Color.Lerp(Color.black,tint,Mathf.Clamp01(level)),Color.white,Mathf.Clamp01(whiteFlash));
        public void Update(Vector3 root,Vector3 tip,bool attached,bool hasTarget,float time,Color tint,float glow,Bounds head,int layer,float minimumSpread=.012f,float maximumSpread=.22f,float diffuseDistance=3f,float motion=0f,float opacity=1f)
        {
            Phase=attached?HeadBindingPhase.Attached:hasTarget?HeadBindingPhase.Reaching:HeadBindingPhase.Dormant;
            if(Phase==HeadBindingPhase.Dormant){Hide();return;}
            Vector3 axis=tip-root;
            Scatter=attached?0:DistanceWeight(axis.magnitude,diffuseDistance);
            Spread=DistanceSpread(attached?0:axis.magnitude,minimumSpread,maximumSpread,diffuseDistance);
            var direction=axis.sqrMagnitude>.0001f?axis.normalized:Vector3.up;
            var right=Vector3.Cross(direction,Vector3.forward);
            if(right.sqrMagnitude<.01f)right=Vector3.Cross(direction,Vector3.right);
            right.Normalize();var forward=Vector3.Cross(direction,right).normalized;
            IsVisible=true;
            for(int k=0;k<lines.Length;k++)
            {
                var line=lines[k];float visibility=StrandVisibility(k,Scatter);line.enabled=visibility>0;line.gameObject.layer=layer;
                if(!line.enabled)continue;
                float phase=k*2.399f;
                Vector3 radial=right*Mathf.Cos(phase)+forward*Mathf.Sin(phase);
                float reach=1;
                for(int j=0;j<points.Length;j++)
                {
                    float u=j/(float)(points.Length-1),v=u*reach;
                    Vector3 c1=root+Vector3.up*Mathf.Min(.12f,axis.magnitude*.4f);
                    Vector3 c2=tip-direction*Mathf.Min(.09f,axis.magnitude*.3f);
                    Vector3 p=(1-v)*(1-v)*(1-v)*root+3*(1-v)*(1-v)*v*c1+3*(1-v)*v*v*c2+v*v*v*tip;
                    float bow=Mathf.Sin(v*Mathf.PI);
                    p+=radial*(.003f+bow*(Spread+(k<6?.006f:k<12?.015f:.033f)));
                    p+=right*Mathf.Sin(v*7+time*.9f+phase)*bow*(.006f+Scatter*.035f);
                    p+=forward*Mathf.Sin(v*9-time*.7f+phase)*bow*(.005f+Scatter*.025f);
                    if(motion>0)
                    {
                        float loose=(1-v)*(1-v);
                        p+=radial*loose*motion*(.045f+.035f*Mathf.Sin(time*3.8f+phase));
                        p+=right*bow*motion*.06f*Mathf.Sin(v*11-time*4.5f+phase);
                        p+=forward*bow*motion*.045f*Mathf.Sin(v*9-time*4f+phase);
                    }
                    points[j]=p;
                }
                line.SetPositions(points);
                Color strandTint=tint;strandTint.a=visibility*opacity;props.SetColor("_Tint",strandTint);props.SetFloat("_Glow",glow*1.6f);
                props.SetFloat("_VisualTime",time);props.SetFloat("_Dissolve",0);props.SetFloat("_Seed",k*3.71f);
                props.SetFloat("_Reach",0);props.SetFloat("_Scatter",Scatter);
                props.SetVector("_HeadBoundsMin",head.min);props.SetVector("_HeadBoundsMax",head.max);
                line.SetPropertyBlock(props);
            }
            particleRenderer.enabled=true;particleRenderer.gameObject.layer=layer;
            int count=0;
            for(int i=0;i<motes.Length;i++){
                float life=Mathf.Repeat(time*(.25f+(i%5)*.035f)+i*.618034f,1);
                float phase=i*2.399f+time*.28f;
                Vector3 radial=right*Mathf.Cos(phase)+forward*Mathf.Sin(phase);
                float reach=1;
                Vector3 pos=Vector3.Lerp(root,tip,life*reach)+radial*(.018f+Mathf.Sin(life*Mathf.PI)*(.03f+(i%7)*.007f+Scatter*Spread));
                pos+=forward*Mathf.Sin(life*8+phase)*.013f;
                float survival=i%6==0?1:StrandVisibility(i%24,Scatter);
                if(survival<=0)continue;
                float fade=Mathf.Sin(life*Mathf.PI)*survival;
                float level=.5f+.5f*Mathf.Sin(life*6.28318f+i*.37f);
                float flash=i%9==0?Mathf.Pow(Mathf.Max(0,Mathf.Sin(time*2.8f+i*.73f)),36):0;
                Color color=GradientColor(tint,level,flash);color.a=fade*.85f*Mathf.Lerp(1,.35f,Scatter)*opacity;
                motes[count++]=new ParticleSystem.Particle{position=pos,startColor=color,startSize=(i%8==0?.026f:.012f+(i%3)*.003f)*Mathf.Sqrt(Mathf.Max(0,fade)),startLifetime=2,remainingLifetime=1,randomSeed=(uint)(i+1)};
            }
            particles.SetParticles(motes,count);
            particleProps.SetColor("_Tint",Color.white);particleProps.SetFloat("_Glow",glow*2.5f);particleProps.SetFloat("_ParticleMode",1);
            particleProps.SetVector("_HeadBoundsMin",head.min);particleProps.SetVector("_HeadBoundsMax",head.max);
            particleRenderer.SetPropertyBlock(particleProps);
        }
    }
}
