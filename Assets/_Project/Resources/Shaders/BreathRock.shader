Shader "DragonRecipe/BreathRock"
{
    // 땅 브레스 돌덩이 (R-376): 입자 메시. 입자 색(정점 색)에 해 방향 빛과 하늘·땅 빛을 더한다
    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A { float4 p:POSITION; float3 n:NORMAL; half4 c:COLOR; };
            struct V { float4 p:SV_POSITION; float3 n:TEXCOORD0; float3 pos:TEXCOORD1; half4 c:COLOR; };
            V vert(A i) {
                V o;
                o.pos=TransformObjectToWorld(i.p.xyz); o.p=TransformWorldToHClip(o.pos);
                o.n=TransformObjectToWorldNormal(i.n); o.c=i.c; return o;
            }
            half4 frag(V i):SV_Target {
                float3 n=normalize(i.n);
                float sun=saturate(dot(n,normalize(float3(-.35,.8,.45))));
                float sky=n.y*.5+.5;
                // 잔 얼룩: 돌 표면이 한 색으로 보이지 않게
                float speck=.9+.1*sin(i.pos.x*7.1+i.pos.z*5.3)*sin(i.pos.y*6.7-i.pos.x*3.1);
                half3 c=i.c.rgb*speck*(lerp(half3(.32,.28,.25),half3(.62,.68,.78),sky)+sun*half3(.95,.88,.75));
                return half4(c,1);
            }
            ENDHLSL
        }
    }
}
