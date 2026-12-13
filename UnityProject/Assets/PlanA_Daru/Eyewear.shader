Shader "PlanA_Daru/Eyewear" {
 SubShader {
 Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+4" "RenderType"="Transparent" }
 Pass {
 Cull Off ZTest LEqual ZWrite Off
 Blend SrcAlpha OneMinusSrcAlpha
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 struct V {float4 p:POSITION;float2 uv:TEXCOORD0;};
 struct F {float4 p:SV_POSITION;float2 uv:TEXCOORD0;float3 view:TEXCOORD1;};
 F vert(V v){
 F o; o.p=TransformObjectToHClip(v.p.xyz);o.uv=v.uv;o.view=GetWorldSpaceViewDir(TransformObjectToWorld(v.p.xyz));return o;
 }
 half4 frag(F f):SV_Target {
 float2 u=f.uv;
 float t=u.x-.48*u.y+.13*normalize(f.view).x;
 float glint=smoothstep(.55,.95,u.y)*exp(-150*pow(abs(t-.43),2));
 float edge=smoothstep(.44,.505,max(abs(u.x-.5),abs(u.y-.5)));
 return half4(.70,.84,.93,.018+.08*glint+.15*edge);
 }
 ENDHLSL
 }
 }
}