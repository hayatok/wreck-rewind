Shader "Wreck/Rubble Dust"
{
    Properties { _Tint ("Tint", Color) = (0.5, 0.4, 0.3, 0.45) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
            CBUFFER_END
            struct Attributes { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.pos = TransformObjectToHClip(input.pos.xyz);
                output.uv = input.uv * 2 - 1;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.uv;
                float radial = dot(p, p);
                float eddies = sin(10*p.x + sin(5*p.y)*1.4) * cos(8*p.y - 4*p.x);
                float grain = sin(51*p.x + 32*p.y) * sin(33*p.y - 39*p.x);
                float cloud = 1 - smoothstep(0.04, 0.93, radial + 0.11*eddies);
                return half4(_Tint.rgb * (1 + eddies*0.12),
                    cloud*cloud*saturate(_Tint.a * (0.90 + eddies*0.17 + grain*0.08)));
            }
            ENDHLSL
        }
    }
}
