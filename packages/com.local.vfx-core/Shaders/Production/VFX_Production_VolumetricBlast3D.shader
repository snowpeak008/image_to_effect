Shader "VFXCore/Production Volumetric Blast 3D"
{
    Properties
    {
        [Header(Noise Volume and Turbulence)]
        [NoScaleOffset] _NoiseVolume ("Periodic 3D Gradient Noise Volume", 3D) = "gray" {}
        _UseNoiseVolume ("Use 3D Noise Volume Texture", Range(0.0, 1.0)) = 0.0
        _NoiseScale ("Turbulence World Frequency", Range(0.25, 8.0)) = 1.85
        _NoiseScroll ("Deterministic Noise Scroll XYZ", Vector) = (0.0, 0.0, 0.0, 0.0)
        _SimTime ("Deterministic Simulation Time", Float) = 0.0
        _Displacement ("Billowy SDF Displacement", Range(0.0, 1.0)) = 0.28
        _BillowSharpness ("Cauliflower Ridge Sharpness", Range(0.5, 2.5)) = 1.15

        [Header(Multi Lobe Smooth Union SDF)]
        _BoundsHalfExtent ("Mesh Local Half Extent", Range(0.1, 2.0)) = 0.5
        _Lobe0 ("Main Core Lobe XYZ Center W Radius", Vector) = (0.01, -0.10, 0.00, 0.36)
        _Lobe1 ("Left Shoulder Lobe XYZ Center W Radius", Vector) = (-0.27, -0.14, -0.09, 0.26)
        _Lobe2 ("Right Shoulder Lobe XYZ Center W Radius", Vector) = (0.25, -0.06, 0.11, 0.25)
        _Lobe3 ("Ground Skirt Lobe XYZ Center W Radius", Vector) = (0.05, -0.38, -0.22, 0.25)
        _Lobe4 ("Upper Crown Lobe XYZ Center W Radius", Vector) = (-0.07, 0.14, 0.06, 0.25)
        _SmoothUnionK ("Smooth Union Blend Radius", Range(0.01, 0.8)) = 0.24
        _CoreShrink ("Outer Shell Erosion Shrink", Range(-0.2, 0.8)) = 0.0
        _CoreHollow ("Inner Core Hollow Radius", Range(0.0, 1.2)) = 0.0
        _EdgeSoftness ("Volume Shell Softness", Range(0.05, 5.0)) = 0.22
        _DensityScale ("Optical Density Extinction", Range(0.5, 24.0)) = 8.5
        _SmokeDecompress ("Smoke Expansion Decompression", Range(0.0, 1.0)) = 0.0

        [Header(Coupled Volumetric Fire Field)]
        _FireFieldEnable ("Enable Coupled Fire Field", Range(0.0, 1.0)) = 0.0
        _FireCoreCenter ("Fire Core Center XYZ", Vector) = (0.0, -0.30, 0.0, 0.0)
        _FireCoreRadius ("Fire Core Normalized Radius", Range(0.0, 1.2)) = 0.50
        _FireShapeAniso ("Fire Aniso XYZ and Erosion W", Vector) = (1.05, 0.92, 1.05, 0.35)
        _FireShellSoftness ("Fire Shell Edge Softness", Range(0.02, 0.8)) = 0.18
        _FireDominance ("Fire Field Thermal Dominance", Range(0.0, 1.5)) = 1.0

        [Header(Blackbody Six Stop Thermal Ramp)]
        _ThermalLow ("Thermal Ramp Low Threshold", Range(-0.5, 1.0)) = 0.05
        _ThermalHigh ("Thermal Ramp High Threshold", Range(0.1, 2.0)) = 0.95
        _ThermalScale ("Turbulence Thermal Scale", Range(0.1, 3.0)) = 1.18
        _ThermalBias ("Thermal Cooling Bias", Range(-1.0, 2.0)) = 0.06
        _CoreThermalWeight ("Radial Core Cooling Weight", Range(0.0, 1.5)) = 0.24
        _FireIntensity ("Master Fire Intensity", Range(0.0, 2.0)) = 1.0
        _FireEmissionBoost ("HDR Fire Emission Boost", Range(0.0, 14.0)) = 4.0
        _ColorCoreHot ("Stop 0 White Hot Core", Color) = (1.000, 0.980, 0.914, 1.0)
        _ColorGold ("Stop 1 Incandescent Gold", Color) = (0.890, 0.749, 0.365, 1.0)
        _ColorOrange ("Stop 2 Molten Orange Red", Color) = (0.875, 0.247, 0.098, 1.0)
        _ColorEmber ("Stop 3 Charred Brown Ember", Color) = (0.318, 0.188, 0.000, 1.0)
        _ColorSoot ("Stop 4 Dense Volcanic Soot", Color) = (0.071, 0.047, 0.043, 1.0)
        _ColorRimAsh ("Stop 5 Outer Charcoal Contour", Color) = (0.212, 0.192, 0.192, 1.0)

        [Header(Volumetric Lighting and Self Shadow)]
        [Toggle(_SELF_SHADOW)] _SelfShadow ("Enable Beer Lambert Self Shadow", Float) = 1
        _MainLightIntensity ("Main Directional Light Intensity", Range(0.0, 4.0)) = 1.45
        _StudioFallbackColor ("Darkroom Fallback Light Color", Color) = (0.95, 0.90, 0.84, 1.0)
        _ShadowStrength ("Self Shadow Extinction Strength", Range(0.0, 8.0)) = 2.85
        _ShadowStepLength ("Self Shadow March Span", Range(0.1, 1.5)) = 0.55
        _PhaseAnisotropy ("Forward Scatter Anisotropy", Range(-0.5, 0.85)) = 0.42
        _AmbientTopColor ("Sky Hemisphere Ambient Color", Color) = (0.26, 0.32, 0.42, 1.0)
        _AmbientBottomColor ("Ground Hemisphere Bounce Color", Color) = (0.14, 0.11, 0.09, 1.0)
        _MoonRimColor ("Dusk Moonlight Crest Rim Color", Color) = (0.34, 0.46, 0.72, 1.0)
        _MoonRimIntensity ("Dusk Moonlight Crest Rim Intensity", Range(0.0, 2.0)) = 0.28
        _CraterBounceBoost ("Crater Ground Warm Bounce Boost", Range(0.0, 2.5)) = 0.32

        [Header(Internal Core Radiative Scatter)]
        [HDR] _InnerGlowColor ("Internal Core Radiance Color", Color) = (2.6, 0.72, 0.14, 1.0)
        _InnerGlowIntensity ("Internal Core Radiance Intensity", Range(0.0, 5.0)) = 1.6
        _InnerGlowFalloff ("Internal Core Falloff Rate", Range(0.5, 8.0)) = 2.35

        [Header(Raymarching Depth Contact and Envelope)]
        _MaxSteps ("Maximum Raymarch Steps", Range(16, 96)) = 52
        [Toggle(_DEPTH_CLIP)] _DepthClip ("Enable Scene Depth Clip", Float) = 1
        _ContactSoftness ("Scene Contact Softness Meters", Range(0.02, 3.0)) = 0.45
        _Opacity ("Master Volume Opacity Envelope", Range(0.0, 1.0)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "PreviewType" = "Sphere"
        }

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend One OneMinusSrcAlpha
            Cull Front
            ZWrite Off
            ZTest Always

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #pragma shader_feature_local _DEPTH_CLIP
            #pragma shader_feature_local _SELF_SHADOW

            #ifdef _DEPTH_CLIP
                #define VFX_USE_DEPTH_TEXTURE
            #endif

            #include "../VFXCommon.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE3D(_NoiseVolume);
            SAMPLER(sampler_NoiseVolume);

            CBUFFER_START(UnityPerMaterial)
                float _UseNoiseVolume;
                float _NoiseScale;
                float4 _NoiseScroll;
                float _SimTime;
                float _Displacement;
                float _BillowSharpness;

                float _BoundsHalfExtent;
                float4 _Lobe0;
                float4 _Lobe1;
                float4 _Lobe2;
                float4 _Lobe3;
                float4 _Lobe4;
                float _SmoothUnionK;
                float _CoreShrink;
                float _CoreHollow;
                float _EdgeSoftness;
                float _DensityScale;
                float _SmokeDecompress;

                float _FireFieldEnable;
                float4 _FireCoreCenter;
                float _FireCoreRadius;
                float4 _FireShapeAniso;
                float _FireShellSoftness;
                float _FireDominance;

                float _ThermalLow;
                float _ThermalHigh;
                float _ThermalScale;
                float _ThermalBias;
                float _CoreThermalWeight;
                half _FireIntensity;
                half _FireEmissionBoost;
                half4 _ColorCoreHot;
                half4 _ColorGold;
                half4 _ColorOrange;
                half4 _ColorEmber;
                half4 _ColorSoot;
                half4 _ColorRimAsh;

                float _SelfShadow;
                half _MainLightIntensity;
                half4 _StudioFallbackColor;
                float _ShadowStrength;
                float _ShadowStepLength;
                float _PhaseAnisotropy;
                half4 _AmbientTopColor;
                half4 _AmbientBottomColor;
                half4 _MoonRimColor;
                half _MoonRimIntensity;
                float _CraterBounceBoost;

                half4 _InnerGlowColor;
                half _InnerGlowIntensity;
                float _InnerGlowFalloff;

                float _MaxSteps;
                float _DepthClip;
                float _ContactSoftness;
                half _Opacity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float fogFactor   : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // Safe power wrapper preventing negative-base NaNs and FXC X3571 warnings.
            float BlastSafePow(float baseVal, float exponent)
            {
                return pow(max(baseVal, 1e-5), max(exponent, 1e-4));
            }

            // Deterministic per-pixel Interleaved Gradient Noise to remove raymarch slicing bands.
            float BlastIGN(float2 pixelPos)
            {
                float3 magic = float3(0.06711056, 0.00583715, 52.9829189);
                return frac(magic.z * frac(dot(pixelPos, magic.xy)));
            }

            // Fast procedural 3D hash value noise fallback (used when no 3D noise texture is bound).
            float BlastHash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float BlastProceduralNoise3D(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                float3 u = f * f * (3.0 - 2.0 * f);

                float n000 = BlastHash31(i + float3(0.0, 0.0, 0.0));
                float n100 = BlastHash31(i + float3(1.0, 0.0, 0.0));
                float n010 = BlastHash31(i + float3(0.0, 1.0, 0.0));
                float n110 = BlastHash31(i + float3(1.0, 1.0, 0.0));
                float n001 = BlastHash31(i + float3(0.0, 0.0, 1.0));
                float n101 = BlastHash31(i + float3(1.0, 0.0, 1.0));
                float n011 = BlastHash31(i + float3(0.0, 1.0, 1.0));
                float n111 = BlastHash31(i + float3(1.0, 1.0, 1.0));

                float nx00 = lerp(n000, n100, u.x);
                float nx10 = lerp(n010, n110, u.x);
                float nx01 = lerp(n001, n101, u.x);
                float nx11 = lerp(n011, n111, u.x);

                float nxy0 = lerp(nx00, nx10, u.y);
                float nxy1 = lerp(nx01, nx11, u.y);

                return lerp(nxy0, nxy1, u.z);
            }

            // Subtle divergence-free-like 3D curl warp breaks axis-aligned noise planes (v7 legacy path).
            float3 EvalBlastCurlOffset(float3 q)
            {
                float timeRate = (_FireFieldEnable > 0.5) ? 1.45 : 0.65;
                float amp = (_FireFieldEnable > 0.5) ? 0.15 : 0.13;
                return float3(
                    sin(q.y * 2.30 + q.z * 1.70 + _SimTime * timeRate),
                    sin(q.z * 2.10 - q.x * 1.90 + _SimTime * (timeRate * 0.88)),
                    sin(q.x * 2.50 + q.y * 1.60 - _SimTime * (timeRate * 0.94))
                ) * amp;
            }

            // V8 orthogonal 3D Domain Warping from periodic 3D noise volume:
            // Completely eliminates 45-degree diagonal sine-wave banding & SW->NE shearing while sculpting
            // plump, multi-directional volcanic cauliflower domes with subtle vertical convective buoyancy.
            float3 EvalV8DomainWarp(float3 q)
            {
                if (_UseNoiseVolume > 0.5)
                {
                    float3 uvwA = q * 0.25 + float3(0.13, -_SimTime * 0.24, 0.37);
                    float3 uvwB = q.yzx * 0.31 + float3(0.61, 0.19 - _SimTime * 0.19, 0.07);
                    float4 nWarpA = SAMPLE_TEXTURE3D_LOD(_NoiseVolume, sampler_NoiseVolume, uvwA, 0.0);
                    float4 nWarpB = SAMPLE_TEXTURE3D_LOD(_NoiseVolume, sampler_NoiseVolume, uvwB, 0.0);
                    float3 warp = (nWarpA.rgb - 0.5) * 0.28 + (nWarpB.gbr - 0.5) * 0.11;
                    // Vertical convective dominance breaks any residual single-axis diagonal drift
                    warp.y *= 1.18;
                    return warp;
                }
                return EvalBlastCurlOffset(q);
            }

            // Singularity-free V8 outward blast expansion advection (isotropic radial dilation around core):
            // Preserves crisp 3D cauliflower silhouettes with zero spherical pinch/streaking while rolling outward!
            // Strictly no-op when _FireFieldEnable <= 0.5 so v7 stays 100% bit-identical.
            float3 ApplyV8BlastAdvection(float3 p)
            {
                if (_FireFieldEnable > 0.5)
                {
                    float3 core = _FireCoreCenter.xyz;
                    float dilate = 1.0 + 0.36 * (1.0 - exp(-_SimTime * 3.2)) + _SimTime * 0.10;
                    return core + (p - core) / dilate;
                }
                return p;
            }

            // Samples seamless 32^3 or 64^3 Texture3D as true billow domes (high = plump cauliflower dome, low = sharp recessed fissure).
            // Critically avoids folding Worley around 0.5 (which caused dark spot artifacts) by combining folded Perlin with pure Worley domes!
            float SampleBillowOctave3D(float3 uvw)
            {
                if (_UseNoiseVolume > 0.5)
                {
                    float4 texSample = SAMPLE_TEXTURE3D_LOD(_NoiseVolume, sampler_NoiseVolume, uvw * 0.44, 0.0);
                    float perlinBillow = saturate(abs((texSample.r - 0.5) * 2.5));
                    // texSample.a is inverted Worley: 1.0 at plump dome centers, 0.0 at sharp interconnected cracks!
                    float worleyDome = saturate(texSample.a * 1.12);
                    // Fine ridge modulation from G + B channels adds micro cauliflower crispness on 64^3 volumes
                    float microRidge = saturate(abs((texSample.g - 0.5) * 2.2));
                    float fineGrain = saturate(abs((texSample.b - 0.5) * 2.0));
                    if (_FireFieldEnable > 0.5)
                    {
                        return saturate(lerp(perlinBillow, worleyDome, 0.57) * 0.85 + microRidge * 0.13 + fineGrain * 0.02);
                    }
                    return saturate(lerp(perlinBillow, worleyDome, 0.44) * 0.82 + microRidge * 0.13 + fineGrain * 0.05);
                }
                else
                {
                    float n = BlastProceduralNoise3D(uvw * 1.35);
                    return saturate(abs((n - 0.5) * 2.5));
                }
            }

            // Fast 2-channel billow probe for lightweight self-shadow marching and 3D volumetric normal gradient.
            float SampleShadowBillowFBM2(float3 p)
            {
                float3 q = ApplyV8BlastAdvection(p) * _NoiseScale - _NoiseScroll.xyz;
                q += (_FireFieldEnable > 0.5) ? EvalV8DomainWarp(q) : EvalBlastCurlOffset(q);
                float b0 = 0.5;
                float b1 = 0.5;
                if (_UseNoiseVolume > 0.5)
                {
                    float4 s0 = SAMPLE_TEXTURE3D_LOD(_NoiseVolume, sampler_NoiseVolume, q * 0.44, 0.0);
                    float p0 = saturate(abs((s0.r - 0.5) * 2.5));
                    float worleyW = (_FireFieldEnable > 0.5) ? 0.57 : 0.44;
                    b0 = lerp(p0, saturate(s0.a * 1.12), worleyW);
                    b1 = saturate(abs((s0.g - 0.5) * 2.4));
                }
                else
                {
                    b0 = saturate(abs((BlastProceduralNoise3D(q * 1.35) - 0.5) * 2.5));
                    b1 = saturate(abs((BlastProceduralNoise3D(q * 2.8 + float3(17.3, 9.1, 5.7)) - 0.5) * 2.4));
                }

                float raw = saturate((b0 + b1 * 0.54) / 1.54);
                return smoothstep(0.22, 0.80, raw);
            }

            // 5-octave multi-scale cauliflower billow turbulence (lacunarity = 2.07, gain = 0.54).
            // Produces crisp bulbous volcanic soot domes (high value) separated by sharp interconnected glowing fissures (low value).
            float FBM5_Billowy(float3 p)
            {
                static const float3x3 OctaveRot = float3x3(
                     0.80,  0.60,  0.00,
                    -0.48,  0.64,  0.60,
                     0.36, -0.48,  0.80
                );

                float3 q = ApplyV8BlastAdvection(p) * _NoiseScale - _NoiseScroll.xyz;
                q += (_FireFieldEnable > 0.5) ? EvalV8DomainWarp(q) : EvalBlastCurlOffset(q);
                float sum = 0.0;
                float amp = 1.0;
                float norm = 0.0;
                float octRollRate = (_FireFieldEnable > 0.5) ? 1.15 : 0.42;

                [unroll]
                for (int oct = 0; oct < 5; oct++)
                {
                    float billow = SampleBillowOctave3D(q);
                    sum += billow * amp;
                    norm += amp;
                    // Differential octave convective roll creates rich living 3D boiling without lateral wind drift
                    if (_FireFieldEnable > 0.5)
                    {
                        // Alternate axis-permuted rotation per octave to eliminate any repeated diagonal shear planes
                        float3 qRot = mul(OctaveRot, q);
                        q = ((oct & 1) == 0 ? qRot.yzx : qRot.zxy) * 2.07 + float3(13.1, 7.7 - _SimTime * octRollRate, 19.3);
                        amp *= 0.48;
                    }
                    else
                    {
                        q = mul(OctaveRot, q) * 2.07 + float3(13.1, 7.7 - _SimTime * octRollRate, 19.3);
                        amp *= 0.54;
                    }
                }

                float rawTurb = saturate(sum / max(norm, 1e-4));
                float contrastTurb = smoothstep(0.24, 0.78, rawTurb);
                return saturate(BlastSafePow(contrastTurb, _BillowSharpness));
            }

            // Polynomial C1 smooth minimum for organic multi-lobe volumetric union.
            float SmoothMinPoly(float a, float b, float k)
            {
                float safeK = max(k, 1e-4);
                float h = saturate(0.5 + 0.5 * (b - a) / safeK);
                return lerp(b, a, h) - safeK * h * (1.0 - h);
            }

            // Evaluates the 5-lobe asymmetric volumetric blast SDF in normalized volume space [-1, 1]^3.
            float EvalMultiLobeSDF(float3 p, out float coreDist)
            {
                float safeCoreR = max(_Lobe0.w, 0.05);
                float3 coreDelta = p - _Lobe0.xyz;
                coreDist = length(coreDelta) / safeCoreR;

                float d = (_Lobe0.w > 1e-4) ? (length(coreDelta) - _Lobe0.w) : 4.0;

                if (_Lobe1.w > 1e-4)
                {
                    float d1 = length(p - _Lobe1.xyz) - _Lobe1.w;
                    d = SmoothMinPoly(d, d1, _SmoothUnionK);
                }

                if (_Lobe2.w > 1e-4)
                {
                    float d2 = length(p - _Lobe2.xyz) - _Lobe2.w;
                    d = SmoothMinPoly(d, d2, _SmoothUnionK);
                }

                if (_Lobe3.w > 1e-4)
                {
                    float d3 = length(p - _Lobe3.xyz) - _Lobe3.w;
                    d = SmoothMinPoly(d, d3, _SmoothUnionK);
                }

                if (_Lobe4.w > 1e-4)
                {
                    float d4 = length(p - _Lobe4.xyz) - _Lobe4.w;
                    d = SmoothMinPoly(d, d4, _SmoothUnionK);
                }

                return d;
            }

            // Computes effective displacement attenuated near AABB walls to eliminate detached floating outer specks.
            float EvalEffectiveDisplacement(float3 p, float baseSdf, float turb, out float coherentTurb)
            {
                float3 absP = abs(p);
                float boxEdgeDist = saturate(1.0 - max(max(absP.x, absP.y), absP.z));
                float edgeDispAtten = smoothstep(0.02, 0.24, boxEdgeDist);
                float outerSmooth = smoothstep(0.14, 0.34, baseSdf) * 0.42;
                coherentTurb = lerp(turb, smoothstep(0.18, 0.86, turb), outerSmooth);
                return _Displacement * lerp(0.32, 1.0, edgeDispAtten);
            }

            // Computes volume density from displaced multi-lobe SDF plus turbulent inside-out late hollowing & smoke decompression.
            float EvalVolumeDensity(float3 p, float turb, out float coreDist)
            {
                coreDist = 1.0;
                float baseSdf = EvalMultiLobeSDF(p, coreDist);
                float coherentTurb = turb;
                float effDisp = EvalEffectiveDisplacement(p, baseSdf, turb, coherentTurb);
                float displacedSdf = baseSdf + _CoreShrink - coherentTurb * effDisp;

                // Late dissipation: carve turbulent cavities inside-out through low-turb valleys first,
                // smoothing high-freq peaks gently as hollowing deepens so ribbons feather gracefully without tiny speck dots!
                if (_CoreHollow > 0.001)
                {
                    float3 hCenter = _Lobe0.xyz + float3(0.0, -0.05, 0.0);
                    float distFromCore = length((p - hCenter) * float3(0.95, 0.88, 0.95));
                    float hollowTurb = lerp(coherentTurb, smoothstep(0.15, 0.85, coherentTurb), 0.35);
                    float hollowSdf = (_CoreHollow - distFromCore) + (0.56 - hollowTurb) * (effDisp * 1.05);
                    displacedSdf = max(displacedSdf, hollowSdf);
                }

                float decompress = saturate(_SmokeDecompress);
                float softWidth = max(_EdgeSoftness * (0.12 + decompress * 0.08), 0.010);
                float rawDensity = saturate(-displacedSdf / softWidth);
                // Smooth shoulder curve keeps pressurized cauliflower blast walls crisp while feathering smoothly late.
                float density = rawDensity * rawDensity * (3.0 - 2.0 * rawDensity);

                if (decompress > 0.001)
                {
                    // Mass-conserving smoke decompression + vortex filament breakup during outward expansion
                    float wispMask = smoothstep(0.10 * decompress, 0.48 + 0.22 * decompress, coherentTurb);
                    float valleyThin = lerp(1.0, lerp(0.46, 1.0, wispMask), decompress);
                    float outerFeather = 1.0 - smoothstep(0.68, 1.42, coreDist) * (decompress * 0.24);
                    density *= saturate(valleyThin * outerFeather);
                }

                return density;
            }

            // Lightweight signed density probe used by 4-step Beer-Lambert self-shadowing and 3D gradient normal.
            float EvalShadowDensity(float3 p)
            {
                float unusedCoreDist = 1.0;
                float baseSdf = EvalMultiLobeSDF(p, unusedCoreDist);
                if (baseSdf > _Displacement + 0.10)
                {
                    return 0.0;
                }

                float turb = SampleShadowBillowFBM2(p);
                float coherentTurb = turb;
                float effDisp = EvalEffectiveDisplacement(p, baseSdf, turb, coherentTurb);
                float displacedSdf = baseSdf + _CoreShrink - coherentTurb * effDisp;

                if (_CoreHollow > 0.001)
                {
                    float3 hCenter = _Lobe0.xyz + float3(0.0, -0.05, 0.0);
                    float distFromCore = length((p - hCenter) * float3(0.95, 0.88, 0.95));
                    float hollowTurb = lerp(coherentTurb, smoothstep(0.15, 0.85, coherentTurb), 0.35);
                    float hollowSdf = (_CoreHollow - distFromCore) + (0.56 - hollowTurb) * (effDisp * 1.05);
                    displacedSdf = max(displacedSdf, hollowSdf);
                }

                float decompress = saturate(_SmokeDecompress);
                float softWidth = max(_EdgeSoftness * (0.15 + decompress * 0.14), 0.016);
                float dens = saturate(-displacedSdf / softWidth);
                return dens * (1.0 - decompress * 0.35);
            }

            // Estimates local outward 3D volumetric cauliflower normal via 3-axis finite difference.
            float3 EvalVolumeNormal(float3 p, float centerDensity)
            {
                const float eps = 0.044;
                float dx = EvalShadowDensity(p + float3(eps, 0.0, 0.0)) - centerDensity;
                float dy = EvalShadowDensity(p + float3(0.0, eps, 0.0)) - centerDensity;
                float dz = EvalShadowDensity(p + float3(0.0, 0.0, eps)) - centerDensity;
                // Outward normal points from higher density toward lower density (-grad)
                float3 grad = -float3(dx, dy, dz);
                float lenSq = dot(grad, grad);
                if (lenSq < 1e-6)
                {
                    return SafeNormalize(p - _Lobe0.xyz + float3(0.0, 0.05, 0.0));
                }
                return grad * rsqrt(lenSq);
            }

            // 6-stop high-contrast blackbody-to-volcanic-soot ramp (zero pink transition via #513000 ember bridge).
            // rampT = 0.00..0.14 White Hot -> 0.40 Gold -> 0.52 Orange Red -> 0.73 Charred Ember -> 0.86 Pitch Black Soot -> 1.00 Charcoal Rim
            half3 EvaluateBlackbodyRamp(float rampT)
            {
                float t = saturate(rampT);
                half3 col = _ColorCoreHot.rgb;

                if (t < 0.14)
                {
                    col = _ColorCoreHot.rgb;
                }
                else if (t < 0.40)
                {
                    float u = (t - 0.14) / 0.26;
                    col = lerp(_ColorCoreHot.rgb, _ColorGold.rgb, (half)u);
                }
                else if (t < 0.52)
                {
                    float u = (t - 0.40) / 0.12;
                    col = lerp(_ColorGold.rgb, _ColorOrange.rgb, (half)u);
                }
                else if (t < 0.73)
                {
                    float u = (t - 0.52) / 0.21;
                    col = lerp(_ColorOrange.rgb, _ColorEmber.rgb, (half)u);
                }
                else if (t < 0.86)
                {
                    float u = (t - 0.73) / 0.13;
                    col = lerp(_ColorEmber.rgb, _ColorSoot.rgb, (half)u);
                }
                else
                {
                    float u = (t - 0.86) / 0.14;
                    col = lerp(_ColorSoot.rgb, _ColorRimAsh.rgb, (half)u);
                }

                return col;
            }

            // Henyey-Greenstein scattering phase function (normalized around isotropic 1.0 baseline).
            float EvalPhaseHG(float cosTheta, float g)
            {
                float g2 = g * g;
                float denom = max(1.0 + g2 - 2.0 * g * cosTheta, 1e-3);
                return (1.0 - g2) / BlastSafePow(denom, 1.5);
            }

            Varyings vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                if (_Opacity <= (half)1e-4)
                {
                    return half4(0.0, 0.0, 0.0, 0.0);
                }

                // 1. Construct camera ray in world space (supports both Perspective & Orthographic cameras).
                float3 camPosWS = GetCameraPositionWS();
                float3 camForwardWS = SafeNormalize(-UNITY_MATRIX_V[2].xyz);

                float3 perspVecWS = input.positionWS - camPosWS;
                float perspLenWS = max(length(perspVecWS), 1e-5);
                float3 perspDirWS = perspVecWS / perspLenWS;

                float orthoProj = dot(perspVecWS, camForwardWS);
                float3 orthoOriginWS = input.positionWS - camForwardWS * orthoProj;

                float isOrtho = unity_OrthoParams.w;
                float3 rayOriginWS = lerp(camPosWS, orthoOriginWS, isOrtho);
                float3 rayDirWS = SafeNormalize(lerp(perspDirWS, camForwardWS, isOrtho));

                // 2. Transform ray to normalized volume space [-1, 1]^3 while keeping t parameterized in World Meters!
                float halfExtent = max(_BoundsHalfExtent, 0.01);
                float4x4 worldToObj = GetWorldToObjectMatrix();
                float3 ro = mul(worldToObj, float4(rayOriginWS, 1.0)).xyz / halfExtent;
                float3 rdVolPerMeter = mul((float3x3)worldToObj, rayDirWS) / halfExtent;

                // Branchless sign-preserving safe reciprocal for analytic AABB ray intersection.
                float3 rdSign = step(0.0, rdVolPerMeter) * 2.0 - 1.0;
                float3 safeRd = (abs(rdVolPerMeter) < 1e-6) ? (rdSign * 1e-6) : rdVolPerMeter;
                float3 invRd = 1.0 / safeRd;

                float3 tMinAxis = (-1.0 - ro) * invRd;
                float3 tMaxAxis = ( 1.0 - ro) * invRd;
                float3 t0 = min(tMinAxis, tMaxAxis);
                float3 t1 = max(tMinAxis, tMaxAxis);

                float tBoxMin = max(max(t0.x, t0.y), t0.z);
                float tBoxMax = min(min(t1.x, t1.y), t1.z);

                float tNear = max(0.0, tBoxMin);
                float tFar = tBoxMax;

                // 3. URP Scene Depth Clipping + Soft Terrain/Pillar Contact Distance
                float tScene = 1e6;
                #ifdef _DEPTH_CLIP
                {
                    float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS.xy);
                    float sceneEyeDepth = VFXSampleSceneEyeDepth(screenUV);
                    float cosRay = max(dot(rayDirWS, camForwardWS), 1e-4);
                    tScene = lerp(sceneEyeDepth / cosRay, sceneEyeDepth, isOrtho);
                    tFar = min(tFar, tScene);
                }
                #endif

                if (tFar <= tNear + 1e-4)
                {
                    return half4(0.0, 0.0, 0.0, 0.0);
                }

                // 4. Resolve URP Main Directional Light (with darkroom studio fallback)
                Light mainLight = GetMainLight();
                half3 rawLightColor = max(half3(mainLight.color), half3(0.0, 0.0, 0.0));
                half lightEnergy = dot(rawLightColor, half3(0.3333, 0.3333, 0.3333));
                half hasMainLight = step((half)0.01, lightEnergy);

                float3 fallbackLightDirWS = normalize(float3(0.45, 0.78, -0.42));
                float3 mainLightDirWS = SafeNormalize(mainLight.direction);
                float3 lightDirWS = SafeNormalize(lerp(fallbackLightDirWS, mainLightDirWS, (float)hasMainLight));
                half3 mainLightColor = lerp(_StudioFallbackColor.rgb, rawLightColor, hasMainLight);

                float3 lightDirVol = SafeNormalize(mul((float3x3)worldToObj, lightDirWS));
                float3 rayDirVol = SafeNormalize(rdVolPerMeter);

                // Dual-lobe Henyey-Greenstein scattering phase
                float cosTheta = dot(rayDirWS, lightDirWS);
                float phase = lerp(EvalPhaseHG(cosTheta, _PhaseAnisotropy), EvalPhaseHG(cosTheta, -0.22), 0.35);
                phase = clamp(phase, 0.55, 2.35);

                // 5. Front-to-Back Premultiplied Volumetric Raymarching with Adaptive Shell Refinement
                //    Total iteration budget strictly capped at min(_MaxSteps, 96) for deterministic real-time cost.
                int maxIterBudget = min((int)clamp(_MaxSteps, 16.0, 96.0), 96);
                float coarseRatio = (_FireFieldEnable > 0.5) ? 0.50 : 0.62;
                float coarseStepCount = max((float)maxIterBudget * coarseRatio, 16.0);
                float marchDistWS = tFar - tNear;
                float stepLenWS = marchDistWS / coarseStepCount;
                float refinedStepLenWS = (_FireFieldEnable > 0.5) ? (stepLenWS * 0.40) : (stepLenWS * 0.55);
                float volPerMeter = length(rdVolPerMeter);

                // V8 disables static screen-space IGN jitter without TAA (zero halftone stipple!) relying on
                // 84-step dense shell refinement (0.40x) + 2-step bisection surface refinement; v7 keeps legacy 0.30.
                float jitter = BlastIGN(input.positionCS.xy);
                float jitterAmp = (_FireFieldEnable > 0.5) ? 0.0 : 0.30;
                float tCurrent = tNear + stepLenWS * (jitter * jitterAmp);

                float3 heartCenter = (_FireFieldEnable > 0.5)
                    ? _FireCoreCenter.xyz
                    : (_Lobe0.xyz + float3(0.0, -0.14, 0.0));
                float safeContactSoft = max(_ContactSoftness, 1e-3);
                float shellRefineThreshold = _Displacement + 0.16;
                float coarseEvalThreshold = _Displacement + _EdgeSoftness * 0.22;

                half4 accum = half4(0.0, 0.0, 0.0, 0.0);
                bool hasRefinedFirstSurface = false;

                [loop]
                for (int stepIdx = 0; stepIdx < maxIterBudget; stepIdx++)
                {
                    if (tCurrent >= tFar || accum.a >= (half)0.985)
                    {
                        break;
                    }

                    float3 p = ro + rdVolPerMeter * tCurrent;

                    // Quick coarse SDF empty-space skip & adaptive shell step refinement
                    float coarseCoreDist = 1.0;
                    float coarseSdf = EvalMultiLobeSDF(p, coarseCoreDist);
                    float localStepWS = (coarseSdf < shellRefineThreshold) ? refinedStepLenWS : stepLenWS;

                    if (coarseSdf < max(coarseEvalThreshold, shellRefineThreshold))
                    {
                        float turb = FBM5_Billowy(p);
                        float coreDist = 1.0;
                        float density = EvalVolumeDensity(p, turb, coreDist);

                        if (density > 0.004)
                        {
                            // Smooth safety fade near cube walls prevents any hard AABB border seam or upper-wall wisps
                            float3 absP = abs(p);
                            float boxEdgeDist = 1.0 - max(max(absP.x, absP.y), absP.z);
                            float boxMarginFade = smoothstep(0.0, 0.12, boxEdgeDist);

                            // Soft depth contact fade against ground tiles and stone pillars
                            float contactFade = 1.0;
                            #ifdef _DEPTH_CLIP
                                float distToSceneWS = max(0.0, tScene - tCurrent);
                                contactFade = smoothstep(0.0, safeContactSoft, distToSceneWS);
                            #endif

                            float effDensity = density * boxMarginFade * contactFade;

                            if (effDensity > 0.002)
                            {
                                // 6-stop Blackbody-to-Soot thermal mapping:
                                // Deep fissures (low turb) & inner belly -> white-hot / gold / molten orange.
                                // Outward billowing domes (high turb) -> pitch-black carbon soot + charcoal rim.
                                float thermalCoord = turb * _ThermalScale + coreDist * _CoreThermalWeight + _ThermalBias;
                                float coolFactor = smoothstep(_ThermalLow, _ThermalHigh, thermalCoord);
                                float heat = saturate(1.0 - coolFactor);
                                float rampT = 1.0 - heat;
                                half coupledFireFieldMask = (half)0.0;

                                // Coupled Dual-Field Fireball (Radial Inward Collapse x Outward Smoke Expansion)
                                if (_FireFieldEnable > 0.5 && _FireCoreRadius > 1e-4 && _FireDominance > 1e-4)
                                {
                                    float3 fireAniso = max(_FireShapeAniso.xyz, float3(0.1, 0.1, 0.1));
                                    float fireDist = length((p - _FireCoreCenter.xyz) / fireAniso);
                                    float fireSdf = fireDist - _FireCoreRadius - (0.44 - turb) * _FireShapeAniso.w;
                                    float safeFireSoft = max(_FireShellSoftness, 0.02);
                                    float fField = saturate(1.0 - smoothstep(-safeFireSoft * 0.42, safeFireSoft, fireSdf));
                                    coupledFireFieldMask = (half)fField;

                                    // High-contrast dark-fantasy combustion sculpture (ZERO milky white marshmallow!):
                                    //   - Deepest inner fissures (low turb & early core) hit incandescent white-gold (<0.22)
                                    //   - Mid billowing folds lock onto saturated molten gold -> fierce orange-red (0.38..0.64)
                                    //   - Raised outer cauliflower caps (turb > 0.38) form charred #3D1804 -> pitch-black soot early!
                                    float radialInFire = saturate(fireDist / max(_FireCoreRadius, 0.05));
                                    float ridgeContrast = smoothstep(0.08, 0.47, turb);
                                    float outerCrustShift = smoothstep(0.46, 0.94, radialInFire) * 0.12;
                                    float timeCoolShift = saturate((_SimTime - 0.18) / 0.56) * 0.12;
                                    float fireInternalRamp = saturate(0.09 + ridgeContrast * 0.76 + radialInFire * 0.24 + outerCrustShift + timeCoolShift);
                                    // Outer shell & retreating edge cools cleanly via #3D1804 ember -> pitch-black soot
                                    float fireEdgeRamp = lerp(0.88, fireInternalRamp, fField);
                                    float fireBlend = saturate(fField * _FireDominance);
                                    rampT = lerp(rampT, fireEdgeRamp, fireBlend);
                                }

                                half3 rampRGB = EvaluateBlackbodyRamp(rampT);

                                // Separate incandescent blackbody fire emission from externally lit volcanic soot
                                half fireMask = (half)(1.0 - smoothstep(0.42, 0.74, rampT));
                                if (_FireFieldEnable > 0.5)
                                {
                                    // Crisp dark-soot caps (rampT > 0.72 => zero emission) framing fierce orange-gold fissures
                                    fireMask = (half)(1.0 - smoothstep(0.45, 0.72, rampT));
                                    half tongueGate = (half)(1.0 - smoothstep(0.54, 0.73, rampT));
                                    fireMask = max(fireMask, coupledFireFieldMask * tongueGate * (half)0.60);
                                }

                                half whiteCoreMask = (half)(1.0 - smoothstep(0.0, 0.22, rampT));
                                half whiteCoreMult = (_FireFieldEnable > 0.5) ? (half)0.28 : (half)1.45;
                                half plasmaShimmer = (half)(1.0 + 0.05 * sin(_SimTime * 36.0 + turb * 6.2831853));
                                half3 emissiveRGB = rampRGB * (fireMask * _FireEmissionBoost * plasmaShimmer * ((half)1.0 + whiteCoreMask * whiteCoreMult) * _FireIntensity);

                                // 4-step Beer-Lambert directional self-shadowing along URP Main Light + 3D volumetric normal
                                float lightTransmittance = 1.0;
                                float powderFactor = 1.0;
                                float3 volNormal = SafeNormalize(p - _Lobe0.xyz + float3(0.0, 0.05, 0.0));
                                #ifdef _SELF_SHADOW
                                {
                                    static const float ShadowOffsets[4] = { 0.09, 0.24, 0.48, 0.82 };
                                    static const float ShadowWeights[4] = { 0.18, 0.26, 0.28, 0.28 };
                                    float shadowOptical = 0.0;

                                    [unroll]
                                    for (int s = 0; s < 4; s++)
                                    {
                                        float3 sp = p + lightDirVol * (ShadowOffsets[s] * _ShadowStepLength);
                                        if (max(max(abs(sp.x), abs(sp.y)), abs(sp.z)) < 1.0)
                                        {
                                            shadowOptical += EvalShadowDensity(sp) * ShadowWeights[s];
                                        }
                                    }

                                    float opticalDepth = shadowOptical * _ShadowStrength;
                                    lightTransmittance = exp(-opticalDepth);
                                    powderFactor = 1.0 - 0.35 * exp(-opticalDepth * 2.4);

                                    // Compute 3D cauliflower surface normal near visible billow shells for crisp sculptural relief
                                    if (accum.a < (half)0.88)
                                    {
                                        float3 normalSampleP = p;
                                        float centerShadowDens = EvalShadowDensity(p);

                                        // First shell hit: v8 uses 2-step bisection iso-surface refinement for silky zero-jitter normals
                                        // without banding or IGN halftone noise; v7 keeps legacy 1-step half-backtrack.
                                        if (!hasRefinedFirstSurface)
                                        {
                                            if (_FireFieldEnable > 0.5)
                                            {
                                                float3 pLo = p - rdVolPerMeter * localStepWS;
                                                float3 pHi = p;
                                                float dLo = EvalShadowDensity(pLo);
                                                float dHi = centerShadowDens;
                                                const float isoTarget = 0.18;

                                                [unroll]
                                                for (int bi = 0; bi < 2; bi++)
                                                {
                                                    float3 pMid = 0.5 * (pLo + pHi);
                                                    float dMid = EvalShadowDensity(pMid);
                                                    if (dMid < isoTarget)
                                                    {
                                                        pLo = pMid;
                                                        dLo = dMid;
                                                    }
                                                    else
                                                    {
                                                        pHi = pMid;
                                                        dHi = dMid;
                                                    }
                                                }

                                                float surfT = saturate((isoTarget - dLo) / max(dHi - dLo, 0.04));
                                                normalSampleP = lerp(pLo, pHi, surfT);
                                                centerShadowDens = lerp(dLo, dHi, surfT);
                                            }
                                            else
                                            {
                                                float3 pHalfBack = p - rdVolPerMeter * (localStepWS * 0.5);
                                                float halfDens = EvalShadowDensity(pHalfBack);
                                                float surfT = saturate((0.22 - halfDens) / max(abs(centerShadowDens - halfDens), 0.06));
                                                normalSampleP = lerp(pHalfBack, p, surfT);
                                                centerShadowDens = lerp(halfDens, centerShadowDens, surfT);
                                            }
                                            hasRefinedFirstSurface = true;
                                        }

                                        volNormal = EvalVolumeNormal(normalSampleP, centerShadowDens);
                                    }
                                }
                                #endif

                                // Sculptural wrapped Lambert + upper billow ridge light (crisp volcanic relief in BOTH Daylight & Dusk!)
                                float rawNdotL = dot(volNormal, lightDirVol);
                                float wrapNdotL = saturate((rawNdotL + 0.34) / 1.34);
                                float billowSculpt = lerp(0.24, 1.58, wrapNdotL) * lerp(0.58, 1.28, turb);

                                // Hemisphere sky/ground ambient + deep crevice self-occlusion
                                float heightGrad = saturate(p.y * 0.5 + 0.5);
                                float skyFacing = saturate(volNormal.y * 0.5 + 0.5);
                                half creviceAO = (half)lerp(0.22, 1.05, turb);
                                half3 ambientLit = lerp(_AmbientBottomColor.rgb, _AmbientTopColor.rgb, (half)lerp(heightGrad, skyFacing, 0.60)) * creviceAO;

                                // Internal warm-orange core radiance illuminating surrounding carbon soot folds & lower crater belly
                                half3 innerScatter = half3(0.0, 0.0, 0.0);
                                if (_InnerGlowIntensity > (half)0.001 && _FireIntensity > (half)0.001)
                                {
                                    float distHeart = length(p - heartCenter);
                                    float heartAtten = exp(-distHeart * max(_InnerGlowFalloff, 0.5));
                                    float inwardFacing = saturate(-dot(volNormal, SafeNormalize(p - heartCenter)) * 0.5 + 0.58);
                                    float foldTransmission = lerp(0.16, 1.75, 1.0 - turb) * inwardFacing;
                                    innerScatter = _InnerGlowColor.rgb * (half)(heartAtten * foldTransmission * _InnerGlowIntensity * _FireIntensity);
                                }

                                // Warm crater ground bounce on bottom-facing smoke folds (anchors plume to glowing crater!)
                                float bellyFacing = saturate(-volNormal.y * 0.65 + 0.35) * (1.0 - smoothstep(0.0, 0.64, heightGrad));
                                float craterTimeAtten = (_FireFieldEnable > 0.5) ? 1.0 : saturate(1.0 - _SimTime / 1.55);
                                half craterBounce = (half)(bellyFacing * craterTimeAtten * _CraterBounceBoost);
                                innerScatter += half3(1.45, 0.36, 0.05) * craterBounce * (half)lerp(0.4, 1.2, 1.0 - turb);

                                // Sculpted grazing & upper-ridge moonlight rim on cooled volcanic domes (keeps Dusk smoke crisp & 3D!)
                                half sootMask = (half)1.0 - fireMask;
                                float viewFresnel = BlastSafePow(saturate(1.0 - abs(dot(volNormal, rayDirVol))), 1.55);
                                float ridgeLit = saturate(lightTransmittance * 0.78 + skyFacing * 0.48) * smoothstep(0.24, 0.82, turb);
                                half crestMask = (half)((0.35 + 0.65 * heightGrad) * ridgeLit * (0.48 + 0.88 * viewFresnel));
                                half3 moonRim = _MoonRimColor.rgb * (crestMask * sootMask * _MoonRimIntensity);

                                // Combine directional sunlit sculptural scatter + hemisphere ambient + internal blast bounce + blackbody fire
                                half3 directLit = mainLightColor * (half)(lightTransmittance * powderFactor * phase * billowSculpt * _MainLightIntensity);
                                half3 smokeAlbedo = rampRGB * ((half)1.0 - fireMask * (half)0.88);
                                half3 stepColor = smokeAlbedo * (directLit + ambientLit + innerScatter) + moonRim + emissiveRGB;

                                // Energy-conserving Beer-Lambert step opacity integration (step-size invariant Front-to-Back premultiplied)
                                float localStepVol = localStepWS * volPerMeter;
                                float stepExtinction = effDensity * _DensityScale * localStepVol;
                                half stepAlpha = (half)saturate(1.0 - exp(-stepExtinction));

                                half remainT = (half)1.0 - accum.a;
                                accum.rgb += remainT * stepColor * stepAlpha;
                                accum.a += remainT * stepAlpha;
                            }
                        }
                    }

                    tCurrent += localStepWS;
                }

                // Master dissipation opacity envelope (premultiplied-safe)
                half envOpacity = saturate(_Opacity);
                accum *= envOpacity;

                // Apply URP scene fog cleanly in unpremultiplied space so empty rays never create fog cards
                if (accum.a > (half)1e-4)
                {
                    half3 unpremulRGB = accum.rgb / accum.a;
                    unpremulRGB = MixFog(unpremulRGB, input.fogFactor);
                    accum.rgb = unpremulRGB * accum.a;
                }

                return accum;
            }
            ENDHLSL
        }
    }

    Fallback Off
}
