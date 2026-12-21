Shader "Hidden/MoeMate/Finish" {
 Properties { _MainTex ("Image", 2D)="white" {} }
 SubShader {
  Pass {
   Cull Off ZTest Always ZWrite Off
   CGPROGRAM
   #pragma vertex vert_img
   #pragma fragment frag
   #pragma target 3.0
   #include "UnityCG.cginc"
   sampler2D _MainTex;
   UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
   float4 _MainTex_TexelSize;
   float _Glow,_Occlusion;
   float eye(float2 uv) {
    #if UNITY_UV_STARTS_AT_TOP
    if (_MainTex_TexelSize.y<0)uv.y=1-uv.y;
    #endif
    float d=SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture,uv);
    #if defined(UNITY_REVERSED_Z)
    d=1-d;
    #endif
    return lerp(_ProjectionParams.y,_ProjectionParams.z,d);
   }
   fixed4 frag(v2f_img i):SV_Target {
    fixed4 src=tex2D(_MainTex,i.uv);
    if(src.a<.001)return src;
    float2 stepUV=abs(_MainTex_TexelSize.xy);
    float3 bloom=0;float occ=0;
    float center=eye(i.uv);
    [unroll] for(int j=0;j<8;j++){
        float a=j*.78539816;
        float2 dir=float2(cos(a),sin(a))*stepUV;
        if(_Glow>0){
            float4 color=tex2D(_MainTex,i.uv+dir*4);
            bloom+=max(color.rgb-.62,0)*color.a;
        }
        if(_Occlusion>0){
            float delta=center-eye(i.uv+dir*3);
            occ+=smoothstep(.005,.04,delta)*(1-smoothstep(.08,.32,delta));
        }
    }
    return fixed4(src.rgb*(1-_Occlusion*occ/8)+bloom*(_Glow/8)*src.a,src.a);
   }
   ENDCG
  }
 }
}
