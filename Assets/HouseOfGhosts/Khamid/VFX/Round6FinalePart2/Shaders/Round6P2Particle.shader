Shader "HouseOfGhosts/Round6P2Particle"
{
    // Round 6 Finale Part 2 — one unlit, texture-free, Quest-3-friendly shader for every Part 2 VFX layer.
    // Output is premultiplied so the same shader works additive (Dst = One) or alpha-blended smoke (Dst = OneMinusSrcAlpha).
    // Colours are soft-clamped (1 - exp(-x)) so crimson stays crimson instead of blowing out to white.
    Properties
    {
        [HDR] _Color ("Main Colour", Color) = (1.0, 0.1, 0.06, 1.0)
        [HDR] _CoreColor ("Hot Core Colour", Color) = (1.0, 0.85, 0.6, 1.0)
        [HDR] _AccentColor ("Accent Colour", Color) = (0.55, 0.15, 1.0, 1.0)
        _Intensity ("Intensity", Range(0.0, 6.0)) = 1.4
        _Speed ("Animation Speed", Float) = 1.0
        _Detail ("Detail / Repeat", Float) = 1.0
        _StretchAxis ("Stretched Billboard Long Axis (0 = U, 1 = V)", Range(0.0, 1.0)) = 0.0
        // 0 SoftGlow, 1 StretchedEmber, 2 SmokePuff, 3 EnergyBand, 4 HolyCross, 5 AngryFace, 6 ElectricArc,
        // 7 RiftSlash, 8 SpikeTooth, 9 ShockRing, 10 PillarBeam, 11 CageBar, 12 Shard,
        // 13 AccretionDisc, 14 SupernovaStarburst, 15 MagicRuneCircle, 16 PlasmaOrb
        [IntRange] _Mode ("Mode (0-12 Core, 13 Accretion, 14 Supernova, 15 MagicRuneCircle, 16 PlasmaOrb)", Range(0, 16)) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend (One = additive, OneMinusSrcAlpha = smoke)", Float) = 1
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+60"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
        }

        Pass
        {
            Name "Round6P2ParticleForward"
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
                float _StretchAxis;
                float _Mode;
                float _SrcBlend;
                float _DstBlend;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4  color      : COLOR;
                // xy = UV, z = particle StableRandom.x (custom vertex stream; 0 on plain meshes)
                float4 uv         : TEXCOORD0;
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

            float Hash11(float n) { return frac(sin(n * 127.1) * 43758.5453); }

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
                return VNoise(p) * 0.55 + VNoise(p * 2.03 + 11.7) * 0.28 + VNoise(p * 4.11 + 27.3) * 0.17;
            }

            float2 Rot(float2 p, float a)
            {
                float s = sin(a);
                float c = cos(a);
                return float2(p.x * c - p.y * s, p.x * s + p.y * c);
            }

            float BoxSDF(float2 p, float2 h)
            {
                float2 q = abs(p) - h;
                return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0);
            }

            float DiamondSDF(float2 p, float2 h)
            {
                float2 q = abs(p) / max(h, float2(0.0001, 0.0001));
                return (q.x + q.y - 1.0) * min(h.x, h.y) * 0.70710678;
            }

            float SegSDF(float2 p, float2 a, float2 b)
            {
                float2 pa = p - a;
                float2 ba = b - a;
                float h = saturate(dot(pa, ba) / max(0.0001, dot(ba, ba)));
                return length(pa - ba * h);
            }

            float CrossSDF(float2 p)
            {
                // Center intersection slightly above middle for classic Latin holy cross proportions
                float2 q = p - float2(0.0, 0.14);

                // Subtle gothic flare widening gently toward each arm tip
                float vFlare = smoothstep(0.08, 0.44, abs(q.y));
                float vW = 0.048 + 0.022 * vFlare;
                float dVert = BoxSDF(q - float2(0.0, -0.13), float2(vW, 0.56));

                float hFlare = smoothstep(0.06, 0.38, abs(q.x));
                float hW = 0.046 + 0.020 * hFlare;
                float dHoriz = BoxSDF(q, float2(0.38, hW));

                float d = min(dVert, dHoriz);

                // Crisp pointed gothic-diamond finials on all four tips
                d = min(d, DiamondSDF(q - float2(0.0, 0.46), float2(0.092, 0.135)));
                d = min(d, DiamondSDF(q - float2(0.0, -0.71), float2(0.095, 0.155)));
                d = min(d, DiamondSDF(float2(abs(q.x) - 0.40, q.y), float2(0.130, 0.088)));

                // Ornate diamond medallion right at the intersection
                d = min(d, DiamondSDF(q, float2(0.118, 0.118)));
                return d;
            }

            Varyings vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.color = input.color;

                // Per-particle seed (stable random stream) mixed with per-object origin so mesh copies also differ
                float3 objOrigin = float3(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m13, UNITY_MATRIX_M._m23);
                float objHash = Hash21(objOrigin.xz * 3.17 + objOrigin.y * 1.31);
                o.uvSeed = float3(input.uv.xy, frac(input.uv.z * 13.37 + objHash));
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

                float mask = 0.0;   // overall glow / coverage
                float core = 0.0;   // white-hot core blend
                float accent = 0.0; // accent colour blend
                bool isSmoke = false;
                half3 smokeRgb = half3(0, 0, 0);
                float smokeAlpha = 0.0;

                if (_Mode < 0.5)
                {
                    // 0: SOFT ROUND GLOW SPARK (replaces Part 1 star-shaped motes)
                    float halo = exp(-r * r * 5.0);
                    float hot = exp(-r * r * 24.0);
                    mask = (halo * 0.55 + hot) * smoothstep(1.0, 0.82, r);
                    core = hot;
                }
                else if (_Mode < 1.5)
                {
                    // 1: STRETCHED EMBER (hot line spark for Stretched Billboard particles)
                    float along = _StretchAxis < 0.5 ? p.x : p.y;
                    float across = _StretchAxis < 0.5 ? p.y : p.x;
                    float dAlong = max(abs(along) - 0.45, 0.0) * 2.2;
                    float d2 = across * across + dAlong * dAlong;
                    mask = exp(-d2 * 22.0) * 0.6 + exp(-d2 * 90.0);
                    core = exp(-d2 * 160.0);
                }
                else if (_Mode < 2.5)
                {
                    // 2: NOISE-ERODED SMOKE / ASH PUFF (alpha blended, dissolves as vertex alpha fades)
                    isSmoke = true;
                    float2 pr = Rot(p, seed * 6.2831853);
                    float n = Fbm(pr * (1.6 * _Detail) + seed * 17.0 + float2(t * 0.12, -t * 0.08));
                    float circle = smoothstep(1.0, 0.2, r);
                    float erode = (1.0 - i.color.a) * 0.85;
                    float dens = smoothstep(erode, erode + 0.32, circle * (0.35 + n * 0.95));
                    float innerGlow = exp(-r * r * 3.2) * dens;
                    smokeRgb = _Color.rgb * i.color.rgb + _CoreColor.rgb * (half)(innerGlow * 0.55);
                    smokeAlpha = dens * _Color.a;
                }
                else if (_Mode < 3.5)
                {
                    // 3: ENERGY BAND (3D ring strip: u = around ring, v = band height) — readable from every angle
                    float v = uv.y;
                    float edgeFade = smoothstep(0.0, 0.16, v) * smoothstep(1.0, 0.84, v);
                    float profile = exp(-abs(v - 0.5) * 8.5);
                    float wave = pow(saturate(sin((uv.x * _Detail - t) * 6.2831853) * 0.5 + 0.5), 3.0);
                    float n = VNoise(float2(uv.x * _Detail * 5.0 - t * 2.3, v * 3.0 + seed * 9.0));
                    mask = (profile * 0.8 + 0.22) * edgeFade * (0.55 + 0.45 * n) * (0.55 + 0.45 * wave);
                    core = exp(-abs(v - 0.5) * 24.0) * (0.35 + 0.65 * wave);
                }
                else if (_Mode < 4.5)
                {
                    // 4: ORNATE 2D HOLY CROSS (crisp flared silhouette, rich gold bevel, blazing white-gold spine,
                    //    pulsing divine waves, delicate 2D sacred halo ring, and soft rotating golden sun-rays)
                    float2 ps = p * 1.12;
                    float2 q = ps - float2(0.0, 0.14);
                    float qr = length(q);
                    float qAng = atan2(q.y, q.x);

                    float d = CrossSDF(ps);
                    float body = smoothstep(0.011, -0.007, d);
                    float rimBevel = body * smoothstep(-0.036, -0.004, d);
                    float innerFill = smoothstep(-0.008, -0.030, d);

                    // Four sharp diagonal filigree spikes framing the center intersection
                    float2 aq = abs(q);
                    float diagAlong = (aq.x + aq.y) * 0.70710678;
                    float diagPerp = abs(aq.x - aq.y) * 0.70710678;
                    float spikeW = lerp(0.022, 0.002, saturate((diagAlong - 0.08) / 0.15));
                    float diagSpikes = smoothstep(spikeW + 0.006, spikeW - 0.004, diagPerp)
                                     * smoothstep(0.06, 0.10, diagAlong)
                                     * smoothstep(0.24, 0.13, diagAlong);

                    // Blazing razor-sharp white-gold centerlines + starburst diamond core at intersection
                    float vSpine = exp(-abs(q.x) * 58.0) * smoothstep(0.56, 0.44, q.y) * smoothstep(-0.82, -0.68, q.y);
                    float hSpine = exp(-abs(q.y) * 58.0) * smoothstep(0.50, 0.36, abs(q.x));
                    float spine = max(vSpine, hSpine) * body;
                    float centerGem = exp(-qr * 15.0) * 1.15 + exp(-DiamondSDF(q, float2(0.045, 0.045)) * 28.0) * 0.45 * body;

                    // Animated divine energy pulses racing outward from the intersection along all 4 arms
                    float wave = pow(saturate(sin(qr * 15.0 - t * 6.0) * 0.5 + 0.5), 3.0);
                    float innerShimmer = 0.76 + 0.24 * Fbm(q * 6.5 - float2(0.0, t * 2.0));

                    // Delicate 2D sacred halo ring + thin inner accent ring behind the intersection
                    float haloOuter = exp(-abs(qr - 0.295) * 68.0) * 0.62 + exp(-abs(qr - 0.295) * 18.0) * 0.14;
                    float haloInner = exp(-abs(qr - 0.245) * 95.0) * 0.32;
                    float haloShimmer = 0.80 + 0.20 * sin(qAng * 8.0 + t * 2.2);
                    float sacredHalo = (haloOuter + haloInner) * haloShimmer;

                    // Soft rotating 2D golden god-rays radiating cleanly from the intersection
                    float raysA = pow(saturate(cos(qAng * 12.0 - t * 0.55) * 0.5 + 0.5), 6.0);
                    float raysB = pow(saturate(cos(qAng * 16.0 + t * 0.38) * 0.5 + 0.5), 8.0) * 0.5;
                    float rayRadial = smoothstep(0.05, 0.22, qr) * smoothstep(0.84, 0.22, qr);
                    float godRays = (raysA + raysB) * rayRadial * 0.34;

                    // Alive golden radiant aura hugging the cross outline
                    float auraNoise = 0.80 + 0.20 * VNoise(float2(qAng * 4.5, qr * 4.5 - t * 2.4));
                    float crossAura = (exp(-max(d, 0.0) * 19.0) * 0.68 + exp(-max(d, 0.0) * 4.8) * 0.18 * smoothstep(1.05, 0.35, r)) * auraNoise;

                    float edgeFade = smoothstep(1.0, 0.84, max(abs(p.x), abs(p.y)));
                    float pulse = 0.94 + 0.06 * sin(t * 5.0);

                    float crossBodyGlow = body * (0.48 * innerFill * innerShimmer + 0.48 * rimBevel + 0.35 * wave * innerFill) + diagSpikes * 0.65;
                    mask = (crossBodyGlow + crossAura + sacredHalo + godRays) * pulse * edgeFade;
                    core = saturate((spine * 0.92 + centerGem * 0.85 + wave * spine * 0.4 + rimBevel * 0.25 + diagSpikes * 0.35 + sacredHalo * 0.22) * edgeFade);
                    accent = saturate((sacredHalo * 0.85 + godRays * 1.4 + rimBevel * 0.5) * (1.0 - core));
                }
                else if (_Mode < 5.5)
                {
                    // 5: LIVING SMOKY-EMBER DEMON FACE (premultiplied dark charred smoke skull + jagged horns +
                    //    molten yellow-white burning eyes + fanged snarl + golden holy-light burnaway along the lower jaw!)
                    isSmoke = true;
                    float2 warp = float2(Fbm(p * 3.6 + float2(t * 0.55, -t * 1.15)), Fbm(p * 3.6 + float2(4.7 - t * 0.45, -t * 1.35))) - 0.5;
                    float2 pf = p + warp * 0.10;
                    float2 ap = float2(abs(pf.x), pf.y);

                    // Organic charred demonic smoke skull + ragged flame-licked horns & wisps
                    float skullR = length(float2(pf.x * 1.15, (pf.y - 0.02) * 0.95));
                    float billow = Fbm(float2(atan2(pf.y, pf.x) * 2.4, skullR * 3.5 - t * 1.1) + warp * 1.4);
                    float skullBody = smoothstep(0.68 + billow * 0.24, 0.22, skullR);

                    // Jagged curved devil horns rising from upper brow
                    float hornL = SegSDF(ap, float2(0.28, 0.30), float2(0.46, 0.74));
                    float hornTip = SegSDF(ap, float2(0.46, 0.74), float2(0.40, 0.88));
                    float hornD = min(hornL, hornTip) - (0.065 * smoothstep(0.92, 0.25, pf.y) + billow * 0.035);
                    float hornSmoke = smoothstep(0.06, -0.02, hornD);
                    float hornEmber = exp(-max(abs(hornD), 0.0) * 28.0) * smoothstep(0.28, 0.82, pf.y);

                    // Deep dark recessed eye sockets + angry slanted blazing molten yellow-white eyes
                    float2 eyeP = Rot(ap - float2(0.22, 0.07), -0.36);
                    float eyeD = length(float2(eyeP.x * 0.82, eyeP.y * 2.15)) - 0.095;
                    float eyeSocket = smoothstep(0.14, 0.0, eyeD);
                    float eyeCore = smoothstep(0.02, -0.045, eyeD);
                    float eyeGlow = exp(-max(eyeD, 0.0) * 16.0);
                    float browRidge = exp(-SegSDF(ap, float2(0.03, 0.10), float2(0.42, 0.29)) * 30.0);

                    // Jagged fanged demonic roaring mouth
                    float mouthY = -0.25 - 0.06 * (pf.x * pf.x * 5.0);
                    float mouthOpen = smoothstep(0.36, 0.14, abs(pf.x));
                    float fangs = abs(sin(pf.x * 36.0 + warp.x * 3.0));
                    float jawGap = abs(pf.y - mouthY);
                    float mouthDark = smoothstep(0.11, 0.02, jawGap) * mouthOpen;
                    float fangGlow = exp(-abs(jawGap - (0.035 + fangs * 0.045)) * 46.0) * mouthOpen;
                    float mouthFire = exp(-jawGap * 18.0) * mouthOpen * (0.65 + 0.35 * fangs);

                    // Swirling internal ember veins tearing across cheeks & horns
                    float veinN = abs(Fbm(pf * 6.5 - float2(0.0, t * 1.8)) - 0.5);
                    float emberVeins = pow(saturate(1.0 - veinN * 7.5), 4.0) * saturate(skullBody + hornSmoke);

                    // HOLY-LIGHT BURNAWAY BOUNDARY along lower jaw (visibly burns & fizzles into gold where cross light hits!)
                    float burnLine = -0.40 + (billow - 0.5) * 0.16 + sin(pf.x * 13.0 + t * 8.5) * 0.032;
                    float burnErode = smoothstep(burnLine - 0.10, burnLine + 0.06, pf.y);
                    float burnEdge = exp(-abs(pf.y - burnLine) * 28.0) * smoothstep(0.54, 0.08, abs(pf.x)) * saturate(skullBody + 0.30);

                    float silhouette = saturate(skullBody + hornSmoke) * burnErode * smoothstep(0.98, 0.78, r);
                    float flicker = 0.88 + 0.12 * sin(t * 15.0 + billow * 8.0);

                    // Pitch-charred demonic shadow flesh vs blazing molten eyes, crimson ember veins, fangs, and sizzling golden burnaway edge
                    float3 darkFlesh = lerp(float3(0.012, 0.003, 0.003), float3(0.14, 0.016, 0.008), saturate(billow * 0.85 + (1.0 - eyeSocket) * 0.28));
                    darkFlesh *= (1.0 - saturate(eyeSocket * 0.75 + mouthDark * 0.85));
                    float3 demonFire = _Color.rgb * (hornEmber * 1.35 + browRidge * 0.95 + emberVeins * 1.55 + mouthFire * 1.25)
                                     + float3(1.0, 0.56, 0.08) * (eyeGlow * 1.75 + fangGlow * 1.15 + burnEdge * 1.95)
                                     + _CoreColor.rgb * (eyeCore * 3.6 + fangGlow * 0.85 + burnEdge * 1.85);
                    demonFire *= _Intensity * 0.74 * flicker;

                    float3 finalDemon = 1.0 - exp(-(darkFlesh * silhouette + demonFire * smoothstep(0.98, 0.78, r)));
                    smokeRgb = (half3)(finalDemon * i.color.rgb);
                    smokeAlpha = saturate(max(silhouette * 0.96, saturate(eyeGlow + fangGlow + burnEdge * 0.95 + hornEmber * 0.75)) * i.color.a);
                }
                else if (_Mode < 6.5)
                {
                    // 6: ELECTRIC ARC (u = along arc, v = across) — fierce branching white-crimson lightning crackling across/past bars
                    float along = uv.x;
                    float across = uv.y - 0.5;
                    float env = sin(3.14159265 * along);
                    float off = (VNoise(float2(along * 8.0 + seed * 31.0, t * 11.0)) - 0.5) * 0.62 * env
                              + (VNoise(float2(along * 24.0 + seed * 7.0, t * 17.0)) - 0.5) * 0.22 * env;
                    float offB = (VNoise(float2(along * 11.0 + seed * 19.0 + 4.3, t * 13.0)) - 0.5) * 0.72 * env;
                    float d = abs(across - off);
                    float dB = abs(across - offB);
                    float flick = step(0.18, VNoise(float2(t * 14.0 + seed * 9.0, seed * 3.0)));
                    float ends = smoothstep(0.0, 0.05, along) * smoothstep(1.0, 0.94, along);
                    float mainBolt = exp(-d * 62.0) + exp(-d * 14.0) * 0.42;
                    float branchBolt = (exp(-dB * 75.0) * 0.65 + exp(-dB * 18.0) * 0.22) * smoothstep(0.18, 0.52, along) * smoothstep(0.92, 0.55, along);
                    mask = (mainBolt + branchBolt) * flick * ends;
                    core = saturate((exp(-d * 155.0) + exp(-dB * 165.0) * 0.55) * flick * ends);
                }
                else if (_Mode < 7.5)
                {
                    // 7: RIFT SLASH (v = along tear, u = across) — torn reality: white core, crimson edge, accent outer glow
                    float along = uv.y;
                    float across = uv.x - 0.5;
                    float env = pow(saturate(sin(3.14159265 * along)), 0.7);
                    float halfW = env * 0.15 + 0.004;
                    float zig = (VNoise(float2(along * 9.0, seed * 5.0 + t * 0.7)) - 0.5) * 0.22
                              + (VNoise(float2(along * 27.0, seed * 11.0 + t * 1.3)) - 0.5) * 0.07;
                    float side = across - zig * env;
                    float d = abs(side);
                    float coreLine = exp(-d / (halfW * 0.28));
                    float edge = exp(-abs(d - halfW) * 42.0) * env;
                    float outer = exp(-d * 6.0) * env;

                    // Reality-crackling branching lightning filaments sprouting outward from both torn edges
                    float bq = along * 18.0;
                    float bId = floor(bq) + (side > 0.0 ? 0.0 : 41.0);
                    float bLocal = frac(bq) - 0.5;
                    float outward = d - halfW;
                    float bExists = step(0.42, Hash11(bId * 1.73 + seed * 9.1));
                    float bLen = 0.05 + 0.13 * Hash11(bId * 3.11 + 0.7);
                    float bSlant = (Hash11(bId * 5.37) - 0.5) * 9.0;
                    float bWobble = (VNoise(float2(outward * 70.0, bId * 1.3 + t * 7.0)) - 0.5) * 0.55;
                    float bDist = abs(bLocal - (Hash11(bId * 7.9) - 0.5) * 0.45 - outward * bSlant - bWobble);
                    float bFlick = step(0.32, VNoise(float2(t * 18.0 + bId * 2.1, seed * 4.0)));
                    float filaments = exp(-bDist * 15.0) * step(0.0, outward) * smoothstep(bLen, bLen * 0.35, outward)
                                    * bExists * bFlick * env;

                    // Glowing cross-stitched energy sutures bridging the rip where space is tearing apart
                    float sq = along * 26.0 + seed * 3.0;
                    float stitchA = abs(frac(sq + side * 9.0) - 0.5);
                    float stitchB = abs(frac(sq - side * 9.0) - 0.5);
                    float stitchFlick = 0.55 + 0.45 * sin(t * 21.0 + floor(sq) * 2.7);
                    float stitch = (exp(-stitchA * 24.0) + exp(-stitchB * 24.0))
                                 * smoothstep(halfW * 1.55, halfW * 0.85, d) * smoothstep(0.0, halfW * 0.35, d)
                                 * stitchFlick * env;

                    mask = coreLine + edge * 0.9 + outer * 0.45 + filaments * 0.95 + stitch * 0.55;
                    core = saturate(coreLine + filaments * 0.55 + stitch * 0.35);
                    accent = saturate(outer * (1.0 - coreLine) + stitch * 0.4);
                }
                else if (_Mode < 8.5)
                {
                    // 8: SPIKE TOOTH (triangle mesh: u across base, v base -> tip)
                    float v = uv.y;
                    float cd = abs(uv.x - 0.5) / (0.5 * (1.0 - v) + 0.002);
                    float flick = 0.75 + 0.25 * sin(t * 9.0 + seed * 40.0);
                    mask = (exp(-cd * cd * 3.0) * (1.0 - v * 0.55) + exp(-v * 5.0) * 0.4) * smoothstep(1.05, 0.8, cd) * flick;
                    core = exp(-cd * cd * 14.0) * pow(1.0 - v, 2.0);
                }
                else if (_Mode < 9.5)
                {
                    // 9: SHOCK RING (radial ring on a quad — use as Horizontal or camera Billboard + size over lifetime)
                    float ang = atan2(p.y, p.x);
                    float n = VNoise(float2(ang * 3.0 + seed * 10.0, r * 4.0 - t));
                    float ring = exp(-abs(r - 0.78) * 24.0) + exp(-abs(r - 0.78) * 7.0) * 0.3;
                    float inner = smoothstep(0.78, 0.15, r) * 0.07;
                    mask = (ring * (0.7 + 0.3 * n) + inner) * smoothstep(1.0, 0.9, r);
                    core = exp(-abs(r - 0.78) * 60.0);
                }
                else if (_Mode < 10.5)
                {
                    // 10: LIGHT PILLAR (u across, v along height)
                    float across = abs(uv.x - 0.5) * 2.0;
                    float along = uv.y;
                    float ends = smoothstep(0.0, 0.15, along) * smoothstep(1.0, 0.5, along);
                    float n = 0.8 + 0.2 * VNoise(float2(across * 3.0, along * 5.0 - t * 1.6));
                    mask = (exp(-across * across * 16.0) + exp(-across * across * 3.0) * 0.28) * ends * n;
                    core = exp(-across * across * 90.0) * ends;
                }
                else if (_Mode < 11.5)
                {
                    // 11: CAGE BAR (crackling energy pillar with climbing hot energy nodes & socket flares)
                    float jitter = (VNoise(float2(uv.y * 14.0 - t * 5.8, seed * 13.0)) - 0.5) * 0.14;
                    float across = abs(uv.x - 0.5 + jitter) * 2.0;
                    float along = uv.y;
                    float flow = 0.55 + 0.45 * pow(saturate(sin(along * 11.0 - t * 6.5 + seed * 6.28) * 0.5 + 0.5), 2.2);
                    // Distinct bright energy nodes climbing smoothly up the vertical beam
                    float nodePhaseA = frac(along * 1.6 - t * 0.55 + seed);
                    float nodePhaseB = frac(along * 1.6 - t * 0.55 + seed + 0.5);
                    float nodeGlow = (exp(-abs(nodePhaseA - 0.5) * 22.0) + exp(-abs(nodePhaseB - 0.5) * 22.0)) * exp(-across * across * 3.5);
                    float ends = smoothstep(0.0, 0.025, along) * smoothstep(1.0, 0.975, along);
                    float sockets = (exp(-along * 18.0) + exp(-(1.0 - along) * 18.0)) * exp(-across * 2.2) * 0.85;
                    mask = ((exp(-across * across * 26.0) * 0.9 + exp(-across * across * 3.8) * 0.36) * flow + nodeGlow * 0.95 + sockets) * ends;
                    core = saturate((exp(-across * across * 160.0) * flow + nodeGlow * 0.85 + sockets * 0.55) * ends);
                }
                else if (_Mode < 12.5)
                {
                    // 12: GLASS SHARD (triangle mesh: bright edges, faint fill)
                    float v = uv.y;
                    float cd = abs(uv.x - 0.5) / (0.5 * (1.0 - v) + 0.002);
                    float edgeDist = min(v * 3.0, 1.0 - saturate(cd));
                    mask = exp(-edgeDist * 9.0) * 0.9 + 0.14;
                    core = exp(-edgeDist * 22.0) * 0.6;
                    accent = 0.3;
                }
                else if (_Mode < 13.5)
                {
                    // 13: SWIRLING ACCRETION DISC (3D annulus: uv.x = 0..1 around disc, uv.y = 0 inner -> 1 outer)
                    // Uses circular coordinates so spiral plasma is 100% seamless around 360 degrees.
                    float rv = uv.y;
                    float ang = uv.x * 6.2831853;
                    float2 dir = float2(cos(ang), sin(ang));
                    float spiralTwist = log(rv + 0.12) * (3.6 + _Detail * 0.8) - t * 2.6;
                    float2 swirled = Rot(dir, spiralTwist);

                    float n1 = Fbm(swirled * (1.8 + rv * 2.4) + float2(t * 0.25, -t * 0.18));
                    float n2 = VNoise(swirled * (4.2 + rv * 3.6) - float2(t * 0.6, t * 0.4));
                    float streaks = pow(saturate(sin(ang * max(2.0, floor(_Detail + 0.5)) + spiralTwist * 1.45) * 0.5 + 0.5), 2.2);

                    float innerFade = smoothstep(0.0, 0.09, rv);
                    float outerFade = smoothstep(1.0, 0.28, rv);
                    float radialHot = exp(-rv * 4.8);
                    float plasma = (0.35 + 0.65 * n1) * (0.48 + 0.52 * streaks) * (0.72 + 0.28 * n2);

                    mask = (radialHot * 1.35 + plasma * 0.92) * innerFade * outerFade;
                    core = saturate((exp(-rv * 9.5) * 1.15 + radialHot * streaks * 0.55) * innerFade);
                    accent = saturate(smoothstep(0.16, 0.72, rv) * (1.0 - core * 0.85));
                }
                else if (_Mode < 14.5)
                {
                    // 14: SUPERNOVA STARBURST (_Detail > 1.5) OR GRAVITATIONAL LENSING HALO (_Detail <= 1.5)
                    float ang = atan2(p.y, p.x);
                    if (_Detail > 1.5)
                    {
                        float raysMajor = pow(saturate(cos(ang * 10.0 - t * 0.9) * 0.5 + 0.5), 5.0);
                        float raysMinor = pow(saturate(cos(ang * 22.0 + t * 0.6) * 0.5 + 0.5), 7.0) * 0.65;
                        float shimmer = 0.82 + 0.18 * VNoise(float2(cos(ang) * 3.0, sin(ang) * 3.0) + r * 4.0 - t * 2.2);
                        float radial = smoothstep(1.0, 0.08, r);
                        float rayBody = (raysMajor + raysMinor) * smoothstep(0.02, 0.16, r) * radial * shimmer;
                        float coreFlare = exp(-r * r * 12.0) * 1.25;
                        mask = (rayBody * 0.95 + coreFlare) * smoothstep(1.0, 0.86, r);
                        core = saturate(exp(-r * r * 26.0) + rayBody * 0.55 * smoothstep(0.7, 0.1, r));
                        accent = saturate(rayBody * (1.0 - core));
                    }
                    else
                    {
                        // Camera-facing gravitational lensing halo hugging the pitch-black singularity sphere
                        float swirl = Fbm(float2(cos(ang) * 2.2, sin(ang) * 2.2) + float2(r * 3.2 - t * 1.5, t * 0.8));
                        float photonRing = exp(-abs(r - 0.45) * 34.0) * 1.15 + exp(-abs(r - 0.45) * 10.5) * 0.42;
                        float outerCorona = exp(-max(r - 0.45, 0.0) * 4.6) * smoothstep(0.36, 0.48, r) * (0.55 + 0.55 * swirl) * 0.58;
                        float lensRays = pow(saturate(cos(ang * 14.0 - t * 1.2) * 0.5 + 0.5), 4.0) * exp(-abs(r - 0.52) * 6.5) * 0.25;
                        float outerClip = smoothstep(1.0, 0.82, r);
                        mask = (photonRing + outerCorona + lensRays) * outerClip;
                        core = saturate(exp(-abs(r - 0.45) * 58.0) * 1.15) * outerClip;
                        accent = saturate(smoothstep(0.46, 0.82, r) * (1.0 - core));
                    }
                }
                else if (_Mode < 15.5)
                {
                    // 15: ARCANE MAGIC RUNE CIRCLE (multi-ring fiery ritual seal with glowing glyphs & geometric star lattice)
                    float ang = atan2(p.y, p.x);
                    // Subtle organic asymmetry so the ritual seal feels hand-forged & surging with heat
                    float rWarp = r + 0.011 * sin(ang * 3.0 + t * 1.4) + 0.007 * cos(ang * 5.0 - t * 1.1);
                    float fireNoise = Fbm(float2(cos(ang) * 3.0, sin(ang) * 3.0) + float2(r * 4.5 - t * 1.8, t * 0.6));

                    // Outer double containment rings
                    float outerRingA = exp(-abs(rWarp - 0.89) * 62.0) + exp(-abs(rWarp - 0.89) * 16.0) * 0.35;
                    float outerRingB = exp(-abs(rWarp - 0.78) * 66.0) * 0.85;
                    // Inner ritual boundary rings
                    float innerRingA = exp(-abs(rWarp - 0.58) * 60.0) * 0.90 + exp(-abs(rWarp - 0.58) * 14.0) * 0.32;
                    float innerRingB = exp(-abs(rWarp - 0.46) * 55.0) * 0.70;

                    // Outer band procedural arcane rune glyphs (36 glowing runic cells between r=0.79..0.88)
                    float runeBand = smoothstep(0.785, 0.805, rWarp) * smoothstep(0.885, 0.865, rWarp);
                    float cellCount = 36.0;
                    float cellAng = (ang + 3.14159265) / 6.2831853 * cellCount;
                    float cellId = floor(cellAng);
                    float2 cUV = float2(frac(cellAng), saturate((rWarp - 0.79) / 0.09)) * 2.0 - 1.0;
                    float gSeed = Hash11(cellId + 7.13);
                    float gStrokeA = exp(-abs(cUV.x + (gSeed - 0.5) * 0.5) * 9.0);
                    float gStrokeB = exp(-abs(cUV.y - cUV.x * (gSeed > 0.5 ? 0.8 : -0.8)) * 8.0) * step(0.25, Hash11(cellId * 2.3 + 1.9));
                    float gStrokeC = exp(-abs(cUV.y + (Hash11(cellId * 3.7) - 0.5) * 0.9) * 9.0) * step(0.45, Hash11(cellId * 5.1));
                    float glyphs = saturate(gStrokeA * 0.75 + gStrokeB * 0.85 + gStrokeC * 0.75) * runeBand * smoothstep(0.92, 0.55, abs(cUV.x));

                    // Middle geometric ritual triangles / 12-point star lattice between r=0.58..0.78
                    float latticeBand = smoothstep(0.57, 0.60, rWarp) * smoothstep(0.785, 0.755, rWarp);
                    float triPhaseA = abs(frac((ang + 3.14159265) / 6.2831853 * 12.0 + rWarp * 2.2) - 0.5);
                    float triPhaseB = abs(frac((ang + 3.14159265) / 6.2831853 * 12.0 - rWarp * 2.2) - 0.5);
                    float lattice = (exp(-triPhaseA * 18.0) + exp(-triPhaseB * 18.0)) * latticeBand * 0.72;

                    // Radial fiery ritual spokes pulling energy from the ring inward (faded out cleanly before r=0 so no center pinch)
                    float spokeWave = pow(saturate(cos(ang * 12.0) * 0.5 + 0.5), 14.0);
                    float innerFire = (exp(-abs(rWarp - 0.52) * 8.5) * (0.45 + 0.55 * fireNoise) + spokeWave * smoothstep(0.86, 0.46, rWarp) * smoothstep(0.24, 0.44, rWarp) * 0.35);

                    float pulse = 0.88 + 0.12 * sin(t * 9.0 + fireNoise * 5.0);
                    float clipOuter = smoothstep(0.99, 0.92, r);
                    float lines = outerRingA + outerRingB + innerRingA + innerRingB + glyphs * 1.15 + lattice;

                    mask = (lines + innerFire * 0.75) * pulse * clipOuter;
                    core = saturate((outerRingA * 0.75 + innerRingA * 0.72 + glyphs * 0.82 + lattice * 0.45) * clipOuter);
                    accent = saturate((innerFire + outerRingB * 0.7 + innerRingB * 0.7) * (1.0 - core * 0.7));
                }
                else
                {
                    // 16: PLASMA ORB (translucent energy sphere with wrapping lightning veins, bright limb rim & soft halo).
                    //     Works on Stretched Billboards: the orb elongates naturally as it is pulled into the tear.
                    float rr = r;
                    float sphere = smoothstep(0.94, 0.86, rr);
                    float z = sqrt(saturate(1.0 - (rr * rr) / 0.82));
                    float rim = pow(saturate(rr / 0.90), 6.0) * smoothstep(0.95, 0.86, rr);

                    // Spherical warp so the veins appear to wrap around a 3D ball instead of sliding across a flat disc
                    float2 sp = p / (z + 0.38) * 1.25;
                    float2 flow = float2(t * 0.7 + seed * 7.0, -t * 0.45 + seed * 3.0);
                    float n1 = Fbm(sp * 2.3 + flow);
                    float n2 = Fbm(sp * 3.9 - flow * 1.35 + 5.1);
                    float veinA = pow(saturate(1.0 - abs(n1 - 0.5) * 10.0), 3.0);
                    float veinB = pow(saturate(1.0 - abs(n2 - 0.5) * 13.0), 3.0) * 0.7;
                    float veinFlick = 0.65 + 0.35 * step(0.35, VNoise(float2(t * 13.0, seed * 17.0)));
                    float veins = saturate(veinA + veinB) * veinFlick * smoothstep(0.90, 0.55, rr);

                    float body = sphere * (0.14 + 0.20 * z);
                    float hot = exp(-rr * rr * 10.0) * 0.5;
                    float halo = exp(-abs(rr - 0.90) * 11.0) * 0.28 * smoothstep(1.0, 0.94, rr);

                    mask = body + rim * 0.9 + veins * 1.0 + hot + halo;
                    core = saturate(veins * 0.85 + hot * 0.65 + rim * 0.22);
                    accent = saturate((rim * 0.8 + (1.0 - z) * 0.35) * (1.0 - core));
                }

                if (isSmoke)
                {
                    half a = (half)saturate(smokeAlpha);
                    return half4(smokeRgb * a, a);
                }

                float3 baseCol = lerp(_Color.rgb, _AccentColor.rgb, saturate(accent));
                float3 col = lerp(baseCol, _CoreColor.rgb, saturate(core)) * (mask + core * 0.45) * _Intensity;
                col *= i.color.rgb;
                // Soft clamp keeps hue (crimson stays crimson) instead of hard-clipping to pink-white
                col = 1.0 - exp(-col);

                half alpha = (half)saturate(saturate(mask + core) * i.color.a * _Color.a);
                return half4((half3)col * alpha, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
