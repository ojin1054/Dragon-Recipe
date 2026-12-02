Shader "DragonRecipe/TorrentWater"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A { float4 p:POSITION; float3 n:NORMAL; float4 uv:TEXCOORD0; };
            struct V { float4 p:SV_POSITION; float3 n:TEXCOORD0; float3 pos:TEXCOORD1; float4 uv:TEXCOORD2; };
            V vert(A i) {
                V o;
                o.pos=TransformObjectToWorld(i.p.xyz); o.p=TransformWorldToHClip(o.pos);
                o.n=TransformObjectToWorldNormal(i.n); o.uv=i.uv; return o;
            }
            half4 frag(V i):SV_Target {
                float x=i.uv.x, a=i.uv.y*6.2831853;
                float roll=sin(x*.91+2*a+sin(a*3-x*.57));
                float ripple=sin(x*2.7-4*a+1.8*roll);
                float lace=sin(x*4.1+5*a+ripple*2.2);
                float3 n=normalize(i.n+float3(.17*roll,.16*ripple,.12*lace));
                float rim=pow(1-saturate(dot(n,normalize(GetWorldSpaceViewDir(i.pos)))),2.2);
                float lit=saturate(dot(n,normalize(float3(-.35,.8,.45))));
                half3 water=lerp(half3(.016,.25,.33),half3(.11,.71,.77),lit*.76+.12*roll);
                float foam=smoothstep(.10,.78,roll)*smoothstep(.24,.86,ripple+.36*lace);
                float glint=pow(saturate(dot(n,normalize(normalize(GetWorldSpaceViewDir(i.pos))+normalize(float3(-.35,.8,.45))))),32);
                water=lerp(water,half3(.88,1,1),saturate(.58*rim+.91*foam+.85*glint));
                // The near stream breaks into irregular patches before the spray takes over.
                float breakup = smoothstep(.08,.70,i.uv.z);
                float patches = smoothstep(.12,.86,.48+.25*roll+.19*ripple+.12*lace);
                float alpha = (.84+.1*rim) * (1-smoothstep(.16,.79,i.uv.z))
                    * lerp(1,patches,breakup) * (1-.8*rim*breakup);
                alpha *= 1-smoothstep(.08+.32*patches,.57+.42*patches,i.uv.w);
                return half4(water,alpha);
            }
            ENDHLSL
        }
    }
}
