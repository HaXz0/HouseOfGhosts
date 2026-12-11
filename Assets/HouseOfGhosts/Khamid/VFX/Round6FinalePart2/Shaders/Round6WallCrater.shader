Shader "HouseOfGhosts/Round6WallCrater"
{
    Properties
    {
        _SootColor ("Charred Soot & Crater Dark Color", Color) = (0.04, 0.015, 0.012, 0.96)
        [HDR] _CrimsonColor ("Molten Crimson Fissure Edge", Color) = (1.0, 0.08, 0.02, 1.0)
        [HDR] _OrangeColor ("Molten Orange Lava Glow", Color) = (1.0, 0.44, 0.04, 1.0)
        [HDR] _HotCoreColor ("White-Hot Gold Lightning Core", Color) = (1.0, 0.96, 0.62, 1.0)
        _HeatBoost ("Molten Heat Radiance", Range(0.5, 6.0)) = 3.2
        _CrackCount ("Primary Fissure Crack Count", Range(6.0, 16.0)) = 11.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+62"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
        }

        Pass
        {
            Name "Round6WallCraterForward"
            Tags { "LightMode" = "UniversalForward" }

            Cull Off
            ZWrite Off
            ZTest LEqual
            // True alpha blending so dark scorched soot & charred crater darken the wall while molten cracks blaze HDR!
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _SootColor;
                half4 _CrimsonColor;
                half4 _OrangeColor;
                half4 _HotCoreColor;
                float _HeatBoost;
                float _CrackCount;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4  color      : COLOR;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4  color      : COLOR;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.53);
                return frac(p.x * p.y);
            }

            float ValueNoise2D(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float Fbm2(float2 p)
            {
                float v = 0.0;
                v += ValueNoise2D(p) * 0.58;
                v += ValueNoise2D(p * 2.17 + 13.7) * 0.28;
                v += ValueNoise2D(p * 4.53 + 29.1) * 0.14;
                return v;
            }

            Varyings vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.color = input.color;
                output.uv = input.uv;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 p = input.uv * 2.0 - 1.0;
                float r = length(p);
                if (r >= 0.99)
                    return half4(0, 0, 0, 0);

                float angle = atan2(p.y, p.x);
                float edgeMask = smoothstep(0.99, 0.72, r);

                // Jagged angular turbulence for broken stone & lightning fissures
                float jagged = Fbm2(p * 4.8 + float2(3.1, 7.4));
                float fineJagged = ValueNoise2D(p * 14.5 + float2(11.3, 5.2));

                // 1. Charred Blast Soot & Smoky Radial Streaks (darkens the wall around the crater!)
                float streakNoise = Fbm2(float2(angle * 3.8, r * 3.4));
                float radialStreaks = smoothstep(0.32, 0.78, streakNoise) * smoothstep(0.86, 0.22, r);
                float craterRadius = 0.24 + (jagged - 0.5) * 0.095;
                float craterHole = smoothstep(craterRadius + 0.06, craterRadius - 0.04, r);
                float sootBody = saturate(craterHole * 0.95 + smoothstep(0.68, 0.14, r) * (0.48 + 0.52 * jagged) + radialStreaks * 0.72);

                // 2. Jagged Molten Crater Rim (white-gold & orange fire erupting around broken rock teeth!)
                float rimDist = abs(r - (craterRadius + 0.025));
                float rimTeeth = 0.55 + 0.45 * sin(angle * 22.0 + jagged * 8.0);
                float moltenRimCore = exp(-rimDist * 28.0) * (0.72 + 0.48 * rimTeeth);
                float moltenRimGlow = exp(-rimDist * 10.5) * (0.65 + 0.40 * fineJagged);

                // 3. Primary + Secondary Forked Molten Lightning Fissure Cracks radiating across the wall!
                float sectorN = max(6.0, floor(_CrackCount + 0.5));
                float sectorAng = (angle + 3.14159265) / 6.2831853 * sectorN;
                float sectorId = floor(sectorAng);
                float sectorSeed = Hash21(float2(sectorId, 17.3));

                // Angular lightning zig-zag displacement along radius r
                float zig1 = (ValueNoise2D(float2(r * 7.5 + sectorSeed * 20.0, sectorId * 3.7)) - 0.5) * 0.52;
                float zig2 = (ValueNoise2D(float2(r * 19.0 + sectorSeed * 43.0, sectorId * 9.1)) - 0.5) * 0.22;
                float crackPhase = frac(sectorAng + zig1 + zig2) - 0.5;
                float crackAngularDist = abs(crackPhase) * (r * 6.2831853 / sectorN);

                // Vary reach per crack so long dramatic fissures stretch asymmetrically across the wall
                float crackReach = 0.58 + sectorSeed * 0.38;
                float crackLenFade = smoothstep(crackReach, crackReach * 0.35, r) * smoothstep(craterRadius - 0.05, craterRadius + 0.05, r);
                float crackWidth = lerp(0.026, 0.004, saturate(r / crackReach));

                float mainCrackCore = exp(-crackAngularDist / max(0.002, crackWidth * 0.48)) * crackLenFade;
                float mainCrackHalo = exp(-crackAngularDist / max(0.005, crackWidth * 2.1)) * crackLenFade;
                float mainCrackSoot = exp(-crackAngularDist / max(0.012, crackWidth * 5.2)) * crackLenFade * 0.85;

                // Secondary forked branch fissures splitting off at mid-radius
                float branchSectorN = sectorN * 2.0;
                float branchAng = (angle + 3.14159265 + r * 0.65) / 6.2831853 * branchSectorN;
                float branchId = floor(branchAng);
                float branchSeed = Hash21(float2(branchId, 53.1));
                float bZig = (ValueNoise2D(float2(r * 14.0 + branchSeed * 15.0, branchId * 5.3)) - 0.5) * 0.65;
                float branchDist = abs(frac(branchAng + bZig) - 0.5) * (r * 6.2831853 / branchSectorN);
                float branchMask = step(0.42, branchSeed) * smoothstep(0.86, 0.44, r) * smoothstep(0.28, 0.44, r);
                float branchCore = exp(-branchDist / 0.0065) * branchMask * 0.85;
                float branchHalo = exp(-branchDist / 0.022) * branchMask * 0.75;

                // Subtle live ember flicker so the freshly blasted wall crackles with heat
                float heatFlicker = 0.88 + 0.12 * sin(_Time.y * 16.0 + jagged * 12.0);
                // Particle vertex color controls cooling: high alpha = scorching white-gold, low alpha = cooling crimson soot
                float heatLife = saturate(input.color.a * 1.15);

                float totalCore = saturate((moltenRimCore * 1.10 + mainCrackCore * 1.25 + branchCore) * heatFlicker);
                float totalGlow = saturate((moltenRimGlow + mainCrackHalo * 1.15 + branchHalo) * heatFlicker);
                float totalSoot = saturate((sootBody + mainCrackSoot) * edgeMask);

                // Layer molten fire color over dark charred soot
                half3 moltenRgb = _CrimsonColor.rgb * (half)(totalGlow * 1.35)
                                + _OrangeColor.rgb * (half)(pow(totalGlow, 1.35) * 1.35 * heatLife)
                                + _HotCoreColor.rgb * (half)(pow(totalCore, 1.15) * 1.55 * heatLife * heatLife);

                moltenRgb *= (half)_HeatBoost;

                // Combine charred black crater soot with blazing molten glow
                float fireWeight = saturate(max(totalGlow, totalCore) * 1.15);
                half3 finalRgb = lerp(_SootColor.rgb, moltenRgb, (half)fireWeight) * input.color.rgb;
                half finalAlpha = (half)saturate(max(totalSoot * _SootColor.a, fireWeight) * edgeMask * input.color.a);

                return half4(finalRgb, finalAlpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
