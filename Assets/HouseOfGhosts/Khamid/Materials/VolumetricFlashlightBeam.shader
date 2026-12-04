Shader "HouseOfGhosts/VolumetricFlashlightBeam"
{
    Properties
    {
        [HDR] _BeamColor ("Volumetric Beam Color (RGB + Alpha)", Color) = (1.0, 0.95, 0.84, 0.088)
        _StartRadius ("Lens Start Radius (m)", Float) = 0.024
        _EndRadius ("Cone End Radius at MeshLength (m)", Float) = 2.52
        _MeshLength ("Active Cone Mesh Length (m)", Float) = 8.0
        _MaxBeamRange ("Full Flashlight Range (m)", Float) = 8.0
        _WallStopDist ("Obstacle Stop Distance (m)", Float) = 8.0
        _FresnelPower ("Radial Edge Softness", Range(1.0, 5.0)) = 2.15
        _CoreFocus ("Center Core Focus", Range(0.0, 2.0)) = 0.90
        _MistStrength ("3D Haunted Air Mist Strength", Range(0.0, 0.8)) = 0.36
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+35"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "VolumetricBeamForward"
            Tags { "LightMode" = "UniversalForward" }

            // Render front faces of the closed convex bounding frustum (1.0x overdraw, never clipped
            // by floors when aiming diagonally) while solving exact analytical entry & exit per pixel!
            Cull Back
            ZWrite Off
            ZTest LEqual
            // Soft additive blending so volumetric light shafts brighten dark air without muddying surfaces
            Blend SrcAlpha One

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BeamColor;
                float _StartRadius;
                float _EndRadius;
                float _MeshLength;
                float _MaxBeamRange;
                float _WallStopDist;
                float _FresnelPower;
                float _CoreFocus;
                float _MistStrength;
            CBUFFER_END

            struct Attributes
            {
                // positionOS.xy = unit circle (cos theta, sin theta) for ring verts, or (0,0) for cap centers.
                // uv.y = 0 at lens .. 1 at far tip.
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 posOS      : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float Hash31(float3 p)
            {
                p = frac(p * float3(127.1, 311.7, 74.7));
                p += dot(p, p.yzx + 19.19);
                return frac((p.x + p.y) * p.z);
            }

            float ValueNoise3D(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                float3 u = f * f * (3.0 - 2.0 * f);

                float n000 = Hash31(i + float3(0, 0, 0));
                float n100 = Hash31(i + float3(1, 0, 0));
                float n010 = Hash31(i + float3(0, 1, 0));
                float n110 = Hash31(i + float3(1, 1, 0));
                float n001 = Hash31(i + float3(0, 0, 1));
                float n101 = Hash31(i + float3(1, 0, 1));
                float n011 = Hash31(i + float3(0, 1, 1));
                float n111 = Hash31(i + float3(1, 1, 1));

                float nx00 = lerp(n000, n100, u.x);
                float nx10 = lerp(n010, n110, u.x);
                float nx01 = lerp(n001, n101, u.x);
                float nx11 = lerp(n011, n111, u.x);

                float nxy0 = lerp(nx00, nx10, u.y);
                float nxy1 = lerp(nx01, nx11, u.y);

                return lerp(nxy0, nxy1, u.z);
            }

            // Evaluates true analytical volumetric light density at a single point p inside the smooth cone.
            float EvaluateConeSampleDensity(float3 p, float eyeDist, float r0, float slope, float maxRange, float wallStop, float wallFadeBand)
            {
                float rHere = max(0.002, r0 + slope * p.z);
                float radSq = dot(p.xy, p.xy) / (rHere * rHere);
                if (radSq >= 1.0)
                    return 0.0;

                // Derivative-smooth radial falloff to exact 0.0 at the cone edge + concentrated bright center shaft
                float outerFeather = pow(saturate(1.0 - radSq), _FresnelPower);
                float coreGlow = exp(-radSq * 4.2) * _CoreFocus;
                float radialDensity = outerFeather * (0.46 + coreGlow);

                // Longitudinal falloff + luminous exit glow right at the flashlight glass + soft wall feathering
                float lensFadeIn = smoothstep(0.0, 0.075, p.z);
                float lensHotCore = exp(-p.z * 3.1) * 0.90;
                float normDist = saturate(p.z / maxRange);
                float rangeFalloff = pow(1.0 - normDist, 1.55);
                float wallFeather = smoothstep(wallStop + 0.02, max(0.02, wallStop - wallFadeBand), p.z);
                float nearEyeFade = smoothstep(0.08, 0.36, eyeDist);

                return radialDensity * lensFadeIn * (rangeFalloff + lensHotCore) * wallFeather * nearEyeFade;
            }

            Varyings vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                float t = saturate(input.uv.y);
                float safeLen = max(0.05, _MeshLength);
                // Pad bounding envelope radius by 4% so the exact mathematical smooth cone fits strictly inside
                // the low-poly proxy mesh with zero clipped silhouette edges.
                float radius = lerp(_StartRadius, _EndRadius, t) * 1.04;
                float zDist = t * safeLen;

                float3 localPos = float3(input.positionOS.xy * radius, zDist);
                output.posOS = localPos;
                output.positionCS = TransformObjectToHClip(localPos);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float safeLen = max(0.05, _MeshLength);
                float r0 = max(0.004, _StartRadius);
                float r1 = max(r0 + 0.001, _EndRadius);
                float k = (r1 - r0) / safeLen;

                // Active VR stereo eye ray in cone local space (1 unit = 1 meter, zero mesh-normal dependency!).
                float3 eyeOS = TransformWorldToObject(GetCameraPositionWS());
                float3 rayVec = input.posOS - eyeOS;
                float tFront = length(rayVec);
                if (tFront <= 0.0005)
                    return half4(0, 0, 0, 0);

                float3 dirOS = rayVec / tFront;

                // 1. Intersect ray with axial frustum slab z in [0, safeLen].
                float tMin = 0.0;
                float tMax = 1e5;
                if (abs(dirOS.z) > 1e-5)
                {
                    float tz0 = (0.0 - eyeOS.z) / dirOS.z;
                    float tz1 = (safeLen - eyeOS.z) / dirOS.z;
                    tMin = max(tMin, min(tz0, tz1));
                    tMax = min(tMax, max(tz0, tz1));
                }
                else
                {
                    if (eyeOS.z < 0.0 || eyeOS.z > safeLen)
                        return half4(0, 0, 0, 0);
                }

                if (tMax <= tMin + 0.0005)
                    return half4(0, 0, 0, 0);

                // 2. Exact analytical ray intersection with smooth infinite cone: x^2 + y^2 <= (r0 + k*z)^2.
                float R0 = r0 + k * eyeOS.z;
                float Kd = k * dirOS.z;
                float A = dot(dirOS.xy, dirOS.xy) - Kd * Kd;
                float B = dot(eyeOS.xy, dirOS.xy) - R0 * Kd;
                float C = dot(eyeOS.xy, eyeOS.xy) - R0 * R0;

                float t0 = tMin;
                float t1 = tMax;

                if (A > 1e-5)
                {
                    // Transverse view (standard upward parabola): inside cone between the two roots.
                    float disc = B * B - A * C;
                    if (disc <= 0.0)
                        return half4(0, 0, 0, 0);

                    float sqrtDisc = sqrt(disc);
                    float rNear = (-B - sqrtDisc) / A;
                    float rFar  = (-B + sqrtDisc) / A;
                    t0 = max(tMin, rNear);
                    t1 = min(tMax, rFar);
                }
                else if (A < -1e-5)
                {
                    // Axial view (looking steeply along beam): downward parabola; positive frustum is convex.
                    float disc = B * B - A * C;
                    if (disc > 0.0)
                    {
                        float sqrtDisc = sqrt(disc);
                        // Since A < 0, (-B + sqrtDisc) / A is the smaller root and (-B - sqrtDisc) / A is the larger root.
                        float rLo = (-B + sqrtDisc) / A;
                        float rHi = (-B - sqrtDisc) / A;

                        if (tMin >= rHi || tMax <= rLo)
                        {
                            // Entire slab segment lies cleanly inside the cone.
                        }
                        else if (tMin < rLo)
                        {
                            t1 = min(tMax, rLo);
                        }
                        else if (tMax > rHi)
                        {
                            t0 = max(tMin, rHi);
                        }
                        else
                        {
                            return half4(0, 0, 0, 0);
                        }
                    }
                }
                else
                {
                    // Degenerate linear case (ray parallel to cone slope): 2*B*t + C <= 0.
                    if (abs(B) > 1e-5)
                    {
                        float tRoot = -C / (2.0 * B);
                        if (B > 0.0)
                            t1 = min(tMax, tRoot);
                        else
                            t0 = max(tMin, tRoot);
                    }
                    else if (C > 0.0)
                    {
                        return half4(0, 0, 0, 0);
                    }
                }

                float segLen = t1 - t0;
                if (segLen <= 0.001)
                    return half4(0, 0, 0, 0);

                // 3. Analytical 3-tap volumetric integration along the exact ray segment [t0, t1] inside the cone.
                float maxRange = max(0.5, _MaxBeamRange);
                float wallStop = max(0.08, _WallStopDist);
                float wallFadeBand = min(0.65, wallStop * 0.45);

                float tA = lerp(t0, t1, 0.22);
                float tM = lerp(t0, t1, 0.50);
                float tB = lerp(t0, t1, 0.78);

                float3 pA = eyeOS + dirOS * tA;
                float3 pM = eyeOS + dirOS * tM;
                float3 pB = eyeOS + dirOS * tB;

                float dA = EvaluateConeSampleDensity(pA, tA, r0, k, maxRange, wallStop, wallFadeBand);
                float dM = EvaluateConeSampleDensity(pM, tM, r0, k, maxRange, wallStop, wallFadeBand);
                float dB = EvaluateConeSampleDensity(pB, tB, r0, k, maxRange, wallStop, wallFadeBand);
                float avgDensity = (dA * 0.27 + dM * 0.46 + dB * 0.27);

                // True optical path thickness: fades smoothly to 0 at grazing cone silhouette with zero hard edge!
                float rMid = max(0.03, r0 + k * pM.z);
                float normalizedPath = saturate(segLen / max(0.18, rMid * 1.65));
                float pathThickness = pow(normalizedPath, 1.35);

                // 4. First-Person VR Aiming Clarity: keep center aiming axis clear so ghosts & UV traces stay razor sharp!
                float onAxis = abs(dirOS.z);
                float vrAimClarity = lerp(1.0, 0.40, smoothstep(0.76, 0.99, onAxis));

                // 5. 3D World-Space Haunted Room Air Mist (beam reveals stationary drifting air pockets as you sweep!)
                float3 midWS = TransformObjectToWorld(pM);
                float3 mistCoordA = midWS * 1.30 + float3(_Time.y * 0.042, -_Time.y * 0.060, _Time.y * 0.032);
                float3 mistCoordB = midWS * 2.75 + float3(-_Time.y * 0.068, -_Time.y * 0.038, _Time.y * 0.055);
                float mistNoise = ValueNoise3D(mistCoordA) * 0.65 + ValueNoise3D(mistCoordB) * 0.35;
                float airMist = lerp(1.0, 0.58 + 0.84 * mistNoise, _MistStrength);

                float lensHotBoost = exp(-pM.z * 2.8) * 0.55;
                float combinedDensity = avgDensity * pathThickness * vrAimClarity * airMist * 1.55;

                // 6. Jimenez Interleaved Gradient Dithering: eliminates 8-bit Mach banding on Quest 3 & dark monitors!
                float ign = frac(52.9829189 * frac(dot(input.positionCS.xy, float2(0.06711056, 0.00583715)))) - 0.5;
                float rawAlpha = combinedDensity * _BeamColor.a;
                float dither = ign * (2.0 / 255.0) * saturate(rawAlpha * 45.0);

                half finalAlpha = (half)saturate(rawAlpha + dither);
                half3 finalRgb = _BeamColor.rgb * (half)(1.10 + lensHotBoost);

                return half4(finalRgb, finalAlpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
