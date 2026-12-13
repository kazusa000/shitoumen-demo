Shader "Canon/Focus" {
 SubShader {
 Tags { "RenderPipeline"="UniversalPipeline" }
 Pass {
 Cull Off ZWrite Off ZTest Always
 HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment Frag
 #pragma target 4.5
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
 float _Focus;
 half3 sampleRGB(float2 uv){return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture,sampler_LinearClamp,uv,0).rgb;}
 float circle(float2 uv){
     float z=LinearEyeDepth(SampleSceneDepth(uv),_ZBufferParams);
     return smoothstep(0,.62,z-_Focus);
 }
 half4 Frag(Varyings i):SV_Target {
     float2 uv=i.texcoord;
     float coc=circle(uv);
     half3 sum=sampleRGB(uv);
     if(coc<.035)return half4(sum,1);
     float count=1;
     float2 d=float2(.96,.28);
     [unroll] for(int j=1;j<=20;j++){
         float2 q=uv+d*sqrt((float)j)*coc*.0012*float2(_ScreenParams.y/_ScreenParams.x,1);
         float w=saturate(circle(q)*4);
         sum+=sampleRGB(q)*w;count+=w;
         d=mul(float2x2(-.73737,-.67549,.67549,-.73737),d);
     }
     return half4(sum/count,1);
 }
 ENDHLSL
 }
 }
}