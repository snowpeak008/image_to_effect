Shader "VFXCore/URP Decal Ground Impact"
{
    Properties
    {
        [Header(Crater Scorch Base Decal)]
        _MainTex ("Crater Scorch Mask Texture", 2D) = "white" {}
        _CraterTint ("Crater Scorch Base Tint", Color) = (0.06, 0.05, 0.05, 0.92)
        _CraterContrast ("Crater Mask Contrast", Range(0.25, 4.0)) = 1.2
        [Toggle] _UseMainRAsAlpha ("Use Main Red Channel As Crater Alpha", Float) = 1

        [Header(Glowing Fissure Cracks)]
        _CrackTex ("Crack Fissure Mask Texture", 2D) = "black" {}
        _CrackScroll ("Crack Flow Scroll (XY)", Vector) = (0.0, 0.0, 0.0, 0.0)
        [HDR] _EmissiveColor ("Crack Emissive Color (HDR)", Color) = (3.8, 1.05, 0.18, 1.0)
        _EmissiveIntensity ("Crack Emissive Intensity", Range(0.0, 12.0)) = 1.6
        _CrackThreshold ("Crack Cutoff Threshold", Range(0.05, 0.95)) = 0.42
        _CrackSoftness ("Crack Edge Softness", Range(0.005, 0.4)) = 0.08
        _PulseSpeed ("Crack Heat Pulse Speed", Range(0.0, 16.0)) = 3.2
        _PulseAmplitude ("Crack Heat Pulse Amplitude", Range(0.0, 0.8)) = 0.25
        _CoolDownProgress ("Crack Cooldown To Ash", Range(0.0, 1.0)) = 0.0

        [Header(Charred Scorch And Radial Cooldown)]
        _RadialCooldownStrength ("Radial Outside-In Cooldown", Range(0.0, 1.5)) = 0.0
        _ScorchDarkness ("Charred Soot Darkness", Range(0.0, 1.5)) = 0.0
        _ScorchRadius ("Charred Soot Radius", Range(0.2, 1.5)) = 0.88
        _ScorchSoftness ("Charred Soot Edge Softness", Range(0.05, 0.8)) = 0.35

        [Header(Radial Footprint and Volume Falloff)]
        _RadialRadius ("Radial Footprint Radius", Range(0.1, 1.0)) = 0.92
        _RadialSoftness ("Radial Edge Softness", Range(0.02, 0.8)) = 0.28
        _VerticalFade ("Projection Box Vertical Fade", Range(0.01, 0.5)) = 0.18
        [Toggle(_USE_SLOPE_FADE)] _UseSlopeFade ("Fade Out On Steep Vertical Walls", Float) = 1
        _SlopeCutoff ("Slope Normal Cutoff", Range(0.0, 0.9)) = 0.32
        _SlopeSoftness ("Slope Fade Softness", Range(0.02, 0.5)) = 0.22

        [Header(Impact Fade and Dissolve)]
        [Toggle(_USE_DISSOLVE)] _UseDissolve ("Enable Decal Dissolve", Float) = 1
        _DissolveTex ("Dissolve Noise Texture", 2D) = "white" {}
        _FadeAmount ("Decal Fade and Dissolve Amount", Range(0.0, 1.0)) = 0.0
        _DissolveSoftness ("Dissolve Softness", Range(0.005, 0.4)) = 0.10
        _EdgeWidth ("Dissolve Burn Edge Width", Range(0.0, 0.35)) = 0.06
        [HDR] _EdgeColor ("Dissolve Edge Color (HDR)", Color) = (2.8, 0.8, 0.15, 1.0)

        [Header(Optional LUT Crack Remapping 256x4)]
        [Toggle(_USE_LUT)] _UseLut ("Enable 256x4 LUT For Cracks", Float) = 0
        [NoScaleOffset] _LutTex ("LUT Texture (256x4)", 2D) = "white" {}
        _LutRow ("LUT Row Index (0=Top)", Float) = 0
        _LutRowCount ("LUT Total Rows", Float) = 4
        _LutPower ("LUT Gradient Power", Range(0.1, 4.0)) = 1.0

        [Header(Particle Custom Streams TEXCOORD1)]
        [Toggle(_USE_CUSTOM_STREAMS)] _UseCustomStreams ("Use Custom1 (x:FadeAdd y:GlowMult z:CoolAdd w:UVShift)", Float) = 0

        [Header(Render States)]
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend (10=Alpha Recommended)", Float) = 10
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull Mode (1=Front Safe Inside Box)", Float) = 1
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent-50"
            "IgnoreProjector" = "True"
            "DisableBatching" = "True"
            "PreviewType" = "Box"
        }

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend [_SrcBlend] [_DstBlend]
            Cull [_Cull]
            ZWrite Off
            ZTest Greater

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #pragma shader_feature_local _USE_SLOPE_FADE
            #pragma shader_feature_local _USE_DISSOLVE
            #pragma shader_feature_local _USE_LUT
            #pragma shader_feature_local _USE_CUSTOM_STREAMS

            #define VFX_USE_DEPTH_TEXTURE
            #include "../VFXCommon.hlsl"

            TEXTURE2D(_MainTex);     SAMPLER(sampler_MainTex);
            TEXTURE2D(_CrackTex);    SAMPLER(sampler_CrackTex);
            TEXTURE2D(_DissolveTex); SAMPLER(sampler_DissolveTex);
            TEXTURE2D(_LutTex);      SAMPLER(sampler_LutTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _CraterTint;
                half _CraterContrast;
                half _UseMainRAsAlpha;

                float4 _CrackTex_ST;
                float4 _CrackScroll;
                half4 _EmissiveColor;
                half _EmissiveIntensity;
                half _CrackThreshold;
                half _CrackSoftness;
                float _PulseSpeed;
                half _PulseAmplitude;
                half _CoolDownProgress;

                half _RadialCooldownStrength;
                half _ScorchDarkness;
                half _ScorchRadius;
                half _ScorchSoftness;

                half _RadialRadius;
                half _RadialSoftness;
                half _VerticalFade;
                half _SlopeCutoff;
                half _SlopeSoftness;

                float4 _DissolveTex_ST;
                half _FadeAmount;
                half _DissolveSoftness;
                half _EdgeWidth;
                half4 _EdgeColor;

                half _LutRow;
                half _LutRowCount;
                half _LutPower;

                float _SrcBlend;
                float _DstBlend;
                float _Cull;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color       : COLOR;
                #ifdef _USE_CUSTOM_STREAMS
                float4 custom1    : TEXCOORD1;
                #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color       : COLOR;
                #ifdef _USE_CUSTOM_STREAMS
                float4 custom1    : TEXCOORD0;
                #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = posInputs.positionCS;
                output.color = input.color;

                #ifdef _USE_CUSTOM_STREAMS
                output.custom1 = input.custom1;
                #endif

                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half fadeAdd = (half)0.0;
                half glowMult = (half)1.0;
                half coolAdd = (half)0.0;
                float uvShift = 0.0;

                #ifdef _USE_CUSTOM_STREAMS
                fadeAdd = (half)input.custom1.x;
                glowMult = max((half)0.0, (half)input.custom1.y);
                coolAdd = (half)input.custom1.z;
                uvShift = input.custom1.w;
                #endif

                // Reconstruct opaque scene world position from _CameraDepthTexture (no DBuffer required)
                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS.xy);
                float rawDepth = SampleSceneDepth(screenUV);

                #if UNITY_REVERSED_Z
                    if (rawDepth <= 0.00001)
                    {
                        discard;
                    }
                    float deviceDepth = rawDepth;
                #else
                    if (rawDepth >= 0.99999)
                    {
                        discard;
                    }
                    float deviceDepth = lerp(UNITY_NEAR_CLIP_VALUE, 1.0, rawDepth);
                #endif

                float3 worldPos = ComputeWorldSpacePosition(screenUV, deviceDepth, UNITY_MATRIX_I_VP);
                float3 localPos = TransformWorldToObject(worldPos);

                // Clip outside the projector unit cube [-0.5, 0.5]^3
                clip(0.5 - abs(localPos));

                // Map XZ plane of the projector box to [0, 1] decal UVs
                float2 decalUV = localPos.xz + 0.5;

                // Soft vertical box boundary falloff
                half verticalMask = saturate((half)((0.5 - abs(localPos.y)) / max((float)_VerticalFade, 0.001)));

                // Optional slope angle attenuation prevents texture stretching on vertical walls
                half slopeMask = (half)1.0;
                #ifdef _USE_SLOPE_FADE
                float3 dpdx = ddx(worldPos);
                float3 dpdy = ddy(worldPos);
                float3 surfNormalWS = SafeNormalize(cross(dpdy, dpdx));
                float3 projectorUpWS = SafeNormalize(TransformObjectToWorldDir(float3(0.0, 1.0, 0.0)));
                half alignment = (half)abs(dot(surfNormalWS, projectorUpWS));
                slopeMask = smoothstep(_SlopeCutoff, saturate(_SlopeCutoff + max(_SlopeSoftness, (half)0.01)), alignment);
                #endif

                // Built-in radial circular footprint falloff
                float2 centeredUV = decalUV * 2.0 - 1.0;
                half radialDist = (half)length(centeredUV);
                half radialSoft = max(_RadialSoftness, (half)0.005);
                half radialMask = (half)1.0 - smoothstep(_RadialRadius - radialSoft, _RadialRadius, radialDist);

                // Sample base scorch/crater stain texture with reinforced deep charcoal pit weight for Daylight readability
                float2 mainUV = TRANSFORM_TEX(decalUV, _MainTex);
                half4 mainSample = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, mainUV);
                half rawCraterAlpha = lerp(mainSample.a, mainSample.r, saturate(_UseMainRAsAlpha));
                half craterMask = (rawCraterAlpha > (half)1e-5) ? pow(max(rawCraterAlpha, (half)1e-5), _CraterContrast) : (half)0.0;

                // Sample fissure crack mask with pulsing heat & cooldown curve (respects alpha for straight-alpha RGBA crack textures)
                float2 crackUV = VFXScrollUV(TRANSFORM_TEX(decalUV, _CrackTex), _CrackScroll.xy) + float2(uvShift, 0.0);
                half4 crackTexSample = SAMPLE_TEXTURE2D(_CrackTex, sampler_CrackTex, crackUV);
                half crackSample = crackTexSample.r * crackTexSample.a;
                half crackMask = smoothstep(_CrackThreshold, _CrackThreshold + max(_CrackSoftness, (half)0.002), crackSample);

                // Anchor charred pit core under fissures so craters stay boldly dark & grounded even on bright Daylight floors
                half pitCoreMask = ((half)1.0 - smoothstep((half)0.16, (half)0.86, radialDist)) * (half)0.92;
                half scorchPresence = smoothstep((half)0.015, (half)0.20, max(rawCraterAlpha, crackSample));
                craterMask = saturate(max(craterMask, pitCoreMask * scorchPresence));

                // Sample dissolve noise once so both charred soot breakup and final dissolve share the tap
                float2 dissUV = TRANSFORM_TEX(decalUV, _DissolveTex);
                half dissolveNoise = SAMPLE_TEXTURE2D(_DissolveTex, sampler_DissolveTex, dissUV).r;

                // Optional radial outside-in cooldown: outer fissure tips cool to charcoal first while inner pit stays glowing
                float baseCooldown = saturate((float)_CoolDownProgress + (float)coolAdd);
                float radialCoolStrength = max(0.0, (float)_RadialCooldownStrength);
                float localCooldown = saturate(
                    baseCooldown * (1.0 + radialCoolStrength * 0.45)
                    + (float)radialDist * radialCoolStrength
                    - radialCoolStrength * 0.22
                );
                half cooldown = (half)localCooldown;

                half pulse = (half)(1.0 + sin(_Time.y * _PulseSpeed) * (float)_PulseAmplitude);
                half crackHeat = saturate((half)1.0 - cooldown) * max(pulse, (half)0.0);

                half3 crackColor = _EmissiveColor.rgb;
                #ifdef _USE_LUT
                half lutKey = pow(max(crackSample * crackHeat, (half)1e-4), _LutPower);
                half4 lutSample = VFXSampleLUT(TEXTURE2D_ARGS(_LutTex, sampler_LutTex), lutKey, _LutRow, _LutRowCount);
                crackColor = lutSample.rgb * max(_EmissiveIntensity, (half)0.1);
                #else
                crackColor *= _EmissiveIntensity;
                #endif

                // Keep charred crater strictly dark charcoal rather than washed out by bright texture RGB
                half3 craterRGB = _CraterTint.rgb * lerp(half3(1.0, 1.0, 1.0), mainSample.rgb, (half)0.25) * input.color.rgb;

                // Optional heavy charred soot halo between cracks (0 when _ScorchDarkness == 0 for 100% backward compatibility)
                half scorchDark = max((half)0.0, _ScorchDarkness);
                half scorchAlpha = (half)0.0;
                if (scorchDark > (half)1e-4)
                {
                    float sootAngle = atan2(centeredUV.y, centeredUV.x + 1e-5);
                    half angularBreakup = (half)(0.5 + 0.28 * sin(sootAngle * 5.0 + (float)radialDist * 6.0) + 0.22 * cos(sootAngle * 11.0 - (float)radialDist * 9.0));
                    half sootNoise = saturate(lerp(angularBreakup, dissolveNoise, (half)0.65) * (half)0.6 + rawCraterAlpha * (half)0.4);
                    half scorchSoft = max(_ScorchSoftness, (half)0.02);
                    half scorchRadial = (half)1.0 - smoothstep(max(_ScorchRadius - scorchSoft, (half)0.0), _ScorchRadius, radialDist);
                    half scorchCore = (half)1.0 - smoothstep((half)0.08, max(_ScorchRadius * (half)0.62, (half)0.12), radialDist);
                    half scorchShape = saturate(max(scorchCore, scorchRadial * lerp((half)0.42, (half)1.18, sootNoise)));
                    half scorchWeight = saturate(scorchShape * scorchDark);
                    half3 sootCharColor = half3(0.025, 0.020, 0.018) * input.color.rgb;
                    craterRGB = lerp(craterRGB, sootCharColor, scorchWeight * (half)0.92);
                    scorchAlpha = saturate(scorchWeight * (half)0.88);
                }

                // Cooled outer fissures darken into deep charred stone cracks once radial cooldown extinguishes them
                half cooledCrackChar = crackMask * cooldown * saturate((half)radialCoolStrength);
                craterRGB = lerp(craterRGB, half3(0.015, 0.012, 0.012) * input.color.rgb, cooledCrackChar * (half)0.85);

                half3 fissureGlow = crackColor * (crackMask * crackHeat * glowMult) * input.color.rgb;

                half3 finalRGB = craterRGB + fissureGlow;
                half craterAlpha = max(craterMask * _CraterTint.a, scorchAlpha);
                half combinedFootprint = saturate(max(craterAlpha, crackMask * max(crackHeat, (half)0.88)));
                half finalAlpha = combinedFootprint * radialMask * verticalMask * slopeMask * input.color.a;

                // Natural dissolve & dissipation over time
                half fadeProgress = saturate(_FadeAmount + fadeAdd);
                #ifdef _USE_DISSOLVE
                half edgeMask = (half)0.0;
                half dissolveAlpha = VFXComputeDissolve(
                    dissolveNoise,
                    fadeProgress,
                    _DissolveSoftness,
                    _EdgeWidth,
                    edgeMask
                );
                finalRGB += _EdgeColor.rgb * edgeMask * crackHeat * input.color.rgb;
                finalAlpha *= dissolveAlpha;
                #else
                finalAlpha *= ((half)1.0 - fadeProgress);
                #endif

                finalAlpha = saturate(finalAlpha);

                // Compute fog at the actual projected ground worldPos
                float4 groundCS = TransformWorldToHClip(worldPos);
                float fogFactor = ComputeFogFactor(groundCS.z);
                half isAdditive = step(abs(_DstBlend - 1.0), 0.5);
                finalRGB = VFXApplyFog(finalRGB, fogFactor, isAdditive);

                return half4(finalRGB, finalAlpha);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
