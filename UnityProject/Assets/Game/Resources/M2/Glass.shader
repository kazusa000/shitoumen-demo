Shader "M2/Glass" {
 SubShader {
 Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" }
 Pass {
 ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 struct V {float4 p:SV_POSITION;float3 n:TEXCOORD0;float3 view:TEXCOORD1;float3 local:TEXCOORD2;};
 V vert(float4 p:POSITION,float3 n:NORMAL){
 V o;o.p=TransformObjectToHClip(p.xyz);o.n=TransformObjectToWorldNormal(n);
 o.view=GetWorldSpaceViewDir(TransformObjectToWorld(p.xyz));o.local=p.xyz;return o;}
 half4 frag(V i):SV_Target {
 float3 n=normalize(i.n),v=normalize(i.view);
 float edge=pow(1-saturate(dot(n,v)),2.8);
 float streak=pow(saturate(1-abs(i.local.x+.34)),82)*smoothstep(-.8,.7,i.local.y);
 return half4(.54+streak,.73+streak,.76+streak,.035+.59*edge+.86*streak);}
 ENDHLSL
 }
 }
}

