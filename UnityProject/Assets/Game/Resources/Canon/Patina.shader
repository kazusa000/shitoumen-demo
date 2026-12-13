Shader "Canon/Patina" {
 Properties {
  _Color("Finish",Color)=(1,1,1,1) _MainTex("Artwork",2D)="white" {}
  _BumpMap("Relief",2D)="bump" {} _NormalStrength("Strength",Float)=.3
  _Metal("Metal",Float)=0 _Rough("Roughness",Float)=.55
  _Glow("Phosphor",Float)=0 _Glass("Transparency",Float)=0
  _Write("Depth",Float)=1 _Cull("Cull",Float)=2 _Cut("Cutoff",Float)=0
  _Highlight("Selected",Float)=0
 }
 SubShader {
 Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
 HLSLINCLUDE
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
 TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
 CBUFFER_START(UnityPerMaterial)
 float4 _Color;
 float _NormalStrength,_Metal,_Rough,_Glow,_Glass,_Write,_Cut,_Cull,_Highlight;
 CBUFFER_END
 struct V {float4 p:SV_POSITION; float2 uv:TEXCOORD0; float3 n:TEXCOORD1; float3 view:TEXCOORD2; float4 t:TEXCOORD3;};
 V vert(float4 p:POSITION,float3 n:NORMAL,float2 uv:TEXCOORD0,float4 t:TANGENT){
 V o; o.p=TransformObjectToHClip(p.xyz);o.n=TransformObjectToWorldNormal(n);
 o.uv=uv;o.view=GetWorldSpaceViewDir(TransformObjectToWorld(p.xyz));
 o.t=float4(TransformObjectToWorldDir(t.xyz),t.w*GetOddNegativeScale());return o;}
 ENDHLSL
 Pass {
 Tags { "LightMode"="DepthNormalsOnly" }
 Cull [_Cull] ZWrite On
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment depthFragment
 half4 depthFragment(V i):SV_Target {clip(.5-_Glass);clip(SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv).a-_Cut);return half4(SafeNormalize(i.n),0);}
 ENDHLSL
 }
 Pass {
 Tags { "LightMode"="UniversalForwardOnly" }
 Cull [_Cull] ZWrite [_Write] Blend SrcAlpha OneMinusSrcAlpha
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 half4 frag(V i):SV_Target {
 float4 art=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv);
 clip(art.a-_Cut);
 float3 m=UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,i.uv),_NormalStrength);
 float3 n=normalize(i.n*m.z+i.t.xyz*m.x+cross(i.n,i.t.xyz)*i.t.w*m.y);
 float3 v=normalize(i.view),r=reflect(-v,n);
 float fresnel=pow(1-saturate(abs(dot(n,v))),3);
 float3 L=normalize(float3(-.32,.81,-.52));
 float f=.62+.49*dot(n,L);
 float stripe=pow(abs(dot(r,L)),lerp(64,9,_Rough));
 float band=smoothstep(.72,.93,abs(r.y+.29*r.x));
 float3 base=_Color.rgb*art.rgb;
 float3 light=base*(f+_Glow)+float3(.76,.86,1)*(.055*fresnel+(.09+_Metal*.32)*(stripe+band*.32));
 if(_Glass>.5)return half4(base*.65+(.11+fresnel)*float3(.35,.52,.56)+stripe*.47,saturate(_Color.a+fresnel*.34));
 return half4(light+_Highlight*float3(.18,.09,.015)*(.28+fresnel),1);}
 ENDHLSL
 }
 }
}