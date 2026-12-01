// 물 밖에서 내려다볼 때 물속 풍경을 "일정 깊이까지만" 비쳐 보이게 하는 셰이더.
// 땅(평면)이 물속을 덮고 있어서 진짜로 들여다볼 수는 없다. 그래서 수면에서 _ViewDepth 깊이까지의 물체를
// 수면 바로 위 얇은 층(_LayerY ~ _LayerY + _LayerThickness)으로 눌러 그린다: 위에서 보면 물속을 들여다본 것처럼 보인다.
// 얕을수록 또렷하고, 깊어질수록 물빛에 묻히다가 _ViewDepth에서 사라진다 (바닥까지는 보이지 않는다).
Shader "DragonRecipe/WaterPeek"
{
    Properties
    {
        _BaseColor("Color", Color) = (1, 1, 1, 1)
        _WaterColor("Water Color", Color) = (0.25, 0.5, 0.85, 1)
        _ViewDepth("View Depth", Float) = 3.5
        _Opacity("Opacity", Range(0, 1)) = 0.7
        _LayerY("Layer Y", Float) = 0.09
        _LayerThickness("Layer Thickness", Float) = 0.04
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _WaterColor;
            float _ViewDepth;
            half _Opacity;
            float _LayerY;
            float _LayerThickness;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float depth : TEXCOORD0;
            };

            Varyings vert(Attributes i)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(i.positionOS.xyz);
                // 수면(y = 0) 아래로 얼마나 깊은지
                o.depth = max(0.0, -ws.y);
                float k = saturate(o.depth / max(0.01, _ViewDepth));
                // 깊은 것이 아래, 얕은 것이 위에 오게 얇은 층으로 누른다
                ws.y = _LayerY + (1.0 - k) * _LayerThickness;
                o.positionCS = TransformWorldToHClip(ws);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                clip(_ViewDepth - i.depth);
                half k = saturate(i.depth / max(0.01, _ViewDepth));
                half3 col = lerp(_BaseColor.rgb, _WaterColor.rgb, 0.3h + 0.7h * k);
                half alpha = (1.0h - k * k) * _Opacity;
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
