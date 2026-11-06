using UHPA.Anatomy;
using Unity.Mathematics;

namespace UHPA.Baked
{
    /// <summary>Inline blittable bands; no arrays, native ownership or per-frame allocations.</summary>
    public readonly struct UHPArmClearanceData
    {
        private readonly float4 b0, b1, b2, b3, b4, b5, b6, b7;
        private readonly byte calibrated;
        public bool IsCalibrated => calibrated != 0;
        public UHPArmClearanceData(ArmClearanceProfile profile)
        {
            this = default;
            if (!profile.IsCalibrated) return;
            var h = profile.BandHeights; var l = profile.Lateral; var f = profile.Front; var b = profile.Back;
            b0 = new float4(h[0],l[0],f[0],b[0]); b1 = new float4(h[1],l[1],f[1],b[1]);
            b2 = new float4(h[2],l[2],f[2],b[2]); b3 = new float4(h[3],l[3],f[3],b[3]);
            b4 = new float4(h[4],l[4],f[4],b[4]); b5 = new float4(h[5],l[5],f[5],b[5]);
            b6 = new float4(h[6],l[6],f[6],b[6]); b7 = new float4(h[7],l[7],f[7],b[7]);
            calibrated = 1;
        }
        private float4 Band(int i)
        {
            switch(i) { case 0:return b0; case 1:return b1; case 2:return b2; case 3:return b3;
                case 4:return b4; case 5:return b5; case 6:return b6; default:return b7; }
        }
        public float3 Sample(float height)
        {
            if (height >= b0.x) return b0.yzw;
            for (int i=1;i<8;i++)
            {
                float4 a=Band(i-1), b=Band(i);
                if (height >= b.x) return math.lerp(a.yzw,b.yzw,math.saturate((a.x-height)/(a.x-b.x)));
            }
            return b7.yzw;
        }
    }
}
