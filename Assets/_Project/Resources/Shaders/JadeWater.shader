Shader "DragonRecipe/JadeWater"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Input { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct Output { float4 pos : SV_POSITION; float2 xz : TEXCOORD0; float depth : TEXCOORD1; };
            Output vert(Input i)
            {
                Output o;
                float3 world = TransformObjectToWorld(i.pos.xyz);
                o.pos = TransformWorldToHClip(world);
                o.xz = world.xz;
                o.depth = i.uv.x;
                return o;
            }
            half4 frag(Output i) : SV_Target
            {
                float2 p = i.xz;
                float time = _Time.y;
                float swell = sin(p.x*.24+p.y*.12+time*.65)+.5*sin(p.y*.71-time*.35);
                float depth = max(0,i.depth);
                half3 col = lerp(half3(.27,.59,.40),half3(.045,.33,.32),smoothstep(0,3.5,depth));
                col = lerp(col,half3(.018,.13,.22),smoothstep(2,13,depth));
                float wave = p.y*1.7+p.x*.23+swell*1.6-time*.95;
                float fade = 1-smoothstep(.12,.9,fwidth(wave));
                float crest = smoothstep(.89,.995,sin(wave))*smoothstep(.50,.92,sin(p.x*.48+p.y*.17+1.7*sin(p.y*.22)+time*.28));
                float shore = 1-smoothstep(.025,.14,abs(depth-.22-.05*swell));
                col += .014*swell+half3(.30,.46,.40)*(crest*.39*fade+shore*.66);
                return half4(col,1);
            }
            ENDHLSL
        }
    }
}
