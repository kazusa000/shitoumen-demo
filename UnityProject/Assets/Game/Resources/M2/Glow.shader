Shader "M2/Glow" {
 SubShader {
 Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+10" }
 Pass {
 Cull Off ZWrite Off Blend One One
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 struct V {float4 p:SV_POSITION; float2 uv:TEXCOORD0;};
 V vert(float4 p:POSITION,float2 uv:TEXCOORD0){
 V o;o.p=TransformObjectToHClip(p.xyz);o.uv=uv;return o;}
 half4 frag(V i):SV_Target {
 float d=abs(i.uv.y-.5)*2;
 float lum=pow(saturate(1-d),2.7)*(.86+.06*sin(_Time.y*43));
 return half4(lum*float3(2,.19,.015),1);}
 ENDHLSL
 }
 }
}