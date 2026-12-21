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
     float shape=floor(i.color.a*4+.1);
     float2 p=i.uv;
     float opacity;
     if(shape>2.5){
       float dotNote=1-smoothstep(.22,.28,length((p-float2(-.22,-.4))*float2(.8,1)));
       float stem=(1-smoothstep(.07,.11,abs(p.x-.02)))*step(-.4,p.y)*step(p.y,.65);
       float flag=(1-smoothstep(.1,.16,abs(p.y-.57+.3*p.x)))*step(0,p.x)*step(p.x,.52);
       opacity=max(dotNote,max(stem,flag));
     }else if(shape>1.5){
       p*=1.15;p.y+=.12;
       float a=dot(p,p)-.48;
       float heart=a*a*a-p.x*p.x*p.y*p.y*p.y;
       opacity=1-smoothstep(-.015,.015,heart);
     }else{
       float2 s=sqrt(abs(p));
       opacity=1-smoothstep(.78,1.04,s.x+s.y);
     }
     return fixed4(i.color.rgb,opacity*.9);
   }
   ENDCG
  }
 }
}
