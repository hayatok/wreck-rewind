Shader "Wreck/City"
{
    Properties
    {
        _Tint ("Tint", Color) = (1,1,1,1)
        _SightFade ("Sight transparency", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "SightCoverage.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Tint;
            half _SightFade;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; };
            struct Varyings { float4 pos : SV_POSITION; half4 color : COLOR; half fog : TEXCOORD0; float3 world : TEXCOORD1; half3 normal:TEXCOORD2; };
            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.pos = TransformObjectToHClip(input.positionOS.xyz);
                o.fog = ComputeFogFactor(o.pos.z);
                o.world = TransformObjectToWorld(input.positionOS.xyz);
                half3 n = TransformObjectToWorldNormal(input.normalOS);
                o.normal=n;
                half lamp = saturate(dot(n, normalize(half3(-.55,.80,-.37))));
                half top = saturate(n.y);
                half plinth = lerp(lerp(.73h,1.0h,smoothstep(.02h,1.8h,input.positionOS.y)),1.0h,abs(n.y));
                o.color.rgb = input.color.rgb * plinth *
                    (half3(.61,.66,.81) + lamp * half3(.42,.37,.30) + top * .11);
                o.color.a = input.color.a;
                return o;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                ClipSight(input.pos.xy,_SightFade);
                half3 n=SafeNormalize(input.normal);
                half3 v=GetWorldSpaceNormalizeViewDir(input.world);
                half3 h=SafeNormalize(v+normalize(half3(-.62,.72,-.39)));
                half highlight=pow(saturate(dot(n,h)),18.0)*.19h;
                half3 molded=input.color.rgb*_Tint.rgb;
                molded+=highlight*half3(1,.89,.73)*(.18h+dot(molded,half3(.31,.51,.18))*.34h);
                return half4(SightColor(MixFog(molded,input.fog),_SightFade),1);
            }
            ENDHLSL
        }
    }
}
