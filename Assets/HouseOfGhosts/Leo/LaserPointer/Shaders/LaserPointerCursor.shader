// Cursor of the House of Ghosts laser pointer: a dot with a ring around it, drawn on a quad that lies on the menu.
// _Hover closes the ring on things that can be pressed, _Press collapses it onto the dot, _Ripple sends a ring out.
Shader "House of Ghosts/Laser Pointer Cursor"
{
    Properties
    {
        _CoreColor ("Dot", Color) = (0.90, 1, 0.98, 1)
        _GlowColor ("Ring (alpha = glow strength)", Color) = (0.20, 0.92, 0.82, 0.9)
        _RimColor ("Dark Rim (alpha = strength)", Color) = (0.03, 0.035, 0.045, 0.62)
        _Alpha ("Opacity", Range(0, 1)) = 1
        _Hover ("Hover", Range(0, 1)) = 0
        _Press ("Press", Range(0, 1)) = 0
        _Ripple ("Ripple Progress", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+101" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }

        Pass
        {
            Name "Cursor"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off
            // Lies almost on the menu surface; never let it flicker against a screen mesh behind the menu.
            Offset -1, -1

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
                half _Hover;
                half _Press;
                half _Ripple;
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
                // r is 0 in the middle of the quad and 1 on its edge.
                float2 p = input.uv * 2.0 - 1.0;
                half r = length(p);
                half aa = max(fwidth(r), 0.0001);

                half ringRadius = lerp(lerp(0.60, 0.44, _Hover), 0.30, _Press);
                half ringWidth = lerp(lerp(0.09, 0.125, _Hover), 0.14, _Press);
                half dotRadius = lerp(lerp(0.13, 0.16, _Hover), 0.21, _Press);

                // Signed distances: negative inside the ring band and inside the dot.
                half ringDistance = abs(r - ringRadius) - ringWidth * 0.5;
                half dotDistance = r - dotRadius;
                half shape = min(ringDistance, dotDistance);

                half fill = 1.0 - smoothstep(-aa, aa, shape);
                half rim = 1.0 - smoothstep(0.065 - aa, 0.065 + aa, shape);
                half glow = exp(-max(shape, 0.0) * 9.0) * (0.22 + 0.4 * _Hover + 0.3 * _Press);
                // Faint dark disc behind everything so the cursor also reads on a white wall.
                half backing = (1.0 - smoothstep(ringRadius * 0.5, ringRadius + 0.32, r)) * 0.4;

                half isDot = step(dotDistance, ringDistance);
                half3 fillColour = lerp(_GlowColor.rgb, _CoreColor.rgb, saturate(isDot + 0.5 * _Hover + _Press));

                // Ring that spreads out once when the trigger goes down.
                half rippleRadius = lerp(ringRadius, 0.93, _Ripple);
                half rippleDistance = abs(r - rippleRadius) - 0.04 * (1.0 - _Ripple);
                half ripple = (1.0 - smoothstep(-aa, aa, rippleDistance)) * (1.0 - _Ripple) * step(0.0001, _Ripple);

                // Layers composited back to front, premultiplied.
                half alpha = saturate(max(backing, rim) * _RimColor.a);
                half3 colour = _RimColor.rgb * alpha;
                half glowAlpha = saturate(glow * _GlowColor.a);
                colour = colour * (1.0 - glowAlpha) + _GlowColor.rgb * glowAlpha;
                alpha = alpha * (1.0 - glowAlpha) + glowAlpha;
                colour = colour * (1.0 - fill) + fillColour * fill;
                alpha = alpha * (1.0 - fill) + fill;
                colour = colour * (1.0 - ripple) + _CoreColor.rgb * ripple;
                alpha = alpha * (1.0 - ripple) + ripple;

                // Nothing may touch the edge of the quad.
                half mask = (1.0 - smoothstep(0.94, 1.0, r)) * _Alpha;
                return half4(colour * mask, alpha * mask);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
