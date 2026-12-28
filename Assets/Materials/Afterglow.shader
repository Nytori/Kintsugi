Shader "Kintsugi/Afterglow"
{
    Properties
    {
        _Night ("Night", Color) = (0.092, 0.065, 0.172, 1)
        _Haze ("Haze", Color) = (0.64, 0.32, 0.45, 1)
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Night;
                half4 _Haze;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 direction : TEXCOORD0;
            };

            Varyings Vert(float3 positionOS : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS);
                o.direction = positionOS;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 ray = normalize(i.direction);
                float y = ray.y + 0.11;
                float a = atan2(ray.x, ray.z);
                float hill = sin(a * 14) * 0.019 + sin(a * 31) * 0.009 + sin(a * 110) * 0.002;
                float horizon = hill + 0.047 * sin(a * 5 + 2.8);
                float ridge = hill * 0.6 - 0.058 + 0.04 * cos(a * 7);
                half3 col = lerp(_Night.rgb, _Haze.rgb, exp2(-abs(y) * 7.5));
                col = lerp(col, _Night.rgb * 1.6, 0.65 * (1 - smoothstep(horizon, horizon + .012, y)));
                col = lerp(_Night.rgb, col, smoothstep(ridge, ridge + .006, y));

                float2 sky = float2(a * 32, y * 32);
                float2 cell = floor(sky);
                float seed = frac(sin(dot(cell, float2(12.37, 45.67))) * 4263.83);
                float2 star = frac(sky) - .16 - .68 * frac(seed * float2(83, 106));
                float glow = (0.68 + 0.32 * sin(seed * 71 + _Time.y * 1.8)) * step(0.82, seed);
                col += half3(1, .72, .46) * glow * exp2(-dot(star, star) * 240) * smoothstep(.01,.17,y);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
