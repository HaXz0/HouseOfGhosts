// Beam of the House of Ghosts laser pointer. Drawn by a LineRenderer: uv.x runs along the beam, uv.y across it.
// Three layers: a dark rim (so it reads on bright surfaces), a warm glow and a bright core.
Shader "House of Ghosts/Laser Pointer Beam"
{
    Properties
    {
        _CoreColor ("Core", Color) = (0.90, 1, 0.98, 1)
        _GlowColor ("Glow (alpha = strength)", Color) = (0.20, 0.92, 0.82, 0.9)
        _RimColor ("Dark Rim (alpha = strength)", Color) = (0.03, 0.035, 0.045, 0.62)
        _Alpha ("Opacity", Range(0, 1)) = 1
        _CoreWidth ("Core Width", Range(0.05, 0.8)) = 0.22
        _Length ("Length (m)", Float) = 1
        _StartFade ("Start Fade (m)", Float) = 0.12
        _EndBrightness ("End Brightness", Range(0, 1)) = 0.8
        _Press ("Press", Range(0, 1)) = 0
        _Shimmer ("Shimmer", Range(0, 0.5)) = 0.12
        _Phase ("Shimmer Phase", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+100" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }

        Pass
        {
            Name "Beam"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _CoreColor;
                half4 _GlowColor;
                half4 _RimColor;
                half _Alpha;
                half _CoreWidth;
                float _Length;
                float _StartFade;
                half _EndBrightness;
                half _Press;
                half _Shimmer;
                float _Phase;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // 0 on the centre line, 1 on the edge of the ribbon.
                half d = abs(input.uv.y * 2.0 - 1.0);
                half aa = max(fwidth(d), 0.0001);
                float metres = input.uv.x * _Length;

                half coreWidth = _CoreWidth * (1.0 + 0.6 * _Press);
                half core = 1.0 - smoothstep(coreWidth - aa, coreWidth + aa, d);
                half glow = saturate(1.0 - d);
                glow *= glow;
                half rim = 1.0 - smoothstep(0.4, 1.0, d);

                // A slow light that travels from the hand to the target.
                half shimmer = 1.0 + _Shimmer * sin(metres * 7.0 - _Phase);
                half glowAlpha = saturate(_GlowColor.a * glow * shimmer * (1.0 + 0.5 * _Press));

                // Layers composited back to front, premultiplied.
                half alpha = _RimColor.a * rim;
                half3 colour = _RimColor.rgb * alpha;
                colour = colour * (1.0 - glowAlpha) + _GlowColor.rgb * glowAlpha;
                alpha = alpha * (1.0 - glowAlpha) + glowAlpha;
                colour = colour * (1.0 - core) + _CoreColor.rgb * core;
                alpha = alpha * (1.0 - core) + core;

                // Soft start at the hand, a little dimmer where it meets the cursor.
                half fade = smoothstep(0.0, max(_StartFade, 0.0001), metres);
                fade *= lerp(1.0, _EndBrightness, input.uv.x * input.uv.x);
                fade *= _Alpha;
                return half4(colour * fade, alpha * fade);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
