Shader "HouseOfGhosts/GhostFurnitureVfx"
{
    // Quest-3-optimized, texture-free URP 17 Stereo VR shader for Ghost Cupboard & Drawer hiding VFX.
    // Supports 4 lightweight procedural modes:
    //   0 = SpectralMist   (organic FBM cold vapor / dark shadow smoke, smooth erosion)
    //   1 = EerieGhostEyes (haunted glowing eyes staring out of dark furniture interiors)
    //   2 = MistStreak     (stretched ethereal ribbon / directional burst & suck-in wisp)
    //   3 = ColdRimFlash   (soft icy spectral flash / search-hint cold pulse)
    Properties
    {
        [HDR] _Color ("Main Colour", Color) = (0.16, 0.72, 1.0, 1.0)
        [HDR] _CoreColor ("Core Colour", Color) = (0.86, 0.96, 1.0, 1.0)
        [HDR] _AccentColor ("Accent Colour", Color) = (0.48, 0.18, 0.92, 1.0)
        _Intensity ("Intensity", Range(0.0, 6.0)) = 1.6
        _Speed ("Animation Speed", Float) = 1.0
        _Detail ("Noise Detail", Float) = 1.3
        [IntRange] _Mode ("Mode (0 Mist, 1 Eyes, 2 Streak, 3 Flash)", Range(0, 3)) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend (One = additive, OneMinusSrcAlpha = smoke)", Float) = 1
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+55"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
        }

        Pass
        {
            Name "GhostFurnitureVfxForward"
            Tags { "LightMode" = "UniversalForward" }

            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend [_SrcBlend] [_DstBlend]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _CoreColor;
                half4 _AccentColor;
                float _Intensity;
                float _Speed;
                float _Detail;
                float _Mode;
                float _SrcBlend;
                float _DstBlend;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4  color      : COLOR;
                float4 uv         : TEXCOORD0; // xy = UV, z = StableRandom.x
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4  color      : COLOR;
                float3 uvSeed     : TEXCOORD0;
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
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float Fbm(float2 p)
            {
                return VNoise(p) * 0.56 + VNoise(p * 2.07 + 13.1) * 0.28 + VNoise(p * 4.13 + 29.7) * 0.16;
            }

            float2 Rot(float2 p, float a)
            {
                float s = sin(a);
                float c = cos(a);
                return float2(p.x * c - p.y * s, p.x * s + p.y * c);
            }

            Varyings vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.color = input.color;

                float3 objOrigin = float3(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m13, UNITY_MATRIX_M._m23);
                float objHash = Hash21(objOrigin.xz * 2.71 + objOrigin.y * 1.19);
                o.uvSeed = float3(input.uv.xy, frac(input.uv.z * 11.43 + objHash));
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float2 uv = i.uvSeed.xy;
                float seed = i.uvSeed.z;
                float2 p = uv * 2.0 - 1.0;
                float r = length(p);
                float t = _Time.y * _Speed;

                if (_Mode < 0.5)
                {
                    // 0: SPECTRAL MIST (works cleanly for both alpha-blended dark shadow vapor & additive cold mist)
                    float2 pr = Rot(p, seed * 6.2831853 + t * 0.18);
                    float n1 = Fbm(pr * (1.8 * _Detail) + seed * 19.0 + float2(t * 0.16, -t * 0.22));
                    float n2 = Fbm(pr * (3.1 * _Detail) - seed * 7.0 + float2(-t * 0.28, t * 0.14));
                    float wisps = saturate(n1 * 0.65 + n2 * 0.55);
                    float radial = smoothstep(1.0, 0.16, r);
                    float erode = (1.0 - i.color.a) * 0.72;
                    float dens = smoothstep(erode, erode + 0.42, radial * (0.30 + wisps * 0.95));

                    float edgeGlow = smoothstep(0.25, 0.85, n2) * dens;
                    float3 col = lerp(_Color.rgb, _AccentColor.rgb, saturate(n2 * 0.75)) * i.color.rgb;
                    col += _CoreColor.rgb * (edgeGlow * 0.38);
                    col *= _Intensity;
                    col = 1.0 - exp(-col);

                    half alpha = (half)saturate(dens * _Color.a * i.color.a);
                    return half4((half3)col * alpha, alpha);
                }
                else if (_Mode < 1.5)
                {
                    // 1: EERIE HAUNTED GHOST GIRL EYES (peering out of dark cupboard/drawer cavity!)
                    float2 warp = (float2(Fbm(p * 3.5 + float2(t * 0.4, -t * 0.8)), Fbm(p * 3.5 + float2(5.1, -t * 0.9))) - 0.5) * 0.045;
                    float2 pf = p + warp;
                    float2 ap = float2(abs(pf.x), pf.y);

                    // Soft dark shadow halo behind the eyes so they pop dramatically even in lit rooms
                    float shadowMask = smoothstep(0.92, 0.18, length(float2(pf.x * 0.92, pf.y * 1.45))) * 0.78;

                    // Haunted slanted eyes staring fiercely out of dark recessed sockets
                    float2 eyeLocal = Rot(ap - float2(0.30, 0.02), -0.22);
                    float eyeShape = length(float2(eyeLocal.x * 1.10, eyeLocal.y * 2.85)) - 0.135;
                    float eyeBody = smoothstep(0.022, -0.038, eyeShape);
                    float eyeHalo = exp(-max(eyeShape, 0.0) * 18.0);

                    // Piercing bright iris + crisp pinpoint white-cyan center
                    float pupilR = length(eyeLocal * float2(1.0, 1.35));
                    float hotCenter = exp(-pupilR * pupilR * 155.0);
                    float irisRing = exp(-abs(pupilR - 0.052) * 38.0) * eyeBody;

                    // Subtle ghostly trailing mist tearing off the outer corners of the eyes
                    float wispTail = exp(-abs(eyeLocal.y) * 18.0) * smoothstep(0.08, 0.22, eyeLocal.x) * smoothstep(0.50, 0.14, eyeLocal.x);
                    wispTail *= (0.45 + 0.55 * Fbm(pf * 5.0 - float2(0.0, t * 1.6)));

                    float flicker = 0.88 + 0.12 * sin(t * 11.0 + seed * 12.0) * cos(t * 4.7);
                    float3 darkMask = float3(0.006, 0.008, 0.020) * shadowMask * (1.0 - eyeBody);
                    float3 glowCol = _AccentColor.rgb * (eyeHalo * 0.55 + wispTail * 0.75)
                                   + _Color.rgb * (eyeHalo * 0.95 + eyeBody * 1.65 + irisRing * 1.25)
                                   + _CoreColor.rgb * (hotCenter * 3.8 + eyeBody * 0.95);
                    glowCol *= _Intensity * flicker;

                    float3 finalRgb = 1.0 - exp(-(darkMask + glowCol));
                    float alpha = saturate(max(shadowMask * 0.88, saturate(eyeHalo * 1.15 + eyeBody + wispTail * 0.75)) * _Color.a * i.color.a);
                    return half4((half3)(finalRgb * i.color.rgb * alpha), (half)alpha);
                }
                else if (_Mode < 2.5)
                {
                    // 2: STRETCHED ETHEREAL MIST STREAK / PHANTOM RIBBON (for burst-out & suck-in)
                    float along = p.x;
                    float across = p.y;
                    float wave = (VNoise(float2(along * 4.0 - t * 3.2, seed * 17.0)) - 0.5) * 0.34;
                    float dAcross = abs(across - wave);
                    float taper = smoothstep(1.0, 0.15, abs(along));
                    float ribbon = (exp(-dAcross * 14.0) * 0.85 + exp(-dAcross * 4.5) * 0.32) * taper;
                    float core = exp(-dAcross * 36.0) * taper;

                    float3 col = lerp(_AccentColor.rgb, _Color.rgb, saturate(ribbon)) * ribbon + _CoreColor.rgb * (core * 1.25);
                    col *= _Intensity * i.color.rgb;
                    col = 1.0 - exp(-col);

                    half alpha = (half)saturate(saturate(ribbon + core) * _Color.a * i.color.a);
                    return half4((half3)col * alpha, alpha);
                }
                else
                {
                    // 3: SOFT COLD SPECTRAL FLASH / SEARCH-HINT PULSE
                    float n = 0.78 + 0.22 * Fbm(p * 3.0 + float2(t * 0.5, -t * 0.6));
                    float halo = exp(-r * r * 4.6) * n;
                    float hot = exp(-r * r * 18.0);
                    float mask = (halo * 0.65 + hot * 0.95) * smoothstep(1.0, 0.80, r);

                    float3 col = lerp(_AccentColor.rgb, _Color.rgb, saturate(halo)) * mask + _CoreColor.rgb * (hot * 1.15);
                    col *= _Intensity * i.color.rgb;
                    col = 1.0 - exp(-col);

                    half alpha = (half)saturate(mask * _Color.a * i.color.a);
                    return half4((half3)col * alpha, alpha);
                }
            }
            ENDHLSL
        }
    }
    FallBack Off
}
