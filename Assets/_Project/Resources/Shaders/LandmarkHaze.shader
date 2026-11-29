// 먼 둥지의 랜드마크(고목·아치·화산·수정)용 셰이더.
// 가까이서는 씬 안개와 똑같이 흐려지지만, 멀리서는 _HazeMax까지만 흐려져서 안개 너머로도 실루엣이 보인다.
// _Glow = 1이면 빛을 받지 않고 제 색으로 빛난다 (용암·정령 빛·수정).
Shader "DragonRecipe/LandmarkHaze"
{
    Properties
    {
        _BaseColor("Color", Color) = (1, 1, 1, 1)
        _Glow("Glow", Range(0, 1)) = 0
        _HazeMax("Haze Max", Range(0, 1)) = 0.7
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half _Glow;
            half _HazeMax;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
            };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                Light light = GetMainLight();
                half3 n = normalize(i.normalWS);
                half ndl = saturate(dot(n, light.direction));
                half3 lit = _BaseColor.rgb * (SampleSH(n) + light.color * ndl);
                half3 col = lerp(lit, _BaseColor.rgb, _Glow);

                // 씬의 선형 안개 (unity_FogParams.zw = -1/(끝-시작), 끝/(끝-시작))를 따르되 _HazeMax에서 멈춘다
                float d = distance(i.positionWS, GetCameraPositionWS());
                half fog = 1.0h - saturate(d * unity_FogParams.z + unity_FogParams.w);
                col = lerp(col, unity_FogColor.rgb, min(fog, _HazeMax));
                return half4(col, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            float4 vert(float4 positionOS : POSITION) : SV_POSITION
            {
                return TransformObjectToHClip(positionOS.xyz);
            }

            half frag() : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
