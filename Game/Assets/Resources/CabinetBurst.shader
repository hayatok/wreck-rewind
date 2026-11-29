Shader "WreckRewind/CabinetBurst"
{
    Properties
    {
        _Origin ("Origin", Vector) = (.5,.5,1.77,0)
        _Burst ("Age, Strength, Style", Vector) = (0,1,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha One
        ZWrite Off
        ZTest Always
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 _Origin, _Burst;
            struct Attributes { float4 position : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.position=TransformObjectToHClip(input.position.xyz);
                output.uv=input.uv;
                return output;
            }

            float Band(float distance, float center, float halfWidth)
            {
                return 1.0-smoothstep(halfWidth*.24,halfWidth,abs(distance-center));
            }

            float4 Frag(Varyings input) : SV_Target
            {
                float2 uv=input.uv;
                float2 p=(uv-_Origin.xy)*float2(_Origin.z,1);
                float radius=length(p);
                float angle=atan2(p.y,p.x+1e-5);
                float t=_Burst.x;
                float power=_Burst.y;
                float style=_Burst.z;
                float wave=t*(2.37-t*.85);
                float shell=Band(radius,wave,.033+t*.085);
                float halo=Band(radius,wave*.84+.04,.10+t*.14);
                float echo=Band(radius,wave*.78-.13,.028+t*.063)*smoothstep(.12,.26,t);
                float2 border=abs(uv-.5)*2.0;
                float rim=smoothstep(.35,1.02,max(border.x,border.y));
                float scan=.72+.28*cos(uv.y*1140.0);

                float sector=floor((angle+3.142)*10.19);
                float seed=frac(sin(sector*89.19+4.6)*21341.63);
                float blade=1.0-smoothstep(.035,.22,abs(frac((angle+3.142)*10.19)-.5));
                float streak=blade*Band(radius,wave*(.60+seed*.59)+.22,.23+seed*.27);
                streak*=rim*(.26+seed*.74);
                float chroma=sin(angle*5.0+radius*3.4-t*5.8)*.5+.5;
                float3 warm=float3(1.0,.51,.095);
                float3 cool=float3(.075,.75,1.0);
                if(style>1.5)
                {
                    warm=float3(.22,.92,.83);
                    cool=float3(.49,.34,1);
                }
                else if(style>.5)warm=lerp(warm,float3(1,.13,.49),.59);
                float3 hue=lerp(warm,cool,smoothstep(.47,.80,chroma));
                float wash=(.23+.77*rim)*exp(-t*4.1)*smoothstep(0,.08,t);
                float fade=(1-smoothstep(.30,1,t))*smoothstep(0,.075,t)*power;
                float energy=min(.85,wash*.54+(shell*.40+halo*.19+echo*.30+streak*.66)*scan);
                return float4(hue*energy+float3(.93,.88,.66)*shell*.34,fade*(.44+rim*.34));
            }
            ENDHLSL
        }
    }
}
