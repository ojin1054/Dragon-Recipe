Shader "DragonRecipe/GroundMark"
{
    // 브레스·볼트가 땅에 남긴 원소 지대의 바닥 무늬 (R-431).
    // 메시 uv0 = 가운데(브레스 띠면 가운데 선분)에서 떨어진 거리 / 반지름 (테두리 모양), uv1 = 바닥 좌표 (무늬 결: 이어진 띠 토막끼리 무늬가 맞물린다).
    // 꼭짓점 알파는 비탈 아래로 크게 떨어진 곳을 옅게 한다.
    // _Kind: 0 그을린 땅과 숯불 틈 · 1 서리와 얼음판 · 2 독웅덩이 · 3 물웅덩이
    Properties
    {
        [HideInInspector] _Kind ("Kind", Float) = 0
        [HideInInspector] _ColorA ("Color A", Color) = (0.1, 0.08, 0.07, 1)
        [HideInInspector] _ColorB ("Color B", Color) = (1, 0.45, 0.1, 1)
        [HideInInspector] _Fade ("Fade", Float) = 1
        [HideInInspector] _Heat ("Heat", Float) = 1
        [HideInInspector] _Seed ("Seed", Float) = 0
        [HideInInspector] _Grow ("Grow", Float) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent-60" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            ZWrite Off
            ZTest LEqual
            Offset -3, -3
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float2 world : TEXCOORD1; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half fade : TEXCOORD1; float2 world : TEXCOORD2; };
            CBUFFER_START(UnityPerMaterial)
            half4 _ColorA, _ColorB;
            float _Kind, _Fade, _Heat, _Seed, _Grow;
            CBUFFER_END

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), u.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), u.x), u.y);
            }
            float Fbm(float2 p)
            {
                float v = 0, a = .5;
                for (int k = 0; k < 4; k++) { v += a * Noise(p); p = p * 2.03 + 17.1; a *= .5; }
                return v;
            }
            // 세포 무늬: 가장 가까운 점까지(x)와 두 번째 점까지(y)의 거리. 두 값의 차가 작은 곳이 금(틈)이다
            float2 Cells(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float d1 = 8, d2 = 8;
                for (int y = -1; y <= 1; y++)
                for (int x = -1; x <= 1; x++)
                {
                    float2 g = float2(x, y);
                    float2 o = float2(Hash(i + g), Hash(i + g + 31.7));
                    float d = length(g + o - f);
                    if (d < d1) { d2 = d1; d1 = d; } else if (d < d2) d2 = d;
                }
                return float2(d1, d2);
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.world = input.world;
                output.fade = input.color.a;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 p = input.uv;
                float t = _Time.y;
                float2 sp = input.world;   // 무늬 결은 바닥 좌표로 (띠 토막 사이 이음매가 안 보이게)
                float r = length(p);
                // 가장자리를 울퉁불퉁하게 (바닥에 번진 자국처럼)
                float n = Fbm(sp * 2.3);
                float edge = r + (n - .5) * .38;
                // 생길 때 가운데부터 번져 나간다
                float reach = .55 + .45 * saturate(_Grow);
                float mask = 1 - smoothstep(.68 * reach, 1. * reach, edge);
                half3 col;
                half a;

                if (_Kind < .5)
                {
                    // 불: 숯처럼 그을린 땅. 금 사이로 숯불이 일렁이고, 바깥은 잿빛으로 옅어진다
                    float2 c = Cells(sp * 4.2);
                    float crack = 1 - smoothstep(.0, .09, c.y - c.x);
                    float pulse = .55 + .45 * sin(t * 5.3 + Hash(floor(sp * 4.2)) * 40 + n * 6);
                    float inner = 1 - smoothstep(.25, .85, edge);
                    float glow = crack * inner * _Heat * pulse;
                    float ash = smoothstep(.45, .9, edge);
                    col = lerp(_ColorA.rgb, half3(.3, .27, .25), ash * .7);
                    col *= .8 + .4 * Fbm(sp * 9);
                    // 숯불: 가운데가 더 뜨겁게 (노란빛) 가장자리는 붉게
                    half3 ember = lerp(_ColorB.rgb, half3(1, .85, .4), crack * pulse * .6);
                    col = lerp(col, ember * 1.6, saturate(glow));
                    // 바닥 전체가 은은하게 달아오른다
                    col += _ColorB.rgb * .25 * _Heat * inner * (.6 + .4 * sin(t * 2.1 + n * 5));
                    a = mask * lerp(.92, .6, ash);
                }
                else if (_Kind < 1.5)
                {
                    // 얼음: 가운데는 매끈한 얼음판, 바깥은 하얀 서리. 결정 줄기가 사방으로 뻗고 반짝인다
                    // 서리 별: 칸마다 한가운데서 사방으로 뻗는 결정 줄기
                    float2 rc = frac(sp * 1.3) - .5;
                    float ang = atan2(rc.y, rc.x);
                    float rays = pow(abs(sin(ang * 7 + n * 4 + Hash(floor(sp * 1.3)) * 9)), 18) * smoothstep(.05, .45, length(rc));
                    float2 c = Cells(sp * 6);
                    float facets = smoothstep(.0, .05, c.y - c.x);
                    float sheet = 1 - smoothstep(.15, .6, edge);
                    col = lerp(_ColorA.rgb, _ColorB.rgb, sheet * .75);
                    col = lerp(col * .9, col, facets);                     // 얼음판 결정 금
                    col = lerp(col, half3(1, 1, 1), rays * .7);
                    float2 cell = floor(sp * 38);
                    float tw = step(.965, Hash(cell)) * (.5 + .5 * sin(t * 6 + Hash(cell + 3) * 50));
                    col += tw * .9;
                    // 맨 바깥 서리는 솜털처럼 옅게
                    float frost = smoothstep(.55, .95, edge);
                    a = mask * lerp(.88, .55, frost) * (.85 + .15 * Fbm(sp * 14));
                }
                else if (_Kind < 2.5)
                {
                    // 독: 보랏빛 웅덩이가 천천히 소용돌이치고, 초록 독이 섞여 흐른다. 가장자리는 형광 초록으로 번들거린다
                    float2 q = sp * 1.2 + float2(sin(t * .3 + sp.y * 1.7), cos(t * .27 + sp.x * 1.5)) * .35; // 일렁이는 소용돌이
                    float m = Fbm(q * 3 + t * .12);
                    col = lerp(_ColorA.rgb * .75, _ColorA.rgb * 1.15, m);
                    col = lerp(col, _ColorB.rgb, smoothstep(.55, .78, m) * .85);
                    float rim = smoothstep(.55, .8, edge) * (1 - smoothstep(.8, .97, edge));
                    col += _ColorB.rgb * rim * (.7 + .3 * sin(t * 3 + n * 9));
                    // 터지는 거품 자국: 칸마다 시간이 어긋난 작은 고리가 커졌다 사라진다
                    float2 g = sp * 5.5;
                    float2 gi = floor(g);
                    float ph = frac(t * (.35 + .3 * Hash(gi)) + Hash(gi + 7));
                    float2 bc = gi + .3 + .4 * float2(Hash(gi + 1), Hash(gi + 2));
                    float bd = length(g - bc);
                    float bubble = (1 - smoothstep(.0, .05, abs(bd - ph * .35))) * (1 - ph) * step(Hash(gi + 5), .55);
                    col += half3(.75, 1, .5) * bubble * (1 - smoothstep(.6, .9, edge));
                    // 번들거리는 윤기
                    col += smoothstep(.93, 1, sin(sp.x * 3.1 + sp.y * 2.3 + t * .4)) * .18;
                    a = mask * .9;
                }
                else
                {
                    // 물: 하늘이 비치는 웅덩이. 빗방울 같은 잔물결이 번지고, 둘레 흙은 젖어 짙어진다
                    float depth = 1 - smoothstep(.0, .68, edge);
                    col = lerp(_ColorB.rgb, _ColorA.rgb, depth);
                    col = lerp(col, half3(.66, .82, .96), saturate(Fbm(sp * .6) * .6 + .35) * depth * .7); // 하늘 반사
                    float ripples = 0;
                    for (int k = 0; k < 4; k++)
                    {
                        // 바닥 칸마다 어긋난 때에 동그란 물결이 번진다
                        float2 g = sp * 1.1 + k * .37;
                        float2 gi = floor(g);
                        float cyc = t * (.55 + .12 * k) + Hash(gi + k) * 7;
                        float id = floor(cyc);
                        float ph = frac(cyc);
                        float2 c = gi + .25 + .5 * float2(Hash(gi + id), Hash(gi + id + 9));
                        float d = length(g - c);
                        ripples += exp(-abs(d - ph * .6) * 45) * (1 - ph) * (1 - ph);
                    }
                    col += ripples * .85 * depth;
                    col += smoothstep(.96, 1, sin(sp.x * 2.4 - sp.y * 1.7 + t * .3)) * .2 * depth; // 반짝이는 띠
                    // 웅덩이 바깥 젖은 흙 (어둡게만)
                    float wet = smoothstep(.7, .84, edge);
                    col = lerp(col, _ColorB.rgb * .35, wet);
                    a = mask * lerp(.82, .4, wet);
                }
                return half4(col, saturate(a) * _Fade * input.fade);
            }
            ENDHLSL
        }
    }
}
