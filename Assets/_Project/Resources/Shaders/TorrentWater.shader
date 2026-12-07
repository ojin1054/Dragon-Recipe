Shader "DragonRecipe/TorrentWater"
{
    // 브레스 기둥 (R-376): _Element 0 물, 1 불, 2 바람, 3 흙먼지
    Properties
    {
        [HideInInspector] _Element ("Element", Float) = 0
    }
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
            float _Element;
            struct A { float4 p:POSITION; float3 n:NORMAL; float4 uv:TEXCOORD0; float2 layer:TEXCOORD1; };
            struct V { float4 p:SV_POSITION; float3 n:TEXCOORD0; float3 pos:TEXCOORD1; float4 uv:TEXCOORD2; float2 layer:TEXCOORD3; };
            V vert(A i) {
                V o;
                o.pos=TransformObjectToWorld(i.p.xyz); o.p=TransformWorldToHClip(o.pos);
                o.n=TransformObjectToWorldNormal(i.n); o.uv=i.uv; o.layer=i.layer; return o;
            }

            // 불: 흰 속불이 주황 · 빨강으로 식고, 끝에서는 검은 연기. 불길은 날름거리는 혀 모양으로 끊긴다
            half4 Fire(V i, float rim) {
                float x=i.uv.x, a=i.uv.y*6.2831853, f=i.uv.z, sheath=i.layer.x;
                float lick=sin(x*1.3+3*a+1.5*sin(2*a-x*.7));
                float lick2=sin(x*2.9-5*a+1.7*lick);
                float lick3=sin(x*5.3+7*a-2.1*lick2);
                float n=.5+.28*lick+.16*lick2+.08*lick3;
                // 뜨거운 정도: 속심 · 입 가까이 · 시선이 정면인 가운데가 뜨겁다
                float heat=saturate(lerp(1.15,.7,sheath)-f*1.05+.35*(n-.5)+.25*(1-rim)-.1);
                half3 smoke=half3(.11,.095,.09), red=half3(.7,.12,.03), orange=half3(1,.43,.08), core=half3(1,.95,.72);
                half3 c=lerp(smoke,red,smoothstep(.0,.28,heat));
                c=lerp(c,orange,smoothstep(.22,.55,heat));
                c=lerp(c,core,smoothstep(.55,.92,heat));
                float tongues=smoothstep(.22,.7,n+.35*(1-sheath)-.35*f);
                float alpha=lerp(.92,.62,sheath)*tongues*(1-.75*rim);
                alpha*=1-smoothstep(.62,.98,f);              // 끝은 연기로 흩어진다
                alpha*=lerp(1,.75,smoothstep(.1,.0,heat));    // 연기는 조금 옅게
                alpha*=1-smoothstep(.05+.3*n,.55+.4*n,i.uv.w);
                return half4(c,alpha);
            }

            // 바람: 거의 투명한 기둥에 나선으로 감기는 흰 바람 줄기, 테두리만 살짝 보인다
            half4 Wind(V i, float rim, float lit) {
                float x=i.uv.x, a=i.uv.y*6.2831853, f=i.uv.z, sheath=i.layer.x, d=i.layer.y;
                float turn=lerp(-1.4,1,sheath);
                float helix=sin(3*a-d*.18*turn+x*.35);
                float fine=sin(7*a-d*.41*turn-x*.8+1.3*helix);
                float streak=smoothstep(.72,.97,helix)*(.55+.45*sin(x*1.9+2*a))+.45*smoothstep(.86,.99,fine);
                half3 c=lerp(half3(.62,.9,.86),half3(.93,1,1),saturate(streak+.4*lit));
                float alpha=(.05+.12*rim+streak*lerp(.75,.5,sheath))*(1-smoothstep(.55,.97,f));
                alpha*=1-smoothstep(.05,.6,i.uv.w*(1-streak*.5));
                return half4(c,alpha);
            }

            // 흙먼지: 진한 흙 줄기(속심)를 옅은 모래 먼지(껍질)가 감싼다. 끝으로 갈수록 뭉게뭉게 흩어진다
            half4 Dust(V i, float rim, float lit) {
                float x=i.uv.x, a=i.uv.y*6.2831853, f=i.uv.z, sheath=i.layer.x;
                float clump=sin(x*.9+2*a+sin(3*a-x*.5));
                float grit=sin(x*6.1+11*a)*sin(x*4.3-9*a+clump);
                float puff=.5+.3*clump+.2*sin(x*2.1-4*a+1.6*clump);
                half3 dark=half3(.3,.22,.14), sand=half3(.74,.62,.45);
                half3 c=lerp(dark,sand,saturate(lit*.65+.25*puff+.12*grit+.25*sheath));
                float alpha=lerp(.9,.55,sheath)*smoothstep(.15,.7,puff+.25*(1-sheath)-.2*f)*(1-.6*rim);
                alpha*=1-smoothstep(.5,.96,f);
                alpha*=1-smoothstep(.1+.3*puff,.6+.4*puff,i.uv.w);
                return half4(c,alpha);
            }

            half4 frag(V i):SV_Target {
                if (_Element > .5) {
                    float3 view=normalize(GetWorldSpaceViewDir(i.pos));
                    float rimE=pow(1-saturate(abs(dot(normalize(i.n),view))),1.6);
                    float litE=saturate(dot(normalize(i.n),normalize(float3(-.35,.8,.45)))*.5+.5);
                    if (_Element < 1.5) return Fire(i,rimE);
                    if (_Element < 2.5) return Wind(i,rimE,litE);
                    return Dust(i,rimE,litE);
                }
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
