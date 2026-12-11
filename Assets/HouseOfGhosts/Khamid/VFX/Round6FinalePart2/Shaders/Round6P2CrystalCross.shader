Shader "HouseOfGhosts/Round6P2CrystalCross"
{
    // Round 6 Finale Part 2 — 3D shimmering faceted crystalline Holy Cross (URP 17, SPI VR ready).
    // Opaque depth-writing diamond-prism cross with blazing white-gold internal refraction,
    // crisp faceted specular glints, and pulsing divine energy climbing up the spine.
    Properties
    {
        [HDR] _GoldColor ("Outer Crystal Gold", Color) = (1.0, 0.58, 0.08, 1.0)
        [HDR] _CoreColor ("Inner White-Gold Core", Color) = (1.0, 0.98, 0.88, 1.0)
        [HDR] _FacetColor ("Shimmering Facet Highlight", Color) = (1.0, 0.90, 0.55, 1.0)
        _Intensity ("Radiance Intensity", Range(0.5, 5.0)) = 2.6
        _PulseSpeed ("Divine Pulse Speed", Float) = 3.2
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+62"
        }

        Pass
        {
            Name "CrystalCrossForward"
            Tags { "LightMode" = "UniversalForward" }

            Cull Back
            ZWrite On
            ZTest LEqual
            Blend Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _GoldColor;
                half4 _CoreColor;
                half4 _FacetColor;
                float _Intensity;
                float _PulseSpeed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 posWS      : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float3 posOS      : TEXCOORD2;
                float2 uv         : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.53);
                return frac(p.x * p.y);
            }

            float VNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(Hash21(i), Hash21(i + float2(1, 0)), u.x),
                    lerp(Hash21(i + float2(0, 1)), Hash21(i + float2(1, 1)), u.x),
                    u.y);
            }

            Varyings vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                o.posWS = TransformObjectToWorld(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.posOS = input.positionOS.xyz;
                o.uv = input.uv;
                o.positionCS = TransformWorldToHClip(o.posWS);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float3 nWS = normalize(i.normalWS);
                float3 viewDir = normalize(GetCameraPositionWS() - i.posWS);
                float t = _Time.y;

                // Distinct per-facet directional shading so every 3D diamond prism plane gleams with crisp gold-to-white facet contrast
                float3 lightA = normalize(float3(0.68, 0.70, -0.22));
                float3 lightB = normalize(float3(-0.72, -0.15, -0.68));
                float3 halfA = normalize(lightA + viewDir);
                float3 halfB = normalize(lightB + viewDir);

                float facetA = saturate(dot(nWS, lightA));
                float facetB = saturate(dot(nWS, lightB));
                // Strong directional facet contrast (0.18..1.0) so left/right/upper/lower crystal bevel planes clearly separate!
                float facetDiff = saturate(0.18 + facetA * 0.68 + facetB * 0.32);
                float specA = pow(saturate(dot(nWS, halfA)), 28.0);
                float specB = pow(saturate(dot(nWS, halfB)), 20.0) * 0.65;
                float fresnel = pow(1.0 - saturate(dot(nWS, viewDir)), 2.2);

                // uv.x = 1 along the raised center diamond ridge, 0 at the sharp outer crystal bevel edge
                float ridge = saturate(i.uv.x);
                float centerDist = length(i.posOS.xy - float2(0.0, 0.20));
                float centerBurst = exp(-centerDist * 4.2);

                // Shimmering crystalline micro-facets & divine energy pulse racing outward from the intersection
                float crystalShimmer = 0.85 + 0.15 * VNoise(i.posOS.xy * 15.0 + float2(0.0, -t * 2.8) + nWS.xy * 4.5);
                float wave = pow(saturate(sin(centerDist * 10.0 - t * _PulseSpeed) * 0.5 + 0.5), 3.0);

                // Sloped crystal faces stay rich warm amber-gold; razor center spine, intersection, and specular glints blaze white-gold
                float coreMix = saturate(pow(ridge, 3.0) * 0.78 + centerBurst * 0.72 + wave * 0.16 + (specA + specB) * 0.85);
                float3 shadowGold = _GoldColor.rgb * 0.72;
                float3 baseCol = lerp(shadowGold, _FacetColor.rgb, saturate(facetDiff * 0.92 + fresnel * 0.45));
                float3 col = lerp(baseCol, _CoreColor.rgb, coreMix);
                col += _FacetColor.rgb * (specA * 1.45 + specB * 0.85 + fresnel * 0.45);
                col *= _Intensity * crystalShimmer * (0.95 + 0.05 * sin(t * 7.0));

                // Preserve rich warm gold hue on bevel facets while ridge & specular glints reach brilliant white-gold
                col = 1.0 - exp(-col);
                return half4((half3)col, 1.0h);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
