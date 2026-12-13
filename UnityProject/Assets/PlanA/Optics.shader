Shader "PlanA/Optics"
{
    Properties
    {
        _MainTex("Reflections", 2D) = "white" {}
        _Travel("Glint offset in iris diameters", Vector) = (0,0,0,0)
        _Probe("Test tint",Color) = (1,1,1,0)
        _Glints("Catchlight intensity",Range(0,1)) = 1
        _Layer("Test layer",Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+6" "RenderType"="Transparent" }
        Pass
        {
            Name "Ocular"
            Cull Off ZTest LEqual ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _Travel, _Probe;
                float _Glints, _Layer;
            CBUFFER_END
            struct V { float4 position:POSITION; float3 normal:NORMAL; float2 uv:TEXCOORD0; };
            struct F { float4 clipPos:SV_POSITION; float2 uv:TEXCOORD0; float3 view:TEXCOORD1; float3 normal:TEXCOORD2; };
            F vert(V v)
            {
                F o;
                float3 world=TransformObjectToWorld(v.position.xyz);
                o.clipPos=TransformWorldToHClip(world);
                o.view=GetWorldSpaceViewDir(world);
                o.normal=TransformObjectToWorldNormal(v.normal);
                o.uv=v.uv;
                return o;
            }
            half4 frag(F i):SV_Target
            {
                bool lens=i.uv.x>.5;
                float2 uv=i.uv;
                // Prevent the translated catchlight from wrapping into the cornea tile.
                if(!lens) uv=clamp(uv-float2(_Travel.x*.5,_Travel.y),float2(.002,.003),float2(.498,.997));
                half4 c=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv);
                if(lens)
                {
                    float3 n=normalize(i.normal);
                    float3 v=normalize(i.view);
                    half grazing=pow(1-saturate(abs(dot(n,v))),2);
                    half sheen=pow(abs(dot(n,normalize(v+float3(-.32,.56,.77)))),32);
                    c.a*=.72+.65*sheen+1.15*grazing;
                }
                else {
                    // Preserve the antialiased edge but fully cover the iris in the key-light core.
                    c.rgb*=lerp(half3(1,1,1),half3(.06,.94,1),saturate(_Travel.z));
                    c.a=saturate(c.a*1.006h)*_Glints;
                }
                if(_Layer>0) {
                    if((_Layer<1.5)==lens) discard;
                    c.rgb=lerp(c.rgb,_Probe.rgb,_Probe.a);
                }
                return c;
            }
            ENDHLSL
        }
    }
}