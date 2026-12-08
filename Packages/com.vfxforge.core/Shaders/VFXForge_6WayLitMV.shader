Shader "VFXForge/URP17/6WayLitMV"
{
    Properties
    {
        [Header(Six Way Maps Linear)]
        _RLTMap ("RLT Map (R:+X G:-X B:+Y A:OptionalAlpha)", 2D) = "white" {}
        _BBFMap ("BBF Map (R:-Y G:+Z B:-Z A:Ambient)", 2D) = "gray" {}
        _FireAlphaMap ("Fire+Alpha Map (sRGB Fire, Linear Alpha)", 2D) = "white" {}
        _UseFireAlphaMap ("Use Separate FireAlphaMap (0=RLT.a, 1=FireAlpha)", Range(0, 1)) = 0.0
        _MVMap ("Motion Vector Map (RG)", 2D) = "bump" {}
        _TempMap ("Temperature / Fire Core Map (R)", 2D) = "black" {}
        _TempRamp ("Temperature Color Ramp LUT", 2D) = "white" {}

        [Header(Flipbook And Optical Flow)]
        _FlipbookGrid ("Flipbook Cols (X) Rows (Y)", Vector) = (8, 8, 0, 0)
        _FrameProgress ("Manual Frame Progress (0-1)", Range(0, 1)) = 0.0
        _UseParticleAge ("Use Custom UV2.x Progress (0=Manual, 1=Particle)", Range(0, 1)) = 0.0
        _MotionVectorStrength ("Motion Vector Blend Strength", Range(0, 0.25)) = 0.04
        _FlipMotionVectorY ("Flip Motion Vector Y", Range(-1, 1)) = 1.0
        _UseManualTime ("Use Manual Deterministic Time", Range(0, 1)) = 1.0
        _VfxTime ("Deterministic VFX Time (Seconds)", Float) = 0.0
        _FlowScrollSpeed ("UV Flow Scroll Speed (XY)", Vector) = (0.0, 0.45, 0.0, 0.0)
        _NoiseTilingScale ("Noise Tiling Scale", Range(0.2, 8.0)) = 1.0

        [Header(Smoke Lighting And Style)]
        _SmokeAlbedo ("Smoke Albedo Tint", Color) = (0.36, 0.34, 0.35, 1)
        _ShadowTint ("Smoke Shadow Tint", Color) = (0.05, 0.05, 0.06, 1)
        _AmbientStrength ("Ambient GI Strength", Range(0, 2)) = 0.55
        _LightingResponse ("Directional Lighting Response", Range(0, 3)) = 1.25
        _InternalScatter ("Internal Fire-to-Smoke Scatter", Range(0, 2)) = 0.45
        _AlphaScale ("Opacity Scale", Range(0, 3)) = 1.15
        _AlphaErosion ("Alpha Erosion", Range(0, 1)) = 0.0
        _ErosionSoftness ("Erosion Softness", Range(0.01, 0.8)) = 0.18
        _FresnelPower ("Rim Fresnel Power", Range(0.5, 8.0)) = 2.2

        [Header(Blackbody Fire Emission And Color Grading)]
        [HDR] _EmissionColor ("Emission HDR Tint", Color) = (1.6, 0.85, 0.35, 1)
        _EmissionIntensity ("Emission Intensity", Range(0, 16)) = 1.6
        _FireDecay ("Dynamic Fire Decay Multiplier", Range(0, 2)) = 1.0
        _TempThreshold ("Temperature Threshold", Range(0, 1)) = 0.08
        _TempGamma ("Temperature Contrast Gamma", Range(0.25, 4.0)) = 1.35
        _UseTempRamp ("Use TempRamp LUT (0=NativeBlackbody, 1=LUT)", Range(0, 1)) = 0.0
        _HueShiftDegrees ("Hue Shift Degrees", Range(-180, 180)) = 0.0
        _SaturationScale ("Saturation Scale", Range(0, 2.5)) = 1.0
        _ContrastGamma ("Contrast Gamma", Range(0.3, 3.0)) = 1.0

        [Header(Soft Particles)]
        _SoftParticleFade ("Soft Particle Fade Distance", Range(0.01, 5.0)) = 0.45
        _EnableSoftParticles ("Enable Soft Particles", Range(0, 1)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "VFXForge6WayForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float4 color      : COLOR;
                float4 uv0        : TEXCOORD0;
                float4 uv1        : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS  : SV_POSITION;
                float2 uv          : TEXCOORD0;
                float4 color       : COLOR;
                float3 positionWS  : TEXCOORD1;
                float3 normalWS    : TEXCOORD2;
                float3 tangentWS   : TEXCOORD3;
                float3 bitangentWS : TEXCOORD4;
                float4 screenPos   : TEXCOORD5;
                float  progress    : TEXCOORD6;
                float  fogFactor   : TEXCOORD7;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            TEXTURE2D(_RLTMap);       SAMPLER(sampler_RLTMap);
            TEXTURE2D(_BBFMap);       SAMPLER(sampler_BBFMap);
            TEXTURE2D(_FireAlphaMap); SAMPLER(sampler_FireAlphaMap);
            TEXTURE2D(_MVMap);        SAMPLER(sampler_MVMap);
            TEXTURE2D(_TempMap);      SAMPLER(sampler_TempMap);
            TEXTURE2D(_TempRamp);     SAMPLER(sampler_TempRamp);

            CBUFFER_START(UnityPerMaterial)
                float4 _FlipbookGrid;
                float _FrameProgress;
                float _UseParticleAge;
                float _MotionVectorStrength;
                float _FlipMotionVectorY;
                float _UseFireAlphaMap;
                float _UseManualTime;
                float _VfxTime;
                float4 _FlowScrollSpeed;
                float _NoiseTilingScale;

                float4 _SmokeAlbedo;
                float4 _ShadowTint;
                float _AmbientStrength;
                float _LightingResponse;
                float _InternalScatter;
                float _AlphaScale;
                float _AlphaErosion;
                float _ErosionSoftness;
                float _FresnelPower;

                float4 _EmissionColor;
                float _EmissionIntensity;
                float _FireDecay;
                float _TempThreshold;
                float _TempGamma;
                float _UseTempRamp;
                float _HueShiftDegrees;
                float _SaturationScale;
                float _ContrastGamma;

                float _SoftParticleFade;
                float _EnableSoftParticles;
            CBUFFER_END

            float3 ApplyVfxColorGrading(float3 col, float hueDeg, float satScale, float contrastGamma)
            {
                float3 safeCol = max(col, 0.0);
                if (abs(hueDeg) > 0.01)
                {
                    float rad = hueDeg * (3.14159265 / 180.0);
                    float cosA = cos(rad);
                    float sinA = sin(rad);
                    float3 k = float3(0.57735027, 0.57735027, 0.57735027);
                    safeCol = safeCol * cosA + cross(k, safeCol) * sinA + k * dot(k, safeCol) * (1.0 - cosA);
                    safeCol = max(safeCol, 0.0);
                }
                float luma = dot(safeCol, float3(0.2126, 0.7152, 0.0722));
                safeCol = max(lerp(luma.xxx, safeCol, max(0.0, satScale)), 0.0);
                if (abs(contrastGamma - 1.0) > 0.001)
                {
                    safeCol = pow(max(safeCol, 1e-5), max(0.3, contrastGamma));
                }
                return safeCol;
            }

            float2 ComputeFlipbookUV(float2 uv, float frameIndex, float2 grid)
            {
                float totalFrames = max(1.0, grid.x * grid.y);
                float idx = fmod(max(0.0, floor(frameIndex)), totalFrames);
                float col = fmod(idx, grid.x);
                float row = floor(idx / grid.x);
                float flippedRow = (grid.y - 1.0) - row;
                return (uv + float2(col, flippedRow)) / grid;
            }

            float Eval6WayLight(float3 lightDirWS, float3 tangentWS, float3 bitangentWS, float3 normalWS, float3 rlt, float3 bbf)
            {
                float3x3 tbn = float3x3(tangentWS, bitangentWS, normalWS);
                float3 lTS = normalize(mul(tbn, lightDirWS));

                float lx = (lTS.x >= 0.0) ? rlt.r : rlt.g;
                float ly = (lTS.y >= 0.0) ? rlt.b : bbf.r;
                float lz = (lTS.z >= 0.0) ? bbf.b : bbf.g;

                float3 w = abs(lTS);
                float wSum = max(0.0001, w.x + w.y + w.z);
                return (lx * w.x + ly * w.y + lz * w.z) / wSum;
            }

            Varyings vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS, input.tangentOS);

                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = normInputs.normalWS;
                output.tangentWS = normInputs.tangentWS;
                output.bitangentWS = normInputs.bitangentWS;
                output.uv = input.uv0.xy;
                output.color = input.color;
                output.screenPos = ComputeScreenPos(posInputs.positionCS);
                output.progress = lerp(_FrameProgress, input.uv1.x, _UseParticleAge);
                output.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                float detTime = _VfxTime * step(0.5, _UseManualTime);
                float2 grid = max(float2(1.0, 1.0), _FlipbookGrid.xy);
                float totalFrames = max(1.0, grid.x * grid.y);
                float frameFloat = clamp(input.progress, 0.0, 0.9999) * (totalFrames - 1.0);
                float frameA = floor(frameFloat);
                float frameB = min(totalFrames - 1.0, frameA + 1.0);
                float blend = frac(frameFloat);

                float2 uvA = ComputeFlipbookUV(input.uv, frameA, grid);
                float2 uvB = ComputeFlipbookUV(input.uv, frameB, grid);

                float2 mvA = (SAMPLE_TEXTURE2D(_MVMap, sampler_MVMap, uvA).rg * 2.0 - 1.0) * float2(1.0, _FlipMotionVectorY);
                float2 mvB = (SAMPLE_TEXTURE2D(_MVMap, sampler_MVMap, uvB).rg * 2.0 - 1.0) * float2(1.0, _FlipMotionVectorY);

                float2 cellScale = 1.0 / grid;
                float2 flowDrift = sin((input.uv * _NoiseTilingScale + _FlowScrollSpeed.xy * detTime) * 6.2831853) * (0.0025 * _MotionVectorStrength) * cellScale;
                float2 warpedUvA = uvA - mvA * (blend * _MotionVectorStrength) * cellScale + flowDrift;
                float2 warpedUvB = uvB + mvB * ((1.0 - blend) * _MotionVectorStrength) * cellScale + flowDrift;

                float4 rlt = lerp(
                    SAMPLE_TEXTURE2D(_RLTMap, sampler_RLTMap, warpedUvA),
                    SAMPLE_TEXTURE2D(_RLTMap, sampler_RLTMap, warpedUvB),
                    blend);

                float4 bbf = lerp(
                    SAMPLE_TEXTURE2D(_BBFMap, sampler_BBFMap, warpedUvA),
                    SAMPLE_TEXTURE2D(_BBFMap, sampler_BBFMap, warpedUvB),
                    blend);

                float4 fireAlpha = lerp(
                    SAMPLE_TEXTURE2D(_FireAlphaMap, sampler_FireAlphaMap, warpedUvA),
                    SAMPLE_TEXTURE2D(_FireAlphaMap, sampler_FireAlphaMap, warpedUvB),
                    blend);

                float tempVal = lerp(
                    SAMPLE_TEXTURE2D(_TempMap, sampler_TempMap, warpedUvA).r,
                    SAMPLE_TEXTURE2D(_TempMap, sampler_TempMap, warpedUvB).r,
                    blend);

                // 6-Way directional lighting (Main + Additional URP 17 lights)
                float3 nWS = normalize(input.normalWS);
                float3 tWS = normalize(input.tangentWS);
                float3 bWS = normalize(input.bitangentWS);

                Light mainLight = GetMainLight();
                float main6Way = Eval6WayLight(mainLight.direction, tWS, bWS, nWS, rlt.rgb, bbf.rgb);
                float3 directLight = mainLight.color * (main6Way * mainLight.distanceAttenuation * _LightingResponse);

                #if defined(_ADDITIONAL_LIGHTS)
                    uint lightCount = GetAdditionalLightsCount();
                    for (uint li = 0u; li < lightCount; ++li)
                    {
                        Light addLight = GetAdditionalLight(li, input.positionWS);
                        float add6Way = Eval6WayLight(addLight.direction, tWS, bWS, nWS, rlt.rgb, bbf.rgb);
                        directLight += addLight.color * (add6Way * addLight.distanceAttenuation * _LightingResponse);
                    }
                #endif

                float cavityAO = saturate(dot(rlt.rgb, float3(0.33, 0.33, 0.34)) * 0.65 + bbf.b * 0.35);
                float3 ambientGI = (SampleSH(nWS) + 0.08) * _AmbientStrength * lerp(0.45, 1.0, cavityAO);
                float lightShade = smoothstep(0.04, 0.88, main6Way);
                float3 smokeBase = lerp(_ShadowTint.rgb, _SmokeAlbedo.rgb, lightShade);
                float3 litSmoke = smokeBase * (directLight + ambientGI);

                // Rim Fresnel highlight modulated by _FresnelPower
                float3 viewDirWS = normalize(GetWorldSpaceViewDir(input.positionWS));
                float rimFactor = pow(1.0 - saturate(abs(dot(nWS, viewDirWS))), max(0.5, _FresnelPower)) * 0.15;
                litSmoke += _SmokeAlbedo.rgb * (mainLight.color * rimFactor * _LightingResponse);

                // Fire emission
                float fireLuma = dot(fireAlpha.rgb, float3(0.30, 0.59, 0.11));
                float combinedTemp = lerp(tempVal, saturate(max(fireLuma * 1.15, tempVal * 0.90)), _UseFireAlphaMap);
                float fireMask = saturate((combinedTemp - _TempThreshold) / max(0.001, 1.0 - _TempThreshold));
                fireMask = pow(fireMask, _TempGamma);

                float3 nativeFire = lerp(
                    _EmissionColor.rgb * fireMask,
                    fireAlpha.rgb * _EmissionColor.rgb * lerp(0.72, 1.35, fireMask),
                    _UseFireAlphaMap);

                float3 rampColor = SAMPLE_TEXTURE2D(_TempRamp, sampler_TempRamp, float2(saturate(fireMask), 0.5)).rgb;
                float3 lutFire = rampColor * (fireMask * (0.45 + 0.85 * saturate(fireLuma * 1.6 + tempVal * 0.6)));

                float3 emission = lerp(nativeFire, lutFire, _UseTempRamp) * (_EmissionIntensity * _FireDecay);
                emission = emission / (1.0 + 0.18 * emission);

                float scatterMask = saturate(tempVal * 0.75 + fireLuma * 0.5) * bbf.r;
                float3 internalScatter = lerp(_EmissionColor.rgb, rampColor, _UseTempRamp) * (scatterMask * _InternalScatter * _FireDecay);

                float3 finalColor = (litSmoke + internalScatter + emission) * input.color.rgb;
                finalColor = ApplyVfxColorGrading(finalColor, _HueShiftDegrees, _SaturationScale, _ContrastGamma);
                finalColor = MixFog(finalColor, input.fogFactor);

                // Opacity & erosion
                float srcAlpha = lerp(rlt.a, fireAlpha.a, _UseFireAlphaMap);
                float alpha = saturate(srcAlpha * _AlphaScale) * input.color.a;
                if (_AlphaErosion > 0.001)
                {
                    alpha = smoothstep(_AlphaErosion, _AlphaErosion + max(0.01, _ErosionSoftness), alpha);
                }

                // Soft particles depth fade
                if (_EnableSoftParticles > 0.5)
                {
                    float2 screenUV = input.screenPos.xy / max(0.0001, input.screenPos.w);
                    float rawSceneDepth = SampleSceneDepth(screenUV);
                    float sceneEyeDepth = LinearEyeDepth(rawSceneDepth, _ZBufferParams);
                    float partEyeDepth = LinearEyeDepth(input.positionCS.z, _ZBufferParams);
                    float depthFade = saturate((sceneEyeDepth - partEyeDepth) / max(0.01, _SoftParticleFade));
                    alpha *= depthFade;
                }

                return half4(finalColor, saturate(alpha));
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Particles/Unlit"
}
