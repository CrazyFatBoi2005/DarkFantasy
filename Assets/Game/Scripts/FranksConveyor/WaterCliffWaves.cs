using UnityEngine;
namespace DarkFantasy.FranksConveyor
{
    /// <summary>Two batched GPU surfaces; no wave objects, simulation or per-frame material writes.</summary>
    [ExecuteAlways,DisallowMultipleComponent]
    public sealed class WaterCliffWaves:MonoBehaviour
    {
        [Range(0,2)] public float waveHeight=1.35f;
        [Range(3,15)] public float period=7;
        [Range(0,1)] public float foam=.95f;
        [Tooltip("-1 uses real time. Non-negative values freeze only this effect for comparison.")] public float captureTime=-1;
        [SerializeField] Renderer[] surfaces;
        MaterialPropertyBlock block;
        public void Configure(Renderer[] value){surfaces=value;Apply();}
        void OnEnable(){Apply();}
        void OnValidate(){Apply();}
        public void Apply()
        {
            if(surfaces==null)return;if(block==null)block=new MaterialPropertyBlock();
            foreach(var surface in surfaces)if(surface){surface.GetPropertyBlock(block);block.SetFloat("_WaveHeight",Mathf.Clamp(waveHeight,0,2));block.SetFloat("_Period",Mathf.Clamp(period,3,15));block.SetFloat("_Foam",Mathf.Clamp01(foam));block.SetFloat("_CaptureTime",captureTime);surface.SetPropertyBlock(block);}
        }
    }
}
