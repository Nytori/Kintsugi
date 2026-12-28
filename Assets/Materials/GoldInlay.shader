Shader "Kintsugi/Gold Inlay"
{
    Properties
    {
        _Gold ("Gold", Color) = (1, 0.73, 0.26, 1)
        _Urushi ("Lacquer", Color) = (0.32, 0.105, 0.047, 1)
        _GoldAmount ("Gold amount", Range(0, 1)) = 1
        _Polish ("Polish", Range(0, 1)) = 0.76
        _BrushIntensity ("Brush glow", Range(0, 3)) = 1.35
        _WaveIntensity ("Repair wave", Range(0, 3)) = 1.6
        _GlintIntensity ("Glint intensity", Range(0, 1)) = 0.32
        _Tiling ("Tiling (repeats per vase height)", Range(1, 12)) = 5
        _Scroll ("Scroll speed", Range(-4, 4)) = 1.8
        [HideInInspector] _Glow ("Glow origin and inverse width", Vector) = (0, 0, 0, 0)
        [HideInInspector] _WaveRadius ("Wave radius", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+1" }
        Pass
        {
            Name "Inlay"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Gold;
                half4 _Urushi;
                half _GoldAmount;
                half _Polish;
                half _BrushIntensity, _WaveIntensity, _GlintIntensity;
                float _Tiling, _Scroll;
                float4 _Glow;
                float _WaveRadius;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 coverage : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half2 coverage : TEXCOORD3;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                o.coverage = v.coverage.rg;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                // A dark lacquer keyline remains at the edges of the gold leaf.
                clip(i.coverage.y - 0.1h);
                half ridge = 1.0h - abs(i.uv.x);
                half metal = smoothstep(0.08h, 0.24h, ridge) *
                    smoothstep(0.05h, 0.94h, i.coverage.x) * _GoldAmount;
                half3 n = normalize(i.normalWS);
                half3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                Light sun = GetMainLight();
                half3 h = SafeNormalize(sun.direction + v);
                half nl = saturate(dot(n, sun.direction));
                half nv = saturate(dot(n, v));
                half specular = pow(saturate(dot(n, h)), lerp(20.0h, 100.0h, _Polish));

                // The workbench has no sky reflection. A broad reflected light band
                // keeps the foil legible when the camera turns away from the sun.
                half3 r = reflect(-v, n);
                half band = saturate(1.0h - abs(dot(r, half3(0.36h, 0.85h, 0.38h)) - 0.28h) * 2.6h);
                half flecks = sin(i.uv.y * 470.0 + i.uv.x * 17.0) * sin(i.uv.y * 920.0 - i.uv.x * 9.0);
                half3 foil = _Gold.rgb * (0.43h + 0.48h * nl + 0.09h * flecks + 0.32h * r.y);
                foil += lerp(_Gold.rgb, half3(1, 0.94h, 0.66h), 0.44h) *
                        (band * band * _Polish + 1.6h * specular * sun.color + 0.22h * (1.0h - nv));

                // Distance along the seam is measured in vase heights. Suppress
                // subpixel highlights when the player walks away from the table.
                float phase = (i.uv.y - _Time.y * _Scroll * 0.04) * _Tiling;
                half glint = pow(saturate(0.5 + 0.5 * cos(TWO_PI * phase)), 16.0);
                half glow = glint * _GlintIntensity * (1 - smoothstep(0.08, 0.4, fwidth(phase)));
                if (_WaveRadius < 0)
                    glow = 0;
                if (_Glow.w > 0)
                {
                    float d = abs(distance(i.positionWS, _Glow.xyz) - max(0, _WaveRadius)) * _Glow.w;
                    glow += (1 - smoothstep(0, 1, d)) * (_WaveRadius < 0 ? _BrushIntensity : _WaveIntensity);
                }
                foil += glow * lerp(_Gold.rgb, half3(1, 0.94h, 0.66h), 0.74h);

                half pulse = 0.5h + 0.5h * sin(_Time.y * 3.1h);
                half3 lacquer = _Urushi.rgb * (0.58h + nl * 0.6h);
                lacquer += (1.0h - i.coverage.x) * smoothstep(0.55h, 0.95h, ridge) *
                    _Gold.rgb * (0.18h + 0.35h * pulse);
                return half4(lerp(lacquer, foil, metal), 1.0h);
            }
            ENDHLSL
        }
    }
}
