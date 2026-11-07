using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace DarkFantasy.Rendering
{
    // Approximate one diffuse bounce in world space. No extra Unity lights or shadow maps.
    public sealed class ReadableSpillFeature : ScriptableRendererFeature
    {
        [SerializeField, Range(0, 1)] float strength = .42f;
        [SerializeField, Range(1, 6)] float radius = 4.2f;
        [SerializeField] LayerMask reflectingLayers = Physics.DefaultRaycastLayers;
        const int Capacity = 24;
        SpillPass gather, reset;
        public override void Create()
        {
            gather = new SpillPass(this, false) { renderPassEvent = RenderPassEvent.BeforeRenderingOpaques };
            reset = new SpillPass(this, true) { renderPassEvent = RenderPassEvent.AfterRendering };
        }
        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData data)
        {
            renderer.EnqueuePass(gather);
            renderer.EnqueuePass(reset);
        }

        sealed class SpillPass : ScriptableRenderPass
        {
            static readonly int Count = Shader.PropertyToID("_DFSpillCount"), Pos = Shader.PropertyToID("_DFSpillPos"),
                Power = Shader.PropertyToID("_DFSpillPower"), Normal = Shader.PropertyToID("_DFSpillNormal");
            static readonly Vector3[] Axes = {Vector3.down,Vector3.right,Vector3.left,Vector3.forward,Vector3.back,Vector3.up};
            readonly ReadableSpillFeature settings;
            readonly bool clear;
            readonly RaycastHit[] contacts = new RaycastHit[12];
            readonly Vector4[] pos = new Vector4[Capacity], power = new Vector4[Capacity], normal = new Vector4[Capacity];
            public SpillPass(ReadableSpillFeature settings, bool clear) { this.settings=settings; this.clear=clear; }
            sealed class Data { public SpillPass pass; public int count; }
            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                int count=0;
                if (!clear && settings.strength>0)
                {
                    var lights=frame.Get<UniversalLightData>().visibleLights;
                    for(int i=0;i<lights.Length && count<Capacity;i++)
                    {
                        var v=lights[i];
                        bool spot=v.lightType==LightType.Spot;
                        if ((!spot && v.lightType!=LightType.Point) || v.range<.1f) continue;
                        var origin=(Vector3)v.localToWorldMatrix.GetColumn(3);
                        var f=(Vector3)v.localToWorldMatrix.GetColumn(2);
                        var right=(Vector3)v.localToWorldMatrix.GetColumn(0);
                        var up=(Vector3)v.localToWorldMatrix.GetColumn(1);
                        float slope=spot?Mathf.Tan(Mathf.Min(75,v.spotAngle*.18f)*Mathf.Deg2Rad):0;
                        var carrier=v.light ? v.light.GetComponentInParent<Rigidbody>() : null;
                        for(int j=0;j<(spot?5:6) && count<Capacity;j++)
                        {
                            Vector3 dir=spot?(f+slope*(j==1?right:j==2?-right:j==3?up:j==4?-up:Vector3.zero)).normalized:Axes[j];
                            var hits=Physics.RaycastNonAlloc(origin,dir,contacts,v.range,settings.reflectingLayers,QueryTriggerInteraction.Ignore);
                            if(hits==0 || hits==contacts.Length) continue;
                            int first=-1; float nearest=float.PositiveInfinity;
                            for(int m=0;m<hits;m++){
                                if(carrier && contacts[m].rigidbody==carrier) continue;
                                if(contacts[m].distance<nearest){nearest=contacts[m].distance;first=m;}
                            }
                            if(first<0) continue;
                            var hit=contacts[first];
                            // Ignore the carrying rig, loose items and the lamp's own fittings.
                            if(hit.rigidbody || hit.distance<.10f || hit.collider is CharacterController) continue;
                            float d=hit.distance, reach=Mathf.Clamp01(1-Mathf.Pow(d/v.range,4));
                            float flux=v.finalColor.maxColorComponent*reach*reach*Mathf.Max(0,Vector3.Dot(-dir,hit.normal))/(1+d*d);
                            float gain=settings.strength*(spot?.65f:.85f)*flux/(1+flux);
                            if(gain<.001f) continue;
                            Vector3 tint=new Vector3(v.finalColor.r,v.finalColor.g,v.finalColor.b)/Mathf.Max(.001f,v.finalColor.maxColorComponent);
                            Vector3 p=hit.point;float r=Mathf.Min(settings.radius,v.range*.8f);
                            pos[count]=new Vector4(p.x,p.y,p.z,1/r);normal[count]=hit.normal;power[count]=tint*gain;count++;
                        }
                    }
                }
                using var b=graph.AddRasterRenderPass<Data>(clear?"Clear local spill":"Gather local spill",out var data);
                data.pass=this;data.count=count;b.AllowGlobalStateModification(true);
                b.SetRenderFunc((Data d,RasterGraphContext ctx)=>{
                    ctx.cmd.SetGlobalInt(Count,d.count);
                    if(d.count==0)return;
                    ctx.cmd.SetGlobalVectorArray(Pos,d.pass.pos);ctx.cmd.SetGlobalVectorArray(Normal,d.pass.normal);
                    ctx.cmd.SetGlobalVectorArray(Power,d.pass.power);
                });
            }
        }
    }
}
