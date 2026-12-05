Shader "VFXCore/Production 6-Way MotionVector"
{
    Properties
    {
        [Header(Production Fluid Atlases 4x 2K 8x8)]
        [NoScaleOffset] _Atlas6WayPos ("6-Way Pos Atlas (RGB:+X/+Y/+Z Front, A:Smoke Alpha, Linear)", 2D) = "gray" {}
        [NoScaleOffset] _Atlas6WayNeg ("6-Way Neg Atlas (RGB:-X/-Y/-Z Back, A:Fire Temp Mask, Linear)", 2D) = "gray" {}
        [NoScaleOffset] _AtlasEmission ("Emission Atlas (RGB:Blackbody Fire sRGB, A:Fire Alpha)", 2D) = "black" {}
        [NoScaleOffset] _AtlasMotionVec ("Motion Vector Atlas (RG:0.5=Zero Flow, Linear)", 2D) = "gray" {}

        [Header(Flipbook and Motion Vector Interpolation)]
        [Toggle(_USE_PARTICLE_FLIPBOOK)] _UseParticleFlipbook ("Use Particle Shuriken Flipbook Streams (UV, UV2, AnimBlend)", Float) = 1
        _Cols ("Atlas Columns", Float) = 8
        _Rows ("Atlas Rows", Float) = 8
        _FrameProgress ("Manual Frame Progress (When Particle Flipbook Off)", Range(0.0, 1.0)) = 0.0
        _MotionStrength ("Motion Vector Flow Strength (In Cell Units)", Range(0.0, 2.5)) = 0.75
        [Toggle(_USE_CUSTOM_STREAMS)] _UseCustomStreams ("Use Custom1 Stream (x:ProgressOffset y:FireFade z:EmissionBoost w:InnerBoost)", Float) = 0

        [Header(Six Way Volumetric Smoke Lighting)]
        _SmokeAlbedoTint ("Smoke Albedo Tint (RGB) & Opacity (A)", Color) = (0.34, 0.31, 0.29, 1.0)
        _SmokeOpacity ("Smoke Alpha Multiplier", Range(0.0, 2.5)) = 1.0
        _MainLightIntensity ("Main Light Scatter Intensity", Range(0.0, 3.0)) = 1.05
        _StudioFallbackColor ("Darkroom Studio Fallback Light Color", Color) = (0.96, 0.91, 0.86, 1.0)
        _AmbientTopColor ("Hemisphere Ambient Top (Sky)", Color) = (0.24, 0.28, 0.36, 1.0)
        _AmbientBottomColor ("Hemisphere Ambient Bottom (Ground Bounce)", Color) = (0.16, 0.12, 0.10, 1.0)
        _AmbientFillStrength ("Ambient Side Fill Weight", Range(0.0, 0.5)) = 0.14

        [Header(Inner Explosion Bounce Lighting)]
        _InnerLightDir ("Inner Blast Direction (Camera Space XYZ)", Vector) = (0.0, -0.65, 0.45, 0.0)
        [HDR] _InnerLightColor ("Inner Blast Bounce Color (HDR)", Color) = (2.8, 0.78, 0.14, 1.0)
        _InnerLightIntensity ("Inner Blast Bounce Intensity", Range(0.0, 5.0)) = 1.45
        _InnerScatterPower ("Inner Temperature Scatter Power", Range(0.25, 6.0)) = 1.6

        [Header(World Radial Blast And Moonlight Rim)]
        _UseRadialBlastLight ("Use World Radial Blast Inner Light", Range(0.0, 1.0)) = 0.0
        _BlastCenterWS ("Blast Center World Position", Vector) = (0.0, 0.65, 0.0, 0.0)
        _BlastInnerRadius ("Blast Inner Light Falloff Radius", Range(0.5, 20.0)) = 6.5
        _MoonRimColor ("Sky Moonlight Rim Color", Color) = (0.32, 0.45, 0.72, 1.0)
        _MoonRimIntensity ("Sky Moonlight Rim Intensity", Range(0.0, 2.0)) = 0.0

        [Header(Blackbody Fire Core Emission)]
        [HDR] _EmissionTint ("Blackbody Emission Tint", Color) = (1.0, 1.0, 1.0, 1.0)
        _EmissionIntensity ("Blackbody Emission Intensity", Range(0.0, 12.0)) = 3.2
        _FireFade ("Fire Core Intensity Multiplier (0=Cooled, 1=Full)", Range(0.0, 1.0)) = 1.0

        [Header(Real Time Smoke Flow And Wispy Erosion)]
        _SmokeDensityGamma ("Smoke Softness Gamma", Range(0.4, 2.5)) = 1.0
        _SmokeFlowSpeed ("Real Time Smoke Flow Speed", Vector) = (0.0, 0.35, 0.0, 0.0)
        _SmokeFlowDistort ("Real Time Smoke Flow Distort", Range(0.0, 0.08)) = 0.0
        _SmokeFlowFreq ("Real Time Smoke Flow Noise Freq", Range(1.0, 12.0)) = 4.5
        _WispyErodeStrength ("Wispy Edge Alpha Erosion", Range(0.0, 1.0)) = 0.0
        _WispyErodeSoftness ("Wispy Erosion Softness", Range(0.05, 0.6)) = 0.25

        [Header(Soft Particles and Depth Blending)]
        [Toggle(_SOFT_PARTICLES)] _SoftParticles ("Enable Soft Particles", Float) = 0
        _SoftParticleFade ("Soft Particle Fade Distance", Range(0.0, 5.0)) = 0.65

        [Header(Render States)]
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend (10=AlphaBlend Recommended)", Float) = 10
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull Mode (0=Off Recommended For Billboards)", Float) = 0
        [Enum(Off, 0, On, 1)] _ZWrite ("ZWrite", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
        }

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend [_SrcBlend] [_DstBlend]
            Cull [_Cull]
            ZWrite [_ZWrite]
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #pragma shader_feature_local _USE_PARTICLE_FLIPBOOK
            #pragma shader_feature_local _SOFT_PARTICLES
            #pragma shader_feature_local _USE_CUSTOM_STREAMS

            #ifdef _SOFT_PARTICLES
                #define VFX_USE_DEPTH_TEXTURE
            #endif

            #include "../VFXCommon.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_Atlas6WayPos);   SAMPLER(sampler_Atlas6WayPos);
            TEXTURE2D(_Atlas6WayNeg);   SAMPLER(sampler_Atlas6WayNeg);
            TEXTURE2D(_AtlasEmission);  SAMPLER(sampler_AtlasEmission);
            TEXTURE2D(_AtlasMotionVec); SAMPLER(sampler_AtlasMotionVec);

            CBUFFER_START(UnityPerMaterial)
                float4 _Atlas6WayPos_TexelSize;
                float4 _AtlasMotionVec_TexelSize;

                float _Cols;
                float _Rows;
                float _FrameProgress;
                float _MotionStrength;

                half4 _SmokeAlbedoTint;
                half _SmokeOpacity;
                half _MainLightIntensity;
                half4 _StudioFallbackColor;
                half4 _AmbientTopColor;
                half4 _AmbientBottomColor;
                half _AmbientFillStrength;

                float4 _InnerLightDir;
                half4 _InnerLightColor;
                half _InnerLightIntensity;
                half _InnerScatterPower;

                float _UseRadialBlastLight;
                float4 _BlastCenterWS;
                float _BlastInnerRadius;
                half4 _MoonRimColor;
                half _MoonRimIntensity;

                half4 _EmissionTint;
                half _EmissionIntensity;
                half _FireFade;

                half _SmokeDensityGamma;
                float4 _SmokeFlowSpeed;
                float _SmokeFlowDistort;
                float _SmokeFlowFreq;
                half _WispyErodeStrength;
                half _WispyErodeSoftness;

                float _SoftParticleFade;

                float _SrcBlend;
                float _DstBlend;
                float _Cull;
                float _ZWrite;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                half4 color       : COLOR;
                // Particle mode: xy = current frame UV0, zw = next frame UV1
                // Manual quad mode: xy = unit quad UV [0..1]
                float4 uv01       : TEXCOORD0;
                #ifdef _USE_PARTICLE_FLIPBOOK
                    // Shuriken standard stream: x = AnimBlend (0..1)
                    float4 animBlend  : TEXCOORD1;
                    #ifdef _USE_CUSTOM_STREAMS
                        // Optional Shuriken Custom1.xyzw stream (packed into TEXCOORD2 after AnimBlend)
                        float4 custom1 : TEXCOORD2;
                    #endif
                #else
                    #ifdef _USE_CUSTOM_STREAMS
                        // Optional Custom1.xyzw stream in non-particle mode
                        float4 custom1 : TEXCOORD1;
                    #endif
                #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color       : COLOR;
                float4 uv01       : TEXCOORD0;
                float3 blendEyeFog : TEXCOORD1; // x = animBlend, y = surfaceEyeDepth, z = fogFactor
                float3 positionWS : TEXCOORD2;
                #ifdef _USE_CUSTOM_STREAMS
                    float4 custom1 : TEXCOORD3;
                #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            half VFXSafePow(half baseVal, half exponent)
            {
                half safeBase = saturate(baseVal);
                return (safeBase > (half)1e-5) ? pow(max(safeBase, (half)1e-5), max(exponent, (half)0.01)) : (half)0.0;
            }

            float VFXHash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float VFXValueNoise2D(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                // Quintic smoothstep for C2 continuous fluid gradients without blocky artifacts
                float2 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);

                float a = VFXHash21(i);
                float b = VFXHash21(i + float2(1.0, 0.0));
                float c = VFXHash21(i + float2(0.0, 1.0));
                float d = VFXHash21(i + float2(1.0, 1.0));

                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float VFXSmokeFBM2(float2 p)
            {
                float n0 = VFXValueNoise2D(p);
                float2 p1 = float2(p.x * 1.6 - p.y * 1.2, p.x * 1.2 + p.y * 1.6) + float2(17.3, 31.7);
                float n1 = VFXValueNoise2D(p1);
                return n0 * 0.65 + n1 * 0.35;
            }

            half Evaluate6WayDot(half3 pos6, half3 neg6, half3 dirCamSpace)
            {
                return pos6.r * max((half)0.0,  dirCamSpace.x)
                     + neg6.r * max((half)0.0, -dirCamSpace.x)
                     + pos6.g * max((half)0.0,  dirCamSpace.y)
                     + neg6.g * max((half)0.0, -dirCamSpace.y)
                     + pos6.b * max((half)0.0,  dirCamSpace.z)
                     + neg6.b * max((half)0.0, -dirCamSpace.z);
            }

            void ComputeManualFlipbookCell(
                float2 unitUV,
                float frameIdx,
                float2 gridSize,
                float2 cellScale,
                out float2 cellUV,
                out float2 cellMin,
                out float2 cellMax)
            {
                float col = fmod(frameIdx, gridSize.x);
                float row = floor(frameIdx / gridSize.x);
                // Top-left frame origin (row 0 at V top), matching Unity TextureSheetAnimation & Blender bake layout
                cellMin = float2(col * cellScale.x, 1.0 - (row + 1.0) * cellScale.y);
                cellMax = cellMin + cellScale;
                cellUV = cellMin + saturate(unitUV) * cellScale;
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
                output.color = input.color;
                output.uv01 = input.uv01;

                float animBlend = 0.0;
                #ifdef _USE_PARTICLE_FLIPBOOK
                    animBlend = saturate(input.animBlend.x);
                #endif

                #ifdef _USE_CUSTOM_STREAMS
                    output.custom1 = input.custom1;
                #endif

                output.blendEyeFog = float3(
                    animBlend,
                    -posInputs.positionVS.z,
                    ComputeFogFactor(posInputs.positionCS.z)
                );

                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float progressOffset = 0.0;
                half customFireFade = (half)0.0;
                half customEmissionBoost = (half)0.0;
                half customInnerBoost = (half)0.0;
                #ifdef _USE_CUSTOM_STREAMS
                    progressOffset = input.custom1.x;
                    customFireFade = saturate((half)input.custom1.y);
                    customEmissionBoost = (half)input.custom1.z;
                    customInnerBoost = (half)input.custom1.w;
                #endif

                // 1. Resolve flipbook frame UVs, blend factor, and strict per-cell bounds
                float2 gridSize = max(floor(float2(_Cols, _Rows) + 0.5), float2(1.0, 1.0));
                float2 cellScale = 1.0 / gridSize;

                // Half-texel inset prevents bilinear taps from bleeding across adjacent atlas cells
                float2 texelPad = max(_Atlas6WayPos_TexelSize.xy, _AtlasMotionVec_TexelSize.xy) * 0.5;
                texelPad = min(texelPad, cellScale * 0.25);

                float2 uv0;
                float2 uv1;
                float2 cellMin0;
                float2 cellMax0;
                float2 cellMin1;
                float2 cellMax1;
                float2 localUV;
                float blend;

                #ifdef _USE_PARTICLE_FLIPBOOK
                    uv0 = input.uv01.xy;
                    uv1 = input.uv01.zw;
                    blend = saturate(input.blendEyeFog.x);

                    float2 cellIdx0 = min(floor(max(uv0, 0.0) * gridSize), gridSize - 1.0);
                    float2 cellIdx1 = min(floor(max(uv1, 0.0) * gridSize), gridSize - 1.0);
                    cellMin0 = cellIdx0 * cellScale + texelPad;
                    cellMax0 = (cellIdx0 + 1.0) * cellScale - texelPad;
                    cellMin1 = cellIdx1 * cellScale + texelPad;
                    cellMax1 = (cellIdx1 + 1.0) * cellScale - texelPad;
                    localUV = saturate((uv0 - cellIdx0 * cellScale) * gridSize);
                #else
                    float totalFrames = max(1.0, gridSize.x * gridSize.y);
                    float manualProgress = saturate(_FrameProgress + progressOffset);
                    float frameCursor = manualProgress * max(0.0, totalFrames - 1.0);
                    float idx0 = floor(frameCursor);
                    float idx1 = min(idx0 + 1.0, totalFrames - 1.0);
                    blend = frac(frameCursor);

                    float2 rawCellMin0, rawCellMax0, rawCellMin1, rawCellMax1;
                    ComputeManualFlipbookCell(input.uv01.xy, idx0, gridSize, cellScale, uv0, rawCellMin0, rawCellMax0);
                    ComputeManualFlipbookCell(input.uv01.xy, idx1, gridSize, cellScale, uv1, rawCellMin1, rawCellMax1);
                    cellMin0 = rawCellMin0 + texelPad;
                    cellMax0 = rawCellMax0 - texelPad;
                    cellMin1 = rawCellMin1 + texelPad;
                    cellMax1 = rawCellMax1 - texelPad;
                    localUV = saturate(input.uv01.xy);
                #endif

                float2 uv0Safe = clamp(uv0, cellMin0, cellMax0);
                float2 uv1Safe = clamp(uv1, cellMin1, cellMax1);

                // 2. Anti-Atlas-Bleed Motion Vector Optical Flow Warping + Real-Time Fluid Advection
                // RG encoded in [0..1] where 0.5 = zero motion, R = +right, G = +up
                float2 mvSampleA = SAMPLE_TEXTURE2D(_AtlasMotionVec, sampler_AtlasMotionVec, uv0Safe).rg;
                float2 mvSampleB = SAMPLE_TEXTURE2D(_AtlasMotionVec, sampler_AtlasMotionVec, uv1Safe).rg;

                float2 mvA = (mvSampleA * 2.0 - 1.0) * _MotionStrength * cellScale;
                float2 mvB = (mvSampleB * 2.0 - 1.0) * _MotionStrength * cellScale;

                float2 flowOffset = float2(0.0, 0.0);
                if (_SmokeFlowDistort > 0.0001)
                {
                    float2 flowScroll = _Time.y * _SmokeFlowSpeed.xy;
                    float flowFreq = max(_SmokeFlowFreq, 0.01);
                    // Subtract flowScroll so positive +Y speed visibly advects smoke turbulence upward
                    float2 flowCoord = localUV * flowFreq - flowScroll;

                    float flowX = VFXValueNoise2D(flowCoord + float2(3.7, 11.3)) * 2.0 - 1.0;
                    float flowY = VFXValueNoise2D(flowCoord + float2(29.1, 7.9)) * 2.0 - 1.0;
                    float swirl = VFXValueNoise2D(flowCoord * 1.85 - flowScroll * 0.6 + float2(13.5, 41.2)) * 2.0 - 1.0;
                    float2 flowDir = float2(flowX + swirl * 0.35, flowY - swirl * 0.25);

                    // Soft edge guard inside each cell prevents border stretching while clamp guarantees zero cross-cell bleed
                    float2 edgeDist = min(localUV, 1.0 - localUV);
                    float edgeGuard = smoothstep(0.0, 0.08, min(edgeDist.x, edgeDist.y));
                    flowOffset = flowDir * (_SmokeFlowDistort * edgeGuard) * cellScale;
                }

                float2 uv0Warped = clamp(uv0Safe - mvA * blend + flowOffset, cellMin0, cellMax0);
                float2 uv1Warped = clamp(uv1Safe + mvB * (1.0 - blend) + flowOffset, cellMin1, cellMax1);

                half blendH = (half)blend;

                half4 pos6A = SAMPLE_TEXTURE2D(_Atlas6WayPos, sampler_Atlas6WayPos, uv0Warped);
                half4 pos6B = SAMPLE_TEXTURE2D(_Atlas6WayPos, sampler_Atlas6WayPos, uv1Warped);
                half4 pos6 = lerp(pos6A, pos6B, blendH);

                half4 neg6A = SAMPLE_TEXTURE2D(_Atlas6WayNeg, sampler_Atlas6WayNeg, uv0Warped);
                half4 neg6B = SAMPLE_TEXTURE2D(_Atlas6WayNeg, sampler_Atlas6WayNeg, uv1Warped);
                half4 neg6 = lerp(neg6A, neg6B, blendH);

                half4 emiA = SAMPLE_TEXTURE2D(_AtlasEmission, sampler_AtlasEmission, uv0Warped);
                half4 emiB = SAMPLE_TEXTURE2D(_AtlasEmission, sampler_AtlasEmission, uv1Warped);
                half4 emission = lerp(emiA, emiB, blendH);

                // 3. True 6-Way Real-Time Volumetric Directional Lighting (Camera Basis)
                Light mainLight = GetMainLight();
                half3 rawLightColor = max(half3(mainLight.color), half3(0.0, 0.0, 0.0));
                half lightEnergy = dot(rawLightColor, half3(0.3333, 0.3333, 0.3333));
                half hasMainLight = step((half)0.01, lightEnergy);

                float3 fallbackLightDirWS = normalize(float3(0.45, 0.78, -0.42));
                float3 mainLightDirWS = SafeNormalize(mainLight.direction);
                float3 lightDirWS = SafeNormalize(lerp(fallbackLightDirWS, mainLightDirWS, (float)hasMainLight));
                half3 mainLightColor = lerp(_StudioFallbackColor.rgb, rawLightColor, hasMainLight);

                // Camera basis: +X Right, +Y Top, +Z Front (toward camera, matching OpenGL/Unity view +Z)
                float3 camRightWS = SafeNormalize(UNITY_MATRIX_V[0].xyz);
                float3 camUpWS    = SafeNormalize(UNITY_MATRIX_V[1].xyz);
                float3 camFrontWS = SafeNormalize(UNITY_MATRIX_V[2].xyz);

                half3 lightDirCam = half3(
                    dot(lightDirWS, camRightWS),
                    dot(lightDirWS, camUpWS),
                    dot(lightDirWS, camFrontWS)
                );

                half dirLit = Evaluate6WayDot(pos6.rgb, neg6.rgb, lightDirCam);

                // 4. Hemisphere Sky/Ground Ambient Lighting (prevents dead-black smoke in daylight & combat)
                half3 midAmbient = (_AmbientTopColor.rgb + _AmbientBottomColor.rgb) * (half)0.5;
                half sideScatter = (pos6.r + neg6.r + pos6.b + neg6.b) * (half)0.25;
                half3 ambientLit = _AmbientTopColor.rgb * pos6.g
                                 + _AmbientBottomColor.rgb * neg6.g
                                 + midAmbient * (sideScatter * _AmbientFillStrength);

                // 5. Inner Explosion Core Self-Illumination (Bottom & Internal Smoke Fold Bounce)
                half fireFade = saturate(_FireFade * ((half)1.0 - customFireFade));
                half tempMask = saturate(neg6.a);
                half tempScatter = VFXSafePow(tempMask, _InnerScatterPower);

                float3 innerDirRaw = _InnerLightDir.xyz;
                float innerLenSq = dot(innerDirRaw, innerDirRaw);
                half3 innerDirCam = (innerLenSq > 1e-6)
                    ? half3(innerDirRaw * rsqrt(innerLenSq))
                    : half3(0.0, -0.8222, 0.5692); // normalize(0, -0.65, 0.45)

                // Optional true world-space radial blast inner bounce: each puff illuminates its blast-facing folds
                float radialWeight = saturate(_UseRadialBlastLight);
                half radialAtten = (half)1.0;
                half effectiveTempScatter = tempScatter;
                if (radialWeight > 0.001)
                {
                    float3 toBlastVec = _BlastCenterWS.xyz - input.positionWS;
                    float distToBlast = length(toBlastVec);
                    float3 toBlastWS = (distToBlast > 1e-4) ? (toBlastVec / distToBlast) : float3(0.0, -1.0, 0.0);
                    float3 radialDirCam = float3(
                        dot(toBlastWS, camRightWS),
                        dot(toBlastWS, camUpWS),
                        dot(toBlastWS, camFrontWS)
                    );
                    float3 blendedDir = lerp(float3(innerDirCam), radialDirCam, radialWeight);
                    float blendedLenSq = dot(blendedDir, blendedDir);
                    innerDirCam = (blendedLenSq > 1e-6)
                        ? half3(blendedDir * rsqrt(blendedLenSq))
                        : half3(radialDirCam);

                    float distAtten = saturate(1.0 - distToBlast / max(_BlastInnerRadius, 0.001));
                    radialAtten = (half)lerp(1.0, distAtten, radialWeight);
                    effectiveTempScatter = lerp(tempScatter, lerp(tempScatter, (half)1.0, (half)0.35), (half)radialWeight);
                }

                half inner6Way = Evaluate6WayDot(pos6.rgb, neg6.rgb, innerDirCam);
                half effectiveInnerIntensity = max((half)0.0, _InnerLightIntensity + customInnerBoost);
                half3 innerBounce = _InnerLightColor.rgb * (inner6Way * effectiveTempScatter * effectiveInnerIntensity * fireFade * radialAtten);

                // Optional subtle sky moonlight rim along +Y top ridge for crisp dusk/night silhouette readability
                half emissionLuma = saturate(dot(emission.rgb, half3(0.299, 0.587, 0.114)) * fireFade);
                half lowEmissionMask = (half)1.0 - smoothstep((half)0.08, (half)0.45, emissionLuma);
                half topRimChannel = pos6.g * ((half)1.0 - neg6.g * (half)0.65);
                half3 moonRim = _MoonRimColor.rgb * (topRimChannel * lowEmissionMask * max((half)0.0, _MoonRimIntensity));

                // 6. Combine Volumetric Smoke + Blackbody Fire Emission
                half3 smokeColor = _SmokeAlbedoTint.rgb * (
                    dirLit * mainLightColor * _MainLightIntensity
                    + ambientLit
                    + innerBounce
                ) + moonRim * lerp(half3(1.0, 1.0, 1.0), _SmokeAlbedoTint.rgb, (half)0.35);

                half effectiveEmissionIntensity = max((half)0.0, _EmissionIntensity + customEmissionBoost);
                half3 fireColor = emission.rgb * _EmissionTint.rgb * (effectiveEmissionIntensity * fireFade);
                half3 finalRGB = (smokeColor + fireColor) * input.color.rgb;

                // 7. Volumetric Smoke Softness Curve, Wispy Edge Erosion & Fire Alpha Composition
                half rawSmokeAlpha = saturate(pos6.a * _SmokeOpacity);
                half smokeAlpha = (abs(_SmokeDensityGamma - (half)1.0) > (half)0.001)
                    ? VFXSafePow(rawSmokeAlpha, _SmokeDensityGamma)
                    : rawSmokeAlpha;

                if (_WispyErodeStrength > (half)0.001)
                {
                    half fadeProgress = (half)1.0 - saturate(input.color.a);
                    half activeFade = smoothstep((half)0.0, (half)0.06, fadeProgress);
                    half effectiveErode = saturate(_WispyErodeStrength) * activeFade;

                    float2 wispSpeed = _SmokeFlowSpeed.xy;
                    if (dot(wispSpeed, wispSpeed) < 1e-5)
                    {
                        wispSpeed = float2(0.0, 0.35);
                    }
                    float wispFreq = max(_SmokeFlowFreq, 1.0);
                    float2 wispUV = localUV * float2(wispFreq * 1.15, wispFreq * 0.85) - _Time.y * (wispSpeed * 1.25);
                    half wispNoise = (half)VFXSmokeFBM2(wispUV);

                    // Thin outer edges shred into rising wispy tendrils first while dense wisps dissipate last
                    half wispyField = saturate(smokeAlpha * (half)0.55 + wispNoise * (half)0.65);
                    half erodeSoft = max(_WispyErodeSoftness, (half)0.05);
                    half erodeThreshold = fadeProgress * ((half)1.0 + erodeSoft) - erodeSoft * (half)0.5;
                    half wispyMask = smoothstep(erodeThreshold, erodeThreshold + erodeSoft, wispyField);
                    smokeAlpha *= lerp((half)1.0, wispyMask, effectiveErode);
                }

                half fireAlpha = saturate(emission.a * fireFade);
                half combinedAlpha = saturate(smokeAlpha + fireAlpha * ((half)1.0 - smokeAlpha));
                half finalAlpha = saturate(combinedAlpha * _SmokeAlbedoTint.a * input.color.a);

                #ifdef _SOFT_PARTICLES
                    float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS.xy);
                    half softFade = VFXComputeSoftParticleFade(screenUV, input.blendEyeFog.y, _SoftParticleFade);
                    finalAlpha *= softFade;
                #endif

                half isAdditive = step(abs(_DstBlend - 1.0), 0.5);
                finalRGB = VFXApplyFog(finalRGB, input.blendEyeFog.z, isAdditive);

                return half4(finalRGB, finalAlpha);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
