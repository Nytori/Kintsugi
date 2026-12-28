Shader "Kintsugi/Memory Ink"
{
    Properties
    {
        _Ink ("Ink", Color) = (0.009, 0.005, 0.014, 1)
        _FrameWidth ("Frame width", Range(0.04, 0.28)) = 0.12
        _Ripple ("Refraction", Range(0, 0.12)) = 0.052
        _Fray ("Ink scatter", Range(0, 2)) = 1
        _Wash ("Colour wash", Range(0, 1)) = 0.6
        _Shadow ("Shadow pigment", Color) = (0.12, 0.065, 0.24, 1)
        _Midtone ("Midtone pigment", Color) = (0.75, 0.34, 0.52, 1)
        _Light ("Sunlight", Color) = (1, 0.92, 0.7, 1)
        _Grain ("Paper grain", Range(0, 1)) = 0.32
        [HideInInspector] _InkBounds ("Wall bounds", Vector) = (-0.5, -0.5, 0.5, 0.5)
        [HideInInspector] _MemoryTex ("Memory", 2D) = "black" {}
        [HideInInspector] _HasMemory ("Has memory", Float) = 0
        [HideInInspector] _Reveal ("Reveal", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "Queue" = "Transparent+100" "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" }
        Pass
        {
            Name "Ink"
            Tags { "LightMode" = "UniversalForwardOnly" }
            ZWrite Off
            ZTest LEqual
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            TEXTURE2D(_MemoryTex);
            SAMPLER(sampler_MemoryTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _Ink, _Shadow, _Midtone, _Light;
                float4 _InkBounds;
                float _Ripple, _Fray, _Reveal, _Wash, _Grain, _HasMemory, _FrameWidth;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(float3 positionOS : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                // Extend the ink past the original quad without stretching the image.
                positionOS.xy = lerp(_InkBounds.xy, _InkBounds.zw, uv);
                o.positionCS = TransformObjectToHClip(positionOS);
                o.uv = positionOS.xy + 0.5;
                return o;
            }

            float Hash(float2 p)
            {
                float3 q = frac(p.xyx * float3(0.1031, 0.103, 0.0973));
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float Wash(float2 p)
            {
                float2 a = floor(p);
                float2 f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(a), Hash(a + float2(1,0)), f.x),
                            lerp(Hash(a + float2(0,1)), Hash(a + 1), f.x), f.y);
            }

            half3 Print(float2 uv, float2 flow, float fibre, float pulse)
            {
                // Compress the source into soft bands, keeping the model's texture
                // and picking up a darker line wherever two values meet.
                float2 pos = uv + flow * float2(0.002, 0.0045) * (1 + 6 * pulse);
                half3 source = SAMPLE_TEXTURE2D(_MemoryTex, sampler_MemoryTex, pos).rgb;
                float light = sqrt(saturate(dot(source, half3(0.23, 0.66, 0.11))));
                float edge = saturate(fwidth(light) * 2.8);
                float paper = (Hash(floor(uv * float2(1400, 630))) - 0.5) * 0.12 + (fibre - 0.5) * 0.14;
                float level = saturate(light + _Grain * paper);
                float stepLight = (floor(level * 8) + smoothstep(0.3, 0.7, frac(level * 8))) * 0.125;
                half3 pigment = lerp(_Shadow.rgb, _Midtone.rgb, smoothstep(0.04, 0.64, stepLight));
                pigment = lerp(pigment, _Light.rgb, smoothstep(0.56, 1, stepLight));
                half3 result = lerp(source, pigment, _Wash);
                result *= 1 + _Grain * paper * 2;
                return lerp(result, _Ink.rgb, 0.47 * edge * _Wash);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                // Both the grain and the opening stay on the original wall plane.
                float progress = smoothstep(0, 1, _Reveal);
                float2 p = i.uv * 2 - 1;
                // Leave room under the lintel and keep the aperture wide.
                p.y = p.y * 0.96 + 0.038;
                p.x *= 0.91;
                float radius = lerp(length(p), sqrt(sqrt(dot(p * p, p * p))), 0.52);

                float2 uv = i.uv * float2(2.2, 1);
                float2 drift = float2(0.08, -0.055);
                float wash = Wash(uv * 5 + drift) - 0.5;
                float2 fibre = uv + 0.026 * wash;
                float blot = Wash(fibre * 24 - drift) - 0.5;
                float fine = Wash(fibre * 89 + drift);
                float spray = Wash(uv * 167);
                float scatter = wash * 0.18 + blot * 0.125 + (fine - 0.5) * 0.091 + (spray - 0.5) * 0.064;
                float sweep = Wash(uv * float2(1.7, 2.8) + drift) - 0.5;
                float fibres = (sweep * 0.16 + scatter * 0.72) * _Fray;
                float rim = radius - (0.82 - _FrameWidth) + fibres;
                float aa = max(fwidth(radius), 0.003);
                // Keep pinholes and flecks only on the edge facing the memory.
                float black = smoothstep(-aa, aa, rim);
                float spots = smoothstep(0.78, 0.93, fine) + smoothstep(0.85, 0.96, spray);
                float flecks = saturate(spots * _Fray) * (1 - smoothstep(0.0, 0.075, abs(rim)));
                black = lerp(black, 1 - black, flecks);

                // Ink soaks outwards from a single spot. Only the last wash needs
                // to reach the extended geometry above the beams.
                float travel = radius + fibres * smoothstep(0, 0.26, radius);
                float front = travel - 1.39 * lerp(_Reveal, progress, 0.35);
                float spread = (1 - smoothstep(-0.17, 0.14, front)) * smoothstep(0, 0.16, _Reveal);
                spread = lerp(spread, 1, smoothstep(0.78, 1, _Reveal));

                // The texture is bound when the wall lands. Blend it in behind
                // the wet ink, keeping the centre visible throughout.
                float opening = saturate((_Reveal - 0.43) / (1 - 0.43));
                float visible = (1 - smoothstep(-0.18, 0.16, travel - 1.07 * opening)) * smoothstep(0, 0.2, opening);
                float stain = min(0.93, 0.68 + 0.38 * wash + 0.23 * blot + 0.12 * (fine - 0.5)) * (1 - visible);
                float pulse = (1 - smoothstep(0, 0.27, abs(front))) * (1 - progress);
                float2 screen = GetNormalizedScreenSpaceUV(i.positionCS);
                float2 normal = p * rsqrt(dot(p, p) + 0.0001);
                normal.y *= _ProjectionParams.x;
                float2 offset = (normal + float2(wash, blot)) * _Ripple * pulse * 0.2;
                half3 warped = SampleSceneColor(saturate(screen + offset));
                float glow = exp2(-abs(rim) * 80) * 0.07;
                half3 pigment = _Ink.rgb * (0.9 + blot) + half3(0.82, 0.33, 0.16) * glow;
                float ink = lerp(stain, 1, black);
                float refraction = (1 - ink) * pulse * 0.6;
                float alpha = ink + refraction;
                half3 color = pigment * ink + warped * refraction;
                if (_HasMemory > 0.5)
                {
                    half3 world = Print(i.uv, float2(blot, wash), fine, pulse);
                    float behind = visible * (1 - alpha);
                    color += world * behind;
                    alpha += behind;
                }
                color /= max(alpha, 0.0001);
                return half4(color, alpha * spread);
            }
            ENDHLSL
        }
    }
}
