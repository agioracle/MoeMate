Shader "MoeMate/Spark" {
 SubShader {
  Tags { "Queue"="Transparent+30" "RenderType"="Transparent" }
  ZWrite Off Cull Off Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
  Pass {
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   struct V {float4 vertex:POSITION; float2 uv:TEXCOORD0; fixed4 color:COLOR;};
   struct F {float4 pos:SV_POSITION; float2 uv:TEXCOORD0; fixed4 color:COLOR;};
   F vert(V v){F o;o.pos=UnityObjectToClipPos(v.vertex);o.color=v.color;o.uv=v.uv*2-1;return o;}
   fixed4 frag(F i):SV_Target{
     float2 s=sqrt(abs(i.uv));
     float d=s.x+s.y;
     return fixed4(i.color.rgb,i.color.a*(1-smoothstep(.78,1.04,d)));
   }
   ENDCG
  }
 }
}
