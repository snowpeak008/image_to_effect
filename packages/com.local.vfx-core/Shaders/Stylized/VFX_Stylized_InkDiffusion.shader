Shader "VFXCore/Stylized Ink Diffusion"
{
    Properties
    {
        [Header(Five Tone Sumi e Ink Palette)]
        _WashInkColor ("Wash Ink Color (Pale Mist)", Color) = (0.420, 0.459, 0.510, 1.0)
        _MidInkColor ("Mid Ink Color (Rich Sumi)", Color) = (0.118, 0.137, 0.169, 1.0)
        _CoreInkColor ("Core Ink Color (Charred Sumi)", Color) = (0.024, 0.031, 0.047, 1.0)
        _InkDensityContrast ("Ink Pigment Contrast", Range(0.4, 3.0)) = 1.18
        _Opacity ("Overall Ink Opacity", Range(0.0, 2.0)) = 1.0

        [Header(Main Ink Wash Texture)]
        _MainTex ("Ink Wash Cloud Texture", 2D) = "white" {}
        _MainScroll ("Main UV Scroll (XY)", Vector) = (0.0, 0.0, 0.0, 0.0)
        [Toggle] _UseMainRAsAlpha ("Use Main Red Channel As Density", Float) = 1
        _RadialSoftMask ("Optional Built-in Radial Soft Falloff", Range(0.0, 1.0)) = 0.25

        [Header(Fluid Rice Paper Diffusion Flow)]
        _FlowTex ("Seamless Flow Noise Texture (RG)", 2D) = "gray" {}
        _FlowScroll ("Flow UV Scroll (XY)", Vector) = (0.06, 0.10, 0.0, 0.0)
        _FlowStrength ("Ink Diffusion Distortion Strength", Range(0.0, 0.45)) = 0.085
        _FlowSpreadByAge ("Radial Diffusion Push By Age", Range(0.0, 0.4)) = 0.09

        [Header(Wet Edge Darkening and Soft Dissolve)]
        _DissolveAmount ("Diffusion Dissolve Progress", Range(0.0, 1.0)) = 0.0
        _InkEdgeThreshold ("Base Natural Ink Edge Threshold", Range(0.02, 0.55)) = 0.16
        _DissolveSoftness ("Soft Ink Edge Feather", Range(0.02, 0.45)) = 0.16
        _WetEdgeWidth ("Wet Edge Pigment Pooling Width", Range(0.01, 0.35)) = 0.11
        _WetEdgeStrength ("Wet Edge Darkening Strength", Range(0.0, 1.5)) = 0.72

        [Header(Rice Paper Fiber Grain)]
        _PaperGrainTex ("Xuan Paper Fiber Grain Texture", 2D) = "gray" {}
        _PaperGrainStrength ("Paper Fiber Grain Strength", Range(0.0, 1.0)) = 0.36
        _PaperToothAlpha ("Dry Paper Fiber Alpha Breakup", Range(0.0, 0.6)) = 0.18

        [Header(Restrained Cinnabar or Gold Core Accent)]
        [HDR] _AccentColor ("Accent Color (HDR Cinnabar/Gold)", Color) = (2.6, 0.36, 0.14, 1.0)
        _AccentIntensity ("Accent Intensity", Range(0.0, 5.0)) = 0.65
        _AccentMaskPower ("Accent Core Concentration Power", Range(1.0, 12.0)) = 4.5
        _AccentDecay ("Accent Rapid Decay Progress", Range(0.0, 1.0)) = 0.0

        [Header(Darkroom Soft Mist Halo)]
        _DarkroomMistRimColor ("Darkroom Mist Rim Color", Color) = (0.722, 0.769, 0.831, 1.0)
        _DarkroomMistStrength ("Darkroom Mist Rim Strength", Range(0.0, 1.5)) = 0.32
        _MainLightTint ("Main Light Paper Harmony", Range(0.0, 0.5)) = 0.14

        [Header(Soft Particles and Custom1)]
        [Toggle(_USE_SOFT_PARTICLES)] _UseSoftParticles ("Enable Soft Particles (Off For Ground Wash)", Float) = 0
        _SoftParticleFade ("Soft Particle Fade Distance", Range(0.0, 5.0)) = 0.35
        [Toggle(_USE_CUSTOM_STREAMS)] _UseCustomStreams ("Use Custom1 (x:Diffuse/Dissolve y:FlowMult z:AccentDecay w:UVPhase)", Float) = 0

        [Header(Render States)]
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend (10=Alpha Recommended)", Float) = 10
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull Mode", Float) = 0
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

            #pragma shader_feature_local _USE_SOFT_PARTICLES
            #pragma shader_feature_local _USE_CUSTOM_STREAMS

            #ifdef _USE_SOFT_PARTICLES
                #define VFX_USE_DEPTH_TEXTURE
            #endif

            #include "../VFXCommon.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_MainTex);       SAMPLER(sampler_MainTex);
            TEXTURE2D(_FlowTex);       SAMPLER(sampler_FlowTex);
            TEXTURE2D(_PaperGrainTex); SAMPLER(sampler_PaperGrainTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _WashInkColor;
                half4 _MidInkColor;
                half4 _CoreInkColor;
                half _InkDensityContrast;
                half _Opacity;

                float4 _MainTex_ST;
                float4 _MainScroll;
                half _UseMainRAsAlpha;
                half _RadialSoftMask;

                float4 _FlowTex_ST;
                float4 _FlowScroll;
                float _FlowStrength;
                float _FlowSpreadByAge;

                half _DissolveAmount;
                half _InkEdgeThreshold;
                half _DissolveSoftness;
                half _WetEdgeWidth;
                half _WetEdgeStrength;

                float4 _PaperGrainTex_ST;
                half _PaperGrainStrength;
                half _PaperToothAlpha;

                half4 _AccentColor;
                half _AccentIntensity;
                half _AccentMaskPower;
                half _AccentDecay;

                half4 _DarkroomMistRimColor;
                half _DarkroomMistStrength;
                half _MainLightTint;

                float _SoftParticleFade;

                float _SrcBlend;
                float _DstBlend;
                float _Cull;
                float _ZWrite;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color       : COLOR;
                float2 uv         : TEXCOORD0;
                #ifdef _USE_CUSTOM_STREAMS
                float4 custom1    : TEXCOORD1;
                #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS  : SV_POSITION;
                half4 color        : COLOR;
                float4 uvRawMain   : TEXCOORD0; // xy = raw UV [0..1], zw = mainUV
                float4 uvFlowGrain : TEXCOORD1; // xy = flowUV, zw = paperGrainUV
                float2 eyeFog      : TEXCOORD2; // x = eyeDepth, y = fogFactor
                #ifdef _USE_CUSTOM_STREAMS
                float4 custom1     : TEXCOORD3;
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

                float2 phaseShift = float2(0.0, 0.0);
                #ifdef _USE_CUSTOM_STREAMS
                phaseShift = float2(input.custom1.w, input.custom1.w * 0.63);
                output.custom1 = input.custom1;
                #endif

                float2 mainUV = TRANSFORM_TEX(input.uv, _MainTex);
                float2 flowUV = TRANSFORM_TEX(input.uv, _FlowTex) + phaseShift;
                float2 grainUV = TRANSFORM_TEX(input.uv, _PaperGrainTex) + phaseShift * 0.5;

                output.uvRawMain = float4(input.uv, mainUV);
                output.uvFlowGrain = float4(flowUV, grainUV);
                output.eyeFog = float2(-posInputs.positionVS.z, ComputeFogFactor(posInputs.positionCS.z));

                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half diffusionProgress = (half)0.0;
                float flowMult = 1.0;
                half accentDecayAdd = (half)0.0;

                #ifdef _USE_CUSTOM_STREAMS
                diffusionProgress = saturate((half)input.custom1.x);
                flowMult = max(0.0, input.custom1.y);
                accentDecayAdd = saturate((half)input.custom1.z);
                #endif

                float2 rawUV = input.uvRawMain.xy;
                float2 centeredUV = rawUV - 0.5;

                // Dual-layer gentle fluid diffusion UV warp (ink spreading into water & Xuan paper)
                float2 flowUV1 = VFXScrollUV(input.uvFlowGrain.xy, _FlowScroll.xy);
                float2 flowUV2 = VFXScrollUV(input.uvFlowGrain.xy * 1.43 + float2(0.37, 0.19), -_FlowScroll.xy * 0.65);
                half2 flowSample1 = SAMPLE_TEXTURE2D(_FlowTex, sampler_FlowTex, flowUV1).rg;
                half2 flowSample2 = SAMPLE_TEXTURE2D(_FlowTex, sampler_FlowTex, flowUV2).rg;
                half2 blendedFlow = (flowSample1 + flowSample2) * (half)0.5;

                float ageSpreadScale = 1.0 + (float)diffusionProgress * 0.85;
                float2 fluidOffset = VFXComputeDistortOffset(blendedFlow, _FlowStrength * flowMult * ageSpreadScale);

                // Subtle outward capillary expansion as Custom1.x advances
                float2 radialPush = -centeredUV * ((float)diffusionProgress * _FlowSpreadByAge);
                float2 diffusedMainUV = VFXScrollUV(input.uvRawMain.zw, _MainScroll.xy) + fluidOffset + radialPush;

                half4 mainSample = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, diffusedMainUV);
                half rawDensity = lerp(mainSample.a, mainSample.r, saturate(_UseMainRAsAlpha));

                // Optional soft radial vignette prevents quad clipping on flowing ink clouds
                half radialDist = (half)length(centeredUV * 2.0);
                half radialFade = (half)1.0 - smoothstep((half)0.55, (half)1.0, radialDist);
                rawDensity *= lerp((half)1.0, radialFade, saturate(_RadialSoftMask));

                // Xuan paper fiber grain breaks up smooth gradients and eliminates glossy plastic sheen
                half paperGrain = SAMPLE_TEXTURE2D(_PaperGrainTex, sampler_PaperGrainTex, input.uvFlowGrain.zw).r;
                half grainSigned = (paperGrain - (half)0.5) * (half)2.0;
                half density = saturate(rawDensity + grainSigned * (_PaperGrainStrength * (half)0.16) * rawDensity);

                // Soft capillary dissolve threshold + wet-edge pigment pooling ring
                half totalDissolve = saturate(_DissolveAmount + diffusionProgress);
                half dissolveThresh = lerp(_InkEdgeThreshold, (half)1.05, totalDissolve);
                half safeSoft = max(_DissolveSoftness, (half)0.01);
                half safeWetWidth = max(_WetEdgeWidth, (half)0.005);

                half texturePresence = smoothstep((half)0.002, (half)0.08, rawDensity);
                half softInkAlpha = smoothstep(max((half)0.001, dissolveThresh - safeSoft), dissolveThresh + safeSoft, density) * texturePresence;
                half endFade = smoothstep((half)1.0, (half)0.88, totalDissolve);

                // Wet-Edge Darkening: pigment concentrates organically along the evaporating boundary
                half edgeBand = saturate((half)1.0 - abs(density - dissolveThresh) / safeWetWidth);
                half wetEdgeMask = edgeBand * softInkAlpha * endFade;

                // Five-Tone Sumi-e ink ramp (Pale Mist -> Wash -> Transitional -> Rich Mid -> Charred Core)
                half toneInput = saturate(pow(max(density, (half)1e-4), (half)1.0 / max(_InkDensityContrast, (half)0.1)));
                toneInput = saturate(toneInput + wetEdgeMask * (_WetEdgeStrength * (half)0.52) - grainSigned * (_PaperGrainStrength * (half)0.08));

                half3 mistOuterColor = lerp(_WashInkColor.rgb, _DarkroomMistRimColor.rgb, (half)0.32);
                half3 tone12 = lerp(mistOuterColor, _WashInkColor.rgb, smoothstep((half)0.0, (half)0.28, toneInput));
                half3 tone23 = lerp(tone12, lerp(_WashInkColor.rgb, _MidInkColor.rgb, (half)0.55), smoothstep((half)0.22, (half)0.54, toneInput));
                half3 tone34 = lerp(tone23, _MidInkColor.rgb, smoothstep((half)0.48, (half)0.76, toneInput));
                half3 sumiRGB = lerp(tone34, _CoreInkColor.rgb, smoothstep((half)0.72, (half)0.96, toneInput));

                // Concentrate extra dark pigment on the wet-edge band so edges read like real wet ink on Xuan paper
                half3 wetEdgeColor = lerp(_MidInkColor.rgb, _CoreInkColor.rgb, (half)0.68);
                sumiRGB = lerp(sumiRGB, wetEdgeColor, saturate(wetEdgeMask * _WetEdgeStrength));

                // Subtle environment lighting harmony + automatic darkroom awareness (studio fallback prevents dead collapse)
                Light mainLight = GetMainLight();
                half3 safeLightColor = max(half3(mainLight.color), half3(0.0, 0.0, 0.0));
                half lightEnergy = dot(safeLightColor, half3(0.333, 0.333, 0.333));
                half hasMainLight = step((half)0.01, lightEnergy);
                half darkroomFactor = (half)1.0 - smoothstep((half)0.05, (half)0.55, lightEnergy);

                half3 effectiveLight = lerp(half3(0.86, 0.89, 0.94), safeLightColor, hasMainLight);
                half3 paperTint = lerp(half3(1.0, 1.0, 1.0), effectiveLight, saturate(_MainLightTint));

                // Soft darkroom mist halo ONLY in low-density outer wash (never a hard glowing wire)
                half lowDensityHalo = smoothstep((half)0.05, (half)0.36, density) * ((half)1.0 - smoothstep((half)0.30, (half)0.74, density));
                half mistWeight = lowDensityHalo * _DarkroomMistStrength * lerp((half)0.38, (half)1.0, darkroomFactor);
                sumiRGB = lerp(sumiRGB * paperTint, _DarkroomMistRimColor.rgb, saturate(mistWeight * (half)0.65));

                // Restrained cinnabar / pale-gold core glow (only highest core density, decays rapidly with Custom1.z)
                half accentLife = saturate((half)1.0 - saturate(_AccentDecay + accentDecayAdd));
                accentLife *= accentLife;
                half coreAccentMask = (density > (half)1e-4) ? pow(density, max(_AccentMaskPower, (half)1.0)) : (half)0.0;
                half accentMask = saturate(coreAccentMask * accentLife * softInkAlpha);
                half3 finalRGB = sumiRGB * input.color.rgb + _AccentColor.rgb * (accentMask * _AccentIntensity) * input.color.rgb;

                // Soft feathered opacity with subtle dry paper fiber tooth
                half fiberAlphaMod = lerp((half)1.0, lerp((half)0.78, (half)1.08, paperGrain), saturate(_PaperToothAlpha));
                half finalAlpha = softInkAlpha * endFade * fiberAlphaMod * _Opacity * _WashInkColor.a * input.color.a;

                #ifdef _USE_SOFT_PARTICLES
                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS.xy);
                half softFade = VFXComputeSoftParticleFade(screenUV, input.eyeFog.x, _SoftParticleFade);
                finalAlpha *= softFade;
                #endif

                finalAlpha = saturate(finalAlpha);

                half isAdditive = step(abs(_DstBlend - 1.0), 0.5);
                finalRGB = VFXApplyFog(finalRGB, input.eyeFog.y, isAdditive);

                return half4(finalRGB, finalAlpha);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
