Shader "Hidden/MoeMate/WindowDepth"
{
    SubShader
    {
        Tags { "Queue"="Geometry-100" }
        Pass
        {
            Cull Off ZWrite On ZTest LEqual ColorMask 0
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 vert(float4 position : POSITION) : SV_POSITION { return UnityObjectToClipPos(position); }
            fixed4 frag() : SV_Target { return 0; }
            ENDCG
        }
    }
}
