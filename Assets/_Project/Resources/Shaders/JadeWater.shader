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
            float patchValue(float2 cell)
            {
                float3 h = frac(cell.xyx * float3(.1031,.1030,.0973));
                h += dot(h,h.yzx+33.33);
                return frac((h.x+h.y)*h.z);
            }
            float reflectionPatch(float2 p)
            {
                float2 cell=floor(p), t=frac(p);
                t=t*t*(3-2*t);
                return lerp(lerp(patchValue(cell),patchValue(cell+float2(1,0)),t.x),
                            lerp(patchValue(cell+float2(0,1)),patchValue(cell+1),t.x),t.y);
            }
            half4 frag(Output i) : SV_Target
            {
                float2 p = i.xz;
                float time = _Time.y;
                float swell = sin(p.x*.24+p.y*.12+time*.65)+.5*sin(p.y*.71-time*.35);
                float depth = max(0,i.depth);
                half3 col = lerp(half3(.27,.59,.40),half3(.045,.33,.32),smoothstep(0,3.5,depth));
                col = lerp(col,half3(.018,.13,.22),smoothstep(2,13,depth));
                // Broad drifting reflections and a softly lit bank, visible at flight height.
                float reflection = reflectionPatch(p*.021+float2(time*.014,0))-.5;
                float shore = 1-smoothstep(.03,.23,abs(depth-.16-.045*swell));
                col += half3(.028,.037,.032)*reflection + half3(.14,.20,.16)*shore;
                return half4(col,1);
            }
            ENDHLSL
        }
    }
}
