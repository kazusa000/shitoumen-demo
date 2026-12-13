Shader "M2/Shell" {
 Properties { _Color("Finish",Color)=(1,1,1,1) _MainTex("Display",2D)="white" {} _Mode("Mode",Float)=0 }
 SubShader {
 Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
 // LabFilm reconstructs silhouettes from the depth-normal prepass.
 // Without this pass it shades the casing with the scene behind it.
 Pass {
 Tags { "LightMode"="DepthNormalsOnly" }
 Cull Off ZWrite On Blend Off
 HLSLPROGRAM
 #pragma vertex depthVertex
 #pragma fragment depthFragment
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 struct DV { float4 p:SV_POSITION; float3 n:TEXCOORD0; };
 DV depthVertex(float4 p:POSITION,float3 n:NORMAL) {
 DV o; o.p=TransformObjectToHClip(p.xyz);o.n=TransformObjectToWorldNormal(n);return o;}
 half4 depthFragment(DV i):SV_Target {return half4(SafeNormalize(i.n),0);}
 ENDHLSL
 }
 Pass {
 Tags { "LightMode"="UniversalForwardOnly" }
 Cull Off ZWrite On Blend Off
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
 float4 _Color; float _Mode;
 struct V {float4 p:SV_POSITION; float2 uv:TEXCOORD0; float3 n:TEXCOORD1; float3 view:TEXCOORD2; float3 local:TEXCOORD3;};
 V vert(float4 p:POSITION,float3 n:NORMAL,float2 uv:TEXCOORD0){
 V o; o.p=TransformObjectToHClip(p.xyz);o.n=TransformObjectToWorldNormal(n);
 o.uv=uv;o.view=GetWorldSpaceViewDir(TransformObjectToWorld(p.xyz));o.local=p.xyz;return o;}
 half4 frag(V i):SV_Target {
 if(_Mode>2.5){
 float3 n=normalize(i.n),v=normalize(i.view);
 float fresnel=pow(1-saturate(abs(dot(n,v))),2);
 float gleam=smoothstep(.86,.99,dot(reflect(-v,n),normalize(float3(-.2,.7,-.45))));
 return half4(lerp(float3(.003,.128,.012),float3(.051,.72,.166),saturate(.4+.5*n.y+fresnel))+
               float3(.8,1,.75)*(.69*gleam+.105*fresnel),1);}
 if(_Mode>1.5)return _Color;
 if(_Mode>.5)return SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv)*_Color;
 float3 n=normalize(i.n),v=normalize(i.view);
 float3 L=normalize(float3(-.32,.81,-.52));
 float edge=pow(1-saturate(abs(dot(n,v))),3);
 float f=.68+.48*dot(n,L);
 float stripe=pow(abs(dot(reflect(-v,n),L)),22);
 return half4(_Color.rgb*f+float3(.56,.72,.81)*(.14*edge+.22*stripe),1);}
 ENDHLSL
 }
 }
}