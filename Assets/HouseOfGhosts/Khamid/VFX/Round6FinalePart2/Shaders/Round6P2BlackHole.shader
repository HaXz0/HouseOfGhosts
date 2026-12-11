Shader "HouseOfGhosts/Round6P2BlackHole"
{
    // Round 6 Finale Part 2 — single-pass URP 17 pitch-black singularity with blazing animated event-horizon photon rim.
    // Writes depth (ZWrite On) so far-side accretion plasma and background particles are occluded by the void core,
    // while front-side plasma and inward streaks draw cleanly over it.
    Properties
    {
        [HDR] _RimColor ("Event Horizon Photon Ring (outer)", Color) = (1.0, 0.90, 0.58, 1.0)
        [HDR] _InnerRimColor ("Event Horizon Crimson Corona (inner)", Color) = (1.0, 0.09, 0.03, 1.0)
        _RimPower ("Rim Sharpness", Range(1.0, 8.0)) = 3.2
        _RimIntensity ("Rim Intensity", Range(0.0, 8.0)) = 3.4
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry+100"
        }

        Pass
        {
            Name "BlackHoleForward"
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
                half4 _RimColor;
                half4 _InnerRimColor;
                float _RimPower;
                float _RimIntensity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 posWS      : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float3 normalOS   : TEXCOORD2;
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
                o.normalOS = normalize(input.normalOS);
                o.positionCS = TransformWorldToHClip(o.posWS);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float3 viewDir = normalize(GetCameraPositionWS() - i.posWS);
                float3 nWS = normalize(i.normalWS);
                float ndotv = saturate(dot(nWS, viewDir));
                float edge = 1.0 - ndotv;

                // Keep inner ~68% of the sphere pure abyssal black; blaze fiercely right on the event-horizon silhouette
                float t = _Time.y;
                float ang = atan2(i.normalOS.z, i.normalOS.x);
                float swirl = VNoise(float2(cos(ang) * 2.8 + t * 2.2, sin(ang) * 2.8 + i.normalOS.y * 3.5 - t * 1.6));

                float crimsonBand = smoothstep(0.56, 0.90, edge) * pow(edge, _RimPower * 0.72) * (0.72 + 0.55 * swirl);
                float photonRing = smoothstep(0.74, 0.96, edge) * pow(edge, _RimPower * 1.15);
                float pulse = 0.90 + 0.10 * sin(t * 24.0 + swirl * 6.0);

                float3 col = (_InnerRimColor.rgb * crimsonBand * 1.15 + _RimColor.rgb * photonRing * 2.1) * _RimIntensity * pulse;
                col = 1.0 - exp(-col);
                return half4((half3)col, 1.0h);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
