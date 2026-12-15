Shader "HouseOfGhosts/BodycamEcgWaveform"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _WaveColor ("Waveform Color", Color) = (0.773, 0.651, 0.459, 1.0)
        _GridColor ("Baseline Grid Color", Color) = (0.28, 0.31, 0.34, 0.28)
        _Danger01 ("Danger Intensity (0=Calm, 1=Critical)", Range(0, 1)) = 0.0
        _HeartRateHz ("Heart Rate Frequency (Hz)", Range(0.5, 4.5)) = 1.15
        _LineThickness ("Core Line Thickness", Range(0.008, 0.06)) = 0.024
        _GlowWidth ("Phosphor Glow Width", Range(0.02, 0.22)) = 0.095
        _GlowIntensity ("Phosphor Glow Intensity", Range(0.0, 2.0)) = 0.75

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
            Name "BodycamEcgWaveformPass"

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
                half4 _WaveColor;
                half4 _GridColor;
                float _Danger01;
                float _HeartRateHz;
                float _LineThickness;
                float _GlowWidth;
                float _GlowIntensity;
            CBUFFER_END

            // Realistic P-Q-R-S-T electrocardiogram wave + supernatural EMF interference spike at high danger
            float EvaluateEcgHeight(float x, float timeSec, float danger, float rateHz)
            {
                // Scroll smoothly right-to-left like a live clinical/bodycam monitor
                float cyclesAcross = lerp(2.6, 5.2, danger);
                float phase = frac(x * cyclesAcross - timeSec * rateHz * 0.48);

                float amp = lerp(0.24, 0.43, danger);

                // P-wave (gentle atrial bump)
                float pWave = 0.14 * exp(-pow((phase - 0.16) / 0.036, 2.0));
                // Q-dip (sharp negative notch before R)
                float qDip = -0.22 * exp(-pow((phase - 0.255) / 0.013, 2.0));
                // R-spike (tall crisp ventricular peak)
                float rSpike = 1.00 * exp(-pow((phase - 0.285) / 0.015, 2.0));
                // S-dip (deep sharp recoil)
                float sDip = -0.44 * exp(-pow((phase - 0.320) / 0.016, 2.0));
                // T-wave (recovery dome)
                float tWave = 0.22 * exp(-pow((phase - 0.46) / 0.052, 2.0));

                float wave = (pWave + qDip + rSpike + sDip + tWave) * amp;

                // Paranormal EMF static tremor ramps up quadratically in danger
                float emfNoise = (sin(x * 78.0 + timeSec * 29.0) * 0.55 + sin(x * 137.0 - timeSec * 41.0) * 0.45);
                wave += emfNoise * (0.095 * danger * danger);

                return 0.44 + wave;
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

                // Horizontal edge fade so waveform blends gracefully inside the OLED frame
                float edgeFade = smoothstep(0.0, 0.06, uv.x) * smoothstep(1.0, 0.94, uv.x);

                // Evaluate waveform & approximate slope so steep R-spikes maintain uniform visual stroke thickness!
                float dx = 0.004;
                float yCenter = EvaluateEcgHeight(uv.x, t, _Danger01, _HeartRateHz);
                float yLeft = EvaluateEcgHeight(uv.x - dx, t, _Danger01, _HeartRateHz);
                float yRight = EvaluateEcgHeight(uv.x + dx, t, _Danger01, _HeartRateHz);
                float slope = (yRight - yLeft) / (2.0 * dx);

                // Distance corrected for aspect ratio (~4.5:1 wide waveform strip)
                float aspectSlope = slope / 4.8;
                float perpDist = abs(uv.y - yCenter) / sqrt(1.0 + aspectSlope * aspectSlope);

                float coreLine = 1.0 - smoothstep(_LineThickness * 0.45, _LineThickness, perpDist);
                float phosphorGlow = exp(-perpDist / max(0.005, _GlowWidth)) * _GlowIntensity;

                // Subtle traveling scanner highlight sweeping across the wave
                float sweepHead = frac(t * lerp(0.32, 0.85, _Danger01));
                float sweepTrail = frac(sweepHead - uv.x);
                float phosphorBoost = 0.72 + 0.55 * exp(-sweepTrail * 3.8);

                // Subtle oscilloscope baseline & minor vertical ticks
                float baseline = (1.0 - smoothstep(0.006, 0.016, abs(uv.y - 0.44))) * 0.45;
                float vTick = (1.0 - smoothstep(0.0, 0.025, abs(frac(uv.x * 12.0) - 0.5))) * 0.25;
                half gridAlpha = (baseline + vTick) * _GridColor.a * edgeFade;

                half3 waveRgb = _WaveColor.rgb * phosphorBoost * (1.0 + coreLine * 0.55);
                half waveAlpha = saturate(coreLine + phosphorGlow * 0.55) * _WaveColor.a * edgeFade;

                half3 finalRgb = _GridColor.rgb * gridAlpha + waveRgb * waveAlpha;
                half finalAlpha = saturate(gridAlpha + waveAlpha) * IN.color.a;

                return half4(finalRgb * IN.color.rgb, finalAlpha);
            }
            ENDHLSL
        }
    }
}
