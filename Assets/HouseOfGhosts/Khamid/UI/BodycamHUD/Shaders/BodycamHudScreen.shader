Shader "HouseOfGhosts/BodycamHudScreen"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _BaseColor ("OLED Backdrop Color", Color) = (0.055, 0.072, 0.088, 0.94)
        _CalmBorderColor ("Calm Hairline Border Color", Color) = (0.773, 0.651, 0.459, 0.72)
        _AlertBorderColor ("Alert Glow Border Color", Color) = (0.902, 0.180, 0.239, 1.0)
        _AlertStrength ("Alert Strength (0=Calm, 1=Critical)", Range(0, 1)) = 0.0
        _ScanlineDensity ("Scanline Density", Range(20, 260)) = 115.0
        _ScanlineStrength ("Scanline Strength", Range(0, 0.35)) = 0.09
        _ScanlineSpeed ("Scanline Scroll Speed", Range(0, 4)) = 0.55
        _GridStrength ("Micro Grid Strength", Range(0, 0.15)) = 0.03
        _VignetteStrength ("Edge Vignette Strength", Range(0, 0.8)) = 0.36
        _BorderThickness ("Inner Hairline Thickness", Range(0.002, 0.03)) = 0.008
        _AspectRatio ("Rect Aspect (Width / Height)", Range(0.5, 6.0)) = 1.48
        _GlitchStrength ("Critical Static Glitch", Range(0, 1)) = 0.0

        // Standard UGUI Stencil properties
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
            "RenderPipeline" = "UniversalPipeline"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "BodycamHudScreenPass"

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color;
                half4 _BaseColor;
                half4 _CalmBorderColor;
                half4 _AlertBorderColor;
                float _AlertStrength;
                float _ScanlineDensity;
                float _ScanlineStrength;
                float _ScanlineSpeed;
                float _GridStrength;
                float _VignetteStrength;
                float _BorderThickness;
                float _AspectRatio;
                float _GlitchStrength;
            CBUFFER_END

            float Hash12(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = TRANSFORM_TEX(IN.uv, _MainTex);
                OUT.color = IN.color * _Color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);

                float2 uv = IN.uv;
                float t = _Time.y;

                // Subtle CRT static tear only during critical danger / Round 6
                float glitchBand = step(0.92, Hash12(float2(floor(uv.y * 28.0), floor(t * 14.0))));
                float glitchOffset = (Hash12(float2(floor(t * 22.0), floor(uv.y * 19.0))) - 0.5) * 0.014 * _GlitchStrength * glitchBand;
                float2 sampleUv = saturate(uv + float2(glitchOffset, 0.0));

                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, sampleUv);

                // Aspect-corrected signed distance to rounded screen border
                float2 centered = (uv - 0.5) * float2(_AspectRatio, 1.0);
                float2 halfExtents = float2(_AspectRatio * 0.5, 0.5);
                float cornerR = 0.055;
                float2 q = abs(centered) - (halfExtents - cornerR);
                float sdf = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - cornerR;

                // Smooth outer mask
                float outerMask = smoothstep(0.004, -0.004, sdf);
                if (outerMask <= 0.001)
                    discard;

                // Deep OLED backdrop with slight central phosphor warmth and outer corner darkening
                float radialDist = length((uv - 0.5) * float2(1.25, 1.1));
                float vignette = 1.0 - saturate(radialDist * radialDist * _VignetteStrength);
                half3 col = _BaseColor.rgb * vignette;

                // Subtle technical micro-grid
                float2 gridUv = uv * float2(24.0 * _AspectRatio, 24.0);
                float2 gridLines = abs(frac(gridUv - 0.5) - 0.5);
                float gridMask = 1.0 - smoothstep(0.0, 0.045, min(gridLines.x, gridLines.y));
                col += lerp(_CalmBorderColor.rgb, _AlertBorderColor.rgb, _AlertStrength) * (gridMask * _GridStrength);

                // Subtle CRT scanlines
                float scanWave = 0.5 + 0.5 * sin(uv.y * _ScanlineDensity * 6.283185 + t * _ScanlineSpeed * 6.283185);
                col *= (1.0 - _ScanlineStrength * (1.0 - scanWave));

                // Occasional faint static grain when in critical danger
                if (_GlitchStrength > 0.01)
                {
                    float grain = (Hash12(floor(uv * float2(160.0, 110.0)) + floor(t * 24.0)) - 0.5);
                    col += _AlertBorderColor.rgb * (grain * 0.08 * _GlitchStrength + glitchBand * 0.07 * _GlitchStrength);
                }

                // Crisp recessed inner hairline frame (inset slightly from outer edge)
                float insetDist = abs(sdf + 0.022);
                float hairline = 1.0 - smoothstep(_BorderThickness * 0.45, _BorderThickness, insetDist);
                float alertPulse = 0.72 + 0.28 * sin(t * lerp(2.5, 9.5, _AlertStrength));
                half3 borderCol = lerp(_CalmBorderColor.rgb, _AlertBorderColor.rgb * (1.15 * alertPulse), _AlertStrength);
                float borderAlpha = lerp(_CalmBorderColor.a, _AlertBorderColor.a, _AlertStrength);
                col = lerp(col, borderCol, hairline * borderAlpha);

                // Soft inward crimson / gold LED bezel bleed when alert rises
                float edgeBleed = exp(sdf * 10.5) * outerMask;
                col += _CalmBorderColor.rgb * (edgeBleed * 0.08 * (1.0 - _AlertStrength));
                col += _AlertBorderColor.rgb * (edgeBleed * 0.42 * _AlertStrength * alertPulse);

                half finalAlpha = _BaseColor.a * outerMask * tex.a * IN.color.a;
                return half4(col * IN.color.rgb, finalAlpha);
            }
            ENDHLSL
        }
    }
}
