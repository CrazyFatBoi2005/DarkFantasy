Shader "Hidden/DarkFantasy/AsciiReviewBlend"
{
 Properties { _MainTex("ASCII",2D)="white"{} _Original("Original",2D)="white"{} _Strength("Strength",Range(0,1))=0.45 }
 SubShader { Pass { ZTest Always Cull Off ZWrite Off
 CGPROGRAM
 #pragma vertex vert_img
 #pragma fragment frag
 #include "UnityCG.cginc"
 sampler2D _MainTex; sampler2D _Original; float _Strength;
 fixed4 frag(v2f_img i):SV_Target { return lerp(tex2D(_Original,i.uv),tex2D(_MainTex,i.uv),_Strength); }
 ENDCG
 } }
}
