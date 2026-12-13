Shader "M2/Steiner" {
 SubShader {
 Tags { "RenderPipeline"="UniversalPipeline" }
 Pass {
 Cull Off ZWrite Off ZTest Always
 HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment Frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
 float _Clock;
 float3 rgb(float2 p){return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture,sampler_LinearClamp,saturate(p),0).rgb;}
 float hash(float x){return frac(sin(x*53.184)*6458.842);}
 half4 Frag(Varyings i):SV_Target {
 float t=_Clock;
 float a=smoothstep(0,.39,t)*(1-smoothstep(1.6,2.52,t));
 float2 uv=i.texcoord,q=uv-.5;
 float r=length(q*float2(1.5,1));
 float n=hash(floor(uv.y*82)+floor(t*19)*91);
 float band=sin(uv.y*23+t*17);
 float wave=sin(44*r-21*t);
 float2 p=uv+a*(q*(.12*wave-.27*r*r)+float2(.008*band+.074*pow(n,14),0));
 float2 d=a*(.017+.018*r)*float2(1+q.x,q.y);
 float3 col=float3(rgb(p+d).r,rgb(p).g,rgb(p-d).b);
 col=lerp(col,col*float3(.37,1.05,1.43)+float3(.015,.048,.083),a);
 col+=a*(.10*pow(n,6)+.09*pow(.5+.5*wave,5));
 col*=1+a*(.23*sin(uv.y*1610)+.20*sin(t*53)-.49*r);
 col+=a*exp(-abs(t-1.55)*13)*1.8;
 return half4(col,1);}
 ENDHLSL
 }
 }
}