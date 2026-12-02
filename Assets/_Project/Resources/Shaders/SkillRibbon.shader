Shader "DragonRecipe/SkillRibbon"
{
    Properties
    {
        [HideInInspector] _BreathStyle ("Breath style", Float) = 0
        [HideInInspector] _Strand ("Strand", Float) = 0
        [HideInInspector] _DstBlend ("Dst blend (10 = alpha, 1 = glow)", Float) = 10
        [HideInInspector] _ZTest ("ZTest (4 = normal, 8 = always on top)", Float) = 4
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha [_DstBlend]
            Cull Off
            ZWrite Off
            ZTest [_ZTest]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            float _BreathStyle, _Strand;
            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.color = input.color;
                output.uv = input.uv;
                return output;
            }
            half4 frag(Varyings input) : SV_Target
            {
                half center = saturate(1.0h - abs(input.uv.y * 2.0h - 1.0h));
                half4 c = input.color;
                if (_BreathStyle > 11.5) // hot flash: white-hot core falling off into the element colour
                {
                    half r = length(input.uv * 2 - 1);
                    half core = saturate(1 - r);
                    c.rgb = lerp(c.rgb, half3(1,1,1), core * core * core);
                    c.a *= core * core * (1 + core);
                    return c;
                }
                if (_BreathStyle > 10.5) // shock shell: bright thick front with a faint pressure fill behind it
                {
                    half2 p = input.uv * 2 - 1;
                    half r = length(p);
                    half wob = .018h * sin(atan2(p.y, p.x) * 9 + _Strand);
                    half front = smoothstep(.6h, .9h, r + wob) * (1 - smoothstep(.9h, 1.h, r + wob));
                    c.rgb = lerp(c.rgb, half3(1,1,1), front * .6h);
                    c.a *= front + .14h * saturate(1 - r) * step(r, 1);
                    return c;
                }
                if (_BreathStyle > 9.5) // leaf / petal: pointed blade with a darker midrib
                {
                    half2 p = input.uv * 2 - 1;
                    half w = (1 - p.y * p.y) * .52h;
                    c.a *= 1 - smoothstep(w - .07h, w, abs(p.x));
                    c.rgb *= .78h + .22h * smoothstep(0, .07h, abs(p.x));
                    return c;
                }
                if (_BreathStyle > 8.5) // vapor cone: streaky sheath brightest toward the open rim
                {
                    half u = input.uv.x, v = input.uv.y;
                    half streak = .5h + .5h * sin(u * 6.2832h * 13 + v * 4 + _Strand);
                    half fine = .7h + .3h * sin(u * 6.2832h * 37 - v * 9);
                    half rim = smoothstep(.05h, .9h, v) * (1 - smoothstep(.9h, 1.h, v));
                    c.rgb = lerp(c.rgb, half3(1,1,1), rim * rim * .5h);
                    c.a *= rim * (.35h + .65h * streak * fine);
                    return c;
                }
                if (_BreathStyle > 5.5)
                {
                    half2 p = input.uv * 2 - 1;
                    half radius = length(p);
                    if (_BreathStyle > 7.5)
                    {
                        half arc = dot(p, half2(7, 11));
                        half edge = radius + .025h * sin(arc) + .02h * sin(13*p.x - 5*p.y);
                        c.a *= (1-smoothstep(.012h,.09h,abs(edge-.84h))) * (.54h+.29h*sin(arc));
                        return c;
                    }
                    if (_BreathStyle > 6.5)
                    {
                        // Break the circular spray billboard into overlapping wisps.
                        half drift = sin(7*p.y + 3*p.x);
                        radius = length(half2(p.x + .17*drift, p.y)) + .08*sin(9*p.x - 5*p.y);
                        c.a *= .68 + .22*drift;
                    }
                    c.a *= 1 - smoothstep(.12h, 1.h, radius);
                    return c;
                }
                if (_BreathStyle > .5)
                {
                    float u = input.uv.x, v = input.uv.y * 2 - 1;
                    float clock = _Time.y;
                    float flow = 20*u - 8*clock + _Strand;
                    float eddy = sin(flow + 4*v + sin(flow*.6 - v*5));
                    if (_BreathStyle < 1.5) // hot core inside rolling tongues
                    {
                        center = saturate(center + u*.26*eddy);
                        c.rgb = lerp(c.rgb * half3(1,.58,.32), half3(1,.96,.67), saturate(center*center + eddy*.19));
                    }
                    else if (_BreathStyle < 2.5) // narrow foam streaks
                        c.rgb = lerp(c.rgb, half3(.89,1,1), smoothstep(.66,1.,sin(flow - 11*v + .7*eddy)));
                    else if (_BreathStyle < 3.5) // diffuse mist with drifting pollen grains
                    {
                        float2 cell = float2(45*u-clock*2, 6*v+sin(6*u-clock)+_Strand);
                        float seed = frac(sin(dot(floor(cell),float2(12.9,78.2)))*4375.3);
                        float grain = 1-smoothstep(.03,.19,length(frac(cell)-float2(.25+.5*seed,.5)));
                        c.a *= .36 + .3*eddy + grain;
                        c.rgb = lerp(c.rgb, half3(1,1,.77), grain);
                    }
                    else if (_BreathStyle < 4.5) // twin pressure fronts
                        center *= .4 + .6*smoothstep(.1,.8,abs(sin(v*6)));
                    else // light filaments
                        center *= .6 + .4*cos(v*9 + sin(flow)*1.9);
                }
                c.rgb = lerp(c.rgb, half3(1,1,1), center * center * 0.35h);
                c.a *= smoothstep(0.0h, 0.85h, center) * saturate(8 * (1 - abs(input.uv.y * 2 - 1)));
                return c;
            }
            ENDHLSL
        }
    }
}
