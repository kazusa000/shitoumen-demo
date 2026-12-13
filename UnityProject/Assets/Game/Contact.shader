Shader "M1/Contact"
{
    SubShader
    {
        Tags { "Queue"="Transparent-20" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Out { float4 position:SV_POSITION; float2 uv:TEXCOORD0; };
            Out Vert(float4 p:POSITION,float2 uv:TEXCOORD0)
            {
                Out o; o.position=TransformObjectToHClip(p.xyz); o.uv=uv*2-1; return o;
            }
            half4 Frag(Out i):SV_Target
            {
                float d=dot(i.uv,i.uv);
                return half4(.015,.009,.023,.91*pow(saturate(1-d),1.48));
            }
            ENDHLSL
        }
    }
}