Shader "HouseOfGhosts/HolyPistolVFX"
{
    Properties
    {
        [HDR] _CoreColor ("Hot Inner Core Color", Color) = (1.0, 0.99, 0.94, 1.0)
        [HDR] _GlowColor ("Primary Sacred Gold Color", Color) = (1.0, 0.76, 0.24, 1.0)
        [HDR] _AccentColor ("Prismatic Accent Color (Violet/Cyan)", Color) = (0.58, 0.80, 1.0, 1.0)
        _GlowBoost ("Radiance Boost", Range(0.5, 6.0)) = 2.1
        _ScrollSpeed ("Animation / Spin Speed", Float) = 1.2
        _DetailScale ("Detail / Ray Density", Float) = 1.0
        _PrismaticStrength ("Prismatic Edge Strength", Range(0.0, 1.0)) = 0.28
        [Enum(HorizontalTrail_UVX,0, VerticalPillar_UVY,1)] _RibbonAxis ("Ribbon / God-Ray UV Axis", Float) = 0
        [Enum(SacredCross,0, SacredHaloSeal,1, AnamorphicFlare,2, PrismaticRing,3, DivineRibbon,4, SparkNeedle,5, RuneScorch,6)] _ShapeMode ("VFX Shape Mode", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+65"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
        }

        Pass
        {
            Name "HolyPistolVFXForward"
            Tags { "LightMode" = "UniversalForward" }

            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha One

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _CoreColor;
                half4 _GlowColor;
                half4 _AccentColor;
                float _GlowBoost;
                float _ScrollSpeed;
                float _DetailScale;
                float _PrismaticStrength;
                float _RibbonAxis;
                float _ShapeMode;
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

            float2 Rotate2D(float2 p, float angleRad)
            {
                float s = sin(angleRad);
                float c = cos(angleRad);
                return float2(p.x * c - p.y * s, p.x * s + p.y * c);
            }

            float BoxSDF2D(float2 p, float2 halfSize)
            {
                float2 q = abs(p) - halfSize;
                return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0);
            }

            float DiamondSDF2D(float2 p, float2 halfSize)
            {
                float2 q = abs(p) / max(halfSize, float2(0.0001, 0.0001));
                return (q.x + q.y - 1.0) * min(halfSize.x, halfSize.y) * 0.70710678;
            }

            float SegmentSDF2D(float2 p, float2 a, float2 b)
            {
                float2 pa = p - a;
                float2 ba = b - a;
                float h = saturate(dot(pa, ba) / max(0.0001, dot(ba, ba)));
                return length(pa - ba * h);
            }

            // Ornate Latin Sacred Cross SDF (longer lower stem + flared diamond arm tips matching Ref #8!)
            float SacredCrossSDF(float2 p)
            {
                // Shift vertical beam slightly so crossbar intersection sits gracefully above geometric center
                float2 pVert = p - float2(0.0, -0.04);
                float dVertBar = BoxSDF2D(pVert, float2(0.068, 0.56));

                // Horizontal crossbar at y = +0.16
                float2 pHoriz = p - float2(0.0, 0.16);
                float dHorizBar = BoxSDF2D(pHoriz, float2(0.41, 0.066));

                // Ornate flared diamond tips at all 4 ends of the cross
                float dTopTip    = DiamondSDF2D(p - float2(0.0,  0.54), float2(0.115, 0.145));
                float dBottomTip = DiamondSDF2D(p - float2(0.0, -0.62), float2(0.115, 0.155));
                float dLeftTip   = DiamondSDF2D(p - float2(-0.42, 0.16), float2(0.135, 0.112));
                float dRightTip  = DiamondSDF2D(p - float2( 0.42, 0.16), float2(0.135, 0.112));

                float dCross = min(dVertBar, dHorizBar);
                dCross = min(dCross, min(dTopTip, dBottomTip));
                dCross = min(dCross, min(dLeftTip, dRightTip));
                return dCross;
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
                float angle = atan2(p.y, p.x);
                float t = _Time.y * _ScrollSpeed;

                float coreMask = 0.0;
                float glowMask = 0.0;
                float accentMask = 0.0;
                float radialSoftFade  = smoothstep(0.98, 0.35, r);
                float radialTightFade = smoothstep(0.99, 0.72, r);
                float quadEdgeFade    = smoothstep(0.98, 0.78, max(abs(p.x), abs(p.y)));

                if (_ShapeMode < 0.5)
                {
                    // =====================================================================
                    // MODE 0: BLAZING SACRED CROSS + SWEEPING RIBBONS + 4-PT STAR GLINT (Ref #8)
                    // =====================================================================
                    // Slightly inset scale so the ornate cross + full halo live completely inside r < 0.98 (zero quad box!)
                    float2 ps = p * 1.14;
                    float dCross = SacredCrossSDF(ps);
                    float pulse = 0.94 + 0.06 * sin(t * 5.0);

                    // Razor-crisp solid body + glowing beveled edge + white-hot inner spine (no blown-out blob!)
                    float solidBody  = smoothstep(0.018, -0.014, dCross);
                    float innerSpine = smoothstep(-0.012, -0.048, dCross);
                    float bevelEdge  = exp(-abs(dCross + 0.008) * 58.0) * 0.95;
                    float tightHalo  = exp(-max(0.0, dCross) * 16.0) * 0.90;
                    float softHalo   = exp(-max(0.0, dCross) * 5.2) * 0.42 * radialSoftFade;

                    // Controlled radiant intersection nexus at crossbar (0, +0.16 in ps space) + sleek celestial flare (Ref #8)
                    float2 nexus = ps - float2(0.0, 0.16);
                    float nexusR = length(nexus);
                    float nexusCore = exp(-nexusR * 8.2) * 0.78;
                    float horizFadeX = smoothstep(1.06, 0.25, abs(nexus.x));
                    float horizFlare = exp(-abs(nexus.y) * 32.0) * exp(-abs(nexus.x) * 2.2) * horizFadeX * 0.95;
                    float diagSlash  = exp(-abs(nexus.y + nexus.x * 0.34) * 36.0) * exp(-abs(nexus.x) * 1.8) * horizFadeX * 0.75;
                    float diagA = exp(-abs(nexus.x + nexus.y) * 28.0) * exp(-nexusR * 4.5) * 0.38;
                    float diagB = exp(-abs(nexus.x - nexus.y) * 28.0) * exp(-nexusR * 4.5) * 0.38;

                    // Sweeping dual celestial S-curve ribbons spiraling gracefully around the cross (Ref #8!)
                    float2 swirlP = Rotate2D(nexus, -t * 0.85);
                    float swirlR = length(swirlP);
                    float swirlA = atan2(swirlP.y, swirlP.x);
                    float spiralWave = sin(swirlA * 2.0 - swirlR * 7.8);
                    float ribbonArc = smoothstep(0.76, 0.99, spiralWave)
                                    * smoothstep(0.22, 0.40, swirlR)
                                    * smoothstep(0.96, 0.56, swirlR) * 0.78;

                    // Iridescent violet-cyan prismatic rim tightly hugging the cross + diagonal slash (Ref #8!)
                    float prismHalo = exp(-max(0.0, dCross - 0.025) * 8.5) * smoothstep(-0.01, 0.06, dCross) * radialSoftFade;

                    coreMask   = saturate(solidBody * 0.72 + innerSpine * 0.85 + bevelEdge * 0.55 + nexusCore + horizFlare * 0.65) * pulse * radialTightFade;
                    glowMask   = saturate(solidBody * 0.95 + tightHalo + softHalo + horizFlare + diagSlash + diagA + diagB + ribbonArc) * pulse * radialTightFade;
                    accentMask = saturate(prismHalo * 1.15 + diagSlash * 0.85 + horizFlare * 0.55 + ribbonArc * 0.75) * radialTightFade;
                }
                else if (_ShapeMode < 1.5)
                {
                    // =====================================================================
                    // MODE 1: INTRICATE SACRED GOLDEN HALO SEAL + CENTRAL CROSS (Refs #2, #3, #7)
                    // =====================================================================
                    float circleFade = smoothstep(0.99, 0.84, r);
                    float2 pr = Rotate2D(p, t * 0.35);
                    float aRot = atan2(pr.y, pr.x);

                    // 1. Ornate double outer ring + segmented rune ticks + outer radiant sunburst rays
                    float ringOuter1 = exp(-abs(r - 0.78) * 48.0);
                    float ringOuter2 = exp(-abs(r - 0.70) * 54.0) * 0.78;
                    float runeTicks = smoothstep(0.15, 0.85, sin(aRot * 24.0)) * exp(-abs(r - 0.74) * 34.0) * 0.65;

                    float rayWave = pow(saturate(0.5 + 0.5 * cos(aRot * 36.0 * _DetailScale)), 4.0) * 0.65
                                  + pow(saturate(0.5 + 0.5 * cos(angle * 16.0 - t * 0.8)), 5.0) * 0.45;
                    float outerSunburst = rayWave * smoothstep(0.66, 0.80, r) * smoothstep(0.98, 0.78, r) * 0.85;

                    // 2. Interlocking 8-pointed sacred star (two rotated squares inscribed inside r = 0.70)
                    float2 pSqA = pr;
                    float2 pSqB = Rotate2D(pr, 0.78539816); // 45 deg
                    float dSqA = abs(BoxSDF2D(pSqA, float2(0.49, 0.49)));
                    float dSqB = abs(BoxSDF2D(pSqB, float2(0.49, 0.49)));
                    float starLines = (exp(-dSqA * 70.0) + exp(-dSqB * 70.0)) * 0.80;

                    // 3. Inner sanctuary ring + 8 delicate golden lotus petals
                    float ringInner = exp(-abs(r - 0.33) * 54.0) * 0.95;
                    float petalWave = abs(sin(aRot * 4.0));
                    float petalEdge = abs(r - (0.34 + petalWave * 0.23));
                    float petals = exp(-petalEdge * 56.0) * smoothstep(0.31, 0.36, r) * smoothstep(0.62, 0.53, r) * 0.74;

                    // 4. Delicate spiraling filaments toward center + central miniature Cross emblem!
                    float filamentWave = pow(saturate(0.5 + 0.5 * sin(aRot * 12.0 + r * 14.0 - t * 3.0)), 6.0);
                    float filaments = filamentWave * smoothstep(0.78, 0.24, r) * smoothstep(0.05, 0.23, r) * 0.50;

                    float dMiniCross = SacredCrossSDF(p * 3.7);
                    float miniCrossCore = smoothstep(0.05, -0.02, dMiniCross) * 1.10;
                    float miniCrossGlow = exp(-max(0.0, dMiniCross) * 8.0) * 0.72;

                    float ringGlow = exp(-abs(r - 0.76) * 14.0) * 0.38 + exp(-abs(r - 0.33) * 15.0) * 0.32;

                    coreMask = saturate(ringOuter1 * 0.95 + ringInner * 0.85 + starLines * 0.65 + miniCrossCore) * circleFade;
                    glowMask = saturate(ringOuter1 + ringOuter2 + runeTicks + outerSunburst + starLines + petals + filaments + ringGlow + miniCrossGlow) * circleFade;
                    accentMask = saturate((outerSunburst * 0.45 + filaments * 0.55) * circleFade);
                }
                else if (_ShapeMode < 2.5)
                {
                    // =====================================================================
                    // MODE 2: ANAMORPHIC SOLAR CORE & GOLDEN STARBURST RAYS (Refs #5, #10)
                    // =====================================================================
                    // Strict radial attenuation so soft core & starburst NEVER touch quad edges!
                    float hotCore  = exp(-r * 8.5) * 1.35 * radialTightFade;
                    float softCore = exp(-r * 3.6) * 0.58 * radialSoftFade;

                    // Sleek wide horizontal anamorphic lens-flare slash + crisp vertical spike
                    float horizFadeX = smoothstep(0.98, 0.28, abs(p.x));
                    float vertFadeY  = smoothstep(0.98, 0.32, abs(p.y));
                    float horizSlash = exp(-abs(p.y) * 34.0) * exp(-abs(p.x) * 2.2) * horizFadeX * 1.20;
                    float horizGlow  = exp(-abs(p.y) * 12.0) * exp(-abs(p.x) * 2.8) * horizFadeX * 0.42;
                    float vertSpike  = exp(-abs(p.x) * 30.0) * exp(-abs(p.y) * 3.8) * vertFadeY  * 0.68;

                    // High-energy streaming golden starburst needles (Ref #10), fading cleanly to 0 before r = 0.95
                    float nRays = pow(saturate(0.5 + 0.5 * cos(angle * 16.0 + t * 0.7)), 6.0) * 0.68
                                + pow(saturate(0.5 + 0.5 * cos(angle * 28.0 - t * 1.1 + 1.3)), 8.0) * 0.58
                                + pow(saturate(0.5 + 0.5 * cos(angle * 7.0  + t * 0.4)), 5.0) * 0.45;
                    float rayNoise = 0.65 + 0.35 * ValueNoise2D(float2(angle * 4.5, r * 5.0 - t * 2.4));
                    float starburst = nRays * rayNoise * exp(-r * 2.4) * smoothstep(0.94, 0.22, r);

                    coreMask   = saturate(hotCore + horizSlash * 0.85 + vertSpike * 0.65) * quadEdgeFade;
                    glowMask   = saturate(hotCore + softCore + horizSlash + horizGlow + vertSpike + starburst * 1.15) * quadEdgeFade;
                    accentMask = saturate((horizGlow * 0.75 + starburst * 0.45) * radialSoftFade);
                }
                else if (_ShapeMode < 3.5)
                {
                    // =====================================================================
                    // MODE 3: LIQUID-PRISMATIC SHOCKWAVE RING & SWIRLING RINGS (Refs #1, #6)
                    // =====================================================================
                    float circleFade = smoothstep(0.99, 0.82, r);
                    float warp = 0.030 * sin(angle * 3.0 + t * 2.6)
                               + 0.018 * cos(angle * 5.0 - t * 3.4)
                               + 0.010 * sin(angle * 8.0 + t * 4.2);
                    float rTarget = 0.64 + warp;

                    // Triple chromatic dispersion wave: warm inner gold, white-hot glass crest, vibrant outer prism!
                    float ringGold  = exp(-abs(r - (rTarget - 0.045)) * 30.0);
                    float ringWhite = exp(-abs(r - rTarget) * 46.0);
                    float ringPrism = exp(-abs(r - (rTarget + 0.052)) * 22.0);
                    float outerAura = exp(-abs(r - rTarget) * 10.5) * 0.32 * radialSoftFade;

                    // Secondary delicate trailing energy ripple inside the main shockwave (Ref #6!)
                    float warp2 = 0.036 * cos(angle * 2.0 - t * 3.8 + 0.7);
                    float rInner = 0.42 + warp2;
                    float innerWave = exp(-abs(r - rInner) * 38.0) * (0.45 + 0.55 * saturate(sin(angle * 2.0 + t * 3.0))) * 0.65;

                    // Subtle orbital plasma swirl wisps along the rim (no bicycle-wheel spokes!)
                    float swirlArc = pow(saturate(0.5 + 0.5 * sin(angle * 3.0 - r * 12.0 + t * 4.5)), 5.0)
                                   * exp(-abs(r - (rTarget - 0.03)) * 14.0) * 0.55;

                    float centerFlash = exp(-r * 6.5) * 0.58 * saturate(_DetailScale) * radialSoftFade;

                    coreMask   = saturate(ringWhite * 1.05 + innerWave * 0.60 + centerFlash) * circleFade;
                    glowMask   = saturate(ringGold * 0.92 + ringWhite * 0.75 + outerAura + innerWave * 0.80 + swirlArc + centerFlash) * circleFade;
                    accentMask = saturate(ringPrism * 1.25 + outerAura * 0.90 + swirlArc * 0.95 + innerWave * 0.55) * circleFade;
                }
                else if (_ShapeMode < 4.5)
                {
                    // =====================================================================
                    // MODE 4: DIVINE LIGHT RIBBON (TrailRenderer UV.x OR God-Ray Pillar UV.y) (Refs #1, #3, #8, #9)
                    // =====================================================================
                    // Axis 0: TrailRenderer -> length along UV.x (0..1), width across UV.y (0..1)
                    // Axis 1: Vertical God-Ray/Pillar -> length along UV.y (0..1), width across UV.x (0..1)
                    float along  = (_RibbonAxis > 0.5) ? input.uv.y : input.uv.x;
                    float across = (_RibbonAxis > 0.5) ? (input.uv.x * 2.0 - 1.0) : (input.uv.y * 2.0 - 1.0);
                    float absAcross = abs(across);

                    float sharpness = max(0.5, _DetailScale);

                    // Flowing silk caustics & subtle organic ribbon wave
                    float waveOffset = (ValueNoise2D(float2(along * 4.8 - t * 2.8, 1.3)) - 0.5) * (0.20 / sharpness);
                    float distFromSpine = abs(across + waveOffset * smoothstep(0.0, 0.35, along));

                    float spineCore = exp(-distFromSpine * (7.5 * sharpness));
                    float silkOuter = exp(-distFromSpine * (2.8 * sqrt(sharpness)));

                    float causticA = ValueNoise2D(float2(along * 7.5 - t * 3.8, across * 3.2 + 2.1));
                    float causticB = ValueNoise2D(float2(along * 13.0 - t * 5.2, across * 5.5 - 1.7));
                    float silkDetail = 0.58 + 0.42 * (causticA * 0.65 + causticB * 0.35);

                    float edgeFade   = smoothstep(0.98, 0.55, absAcross);
                    float lengthFade = smoothstep(0.0, 0.08, along) * smoothstep(1.0, 0.14, along);

                    // Chromatic prism edge shimmer along the outer silk borders
                    float edgePrism = smoothstep(0.18, 0.68, distFromSpine) * silkOuter;

                    coreMask   = saturate(spineCore * silkDetail * 1.20) * edgeFade * lengthFade;
                    glowMask   = saturate(silkOuter * silkDetail * 1.05) * edgeFade * lengthFade;
                    accentMask = saturate(edgePrism * 1.15) * edgeFade * lengthFade;
                }
                else if (_ShapeMode < 5.5)
                {
                    // =====================================================================
                    // MODE 5: RAZOR-SHARP SPARK NEEDLE & 4-POINT STAR MOTE (Refs #1, #4, #7, #8)
                    // =====================================================================
                    if (_DetailScale > 1.5)
                    {
                        // 4-point crisp starlight sparkle mote
                        float starH = exp(-abs(p.y) * 20.0) * exp(-abs(p.x) * 3.2) * smoothstep(0.96, 0.35, abs(p.x));
                        float starV = exp(-abs(p.x) * 20.0) * exp(-abs(p.y) * 3.2) * smoothstep(0.96, 0.35, abs(p.y));
                        float starCore = exp(-r * 7.2) * radialTightFade;
                        coreMask   = saturate(starCore + (starH + starV) * 0.78);
                        glowMask   = saturate(starCore * 0.9 + (starH + starV) * 1.12);
                        accentMask = saturate((starH + starV) * 0.55);
                    }
                    else
                    {
                        // Tapered razor-sharp diamond spark needle
                        float dNeedle = DiamondSDF2D(p, float2(0.86, 0.22));
                        float needleCore = smoothstep(0.025, -0.05, dNeedle) + exp(-max(0.0, dNeedle) * 20.0) * 0.75;
                        float needleHalo = exp(-max(0.0, dNeedle) * 8.0) * 0.78 * quadEdgeFade;
                        coreMask   = saturate(needleCore) * quadEdgeFade;
                        glowMask   = saturate(needleHalo) * quadEdgeFade;
                        accentMask = saturate(exp(-max(0.0, dNeedle - 0.03) * 9.5) * 0.65) * quadEdgeFade;
                    }
                }
                else
                {
                    // =====================================================================
                    // MODE 6: COOLING SACRED RUNE SCORCH MARK (Refs #4, #5, #7)
                    // =====================================================================
                    float circleFade = smoothstep(0.98, 0.80, r);

                    float ring1 = exp(-abs(r - 0.72) * 36.0);
                    float ring2 = exp(-abs(r - 0.42) * 40.0) * 0.82;
                    float dSq1 = abs(BoxSDF2D(p, float2(0.47, 0.47)));
                    float dSq2 = abs(BoxSDF2D(Rotate2D(p, 0.78539816), float2(0.47, 0.47)));
                    float runeGeom = (exp(-dSq1 * 54.0) + exp(-dSq2 * 54.0)) * 0.74;

                    // Jagged glowing impact fracture cracks radiating outward (Ref #4)
                    float crackNoise = ValueNoise2D(float2(angle * 3.8 + 4.2, r * 6.5));
                    float crackSpokes = pow(saturate(0.5 + 0.5 * sin(angle * 10.0 + crackNoise * 5.2)), 9.0);
                    float cracks = crackSpokes * smoothstep(0.86, 0.12, r) * 0.92;

                    float burnCore = exp(-r * 4.6) * 0.82 * radialSoftFade;

                    // Cool down from white-hot core -> molten gold -> warm ember as particle alpha fades!
                    float heat = saturate(input.color.a * 1.35);
                    coreMask   = saturate((burnCore + ring1 * 0.7 + cracks * 0.8) * heat) * circleFade;
                    glowMask   = saturate(ring1 + ring2 + runeGeom + cracks + burnCore * 0.9) * circleFade;
                    accentMask = saturate(runeGeom * 0.35 * circleFade);
                }

                // Compose HDR celestial palette: White-Hot Core + Rich Sacred Gold + Subtle Prismatic Accent
                half3 goldLayer   = _GlowColor.rgb * (half)glowMask;
                half3 coreLayer   = _CoreColor.rgb * (half)(coreMask * 1.25);
                half3 accentLayer = _AccentColor.rgb * (half)(accentMask * _PrismaticStrength);

                half3 combinedRgb = (goldLayer + coreLayer + accentLayer) * input.color.rgb * (half)_GlowBoost;
                float rawAlpha = saturate(max(coreMask, max(glowMask * 0.92, accentMask * _PrismaticStrength * 0.75)) * input.color.a);

                // Jimenez Interleaved Gradient Dithering to eliminate 8-bit Mach banding in dark horror scenes
                float ign = frac(52.9829189 * frac(dot(input.positionCS.xy, float2(0.06711056, 0.00583715)))) - 0.5;
                float dither = ign * (1.5 / 255.0) * saturate(rawAlpha * 36.0);
                half finalAlpha = (half)saturate(rawAlpha + dither);

                return half4(combinedRgb, finalAlpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
