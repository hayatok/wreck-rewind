Shader "Wreck/RealTownSurface"
{
    Properties
    {
        _Tint ("Tint", Color) = (1,1,1,1)
        _Warmth ("Sun warmth", Range(0,1)) = .60
        _SightFade ("Sight transparency", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "SightCoverage.hlsl"
        CBUFFER_START(UnityPerMaterial)
        half4 _Tint;
        half _Warmth;
        half _SightFade;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                float3 finish : TEXCOORD0;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 color : COLOR;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                float3 finish : TEXCOORD2;
                half fog : TEXCOORD3;
                float localHeight : TEXCOORD4;
            };
            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS=TransformObjectToHClip(input.positionOS.xyz);
                o.world=TransformObjectToWorld(input.positionOS.xyz);
                o.normal=TransformObjectToWorldNormal(input.normalOS);
                o.color=input.color.rgb;
                o.finish=input.finish;
                o.localHeight=input.positionOS.y;
                o.fog=ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float Hash(float2 cell)
            {
                float3 p=frac(cell.xyx*float3(.1031,.1099,.0973));
                p+=dot(p,p.yzx+33.33);
                return frac((p.x+p.y)*p.z);
            }

            half3 Masonry(float2 uv,float2 size,float offset,half3 color,half3 joint,
                float width,float contrast,float2 derivatives)
            {
                float2 grid=uv/size;
                grid.x+=fmod(abs(floor(grid.y)),2)*offset;
                float2 local=frac(grid),cell=floor(grid);
                float2 border=min(local,1-local);
                float2 aa=clamp(derivatives/size*.50,.018,.46);
                float coverage=smoothstep(width-aa.x,width+aa.x,border.x)*
                    smoothstep(width-aa.y,width+aa.y,border.y);
                float fade=1-smoothstep(.49,1.14,max(derivatives.x/size.x,derivatives.y/size.y));
                float bevel=.86+smoothstep(.04,.20,local.y)*.14+(1-smoothstep(.70,.94,local.x))*.04;
                float salt=Hash(cell+float2(11,49));
                half3 block=color*((.89+(Hash(cell)-.33)*contrast)*bevel);
                block=lerp(block,block*half3(1.25,.99,.81),salt*.19);
                return lerp(color,lerp(joint,block,coverage),fade);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                ClipSight(input.positionCS.xy,_SightFade);
                float3 normal=input.normal;
                half3 n=dot(normal,normal)>.00001?SafeNormalize(normal):half3(0,1,0);
                float2 uv=input.finish.xy;
                float2 footprint=fwidth(uv);
                float grain=Hash(floor(input.world.xz*12)+floor(input.world.y*9));
                float stains=sin(input.world.x*.22+sin(input.world.z*.17))*
                    sin(input.world.z*.29-input.world.y*.34)*.053;
                int surface=(int)round(input.finish.z);
                half textureAmount=surface==0||surface>=16?.20h:.68h;
                half3 baseColor=input.color*(.985+((grain-.5)*.052+stains)*textureAmount);
                if(surface==1)
                    baseColor=Masonry(uv,float2(.61,.32),.5,baseColor,
                        lerp(baseColor*.39,half3(.30,.24,.19),.30),.068,.44,footprint);
                if(surface==2)
                    baseColor=Masonry(uv,float2(.48,.31),.5,baseColor,baseColor*half3(.46,.44,.50),.074,.58,footprint);
                if(surface==3)
                    baseColor=Masonry(uv,float2(.77,.60),.5,baseColor,baseColor*.58,.042,.31,footprint);
                if(surface==4)
                    baseColor=Masonry(uv,float2(.48,.39),.50,baseColor,baseColor*.54,.061,.34,footprint);
                if(surface==6)
                {
                    float seam=abs(frac((uv.x+.29)/9.0)-.5)*9.0;
                    float bevel=smoothstep(.02,.11,seam+.29*footprint.x);
                    baseColor*=(.96+grain*.035+Hash(float2(floor((uv.x+.29)/9.0+.5),.51))*.046)*
                        lerp(.69,1,bevel);
                }
                if(surface==7)
                    baseColor*=.93+Hash(floor(input.world.xz*1.60))*.19;
                // Indices match CityFinish in Forms.cs.
                if(surface==9)
                    baseColor=Masonry(uv,float2(1.09,.55),.50,baseColor,baseColor*.69,.046,.36,footprint);
                if(surface==10)
                {
                    float board=uv.x/.235;
                    float edge=min(frac(board),1-frac(board));
                    float grainline=sin(uv.x*110+sin(uv.y*2.4)*1.4+sin(uv.y*.78+uv.x)*3.8);
                    float mask=1-smoothstep(.21,.44,footprint.x);
                    baseColor*=lerp(1,.86+smoothstep(.03,.16,edge)*.17+
                        Hash(float2(floor(board),0))*.12+grainline*.052,mask);
                }
                if(surface==11)
                {
                    float rib=.78+.28*pow(saturate(.51+.49*cos(uv.x*22.5)),4);
                    float seam=smoothstep(.018,.052,min(frac(uv.y/2.4),1-frac(uv.y/2.4)));
                    baseColor*=lerp(1,rib*(.88+seam*.12),1-smoothstep(.17,.43,footprint.x));
                }
                if(surface==12)
                    baseColor*=.91+grain*.091+Hash(floor(uv*1.42))*.058;
                if(surface==13)
                    baseColor=Masonry(uv,float2(2.07,1.48),0,baseColor,baseColor*.80,.023,.20,footprint);
                if(surface==14)
                    baseColor*=.78+grain*.24+Hash(floor(uv*3.8))*.17;
                if(surface==15)
                    baseColor*=.92+grain*.08+sin(uv.y*9+sin(uv.x*.79)*3)*.069;
                if(surface==17&&n.y>.35h)
                {
                    float2 delta=abs(frac(uv/7.4+.5)-.5)*7.4;
                    float gap=min(delta.x,delta.y);
                    float aa=max(footprint.x,footprint.y);
                    float rim=smoothstep(.025,.14+aa*.50,gap+aa*.10);
                    baseColor*=lerp(.76,1.02,rim)*(.967+Hash(floor(uv/7.4+.5))*.062);
                }
                if(surface==18)
                    baseColor*=.95h+Hash(floor(uv*.73))*.066h;

                Light sun=GetMainLight(TransformWorldToShadowCoord(input.world));
                half lit=saturate(dot(n,sun.direction));
                half bounced=lerp(.89h,1.08h,saturate(n.y));
                half foot=lerp(lerp(.68h,1.0h,smoothstep(-.04,1.75,input.localHeight)),1.0h,abs(n.y));
                half3 ambient=half3(.46,.53,.65)*bounced;
                half3 direct=lerp(half3(.89,.87,.78),half3(.99,.83,.65),_Warmth);
                half3 light=ambient+direct*lit*sun.shadowAttenuation;
                half3 result=baseColor*light*foot;
                half3 v=GetWorldSpaceNormalizeViewDir(input.world);
                half3 h=SafeNormalize(sun.direction+v);
                half halfway=saturate(dot(n,h));
                half rough=surface==16?.55h:surface==18?.22h:surface==0?.23h:.12h;
                half polish=pow(halfway,surface==16?23.0:14.0)*rough+
                    pow(halfway,7.0)*rough*.11h;
                half edgeLight=pow(1-saturate(dot(n,v)),3.0)*.025h;
                result+=half3(1.0,.90,.74)*polish*sun.shadowAttenuation*sqrt(max(.01h,lit))*
                    (.14h+dot(baseColor,half3(.31,.51,.18))*.46h)+edgeLight*baseColor;
                if(surface==5)
                {
                    float drift=_Time.y*.78;
                    float wave=sin(uv.y*5.9+sin(uv.x*.61+drift)*1.7-drift*1.2)+
                        .48*sin(uv.y*9.9+uv.x*.85+drift*.69);
                    float pulse=.49+.51*sin(uv.x*.58+uv.y*.33+sin(drift*.42+uv.y)*1.5);
                    float glints=smoothstep(.92,1.46,wave)*pulse*(1-smoothstep(.43,1.23,footprint.y*5));
                    result=baseColor*(half3(.44,.81,.86)+half3(.71,.56,.40)*sun.shadowAttenuation*.81);
                    result+=half3(.08,.14,.15)*glints*lerp(.30,1,sun.shadowAttenuation);
                }
                if(surface==8)
                {
                    float reflective=smoothstep(.91,.99,sin(input.world.y*2-input.world.x*.81+input.world.z*.81));
                    half warm=saturate((input.color.r-input.color.b)*1.40);
                    result=lerp(result+half3(.08,.11,.13)*reflective,baseColor*.84+half3(.14,.067,.025),warm*.85);
                }
                float3 graded=MixFog(result*_Tint.rgb,input.fog);
                if(AnyIsNaN(graded)||AnyIsInf(graded))graded=input.color*ambient;
                return half4(clamp(SightColor(graded,_SightFade),0,3),1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ColorMask 0
            Cull Off
            HLSLPROGRAM
            #pragma vertex Cast
            #pragma fragment DepthOnly
            float3 _LightDirection;
            struct ShadowVertex { float4 pos : POSITION; float3 normal : NORMAL; };
            float4 Cast(ShadowVertex input) : SV_POSITION
            {
                float3 world=TransformObjectToWorld(input.pos.xyz);
                float3 normal=TransformObjectToWorldNormal(input.normal);
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(world,normal,_LightDirection)));
            }
            half4 DepthOnly() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
