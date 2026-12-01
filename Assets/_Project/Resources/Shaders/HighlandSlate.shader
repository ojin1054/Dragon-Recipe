Shader "DragonRecipe/HighlandSlate"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct Input { float4 pos:POSITION; float3 normal:NORMAL; };
            struct Output { float4 pos:SV_POSITION; float3 world:TEXCOORD0; half3 normal:TEXCOORD1; half fog:TEXCOORD2; };
            Output vert(Input i)
            {
                Output o;
                o.world=TransformObjectToWorld(i.pos.xyz);
                o.pos=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(i.normal);
                o.fog=ComputeFogFactor(o.pos.z);
                return o;
            }
            half4 frag(Output i):SV_Target
            {
                float3 p=i.world;
                half3 n=normalize(i.normal);
                float bend=sin(p.x*.035)+.7*sin(p.z*.053+p.x*.018);
                float layer=frac(p.y*.115+bend*.31+.11*sin(p.x*.18+p.z*.061));
                half3 stone=lerp(half3(.134,.164,.179),half3(.235,.245,.234),smoothstep(.10,.45,layer));
                float seam=(1-smoothstep(.015,.066,abs(layer-.69)))*smoothstep(-.20,.72,bend);
                stone=lerp(stone,half3(.54,.39,.235),seam*.77);
                stone=lerp(stone,half3(.25,.32,.16),smoothstep(.56,.92,n.y+.11*bend));
                Light sun=GetMainLight(TransformWorldToShadowCoord(p));
                half3 illumination=SampleSH(n)+sun.color*(saturate(dot(n,sun.direction))*sun.shadowAttenuation);
                return half4(MixFog(stone*max(illumination,.25),i.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
