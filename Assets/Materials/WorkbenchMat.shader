Shader "Kintsugi/Workbench Mat"
{
    Properties
    {
        _Cloth ("Cloth", Color) = (0.137, 0.235, 0.26, 1)
        _Thread ("Thread", Color) = (0.856, 0.683, 0.45, 1)
        _Radius ("Radius", Float) = 0.119
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            ZWrite Off
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Cloth;
                half4 _Thread;
                float _Radius;
                float _Aligned;
                float4 _Contacts[8];
                int _Count;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 offset : TEXCOORD0;
            };

            Varyings Vert(float3 positionOS : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS);
                o.offset = mul((float3x3)unity_ObjectToWorld, positionOS).xz;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.offset / _Radius;
                float r = length(p);
                float aa = max(fwidth(r) * 0.55, 0.001);
                float fabric = 1 - smoothstep(1 - aa, 1 + aa, r);
                float rim = 1 - smoothstep(0.012 - aa, 0.012 + aa, abs(r - 0.931));
                rim += 1 - smoothstep(0.005 - aa, 0.005 + aa, abs(r - 0.858));

                // Staggered rows of nested arcs woven into the cloth.
                float2 row = p * 3.5;
                row.x += 0.5 * floor(row.y * 2);
                float arc = length(float2(frac(row.x) - 0.5, frac(row.y * 2) * 0.5));
                float thread = smoothstep(0.7, 1.0, cos(arc * 38)) * (1 - smoothstep(0.45, 0.51, arc));
                half3 cloth = _Cloth.rgb * (0.9 + 0.19 * thread + 0.15 * p.y);
                half3 trim = lerp(_Thread.rgb * 0.7, half3(1.6, 0.86, 0.2), _Aligned);
                cloth = lerp(cloth, trim, saturate(rim));
                float shadow = 0.6 * (1 - smoothstep(0.97, 1.07, length(p + float2(0, 0.021))));
                half4 result = half4(cloth * fabric, fabric + shadow * (1 - fabric));

                for (int j = 0; j < _Count; j++)
                {
                    float4 contact = _Contacts[j];
                    float2 d = (i.offset - contact.xy) / contact.z;
                    float dist = dot(d, d);
                    float shade = contact.w * (0.41 * exp2(-dist) + 0.55 * exp2(-5.4 * dist));
                    result = lerp(result, half4(0.003, 0.001, 0.001, 1), shade);
                }
                return result;
            }
            ENDHLSL
        }
    }
}
