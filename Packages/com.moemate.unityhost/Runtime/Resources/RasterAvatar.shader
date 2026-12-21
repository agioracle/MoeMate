Shader "MoeMate/RasterAvatar" {
Properties {_MainTex ("Character",2D)="white"{}}
SubShader {Tags {"Queue"="Transparent" "RenderType"="Transparent"} Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
Pass { CGPROGRAM
#pragma vertex vert_img
#pragma fragment frag
#include "UnityCG.cginc"
sampler2D _MainTex;
fixed4 frag(v2f_img i):SV_Target{return tex2D(_MainTex,i.uv);}
ENDCG }} }
