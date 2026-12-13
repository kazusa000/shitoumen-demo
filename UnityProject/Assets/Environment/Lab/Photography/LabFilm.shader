Shader "Hidden/Lab/AnimationPhotography"
{
    Properties
    {
        _Wash("Paper and pigment",2D)="gray" {}
        _Ink("Pencil opacity",Range(0,1))=0.62
        _Air("Light in air",Range(0,2))=1
        _Halo("Halation",Range(0,2))=1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off ZTest Always
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"
        TEXTURE2D(_Wash);
        SAMPLER(sampler_Wash);
        TEXTURE2D_X(_Halation);
        float4 _PixelSize;
        float _Period, _Ink, _Air, _Halo;
        #define DAY (_Period < .5)
        #define NIGHT (_Period > 1.5)
        #define PLAN (unity_OrthoParams.w > .5)
        float peak(float3 c) { return max(max(c.x,c.y),c.z); }
        float3 rgb(float2 uv) {return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture,sampler_LinearClamp,uv,0).rgb;}
        float hash(float2 p)
        {
            float3 p3=frac(p.xyx*float3(.1031,.1030,.0973));
            p3+=dot(p3,p3.yzx+33.33);
            return frac((p3.x+p3.y)*p3.z);
        }
        float eye(float d)
        {
            return PLAN ? LinearDepthToEyeDepth(d) : LinearEyeDepth(d,_ZBufferParams);
        }
        // Depth on the near side only. A fold shared by coplanar faces never acquires an ink line.
        float lineSample(float2 uv,float z,float3 n,float bias)
        {
            float nz=eye(SampleSceneDepth(uv));
            float rel=(nz-z)/max(.55,z);
            float dz=smoothstep(.0045,.022,rel);
            float3 m=SampleSceneNormals(uv);
            float bend=dot(n-m,n-m);
            float fold=smoothstep(.36,1.42,bend)*bias*(1-smoothstep(.011,.026,abs(rel)));
            return max(dz,fold);
        }
        float pencil(float2 uv,float z,float3 n)
        {
            float2 px=_PixelSize.xy;
            float a=lineSample(uv+float2(px.x,0),z,n,.80);
            float b=lineSample(uv+float2(0,px.y),z,n,.80);
            float c=lineSample(uv-float2(px.x,0),z,n,.16);
            float d=lineSample(uv-float2(0,px.y),z,n,.16);
            float fade=PLAN?.63:1-.77*smoothstep(2.0,7.8,z);
            return max(max(a,b),max(c,d))*fade*_Ink;
        }
        float2 sunSlope(){return DAY?float2(.525,-.34):float2(.363,.16);}
        // Project the 3.04 m sash and the lifted venetian blind along the key.
        float windowShape(float3 p,float blur)
        {
            float x=2.25-p.x;
            float2 q=p.yz+sunSlope()*x;
            float2 edge=float2(.723,1.479)-abs(q-float2(1.54,-1.38));
            float frame=smoothstep(-blur,blur,min(edge.x,edge.y));
            frame*=.10+.90*smoothstep(.016,.043+blur,abs(q.y+1.38));
            float blind=.14+.46*smoothstep(.24,.50,abs(frac(q.x*13.4)-.5));
            return frame*lerp(1,blind,smoothstep(1.985,2.045,q.x))*smoothstep(-.05,.14,x);
        }
        float pendant(float3 p)
        {
            float v=2.10-p.y;
            float2 radius=(p.xz-float2(.04,2.085))/max(.10,v+.15);
            return (1-smoothstep(.29,.80,length(radius*float2(.99,1.4))))*smoothstep(.0,.11,v);
        }
        // Translucent depth slices intersect the virtual window and terminate on visible geometry.
        // The dust planes are world anchored, independent of resolution and film grain.
        float3 aerial(float3 p,float2 screenXY)
        {
            float3 start=_WorldSpaceCameraPos;
            float3 ray=p-start;
            float dist=length(ray);
            float3 dir=ray/max(dist,.001);
            float glow=0, cone=0, dust=0;
            const int layers=38;
            float jitter=hash(floor(screenXY));
            float stepLength=min(dist,8.)/layers;
            [loop] for(int j=0;j<layers;j++)
            {
                float3 s=start+dir*((j+.5+(jitter-.5)*.84)*stepLength);
                float lamp=pendant(s);
                cone+=lamp*saturate(s.y-.54);
                if(!NIGHT)
                {
                    float lit=windowShape(s,.063);
                    float u=s.z+sunSlope().y*(2.25-s.x);
                    float edge=s.y+sunSlope().x*(2.25-s.x);
                    float gap=1-smoothstep(.011,.119,abs(edge-1.93));
                    gap+=.71*(1-smoothstep(.009,.058,abs(edge-1.71)));
                    float ribbons=.16+.39*smoothstep(.07,.38,abs(frac((u+1.36)*1.32)-.5))+.16*smoothstep(.13,.41,abs(frac(edge*3.65)-.5))+gap*.80;
                    glow+=lit*ribbons*saturate((s.x+2.18)*.235);
                }
            }
            if(!NIGHT)
            {
                int axis=abs(dir.z)>abs(dir.x)?2:0;
                float r=dir[axis];
                float origin=start[axis];
                [unroll] for(int k=0;k<8;k++)
                {
                    float plane=-3.13+k*.73;
                    float t=(plane-origin)/(r+.00001);
                    float3 s=start+dir*t;
                    float2 xy=float2(axis==2?s.x:s.z,s.y);
                    float2 grid=xy*3.7;
                    float2 tile=floor(grid)+plane;
                    float2 center=.18+.64*float2(hash(tile),hash(tile+91));
                    float size=.003+min(5.,abs(t))*.003;
                    float fleck=(1-smoothstep(.0,size,length(frac(grid)-center)))*step(.66,hash(tile-33));
                    dust+=fleck*windowShape(s,.025)*step(.12,t)*step(t,dist);
                }
            }
            float3 air=DAY?float3(1,.93,.69):float3(1,.36,.065);
            float3 lampColor=NIGHT?float3(1,.79,.53):float3(.98,.85,.58);
            return _Air*(air*(glow*stepLength*(DAY?.098:.073)+dust*.97)+lampColor*cone*stepLength*(NIGHT?.092:.034));
        }
        float3 pigment(float3 p,float3 n)
        {
            float3 an=abs(n);
            float2 coord=an.y>max(an.x,an.z)?p.xz:(an.x>an.z?p.zy:p.xy);
            float3 stain=SAMPLE_TEXTURE2D_LOD(_Wash,sampler_Wash,coord*float2(.47,.59),0).rgb;
            float wall=max(abs(p.x)-2.15,abs(p.z)-3.65);
            float broad=smoothstep(-.065,.055,wall);
            float ceiling=smoothstep(2.53,2.68,p.y);
            float trim=1-smoothstep(.055,.41,p.y);
            float rim=1-smoothstep(-.05,.54,min(2.25-abs(p.x),3.75-abs(p.z)));
            float age=max(broad*max(ceiling,trim),ceiling*rim);
            float corner=1-smoothstep(.0,.69,2.25-abs(p.x));
            float fall=age*(.34+(stain.g-.5)*1.4)+ceiling*corner*.19;
            return (1+(stain-float3(.51,.50,.48))*(.09+.23*max(ceiling,broad)))*clamp(1-fall,.30,1);
        }
        float4 Shade(Varyings i):SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
            float2 uv=i.texcoord;
            float3 c=rgb(uv);
            float raw=SampleSceneDepth(uv);
            float z=eye(raw);
            if(z>45)return float4(c,1);
            float3 p=ComputeWorldSpacePosition(uv,raw,UNITY_MATRIX_I_VP);
            float3 n=SampleSceneNormals(uv);
            float3 wa=DAY?float3(.97,1.025,1.17):NIGHT?float3(.69,.85,1.06):float3(.79,.88,1.11);
            float3 key=DAY?float3(1.16,1.015,.82):float3(1.74,.613,.167);
            float3 lightDir=normalize(float3(1,sunSlope()));
            float sun=NIGHT?0:windowShape(p,.021+.008*abs(2.25-p.x))*saturate(dot(n,lightDir)*1.88);
            float interior=1-smoothstep(2.50,2.81,p.x);
            float depth=smoothstep(.22,1.09,p.z);
            float high=smoothstep(1.68,2.65,p.y);
            float farWall=smoothstep(2.40,3.54,p.z);
            float eyeSide=saturate((p.x+2.25)*.225);
            float pool=pendant(p);
            float3 shade=wa*(DAY?.72:NIGHT?.75:.72);
            shade*=lerp(1.,.51,high)*lerp(.83,1.25,eyeSide);
            float3 lab=lerp(wa*(NIGHT?.455:.47),wa*(NIGHT?.255:.315),farWall);
            lab*=1-.28*high;
            float stage=(1-smoothstep(1.32,1.84,p.z))*(1-smoothstep(.93,1.37,abs(p.x)))*smoothstep(.88,1.31,p.y)*(1-smoothstep(1.77,2.1,p.y));
            lab+=stage*(NIGHT?float3(.46,.38,.28):float3(.12,.12,.10));
            float3 lamp=DAY?float3(1.10,.99,.74):NIGHT?float3(1.49,1.28,1.06):float3(1.23,.99,.74);
            float3 mixLight=lerp(shade,lerp(lab,lamp,pool),depth);
            mixLight=lerp(mixLight,key*(DAY?1.52:1.88),sun);
            if(PLAN)mixLight=lerp(mixLight,1.,.40)*.84;
            float lum=peak(c);
            float preserve=smoothstep(.74,1.46,lum)*(PLAN?.49:1.0);
            float3 coated=c*mixLight*pigment(p,n);
            coated=lerp(coated,c*1.12,preserve*(1-.82*sun));
            float3 col=lerp(c,coated,interior);
            float edge=pencil(uv,z,n)*interior;
            float3 hue=DAY?float3(.052,.031,.024):float3(.013,.016,.045);
            if(!PLAN)col+=aerial(p,i.positionCS.xy);
            col=lerp(col,min(col,col*.09+hue*.52),edge*(1-.45*preserve));
            return float4(max(col,0),1);
        }
        float3 blur(float2 uv,float2 r)
        {
            float3 a=rgb(uv-r)+rgb(uv+r)+rgb(uv+r*float2(-1,1))+rgb(uv+r*float2(1,-1));
            return a*.25;
        }
        float4 Luminous(Varyings i):SV_Target
        {
            float3 c=blur(i.texcoord,_PixelSize.xy*.52);
            float l=peak(c);
            return float4(min(c,4.0)*smoothstep(.27,.94,l),1);
        }
        float4 Soften(Varyings i):SV_Target
        {
            return float4(blur(i.texcoord,_PixelSize.xy*1.35)*.72+rgb(i.texcoord)*.28,1);
        }
        float3 glow(float2 uv)
        {
            return SAMPLE_TEXTURE2D_X_LOD(_Halation,sampler_LinearClamp,uv,0).rgb;
        }
        float4 Print(Varyings i):SV_Target
        {
            float2 uv=i.texcoord;
            float2 r=_PixelSize.xy*14.;
            float3 c=rgb(uv);
            float3 halo=glow(uv)*.32+(glow(uv-r)+glow(uv+r)+glow(uv+r*float2(-1,1))+glow(uv+r*float2(1,-1)))*.17;
            c=lerp(c,blur(uv,_PixelSize.xy*1.5),.054);
            float scatter=(DAY?.275:NIGHT?.215:.245)+.12*smoothstep(.08,.33,peak(halo));
            c+=halo*_Halo*scatter;
            // Keep a bright core inside the softer aureole of the fittings and displays.
            c+=c*.106*smoothstep(.76,1.30,peak(c));
            float lum=dot(c,float3(.2126,.7152,.0722));
            c=lerp(lum.xxx,c,DAY?1.04:1.074);
            c=pow(max(c,0),1.037)*1.03+float3(.0023,.0021,.0032);
            // Compress the brightest exposed washes while retaining their chroma.
            float high=peak(c);
            float selfLight=smoothstep(.91,2.1,high);
            float roll=max(0,high-.604);
            c*=((high-roll)+roll/(1+roll*lerp(.91,.70,selfLight)))/max(high,.00001);
            float2 pos=uv-.5;
            c*=1-(PLAN?.055:.225)*smoothstep(.08,.47,dot(pos,pos));
            float fibre=hash(floor(i.positionCS.xy*.74))-.5;
            return float4(max(0,c+fibre*.014*(.16+sqrt(saturate(lum)))),1);
        }
        ENDHLSL
        Pass
        {
            Name "Ink"
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Shade
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            ENDHLSL
        }
        Pass
        {
            Name "Extract"
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Luminous
            ENDHLSL
        }
        Pass
        {
            Name "Diffuse"
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Soften
            ENDHLSL
        }
        Pass
        {
            Name "Finish"
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Print
            ENDHLSL
        }
    }
    Fallback Off
}
