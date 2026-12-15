Shader "DragonRecipe/GroundShadow"
{
    // 드래곤 바로 아래 지면에 깔리는 접지 그림자 (R-426).
    // 메시 uv는 타원 안쪽 좌표(-1~1)이고, 가장자리로 갈수록 부드럽게 옅어진다.
    // _Inner: 이 반지름까지는 진하게 (0 = 가운데부터 바로 옅어짐, 높이 날수록 0에 가깝다)
    Properties
    {
        [HideInInspector] _ShadowColor ("Shadow color", Color) = (0.05, 0.06, 0.1, 1)
        [HideInInspector] _Alpha ("Alpha", Float) = 0.5
        [HideInInspector] _Inner ("Inner radius", Float) = 0.5
    }
    SubShader
    {
        Tags { "Queue"="Transparent-50" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            ZWrite Off
            ZTest LEqual
            Offset -2, -2
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half fade : TEXCOORD1; };
            CBUFFER_START(UnityPerMaterial)
            half4 _ShadowColor;
            half _Alpha;
            half _Inner;
            CBUFFER_END
            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.fade = input.color.a; // 꼭짓점마다: 비탈 아래로 크게 떨어진 곳은 옅게
                return output;
            }
            half4 frag(Varyings input) : SV_Target
            {
                half r = length(input.uv);
                half a = 1.0h - smoothstep(_Inner, 1.0h, r);
                a *= a * (3.0h - 2.0h * a); // 가장자리를 한 번 더 부드럽게
                return half4(_ShadowColor.rgb, a * _Alpha * input.fade);
            }
            ENDHLSL
        }
    }
}
