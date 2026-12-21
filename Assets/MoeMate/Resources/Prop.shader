Shader "MoeMate/Prop" {
Properties { _Color ("Color",Color)=(1,1,1,1) }
SubShader { Tags { "RenderType"="Opaque" }
Pass {
CGPROGRAM
#pragma vertex vert
#pragma fragment frag
#include "UnityCG.cginc"
struct Output {float4 p:SV_POSITION;float3 n:TEXCOORD0;};
Output vert(appdata_base v) {
    Output o; o.p=UnityObjectToClipPos(v.vertex); o.n=UnityObjectToWorldNormal(v.normal); return o;
}
fixed4 _Color;
fixed4 frag(Output i):SV_Target {
    float3 n=normalize(i.n);
    float d=saturate(dot(n,normalize(float3(.4,.8,.6))));
    float shine=pow(saturate(dot(n,normalize(float3(.33,.52,.8)))),32);
    return fixed4(_Color.rgb*(.55+.5*d)+.22*shine,1);
}
ENDCG
}
}
}
