Shader "DragonRecipe/IceSpike"
{
    // 얼음송곳 (R-431): 밑동은 짙은 푸른 얼음, 끝은 하얗게. 면마다 빛을 받아 각지게 보이고,
    // 가장자리(비스듬히 보이는 면)는 하얗게 빛나 투명한 얼음처럼 보인다. uv.y = 밑동 0 ~ 끝 1
    Properties
    {
        [HideInInspector] _Deep ("Deep", Color) = (0.22, 0.48, 0.8, 1)
        [HideInInspector] _Light ("Light", Color) = (0.86, 0.97, 1, 1)
        [HideInInspector] _Glint ("Glint", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 positionWS : TEXCOORD1; float2 uv : TEXCOORD2; };
            CBUFFER_START(UnityPerMaterial)
            half4 _Deep, _Light;
            float _Glint;
            CBUFFER_END
            Varyings vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.uv = input.uv;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                float3 v = normalize(GetWorldSpaceViewDir(i.positionWS));
                Light l = GetMainLight();
                float ndl = saturate(dot(n, l.direction));
                half3 baseCol = lerp(_Deep.rgb, _Light.rgb, smoothstep(.05, .95, i.uv.y));
                // 안쪽에 갇힌 금 (높이에 따라 엇갈리는 줄)
                float inner = smoothstep(.85, 1, sin(i.uv.y * 23 + i.uv.x * 7)) * .12;
                half3 lit = baseCol * (.55 + .55 * ndl * l.color) + inner;
                float fres = pow(1 - saturate(dot(n, v)), 3);
                float3 h = normalize(l.direction + v);
                float spec = pow(saturate(dot(n, h)), 60) * 1.2;
                half3 col = lit + fres * half3(.75, .9, 1) * .8 + spec * l.color + _Glint * half3(.6, .85, 1);
                return half4(col, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS : POSITION; };
            float4 vert(Attributes input) : SV_POSITION { return TransformObjectToHClip(input.positionOS.xyz); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
